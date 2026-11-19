// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115SubTickHook
// @purpose: Implements Option A ISubTickFrameHook for SLUS_011.15 with $gp VSync stride detection, pad override injection, --jit-bringup assert handling, and read-only guest RAM enforcement.
// @depends-on: System.Diagnostics, System.Reflection, System.Runtime.Loader, reStation.Contracts, reStation.Core.Bringup, reStation.Core.Cpu, HMBackToNatureRecomp.Module.Contracts, HMBackToNatureRecomp.Module.Overlays, HMBackToNatureRecomp.Module.Video
// @exports: Slus01115SubTickHook

using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Video;
using reStation.Contracts;
using reStation.Core.Bringup;
using reStation.Core.Cpu;

namespace HMBackToNatureRecomp.Module.Hooks;

/// <summary>
/// <see cref="ISubTickFrameHook"/> for Harvest Moon: Back to Nature (<c>SLUS_011.15</c>).
/// Reads the <c>0($gp)</c> VSync stride, disables smoothing during <c>480i</c> interlace or non-gameplay
/// transitions, interpolates isometric camera state, and enforces read-only guest RAM protection while
/// <see cref="IReStationCpu.InSubTickRender"/> is active.
/// </summary>
public sealed class Slus01115SubTickHook : ISubTickFrameHook, IDisposable
{
    /// <summary>Resident GPU ordering-table flush and buffer-swap entrypoint (<c>hm_gpu_swap_buffers_and_draw_ot</c>).</summary>
    public const uint HmGpuSwapBuffersAndDrawOtPc = 0x8001B118U;

    /// <summary>Resident per-frame VSync and pad poll barrier (<c>hm_frame_sync_and_poll</c>).</summary>
    public const uint HmFrameSyncAndPollPc = 0x80011C24U;

    /// <summary>Resident VSync/DrawSync/CD async wait helper (<c>hm_wait_vsync_and_cd_sync</c>).</summary>
    public const uint HmWaitVsyncAndCdSyncPc = 0x80012D30U;

    /// <summary>Resident VSync callback and buffer swap (<c>sys_run_vsync_cb_and_swap</c>).</summary>
    public const uint SysRunVsyncCbAndSwapPc = 0x80011334U;

    /// <summary>Resident OT reset helper (<c>hm_gpu_reset_ot_and_sprites</c>).</summary>
    public const uint HmGpuResetOtAndSpritesPc = 0x8001B074U;

    /// <summary>Resident VSync stride setter (<c>sys_set_vsync_stride</c>).</summary>
    public const uint SysSetVsyncStridePc = 0x80011F2CU;

    /// <summary>Resident retail assert halt stub (<c>break 0x400; jr $ra; li $v0, 1</c>).</summary>
    public const uint SysAssertFailPc = 0x800129E8U;

    /// <summary>Resident PsyQ VSync wait loop entrypoint (<c>VSYNC_OBJ_178</c>) and counter address.</summary>
    public const uint VSyncWaitPc = Slus01115VSyncHelper.VSyncWaitPc, VSyncCounterAddr = Slus01115VSyncHelper.VSyncCounterAddr;

    /// <summary>Resident <c>HmEngineState.fade_state</c> word (<c>0x8005E384 + 0x40</c>); non-zero indicates active fade transition.</summary>
    public const uint FadeStateAddr = 0x8005E3C4U;

    /// <summary>Resident <c>HmCameraIsoState</c> base (<c>0x80061DE8</c>).</summary>
    public const uint CameraIsoStateAddr = Slus01115SubTickRamGuard.CameraIsoStateAddr;

    private static readonly Func<PsxCpu, int, (byte LeftX, byte LeftY, byte RightX, byte RightY)>? s_getControllerAxes = CreateAxesAccessor();
    private readonly IReStationHostEx? _host;
    private readonly Func<long> _timestampProvider;
    private readonly Func<(ushort OrMask, ushort ClearMask)>? _pendingPadOverrideProvider;
    private readonly bool _jitBringupFailFast;
    private readonly Slus01115SubTickRamGuard _ramGuard = new();
    private long _lastFrameTicks = -1;

    /// <summary>Initializes a new <see cref="Slus01115SubTickHook"/> instance.</summary>
    public Slus01115SubTickHook(
        IReStationHostEx? host = null,
        IsometricVramGuard? vramGuard = null,
        DualSlotOverlayTracker? overlayTracker = null,
        uint subTickEntryPc = HmGpuSwapBuffersAndDrawOtPc,
        Func<long>? timestampProvider = null,
        long? tickFrequency = null,
        Func<(ushort OrMask, ushort ClearMask)>? pendingPadOverrideProvider = null,
        bool? jitBringupFailFast = null)
    {
        _host = host;
        VramGuard = vramGuard ?? new IsometricVramGuard();
        OverlayTracker = overlayTracker;
        SubTickEntryPc = subTickEntryPc;
        _timestampProvider = timestampProvider ?? Stopwatch.GetTimestamp;
        TickFrequency = Math.Max(1L, tickFrequency ?? Stopwatch.Frequency);
        _pendingPadOverrideProvider = pendingPadOverrideProvider;
        _jitBringupFailFast = jitBringupFailFast ?? IsJitBringupActive();
    }

    /// <inheritdoc />
    public uint SubTickEntryPc { get; }

    /// <summary>Gets the timestamp counter frequency in ticks per second used for sub-frame pacing.</summary>
    public long TickFrequency { get; }

    /// <inheritdoc />
    public uint MaxSubTickCycles { get; set; } = 80_000U;

    /// <summary>Gets or sets whether sub-tick pacing runs deterministically for automated tests.</summary>
    public bool DeterministicPacing { get; set; }

    /// <summary>Gets or sets the upper cap on synthesized sub-frames per emulated game tick.</summary>
    public int MaxSubFramesPerTick { get; set; } = 4;

    /// <summary>Gets the VRAM guard consulted for <c>480i</c> interlace mode detection.</summary>
    public IsometricVramGuard VramGuard { get; }

    /// <summary>Gets the optional dual-slot overlay tracker checked during gameplay eligibility checks.</summary>
    public DualSlotOverlayTracker? OverlayTracker { get; }

    /// <summary>Gets the last VSync stride read from <c>0($gp)</c> (<c>0x8005E274</c>).</summary>
    public byte LastObservedVSyncStride { get; private set; }

    /// <summary>Gets the number of sub-frames rendered during the most recent intercepted main render tick.</summary>
    public int LastSubFramesPresented { get; private set; }

    /// <summary>Gets the reason smoothing was skipped on the most recent eligibility evaluation, or empty string if enabled.</summary>
    public string LastDisableReason { get; private set; } = string.Empty;

    /// <summary>Gets total guest RAM write violations blocked while <see cref="IReStationCpu.InSubTickRender"/> was true.</summary>
    public long SubTickRamWriteViolationCount => _ramGuard.WriteViolationCount;

    /// <summary>Gets the guest address of the most recent blocked RAM write violation.</summary>
    public uint LastViolationGuestAddress => _ramGuard.LastViolationGuestAddress;

    /// <summary>Gets how many times retail assert stub <c>0x800129E8</c> was intercepted.</summary>
    public long AssertHitCount { get; private set; }

    /// <summary>Gets the return address (<c>$ra</c>) recorded on the most recent intercepted assert stub call.</summary>
    public uint LastAssertCallerPc { get; private set; }

    /// <summary>Reads the active VSync frame-pacing stride byte via <c>cpu.Read8(cpu.R[28])</c> (<c>0($gp)</c> -> <c>0x8005E274</c>).</summary>
    public static byte ReadVSyncStride(IReStationCpu cpu)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        uint gp = cpu.R[28];
        if (gp >= 0x8000_0000U && gp < 0x8020_0000U)
            return cpu.Read8(gp);
        return cpu.Read8(Slus01115ModuleConstants.VSyncStrideAddr);
    }

    /// <summary>Attaches guest RAM bus write protection handlers to <paramref name="cpu"/> when backed by a <see cref="reStation.Core.Cpu.PsxCpu"/>.</summary>
    public void AttachCpu(IReStationCpu cpu)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        _ramGuard.AttachCpu(cpu);
    }

    /// <summary>Detaches any registered bus RAM write protection handler.</summary>
    public void DetachCpu() => _ramGuard.DetachCpu();

    /// <inheritdoc />
    public void Dispose() => _ramGuard.Dispose();

    /// <summary>Captures a baseline copy of guest RAM for read-only rollback protection during sub-tick rendering.</summary>
    public void CaptureProtectedRamSnapshot(IReStationCpuEx cpuEx)
    {
        ArgumentNullException.ThrowIfNull(cpuEx);
        _ramGuard.CaptureBaseline(cpuEx);
    }

    /// <inheritdoc />
    public void Reset()
    {
        _ramGuard.Reset();
        _lastFrameTicks = -1;
        LastObservedVSyncStride = 0;
        LastSubFramesPresented = 0;
        LastDisableReason = string.Empty;
        AssertHitCount = 0;
        LastAssertCallerPc = 0U;
    }

    /// <inheritdoc />
    public bool ShouldRunSubTick(uint subFrameIndex, uint totalSubFrames) => false;

    /// <summary>Evaluates whether sub-tick camera smoothing is safe and computes target sub-frames per tick.</summary>
    public bool IsSubTickAllowed(IReStationCpu cpu, out string reason, out int subFrames)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        _ramGuard.AttachCpu(cpu);
        subFrames = 1;

        byte stride = ReadVSyncStride(cpu);
        LastObservedVSyncStride = stride;

        VramGuard.UpdateFromCpu(cpu);
        if (VramGuard.Is480i)
        {
            reason = "480i-interlace";
            LastDisableReason = reason;
            return false;
        }

        if (IsNonGameplayOrTransition(cpu, out reason))
        {
            LastDisableReason = reason;
            return false;
        }

        if (!IsHostEligible(out reason))
        {
            LastDisableReason = reason;
            return false;
        }

        double nativeFps = 60.0 / Math.Clamp((int)stride, 1, 6);
        int requestedSubFrames = (int)Math.Round(_host!.TargetFps / nativeFps, MidpointRounding.AwayFromZero);
        subFrames = Math.Clamp(requestedSubFrames, 1, Math.Max(1, MaxSubFramesPerTick));
        if (subFrames <= 1)
        {
            reason = "native-rate";
            LastDisableReason = reason;
            return false;
        }

        reason = string.Empty;
        LastDisableReason = string.Empty;
        return true;
    }

    /// <inheritdoc />
    public bool TryInterceptCall(IReStationCpu cpu, uint canonPc)
    {
        if (cpu is not IReStationCpuEx cpuEx || cpuEx.InSubTickRender)
            return false;
        if (canonPc == SysAssertFailPc)
            return HandleRetailAssertStub(cpuEx);
        if (canonPc == VSyncWaitPc && Slus01115VSyncHelper.TryInterceptVSyncWait(cpuEx)) { _lastFrameTicks = _timestampProvider(); return true; }
        if (canonPc == HmFrameSyncAndPollPc)
        {
            ApplyPendingPadOverride(cpuEx);
            return false;
        }
        if (canonPc != SubTickEntryPc)
            return false;

        ApplyPendingPadOverride(cpuEx);
        _ramGuard.AttachCpu(cpuEx);
        LastSubFramesPresented = 0;

        if (!IsSubTickAllowed(cpuEx, out _, out int subFrames) ||
            !cpuEx.HasCompiledEntry(SubTickEntryPc) ||
            !_ramGuard.PrepareFrameCameraHistory(cpuEx.Ram))
        {
            if (LastDisableReason.Length > 0)
                _ramGuard.ResetCameraHistory();
            _lastFrameTicks = _timestampProvider();
            return false;
        }

        long nowTicks = _timestampProvider();
        long rawDelta = _lastFrameTicks >= 0 ? nowTicks - _lastFrameTicks : 0L;
        long maxBudget = (TickFrequency * Math.Clamp((int)LastObservedVSyncStride, 1, 4)) / 60L;
        long frameDurationTicks = Math.Clamp(rawDelta, 0L, maxBudget);

        _ramGuard.CaptureBaseline(cpuEx);
        _ramGuard.SaveCpuRegisters(cpuEx);
        int executedSubFrames = 0;

        try
        {
            for (int i = 0; i < subFrames; i++)
            {
                OnSubTickBegin(cpuEx, (uint)i, (uint)subFrames);
                bool unwindBefore = cpuEx.ShouldUnwind;
                cpuEx.ShouldUnwind = false;
                cpuEx.SubTickDeadlineCycle = cpuEx.TotalCycles + MaxSubTickCycles;
                cpuEx.NextEventCycle = cpuEx.TotalCycles + 4096L;
                cpuEx.BeginSubTickFrame();
                cpuEx.RunSlice(SubTickEntryPc, IReStationCpu.ReturnSentinelPc, inSubTickRender: true);
                bool completed = !cpuEx.ShouldUnwind;
                cpuEx.ShouldUnwind = unwindBefore;
                OnSubTickEnd(cpuEx, (uint)i, completed);

                if (completed)
                {
                    _host!.PresentSubTickFrame();
                    executedSubFrames++;
                    if (i + 1 < subFrames && frameDurationTicks > 0 && !DeterministicPacing)
                        _host.WaitUntilTimestamp(nowTicks + (frameDurationTicks * (i + 1)) / subFrames);
                }
            }
        }
        finally
        {
            cpuEx.SubTickDeadlineCycle = 0L;
            _ramGuard.RestoreBaseline(cpuEx);
            _ramGuard.RestoreCpuRegisters(cpuEx);
            _ramGuard.CommitCurrentCameraAsPrevious();
            _lastFrameTicks = _timestampProvider();
            LastSubFramesPresented = executedSubFrames;
            cpuEx.SkipPolygonRasterization = executedSubFrames > 0;
        }

        return false;
    }

    /// <inheritdoc />
    public bool TryInterceptSubTickCall(IReStationCpuEx cpu, uint canonPc)
    {
        if (!cpu.InSubTickRender)
            return false;

        if (canonPc == HmFrameSyncAndPollPc ||
            canonPc == HmWaitVsyncAndCdSyncPc ||
            canonPc == VSyncWaitPc ||
            canonPc == SysRunVsyncCbAndSwapPc ||
            canonPc == HmGpuResetOtAndSpritesPc ||
            canonPc == SysSetVsyncStridePc)
        {
            cpu.R[2] = 0U;
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public void OnSubTickBegin(IReStationCpuEx cpu, uint subFrameIndex, uint totalSubFrames)
    {
        _ramGuard.EnsureSubTickBaseline(cpu, subFrameIndex);
        _ramGuard.ApplyInterpolatedCamera(cpu, subFrameIndex, totalSubFrames);
    }

    /// <inheritdoc />
    public void OnSubTickEnd(IReStationCpuEx cpu, uint subFrameIndex, bool completedCleanly)
        => _ramGuard.RestoreBaseline(cpu);

    /// <inheritdoc />
    public void OnAfterCall(IReStationCpuEx cpu, uint canonPc)
    {
        if (canonPc == SubTickEntryPc)
            cpu.SkipPolygonRasterization = false;
    }

    private bool IsHostEligible(out string reason)
    {
        reason = _host is null ? "no-host"
            : !_host.IsEnhancedFrameRateEnabled ? "enhanced-fps-disabled"
            : _host.HasPendingCapture ? "capture-pending"
            : string.Empty;
        return reason.Length == 0;
    }

    private bool IsNonGameplayOrTransition(IReStationCpu cpu, out string reason)
    {
        if (cpu.Read32(FadeStateAddr) != 0U) { reason = "fade-transition"; return true; }
        uint ramOverlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        if (ramOverlayId != 0U && ramOverlayId is not (0x02U or 0x06U)) { reason = $"non-gameplay-overlay-0x{ramOverlayId:X2}"; return true; }
        if (OverlayTracker?.ActiveSlotASpec is { OverlayId: not 0x06 } slotA) { reason = $"non-gameplay-overlay-0x{slotA.OverlayId:X2}"; return true; }
        if (cpu.Read32(Slus01115ModuleConstants.DialogueActiveAddr) != 0U ||
            cpu.Read16(Slus01115ModuleConstants.Part11MapUiModalAddr) != 0 ||
            cpu.Read32(Slus01115ModuleConstants.Part11UiMenuModeAddr) != 0U ||
            cpu.Read32(Slus01115ModuleConstants.Part11UiStateAddr) != 0U) { reason = "modal-or-dialogue"; return true; }
        reason = string.Empty;
        return false;
    }

    private void ApplyPendingPadOverride(IReStationCpuEx cpu)
    {
        if (_pendingPadOverrideProvider is null || cpu is not PsxCpu psxCpu) return;
        (ushort orMask, ushort clearMask) = _pendingPadOverrideProvider();
        if (orMask == 0 && clearMask == 0) return;
        ushort cur = psxCpu.GetControllerButtons(0);
        ushort next = (ushort)((cur & ~clearMask) | orMask);
        if (next == cur) return;
        (byte lx, byte ly, byte rx, byte ry) = s_getControllerAxes is not null ? s_getControllerAxes(psxCpu, 0) : ((byte)0x80, (byte)0x80, (byte)0x80, (byte)0x80);
        psxCpu.SetControllerState(0, next, lx, ly, rx, ry);
    }

    private bool HandleRetailAssertStub(IReStationCpuEx cpu)
    {
        AssertHitCount++;
        LastAssertCallerPc = cpu.R[31];
        if (!_jitBringupFailFast) return false;
        (cpu as PsxCpu)?.Logger?.Error("BRINGUP", $"Fail-fast assert stub 0x{SysAssertFailPc:X8} reached (ra=0x{cpu.R[31]:X8} a0=0x{cpu.R[4]:X8}); unwinding --jit-bringup (exitCode={JitBringupRecorder.SpinWatchdogExitCode}).");
        cpu.Break(0x400U);
        cpu.R[2] = 1U;
        cpu.RequestExit();
        if (HasCliJitBringupFlag()) Environment.ExitCode = JitBringupRecorder.SpinWatchdogExitCode;
        return true;
    }

    private static Func<PsxCpu, int, (byte, byte, byte, byte)>? CreateAxesAccessor()
    {
        MethodInfo? mi = typeof(PsxCpu).GetMethod("GetControllerAxes", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [typeof(int)], null);
        return mi?.CreateDelegate<Func<PsxCpu, int, (byte, byte, byte, byte)>>();
    }

    private static bool HasCliJitBringupFlag() => Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--jit-bringup", StringComparison.OrdinalIgnoreCase));

    private static bool IsJitBringupActive()
    {
        if (HasCliJitBringupFlag()) return true;
        AssemblyLoadContext? alc = AssemblyLoadContext.GetLoadContext(typeof(Slus01115SubTickHook).Assembly);
        PropertyInfo? prop = alc?.GetType().GetProperty("JitBringupEnabled", BindingFlags.Instance | BindingFlags.Public);
        return prop?.GetValue(alc) is true;
    }
}
