// @module: HMBackToNatureRecomp.Tests.V032ControlsAndCadenceTests
// @purpose: Verifies v0.3.2 controller move* defaults, zero Menu D-Pad/Select collision, KBM vs physical D-Pad isolation, VSync <64-cycle guard, Max=0 cadence, SettingsMigrator controllerBindings preservation, and v0.3.0-hf.2 installer upgrade detection.
// @depends-on: Xunit, System.Text.Json.Nodes, HMBackToNatureRecomp.Module, HMBackToNatureRecomp.Installer, reStation.Contracts, reStation.Core
// @exports: V032ControlsAndCadenceTests

using System.Text.Json.Nodes;
using Foundation.Installer;
using Foundation.Retro;
using HMBackToNatureRecomp.Installer;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using HMBackToNatureRecomp.Module.Input;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Settings;
using HMBackToNatureRecomp.Module.Video;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using reStation.Core.Input;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class V032ControlsAndCadenceTests : IDisposable
{
    private const ushort PadSelect = 0x0001, PadStart = 0x0008, PadUp = 0x0010, PadRight = 0x0020, PadDown = 0x0040, PadLeft = 0x0080;
    private const ushort PadL2 = 0x0100, PadL1 = 0x0400, PadCircle = 0x2000;
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-v032-{Guid.NewGuid():N}");

    public V032ControlsAndCadenceTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public void InputProfile_HasDpadMoveDefaults_AndNoMenuSelectLeakageOnDpadLeft()
    {
        Dictionary<string, GameActionDescriptor> map = Slus01115InputProfile.Instance.ModernActions
            .ToDictionary(a => a.ActionId, StringComparer.Ordinal);

        Assert.Equal([GamepadBindingCode.DPadUp], map["moveUp"].DefaultControllerCodes);
        Assert.Equal([GamepadBindingCode.DPadDown], map["moveDown"].DefaultControllerCodes);
        Assert.Equal([GamepadBindingCode.DPadLeft], map["moveLeft"].DefaultControllerCodes);
        Assert.Equal([GamepadBindingCode.DPadRight], map["moveRight"].DefaultControllerCodes);

        Assert.Equal([GamepadBindingCode.Back, GamepadBindingCode.Touchpad], map["map"].DefaultControllerCodes);
        Assert.Equal((ushort)0, map["map"].MenuPadMask);
        Assert.Equal([GamepadBindingCode.R3], map["journal"].DefaultControllerCodes);
        Assert.Empty(map["callMount"].DefaultControllerCodes);
        Assert.Empty(map["callCompanion"].DefaultControllerCodes);
    }

    [Fact]
    public void NativeActionHook_MenuAllowsDpadAndLeftStickWithoutSelectLeak_AndGameplayIsolatesClaimedDpad()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, backend);
        var hook = new Slus01115NativeActionHook();

        // Title Menu (phase 7, !gameplayActive): physical DPadLeft sets PadLeft with ZERO PadSelect; Left Stick navigates Up.
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, Slus01115NativeActionHook.TitleOverlayId);
        cpu.Write16(0x800C4A24U, Slus01115NativeActionHook.TitlePhaseMenuSelect);
        var menuCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, -0.8f, true)
        {
            GamepadButtonsMask = 1u << (GamepadBindingCode.DPadLeft - GamepadBindingCode.MinCode)
        };
        hook.ApplyNativeActions(cpu, ["moveLeft"], [], in menuCtx, gameplayActive: false, out _);
        (ushort menuOr, _) = hook.ConsumePendingPadOverride();
        Assert.True((menuOr & PadLeft) != 0);
        Assert.True((menuOr & PadUp) != 0);
        Assert.Equal(0, menuOr & PadSelect);

        // Free-Roam quickActions with physical DPadLeft: fires PadSelect without moving Left, even if moveLeft bound.
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 0U);
        var quickCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, true)
        {
            GamepadButtonsMask = (1u << (GamepadBindingCode.DPadLeft - GamepadBindingCode.MinCode))
                | (1u << (GamepadBindingCode.DPadUp - GamepadBindingCode.MinCode)),
            KbmMoveMask = 0,
            ControllerDpadClaimedByNonMoveMask = 0
        };
        hook.ApplyNativeActions(cpu, ["moveLeft", "moveUp"], [], in quickCtx, gameplayActive: true, out _);
        (ushort quickOr, ushort quickClear) = hook.ConsumePendingPadOverride();
        Assert.True((quickOr & (PadSelect | PadL2)) == (PadSelect | PadL2));
        Assert.Equal(0, quickOr & (PadLeft | PadUp));
        Assert.Equal(0x00F0, quickClear & 0x00F0);

        // Claimed DPadLeft (player rebound non-move action to DPadLeft) yields completely in BOTH quickActions and dpadWalkStickRun.
        var claimedCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "dpadWalkStickRun", "cropGrid", 0f, 0f, true)
        {
            GamepadButtonsMask = (1u << (GamepadBindingCode.DPadLeft - GamepadBindingCode.MinCode))
                | (1u << (GamepadBindingCode.DPadRight - GamepadBindingCode.MinCode)),
            ControllerDpadClaimedByNonMoveMask = 4 // bit 4 = DPadLeft
        };
        hook.ApplyNativeActions(cpu, ["map"], [], in claimedCtx, gameplayActive: true, out _);
        (ushort claimedOr, _) = hook.ConsumePendingPadOverride();
        Assert.True((claimedOr & PadRight) != 0);
        Assert.Equal(0, claimedOr & PadLeft);
        Assert.True((claimedOr & PadSelect) != 0);

        // KbmMoveMask vs GamepadButtonsMask separation: KBM Up rotates 45 deg in cropGrid while physical D-Pad in dpadWalkStickRun stays cardinal.
        var splitCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "dpadWalkStickRun", "cropGrid", 0f, 0f, true)
        {
            KbmMoveMask = 1, // KBM Up -> PadUp | PadRight
            GamepadButtonsMask = 0u
        };
        hook.ApplyNativeActions(cpu, ["moveUp"], [], in splitCtx, gameplayActive: true, out _);
        (ushort kbmOr, _) = hook.ConsumePendingPadOverride();
        Assert.Equal((ushort)(PadUp | PadRight), (ushort)(kbmOr & 0x00F0));

        var padOnlyCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "dpadWalkStickRun", "cropGrid", 0f, 0f, true)
        {
            KbmMoveMask = 0,
            GamepadButtonsMask = 1u << (GamepadBindingCode.DPadUp - GamepadBindingCode.MinCode)
        };
        hook.ApplyNativeActions(cpu, ["moveUp"], [], in padOnlyCtx, gameplayActive: true, out _);
        (ushort padOr, ushort padClear) = hook.ConsumePendingPadOverride();
        Assert.Equal(PadUp, (ushort)(padOr & 0x00F0));
        Assert.True((padClear & PadCircle) != 0);
    }

    [Fact]
    public void VSyncHelper_AndSubTickHook_SurviveSub64CycleGapAndMapTargetFpsZeroTo8()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, backend);
        cpu.TimersAndDma.InterruptMask = 1;
        cpu.Write32(Slus01115VSyncHelper.VSyncCounterAddr, 1U);
        cpu.R[4] = 2U;
        long nextVBlankBefore = cpu.Gpu.NextVBlankCycle;
        cpu.TotalCycles = nextVBlankBefore - 16L;

        Assert.False(Slus01115VSyncHelper.TryInterceptVSyncWait(cpu));
        Assert.True(cpu.TotalCycles >= nextVBlankBefore);
        cpu.TotalCycles = cpu.Gpu.NextVBlankCycle - 16L;
        Assert.True(cpu.TryAdvanceToNextVBlank());

        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(Slus01115ModuleConstants.CorePart11ExeId);
        var host = new UnlockedStubHost();
        using var hook = new Slus01115SubTickHook(host, new IsometricVramGuard(), tracker);
        cpu.R[28] = Slus01115ModuleConstants.VSyncStrideAddr;
        cpu.Write8(Slus01115ModuleConstants.VSyncStrideAddr, 2);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);

        Assert.True(hook.IsSubTickAllowed(cpu, out string reason, out int subFrames));
        Assert.Equal(string.Empty, reason);
        Assert.Equal(8, subFrames);
        Assert.False(hook.EnableLiveSubTickExecution);
    }

    [Fact]
    public void CadenceHelper_AllowsLoadedDiaryOverlaySteadyState_AndRejectsAreaLoading()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, backend);
        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(Slus01115ModuleConstants.CorePart11ExeId);
        var host = new UnlockedStubHost();
        using var hook = new Slus01115SubTickHook(host, new IsometricVramGuard(), tracker);
        cpu.R[28] = Slus01115ModuleConstants.VSyncStrideAddr;
        cpu.Write8(Slus01115ModuleConstants.VSyncStrideAddr, 2);

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x0EU);
        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 2U);
        Assert.True(hook.IsSubTickAllowed(cpu, out string loadedReason, out int loadedSubFrames));
        Assert.Equal(string.Empty, loadedReason);
        Assert.Equal(8, loadedSubFrames);

        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 1U);
        Assert.False(hook.IsSubTickAllowed(cpu, out string loadingReason, out _));
        Assert.Equal("area-loading", loadingReason);
    }

    [Fact]
    public void SettingsMigrator_PreservesControllerBindingsAndZeroEntries_WithoutForcingV2Migration()
    {
        string cfgDir = Path.Combine(_tempRoot, "cfg");
        Directory.CreateDirectory(cfgDir);
        string v2NoCtrl = Path.Combine(cfgDir, "v2_no_ctrl.json");
        File.WriteAllText(v2NoCtrl, """
        {
          "schemaVersion": 2,
          "appId": "reslate",
          "useGlobalFormatRules": true,
          "frameRateMode": "enhanced",
          "controllerDpadMode": "quickActions",
          "isometricMoveMode": "cropGrid",
          "inputProfileMode": "perGameModern",
          "keyBindings": { "bindings": { "DPadUp": 26, "Cross": 44 } }
        }
        """);
        SettingsMigrationReport noMig = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, v2NoCtrl);
        Assert.False(noMig.Migrated);

        string v1WithCtrl = Path.Combine(cfgDir, "v1_with_ctrl.json");
        File.WriteAllText(v1WithCtrl, """
        {
          "schemaVersion": 1,
          "appId": "reslate",
          "useGlobalFormatRules": true,
          "frameRateMode": "original",
          "controllerDpadMode": "quickActions",
          "isometricMoveMode": "cropGrid",
          "inputProfileMode": "perGameController",
          "keyBindings": {
            "bindings": { "DPadUp": 26, "Cross": 44 },
            "controllerBindings": { "Cross": 2002, "Circle": 0, "DPadUp": 9999 }
          }
        }
        """);
        SettingsMigrationReport mig = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, v1WithCtrl);
        Assert.True(mig.Migrated);
        JsonObject ctrl = JsonNode.Parse(File.ReadAllText(v1WithCtrl))!["keyBindings"]!["controllerBindings"]!.AsObject();
        Assert.Equal(2002, ctrl["Cross"]!.GetValue<int>());
        Assert.Equal(0, ctrl["Circle"]!.GetValue<int>());
        Assert.False(ctrl.ContainsKey("DPadUp"));
    }

    [Fact]
    public void InstallerBootstrapHelper_UpgradesExistingV030Hf1ToV030Hf2()
    {
        string isolated = Path.Combine(_tempRoot, "suite_root");
        string oldSlateRoot = Path.Combine(isolated, "reEngine", "engines", "reSlate", "v0.3.0-hf.1");
        string oldSlateApp = Path.Combine(oldSlateRoot, "app");
        Directory.CreateDirectory(oldSlateApp);
        File.WriteAllText(Path.Combine(oldSlateApp, "install-manifest.json"), """{"product_name":"reSlate","appId":"reslate","version":"0.3.0-hf.1"}""");
        File.WriteAllText(Path.Combine(oldSlateApp, "reSlate.Player.exe"), "stub");
        HMBackToNatureRecomp.Installer.Program.WriteReadyMarker(oldSlateRoot);

        string? prevIso = Environment.GetEnvironmentVariable("APP_ISOLATED_TEST");
        Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", "1");
        try
        {
            HostCliOptions host = InstallerArgsAndContainment.ExtractHostArgs(["--data-dir", isolated]);
            var ctx = new InstallerRuntimeContext(isolated, null, null, dryRun: false, "HMBTN_");
            SuiteBootstrapPlan plan = InstallerBootstrapHelper.InspectSuiteForProfile(host, ctx, Path.Combine(isolated, "game"));
            Assert.Equal("0.3.0-hf.1", plan.InstalledReSlateVersion);
            Assert.True(plan.NeedsReSlate);
        }
        finally
        {
            Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prevIso);
        }
    }

    [Fact]
    public void TitleMenuSelect_FreshMenuConfirmHold_PreservesPadCrossAcrossFramesWithoutSelfSuppressing()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, backend);
        var hook = new Slus01115NativeActionHook();
        var ctx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, true);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, Slus01115NativeActionHook.TitleOverlayId);

        cpu.Write16(0x800C4A24U, Slus01115NativeActionHook.TitlePhasePressStart);
        hook.ApplyNativeActions(cpu, ["menuConfirm"], ["menuConfirm"], in ctx, false, out _);
        Assert.Equal(PadStart, hook.ConsumePendingPadOverride().OrMask);

        cpu.Write16(0x800C4A24U, Slus01115NativeActionHook.TitlePhaseMenuSelect);
        hook.ApplyNativeActions(cpu, ["menuConfirm"], [], in ctx, false, out _);
        Assert.Equal((ushort)0x4008, (ushort)(hook.ConsumePendingPadOverride().ClearMask & 0x4008));

        hook.ApplyNativeActions(cpu, [], [], in ctx, false, out _);
        _ = hook.ConsumePendingPadOverride();

        hook.ApplyNativeActions(cpu, ["menuConfirm"], ["menuConfirm"], in ctx, false, out _);
        Assert.Equal((ushort)0, hook.ConsumePendingPadOverride().ClearMask);

        for (int frame = 2; frame <= 5; frame++)
        {
            hook.ApplyNativeActions(cpu, ["menuConfirm"], [], in ctx, false, out _);
            Assert.Equal((ushort)0, hook.ConsumePendingPadOverride().ClearMask);
        }
    }

    private sealed class UnlockedStubHost : IReStationHostEx
    {
        public RecompHostOptions Options { get; } = new() { TargetFps = 0.0, UnlockFps = true };
        public IRecompRenderBackend RenderBackend { get; } = new SoftwareCpuRenderBackend();
        public IReStationModuleManifest ModuleManifest { get; } = Slus01115ModuleConstants.CreateDefaultManifest();
        public string GameDataDirectory => string.Empty;
        public string SaveDirectory => string.Empty;
        public IReStationCpu Cpu => throw new NotImplementedException();
        public bool HasPendingCapture => false;
        public int TargetFps => 0;
        public bool IsEnhancedFrameRateEnabled => true;
        public bool IsModernMouseLookActive => false;
        public float MouseSensitivity => 1.0f;
        public void RegisterModule(IRecompModule module) { }
        public void SetFramePatch(IGameFramePatch? patch) { }
        public bool LoadExecutable(string exeRelativePath, int exeId) => false;
        public void RunFrame() { }
        public Task StepModuleFrameAsync(IRecompGameModule module, CancellationToken ct) => Task.CompletedTask;
        public PsxTelemetrySnapshot GetTelemetry() => PsxTelemetrySnapshot.Empty;
        public RecompFrameStats GetFrameStats() => new(0, 8.3, 120.0, 8.4, 0.5, 0);
        public void SetTargetFps(double targetFps, bool unlock = false) { }
        public (float MouseDx, float MouseDy, float StickX, float StickY) PollSubTickLook() => default;
        public void PresentSubTickFrame() { }
        public void WaitUntilTimestamp(long targetStopwatchTicks) { }
    }
}
