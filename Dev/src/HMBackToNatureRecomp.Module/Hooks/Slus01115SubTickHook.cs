// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115SubTickHook
// @purpose: Implements Option A ISubTickFrameHook for SLUS_011.15 with $gp VSync stride detection, 480i/transition gating, and read-only guest RAM enforcement.
// @depends-on: System.Diagnostics, reStation.Contracts, HMBackToNatureRecomp.Module.Contracts, HMBackToNatureRecomp.Module.Overlays, HMBackToNatureRecomp.Module.Video
// @exports: Slus01115SubTickHook

using System.Diagnostics;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Video;
using reStation.Contracts;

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

    /// <summary>Resident <c>HmEngineState.fade_state</c> word (<c>0x8005E384 + 0x40</c>); non-zero indicates active fade transition.</summary>
    public const uint FadeStateAddr = 0x8005E3C4U;

    /// <summary>Resident <c>HmCameraIsoState</c> base (<c>0x80061DE8</c>).</summary>
    public const uint CameraIsoStateAddr = Slus01115SubTickRamGuard.CameraIsoStateAddr;

    private readonly IReStationHostEx? _host;
    private readonly Func<long> _timestampProvider;
    private readonly Slus01115SubTickRamGuard _ramGuard = new();
    private long _lastFrameTicks = -1;

    /// <summary>Initializes a new <see cref="Slus01115SubTickHook"/> instance.</summary>
    public Slus01115SubTickHook(
        IReStationHostEx? host = null,
        IsometricVramGuard? vramGuard = null,
        DualSlotOverlayTracker? overlayTracker = null,
        uint subTickEntryPc = HmGpuSwapBuffersAndDrawOtPc,
        Func<long>? timestampProvider = null,
        long? tickFrequency = null)
    {
        _host = host;
        VramGuard = vramGuard ?? new IsometricVramGuard();
        OverlayTracker = overlayTracker;
        SubTickEntryPc = subTickEntryPc;
        _timestampProvider = timestampProvider ?? Stopwatch.GetTimestamp;
        TickFrequency = Math.Max(1L, tickFrequency ?? Stopwatch.Frequency);
    }

    /// <inheritdoc />
    public uint SubTickEntryPc { get; }

    /// <summary>Gets the timestamp counter frequency in ticks per second used for sub-frame pacing.</summary>
    public long TickFrequency { get; }

    /// <inheritdoc />
    public uint MaxSubTickCycles { get; set; } = 80_000U;

    /// <summary>Gets or sets whether headless sub-tick execution runs deterministically for automated tests.</summary>
    public bool DeterministicHeadless { get; set; }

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
        if (cpu is not IReStationCpuEx cpuEx || cpuEx.InSubTickRender || canonPc != SubTickEntryPc)
            return false;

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
        long frameDurationTicks = _lastFrameTicks >= 0 ? nowTicks - _lastFrameTicks : 0L;
        _lastFrameTicks = nowTicks;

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
                    if (frameDurationTicks > 0 && !DeterministicHeadless)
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
        if (_host is null)
        {
            reason = "no-host";
            return false;
        }
        if (!_host.IsEnhancedFrameRateEnabled)
        {
            reason = "enhanced-fps-disabled";
            return false;
        }
        if (_host.HasPendingCapture)
        {
            reason = "capture-pending";
            return false;
        }
        if (_host.IsHeadless && !DeterministicHeadless)
        {
            reason = "headless-disabled";
            return false;
        }
        reason = string.Empty;
        return true;
    }

    private bool IsNonGameplayOrTransition(IReStationCpu cpu, out string reason)
    {
        if (cpu.Read32(FadeStateAddr) != 0U)
        {
            reason = "fade-transition";
            return true;
        }

        uint ramOverlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        if (ramOverlayId != 0U && !IsGameplayOverlayId(unchecked((byte)ramOverlayId)))
        {
            reason = $"non-gameplay-overlay-0x{ramOverlayId:X2}";
            return true;
        }

        byte activeOverlayId = OverlayTracker?.ActiveSlotASpec?.OverlayId ?? unchecked((byte)ramOverlayId);
        if (!IsGameplayOverlayId(activeOverlayId))
        {
            reason = $"non-gameplay-overlay-0x{activeOverlayId:X2}";
            return true;
        }

        if (cpu.Read32(Slus01115ModuleConstants.DialogueActiveAddr) != 0U ||
            cpu.Read16(Slus01115ModuleConstants.Part11MapUiModalAddr) != 0 ||
            cpu.Read32(Slus01115ModuleConstants.Part11UiMenuModeAddr) != 0U ||
            cpu.Read32(Slus01115ModuleConstants.Part11UiStateAddr) != 0U)
        {
            reason = "modal-or-dialogue";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    private static bool IsGameplayOverlayId(byte overlayId)
        => overlayId is 0x02 or 0x06 or (>= 0x0A and <= 0x10);
}
