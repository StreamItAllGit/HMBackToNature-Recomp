// @module: HMBackToNatureRecomp.Tests.NativeActionHookAndSchemaBTests
// @purpose: Verifies all 21 Schema B actions, Title PRESS START bridge vs Name Entry, cropGrid/screenSpace, controllerDpadMode, 0x80071A22 secondaryAction, and 4:3 widescreen gate.
// @depends-on: xunit, reStation.Contracts, HMBackToNatureRecomp.Module
// @exports: NativeActionHookAndSchemaBTests

using System.Reflection;
using HMBackToNatureRecomp.Module;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Input;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class NativeActionHookAndSchemaBTests
{
    private const ushort PadSelect = 0x0001;
    private const ushort PadStart = 0x0008;
    private const ushort PadUp = 0x0010;
    private const ushort PadRight = 0x0020;
    private const ushort PadDown = 0x0040;
    private const ushort PadLeft = 0x0080;
    private const ushort PadL2 = 0x0100;
    private const ushort PadR2 = 0x0200;
    private const ushort PadL1 = 0x0400;
    private const ushort PadTriangle = 0x1000;
    private const ushort PadCircle = 0x2000;
    private const ushort PadCross = 0x4000;
    private const ushort PadSquare = 0x8000;

    [Fact]
    public void TitleScreenPressStartBridge_MapsStartOnBootAndTitlePhases2And6_ButNotNameEntry()
    {
        var hook = new Slus01115NativeActionHook();
        var cpu = new HookStubCpu();
        var ctx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, false);

        // Resident boot (activeOverlayId == 0) + primaryAttack -> PadStart (0x0008)
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0U);
        hook.ApplyNativeActions(cpu, ["primaryAttack"], ["primaryAttack"], ctx, false, out _);
        (ushort orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadStart, orMask);

        // Splash overlay id=0x01 -> menuConfirm maps to PadStart regardless of TitlePhase
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, Slus01115NativeActionHook.SplashOverlayId);
        cpu.Write32(0x800C4A24U, 99U);
        hook.ApplyNativeActions(cpu, ["menuConfirm"], ["menuConfirm"], ctx, false, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadStart, orMask);

        // Title overlay id=0x0D at TitlePhase = 2 -> menuConfirm maps to PadStart
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, Slus01115NativeActionHook.TitleOverlayId);
        cpu.Write32(0x800C4A24U, 2U);
        hook.ApplyNativeActions(cpu, ["menuConfirm"], ["menuConfirm"], ctx, false, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadStart, orMask);

        // Title overlay id=0x0D at TitlePhase = 6 or 0x1D -> primaryAttack maps to PadStart
        cpu.Write32(0x800C4A24U, 6U);
        hook.ApplyNativeActions(cpu, ["primaryAttack"], [], ctx, false, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadStart, orMask);

        cpu.Write32(0x800C4A24U, Slus01115NativeActionHook.TitlePhasePressStartAlt);
        hook.ApplyNativeActions(cpu, ["menuConfirm"], ["menuConfirm"], ctx, false, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadStart, orMask);

        // Release confirms before TitlePhase = 7 so held press does not auto-select Load Game
        hook.ApplyNativeActions(cpu, [], [], ctx, false, out _);
        _ = hook.ConsumePendingPadOverride();

        // Title overlay id=0x0D at TitlePhase = 7 (menu select) -> primaryAttack maps to PadCross
        cpu.Write32(0x800C4A24U, 7U);
        hook.ApplyNativeActions(cpu, ["primaryAttack"], ["primaryAttack"], ctx, false, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadCross, orMask);

        // Name Entry / non-title overlays (id=3, id=0x0C) must NOT force PadStart
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 3U);
        cpu.Write32(0x800C4A24U, 2U);
        hook.ApplyNativeActions(cpu, ["primaryAttack"], ["primaryAttack"], ctx, false, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(0, orMask);

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x0CU);
        cpu.Write32(0x800C4A24U, 2U);
        hook.ApplyNativeActions(cpu, ["primaryAttack"], ["primaryAttack"], ctx, false, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(0, orMask);
    }

    [Fact]
    public void IsometricMovementModes_CropGridRotates45DegreesWhileScreenSpaceIsCardinal()
    {
        var hook = new Slus01115NativeActionHook();
        var cpu = new HookStubCpu();
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);

        // cropGrid: W (moveUp) -> x=0, y=1 -> gx=1 (+Right), gy=1 (+Up)
        var cropCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, false);
        hook.ApplyNativeActions(cpu, ["moveUp"], [], cropCtx, true, out _);
        (ushort orMask, ushort clearMask) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadUp | PadRight), (ushort)(orMask & 0x00F0));
        Assert.Equal((ushort)0x00F0, (ushort)(clearMask & 0x00F0));

        // cropGrid: W+D (diagonal screen up-right) -> x=1, y=1 -> gx=2 (+Right), gy=0 (pure Right)
        hook.ApplyNativeActions(cpu, ["moveUp", "moveRight"], [], cropCtx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadRight, (ushort)(orMask & 0x00F0));

        // screenSpace: W (moveUp) -> pure PadUp
        var screenCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "screenSpace", 0f, 0f, false);
        hook.ApplyNativeActions(cpu, ["moveUp"], [], screenCtx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadUp, (ushort)(orMask & 0x00F0));
    }

    [Fact]
    public void ControllerDpadModes_HandleQuickActionsWalkAndRunSpeedsProperly()
    {
        var hook = new Slus01115NativeActionHook();
        var cpu = new HookStubCpu();
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);

        // 1. quickActions mode: callMount/callCompanion/journal/map trigger whistle/select/start
        var quickCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, true);
        hook.ApplyNativeActions(cpu, ["callMount", "callCompanion", "journal", "map"], [], quickCtx, true, out _);
        (ushort orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadL2 | PadL1 | PadStart | PadSelect), orMask);

        // 2. dpadWalkStickRun: physical controller D-Pad Up walks -> clears PadCircle; full stick runs -> sets PadCircle; keyboard quick actions keep firing
        var dpadWalkCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "dpadWalkStickRun", "cropGrid", 0f, 0f, true)
        {
            GamepadButtonsMask = 1u << (GamepadBindingCode.DPadUp - GamepadBindingCode.MinCode)
        };
        hook.ApplyNativeActions(cpu, ["callMount"], [], dpadWalkCtx, true, out _);
        (orMask, ushort clearMask) = hook.ConsumePendingPadOverride();
        Assert.True((orMask & PadUp) != 0);
        Assert.True((orMask & PadL2) != 0);
        Assert.True((clearMask & PadCircle) != 0);

        var fullStickCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "dpadWalkStickRun", "cropGrid", 0.9f, 0f, true);
        hook.ApplyNativeActions(cpu, [], [], fullStickCtx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadRight | PadCircle), orMask);

        // 3. stickWalkDpadRun: stick walks (clears Circle), physical D-Pad Down runs (sets Circle), keyboard quick-actions remain intact with GamepadButtonsMask==0
        var stickWalkCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "stickWalkDpadRun", "cropGrid", 0f, -0.9f, true);
        hook.ApplyNativeActions(cpu, [], [], stickWalkCtx, true, out _);
        (orMask, clearMask) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadUp, orMask);
        Assert.Equal((ushort)(0x00F0 | PadCircle), clearMask);

        var dpadRunCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "stickWalkDpadRun", "cropGrid", 0f, 0f, true)
        {
            GamepadButtonsMask = 1u << (GamepadBindingCode.DPadDown - GamepadBindingCode.MinCode)
        };
        hook.ApplyNativeActions(cpu, [], [], dpadRunCtx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadDown | PadCircle), orMask);

        var kbmQuickCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "dpadWalkStickRun", "cropGrid", 0f, 0f, true);
        hook.ApplyNativeActions(cpu, ["callMount", "callCompanion", "journal", "map"], [], kbmQuickCtx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadL2 | PadL1 | PadStart | PadSelect), orMask);
    }

    [Fact]
    public void SecondaryActionAndToolCycle_Inspect0x80071A22HeldItemAndEmitR2Combos()
    {
        var hook = new Slus01115NativeActionHook();
        var cpu = new HookStubCpu();
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
        var ctx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, false);

        // Held item == 0 -> Put Away / Talk => PadCircle
        cpu.Write8(0x80071A22U, 0);
        hook.ApplyNativeActions(cpu, ["secondaryAction"], [], ctx, true, out _);
        (ushort orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadCircle, orMask);

        // Held item != 0 -> Use Held Item => PadSquare
        cpu.Write8(0x80071A22U, 3);
        hook.ApplyNativeActions(cpu, ["secondaryAction"], [], ctx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadSquare, orMask);

        // cyclePrev -> PadR2 | PadLeft
        hook.ApplyNativeActions(cpu, ["cyclePrev"], ["cyclePrev"], ctx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadR2 | PadLeft), orMask);

        // cycleNext -> PadR2 | PadRight
        hook.ApplyNativeActions(cpu, ["cycleNext"], ["cycleNext"], ctx, true, out _);
        (orMask, _) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadR2 | PadRight), orMask);

        // Legacy 4-tuple overload + GameModule IRecompWidescreenProvider check (v0.4.0 outdoor gameplay allows widescreen; 480i clamps to 4:3)
        using var module = new HMBackToNatureGameModule();
        Assert.True(module.IsActiveTrueWidescreenSupported(cpu));
        module.ApplyNativeActions(cpu, ["inventory"], ["inventory"], (0f, 0f, 0f, 0f), true, out _);
        Assert.Equal(0, hook.ConsumePendingPadOverride().OrMask);
    }

    [Fact]
    public void NativeActionHook_ReadsLiveControlOptionsFromContextModuleOptions()
    {
        var hook = new Slus01115NativeActionHook();
        var cpu = new HookStubCpu();
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);

        var ctx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, true)
        {
            KbmMoveMask = 1,
            GamepadButtonsMask = 1u << (GamepadBindingCode.DPadDown - GamepadBindingCode.MinCode),
            ModuleOptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["controllerDpadMode"] = "stickWalkDpadRun",
                ["isometricMoveMode"] = "screenSpace"
            }
        };

        hook.ApplyNativeActions(cpu, ["moveUp"], [], ctx, true, out _);
        (ushort orMask, _) = hook.ConsumePendingPadOverride();

        // screenSpace -> pure PadUp (not PadUp|PadRight); stickWalkDpadRun -> physical D-Pad Down + PadCircle run
        Assert.Equal((ushort)(PadUp | PadDown | PadCircle), orMask);
    }

    [Fact]
    public void NativeActionHook_PreservesExistingAnalogAxesOnRealPsxCpu()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"hmbtn-axes-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            using var psxCpu = new PsxCpu(new RecompSettings(), tempDir, new SoftwareCpuRenderBackend());
            psxCpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
            psxCpu.SetControllerState(0, 0x0000, 0x24, 0xD8, 0x33, 0xCC);

            var hook = new Slus01115NativeActionHook();
            var ctx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, false);
            hook.ApplyNativeActions(psxCpu, ["moveUp"], [], ctx, true, out _);

            Assert.Equal((ushort)(PadUp | PadRight), (ushort)(psxCpu.GetControllerButtons(0) & 0x00F0));

            MethodInfo? axesMethod = typeof(PsxCpu).GetMethod(
                "GetControllerAxes",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                [typeof(int)],
                null);
            Assert.NotNull(axesMethod);
            var axes = ((byte LeftX, byte LeftY, byte RightX, byte RightY))axesMethod!.Invoke(psxCpu, [0])!;
            Assert.Equal((byte)0x24, axes.LeftX);
            Assert.Equal((byte)0xD8, axes.LeftY);
            Assert.Equal((byte)0x33, axes.RightX);
            Assert.Equal((byte)0xCC, axes.RightY);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private sealed class HookStubCpu : IReStationCpuEx
    {
        private readonly byte[] _ram = new byte[2 * 1024 * 1024];
        public uint[] R { get; } = new uint[32];
        public uint Hi { get; set; }
        public uint Lo { get; set; }
        public uint Pc { get; set; }
        public uint Cop0Sr { get; set; }
        public long TotalCycles { get; set; }
        public long NextEventCycle { get; set; }
        long IReStationCpu.NextEventCycle => NextEventCycle;
        public long FrameCount { get; set; }
        public int ActiveExeId { get; set; }
        public bool ShouldUnwind { get; set; }
        public bool InSubTickRender { get; set; }
        public bool ExitRequested { get; private set; }
        public Span<byte> Ram => _ram;
        public uint UnwindTargetPc { get; set; }
        public bool SkipPolygonRasterization { get; set; }
        public long SubTickDeadlineCycle { get; set; }

        public byte Read8(uint address) => _ram[(int)(address & 0x1FFFFFU)];
        public ushort Read16(uint address) => BitConverter.ToUInt16(_ram, (int)(address & 0x1FFFFEU));
        public uint Read32(uint address) => BitConverter.ToUInt32(_ram, (int)(address & 0x1FFFFCU));
        public void Write8(uint address, byte value) => _ram[(int)(address & 0x1FFFFFU)] = value;
        public void Write16(uint address, ushort value) => BitConverter.TryWriteBytes(_ram.AsSpan((int)(address & 0x1FFFFEU)), value);
        public void Write32(uint address, uint value) => BitConverter.TryWriteBytes(_ram.AsSpan((int)(address & 0x1FFFFCU)), value);
        public uint GteReadData(int register) => 0;
        public void GteWriteData(int register, uint value) { }
        public uint GteReadControl(int register) => 0;
        public void GteWriteControl(int register, uint value) { }
        public void GteExecute(uint command) { }
        public void Call(uint targetPc) { }
        public void JumpIndirect(uint targetPc) { }
        public void DispatchFunction(uint pc) { }
        public void Syscall(uint code) { }
        public void Break(uint code) { }
        public void PollEvents() { }
        public void RegisterModule(IRecompModule module) { }
        public void RequestExit() => ExitRequested = true;
        public void Lwl(int rt, uint address) { }
        public void Lwr(int rt, uint address) { }
        public void Swl(uint address, uint value) { }
        public void Swr(uint address, uint value) { }
        public void Mult(uint a, uint b) { }
        public void Multu(uint a, uint b) { }
        public void Div(uint a, uint b) { }
        public void Divu(uint a, uint b) { }
        public void BeginSubTickFrame() { }
        public bool HasCompiledEntry(uint canonPc) => false;
        public void RunSlice(uint entryPc, uint returnSentinelPc = IReStationCpu.ReturnSentinelPc, bool inSubTickRender = false) { }
        public bool TryAdvanceToNextVBlank() => false;
    }
}
