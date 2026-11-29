// @module: HMBackToNatureRecomp.Tests.V050PureStaticAndRumbleTests
// @purpose: Verifies v0.5.0 pure-static 14-binary readiness, D4b 4-scene trace parity, 360-degree analog deadzone, zero-RAM haptic rumble, and v0.5.0 settings normalization.
// @depends-on: Xunit, System.Text.Json, HMBackToNatureRecomp.Module, reStation.Contracts, reStation.Core
// @exports: V050PureStaticAndRumbleTests

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Foundation.Retro;
using HMBackToNatureRecomp.Module;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using HMBackToNatureRecomp.Module.Input;
using HMBackToNatureRecomp.Module.Settings;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class V050PureStaticAndRumbleTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-v050-a-{Guid.NewGuid():N}");

    public V050PureStaticAndRumbleTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    private sealed class FakeStaticHost(IReStationCpu cpu, string gameDir, string saveDir) : IReStationHostEx
    {
        public RecompHostOptions Options { get; } = new() { TargetFps = 60.0 };
        public IRecompRenderBackend RenderBackend { get; } = new SoftwareCpuRenderBackend();
        public IReStationCpu Cpu { get; } = cpu;
        public IReStationModuleManifest ModuleManifest { get; } = Slus01115ModuleConstants.CreateDefaultManifest();
        public string GameDataDirectory { get; } = gameDir;
        public string SaveDirectory { get; } = saveDir;
        public bool HasPendingCapture => false;
        public int TargetFps => 60;
        public bool IsEnhancedFrameRateEnabled => false;
        public bool IsModernMouseLookActive => false;
        public float MouseSensitivity => 1.0f;
        public void RegisterModule(IRecompModule module) { }
        public void SetFramePatch(IGameFramePatch? patch) { }
        public bool LoadExecutable(string exeRelativePath, int exeId) => true;
        public void RunFrame() { }
        public PsxTelemetrySnapshot GetTelemetry() => PsxTelemetrySnapshot.Empty;
        public RecompFrameStats GetFrameStats() => new(0, 16.6, 60.0, 16.7, 0.1, 0);
        public void SetTargetFps(double targetFps, bool unlock = false) { }
        public void WaitUntilTimestamp(long targetStopwatchTicks) { }
        public (float MouseDx, float MouseDy, float StickX, float StickY) PollSubTickLook() => (0, 0, 0, 0);
        public void PresentSubTickFrame() { }
    }

    [Fact]
    public async Task PureStaticReadiness_RequiresAll14BinariesAndStaticAotOnlyTier()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var staticCpu = new PsxCpu(
            new RecompSettings { ExecutionTierMode = ReStationExecutionTierModes.StaticAotOnly },
            _tempRoot,
            backend);
        var all14 = Slus01115ModuleConstants.Binaries.Select(b => b.ExeId).ToHashSet();

        Slus01115PureStaticReport ready = Slus01115PureStaticReadiness.Evaluate(staticCpu, all14);
        Assert.True(ready.IsPureStaticReady, ready.Summary);
        Assert.Equal(ReStationExecutionTierModes.StaticAotOnly, ready.ExecutionTierMode);
        Assert.Equal(14, ready.RegisteredBinaryCount);
        Assert.Equal(14, ready.ExpectedBinaryCount);
        Assert.Empty(ready.MissingBinaryExeIds);
        Assert.Equal(0L, ready.JitDispatchCount);
        Assert.Equal(0L, ready.ThreadedIrDispatchCount);
        Assert.Equal(0L, ready.InterpreterFallbackCount);

        HashSet<int> incomplete = [.. all14];
        incomplete.Remove(3);
        Slus01115PureStaticReport missing = Slus01115PureStaticReadiness.Evaluate(staticCpu, incomplete);
        Assert.False(missing.IsPureStaticReady);
        Assert.Contains(3, missing.MissingBinaryExeIds);

        using var fallbackCpu = new PsxCpu(
            new RecompSettings { ExecutionTierMode = ReStationExecutionTierModes.AotWithJitFallback },
            _tempRoot,
            backend);
        Slus01115PureStaticReport notStatic = Slus01115PureStaticReadiness.Evaluate(fallbackCpu, all14);
        Assert.False(notStatic.IsPureStaticReady);

        Slus01115PureStaticReport unavailable = Slus01115PureStaticReadiness.Evaluate(null, all14);
        Assert.False(unavailable.IsPureStaticReady);
        Assert.Equal("unavailable", unavailable.ExecutionTierMode);

        using var module = new HMBackToNatureGameModule();
        var host = new FakeStaticHost(staticCpu, Path.Combine(_tempRoot, "gamedata"), Path.Combine(_tempRoot, "saves"));
        await module.InitializeAsync(host);
        Slus01115PureStaticReport modReport = module.EvaluatePureStaticReadiness(requireAllBinaries: false);
        Assert.True(modReport.IsPureStaticReady);
    }

    [Fact]
    public void TraceParityVerifier_ValidatesAll4ScenesReadOnlyWithoutMutatingRam()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, backend);

        void AssertValidWithoutRamMutation(Slus01115TraceSceneId scene)
        {
            byte[] before = SHA256.HashData(cpu.Ram);
            Slus01115TraceCheckResult result = Slus01115TraceParityVerifier.VerifyScene(cpu, scene);
            byte[] after = SHA256.HashData(cpu.Ram);
            Assert.True(result.IsParityValid, result.Summary);
            Assert.Equal(before, after);
        }

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x0DU);
        cpu.Write16(Slus01115ModuleConstants.TitlePhaseAddr, 7);
        AssertValidWithoutRamMutation(Slus01115TraceSceneId.TitleScreen);

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x0EU);
        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 2U);
        AssertValidWithoutRamMutation(Slus01115TraceSceneId.FarmhouseInterior);

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x02U);
        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 0U);
        AssertValidWithoutRamMutation(Slus01115TraceSceneId.OutdoorFarmFreeRoam);

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x10U);
        cpu.Write32(Slus01115ModuleConstants.EventScriptCtxAddr + 0x118U, 1U);
        AssertValidWithoutRamMutation(Slus01115TraceSceneId.Year3EvaluationAndCredits);

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x01U);
        Assert.False(Slus01115TraceParityVerifier.VerifyScene(cpu, Slus01115TraceSceneId.FarmhouseInterior).IsParityValid);
    }

    [Fact]
    public void NativeActionHook_Rescales360AnalogDeadzoneAndNeutralBand0x5Cto0xA4()
    {
        (float cx, float cy) = Slus01115NativeActionHook.ComputeRescaledAnalogVector(0.08f, -0.06f, 0.15f, 0.95f);
        Assert.Equal(0f, cx);
        Assert.Equal(0f, cy);
        byte neutralByte = Slus01115NativeActionHook.ToPs1AnalogAxisByte(cx);
        Assert.InRange(neutralByte, 0x5C, 0xA4);
        Assert.Equal((byte)0x80, neutralByte);

        (float midX, float midY) = Slus01115NativeActionHook.ComputeRescaledAnalogVector(0.55f, 0.0f, 0.15f, 0.95f);
        Assert.InRange(midX, 0.49f, 0.51f);
        Assert.Equal(0f, midY);

        (float satX, float satY) = Slus01115NativeActionHook.ComputeRescaledAnalogVector(-0.98f, 0.0f, 0.15f, 0.95f);
        Assert.Equal(-1f, satX, 3);
        Assert.Equal(0f, satY, 3);
        Assert.Equal((byte)0x01, Slus01115NativeActionHook.ToPs1AnalogAxisByte(satX));
        Assert.Equal((byte)0xFF, Slus01115NativeActionHook.ToPs1AnalogAxisByte(1f));

        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, backend);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x02U);
        var hook = new Slus01115NativeActionHook();
        var ctx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0.10f, -0.05f, true)
        {
            ModuleOptions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["stickDeadzoneInnerPercent"] = "20",
                ["stickDeadzoneOuterPercent"] = "90"
            }
        };
        hook.ApplyNativeActions(cpu, [], [], in ctx, gameplayActive: true, out _);
    }

    [Fact]
    public void HapticRumbleController_ReadsSio0MotorsWithoutGuestRamMutation()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(
            new RecompSettings { IsRumbleEnabled = true, PadPort1Type = PsxPadTypes.AnalogDualStick },
            _tempRoot,
            backend);

        byte[] before = SHA256.HashData(cpu.Ram);
        cpu.Joypad.Write16(0x1F80104AU, 0x0003);
        byte[] packet = [0x01, 0x42, 0x00, 0x01, 0xB4, 0x00, 0x00, 0x00, 0x00];
        foreach (byte b in packet)
            cpu.Joypad.Write8(0x1F801040U, b);
        cpu.Joypad.Write16(0x1F80104AU, 0x0000);

        var rumble = new Slus01115HapticRumbleController();
        Slus01115HapticSample active = rumble.ObserveTickEnd(cpu, isRumbleEnabled: true);
        Assert.True(active.IsEnabled);
        Assert.Equal((byte)0xFF, active.SmallMotor);
        Assert.Equal((byte)0xB4, active.LargeMotor);
        Assert.Equal(1L, active.PulseCount);
        Assert.False(active.HasGuestRamMutation);
        Assert.Equal(before, SHA256.HashData(cpu.Ram));

        cpu.InSubTickRender = true;
        Slus01115HapticSample subTick = rumble.ObserveTickEnd(cpu, isRumbleEnabled: true);
        Assert.Equal(1L, subTick.PulseCount);
        cpu.InSubTickRender = false;

        Slus01115HapticSample muted = rumble.ObserveTickEnd(cpu, isRumbleEnabled: false);
        Assert.False(muted.IsEnabled);
        Assert.Equal((byte)0, muted.SmallMotor);
        Assert.Equal((byte)0, muted.LargeMotor);
    }

    [Fact]
    public void SettingsMigrator_CanonicalV050DoesNotRetrigger_AndOutOfRangeValuesNormalize()
    {
        string cfgDir = Path.Combine(_tempRoot, "cfg");
        Directory.CreateDirectory(cfgDir);
        string examplePath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "settings.example.json"));
        string canonicalPath = Path.Combine(cfgDir, "canonical.json");
        JsonObject canonicalNode = JsonNode.Parse(File.ReadAllText(examplePath))!.AsObject();
        canonicalNode["useGlobalFormatRules"] = true;
        canonicalNode["inputProfileMode"] = "modern";
        canonicalNode["keyBindings"] = new JsonObject { ["bindings"] = new JsonObject() };
        canonicalNode["metadataJson"] = new JsonObject
        {
            ["stickDeadzoneInnerPercent"] = "15",
            ["stickDeadzoneOuterPercent"] = "95"
        };
        File.WriteAllText(canonicalPath, canonicalNode.ToJsonString());

        SettingsMigrationReport first = SettingsMigrator.MigrateAllIfNeeded(cfgDir, canonicalPath);
        Assert.False(first.Migrated);

        string dirtyPath = Path.Combine(cfgDir, "dirty.json");
        JsonNode root = canonicalNode.DeepClone();
        root["cddaVolume"] = 2.5;
        root["padPort1Type"] = "ds";
        root["padPort2Type"] = "pad";
        JsonObject meta = root["metadataJson"]!.AsObject();
        meta["stickDeadzoneInnerPercent"] = "2";
        meta["stickDeadzoneOuterPercent"] = "120";
        File.WriteAllText(dirtyPath, root.ToJsonString());

        SettingsMigrationReport cleaned = SettingsMigrator.MigrateAllIfNeeded(cfgDir, dirtyPath);
        Assert.True(cleaned.Migrated);
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(dirtyPath));
        Assert.Equal(1.0, doc.RootElement.GetProperty("cddaVolume").GetDouble(), 3);
        Assert.Equal("analogDualStick", doc.RootElement.GetProperty("padPort1Type").GetString());
        Assert.Equal("digital", doc.RootElement.GetProperty("padPort2Type").GetString());
        JsonElement savedMeta = doc.RootElement.GetProperty("metadataJson");
        Assert.Equal("5", savedMeta.GetProperty("stickDeadzoneInnerPercent").GetString());
        Assert.Equal("100", savedMeta.GetProperty("stickDeadzoneOuterPercent").GetString());

        Assert.False(SettingsMigrator.MigrateAllIfNeeded(cfgDir, dirtyPath).Migrated);
    }
}
