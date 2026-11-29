// @module: HMBackToNatureRecomp.Tests.V040EnhancementsAndQolTests
// @purpose: Verifies v0.4.0 ParallelCpu parity, SettingsMigrator/CLI pass-through, SmartIsometricViewportPolicy, 60-240+ Hz smoothing, ISkipCutsceneHook, hdpacks/p11_animl shield, and Fast-Forward zero XA drops.
// @depends-on: Xunit, System.Security.Cryptography, System.Text.Json.Nodes, HMBackToNatureRecomp.Launcher, HMBackToNatureRecomp.Module, reStation.Contracts, reStation.Core
// @exports: V040EnhancementsAndQolTests

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Foundation.Core;
using Foundation.Retro;
using HMBackToNatureRecomp.Launcher;
using HMBackToNatureRecomp.Module;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using HMBackToNatureRecomp.Module.Input;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Settings;
using HMBackToNatureRecomp.Module.Video;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Audio;
using reStation.Core.Cpu;
using reStation.Core.Enhancement;
using reStation.Core.Gpu;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class V040EnhancementsAndQolTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-v040-{Guid.NewGuid():N}");

    public V040EnhancementsAndQolTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public void ParallelCpu_MatchesSoftware_1xSha256Parity()
    {
        using var sw = new SoftwareCpuRenderBackend();
        using var par = new ParallelCpuRenderBackend(4);
        Assert.Equal(PsxRenderBackendIds.ParallelCpu, par.BackendId);

        static byte[] RenderSample(IPsxRenderBackend backend)
        {
            backend.Initialize(320, 240, 1);
            backend.FillDisplayRect(0, 0, 320, 240, 0x201008U);
            ushort[] tex = [0x7C00, 0x03E0, 0x001F, 0x7FFF, 0x7FE0, 0x7C1F, 0x03FF, 0x4210, 0x7C00, 0x03E0, 0x001F, 0x7FFF, 0x7FE0, 0x7C1F, 0x03FF, 0x4210];
            backend.UploadVramRect(320, 0, 4, 4, tex);
            uint[] quad = [0x2C808080U, (40U << 16) | 30U, 0x0000U, (40U << 16) | 90U, (5U << 16) | 0x0003U, (100U << 16) | 30U, 0x0300U, (100U << 16) | 90U, 0x0303U];
            backend.SubmitPrimitive(0x2C, quad, 5, 0, 0, 0, 0, 319, 239);
            backend.EndFrameAndPresent(0, 0, 320, 240, is24Bit: false, widescreen16By9: false);
            return backend.CaptureRgba(out _, out _);
        }

        Assert.Equal(SHA256.HashData(RenderSample(sw)), SHA256.HashData(RenderSample(par)));
    }

    [Fact]
    public void SettingsMigrator_AndLauncherCli_Preserve4BackendsAspectQolAndMetadata()
    {
        string[] backends = ["opengl", "vulkan", "parallelCpu", "software"];
        foreach (string expected in backends)
        {
            string alias = expected switch { "opengl" => "gl", "parallelCpu" => "parallel-cpu", _ => expected.ToUpperInvariant() };
            string path = Path.Combine(_tempRoot, $"cfg_{expected}.json");
            File.WriteAllText(path, $$"""
            {
              "schemaVersion": 1,
              "backendId": "{{alias}}",
              "isWidescreen16By9": true,
              "isHdTexturePackEnabled": true,
              "isFastForwardEnabled": true,
              "fastForwardMultiplier": 7.5,
              "overscanCropPx": { "top": 4, "bottom": 8, "left": 2, "right": 6 },
              "metadataJson": { "indoorWidthClampPx": 999, "isHudPinned4By3": false, "shouldSuppress480iSmoothing": false }
            }
            """);

            SettingsMigrationReport rep = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, path);
            Assert.True(rep.Migrated);
            JsonObject doc = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Assert.Equal(expected, doc["backendId"]!.GetValue<string>());
            Assert.Equal("horPlus16By9", doc["aspectRatioMode"]!.GetValue<string>());
            Assert.True(doc["isWidescreen16By9"]!.GetValue<bool>());
            Assert.True(doc["isHdTexturePackEnabled"]!.GetValue<bool>());
            Assert.True(doc["isFastForwardEnabled"]!.GetValue<bool>());
            Assert.Equal(4.0, doc["fastForwardMultiplier"]!.GetValue<double>());
            Assert.Equal(4, doc["overscanCropPx"]!["top"]!.GetValue<int>());
            Assert.Equal("640", doc["metadataJson"]!["indoorWidthClampPx"]!.GetValue<string>());
            Assert.Equal("false", doc["metadataJson"]!["isHudPinned4By3"]!.GetValue<string>());
            Assert.Equal("false", doc["metadataJson"]!["shouldSuppress480iSmoothing"]!.GetValue<string>());
            Assert.False(SettingsMigrator.MigrateAllIfNeeded(_tempRoot, path).Migrated);
        }

        LauncherCliOptions cli = LauncherCliAndContainment.ParseArgs(["--aspect-mode", "21:9", "--fast-forward", "on", "--hd-packs=off"]);
        Assert.Equal("horPlus21By9", cli.AspectMode);
        Assert.True(cli.FastForward);
        Assert.False(cli.HdPacks);
        Assert.Equal(["--aspect-mode", "horPlus21By9", "--fast-forward", "on", "--hd-packs", "off"], cli.PlayerForwardedArgs);
        LauncherCliOptions bareFlags = LauncherCliAndContainment.ParseArgs(["--fast-forward", "--hd-packs", "--tray-only"]);
        Assert.True(bareFlags.FastForward);
        Assert.True(bareFlags.HdPacks);
        Assert.True(bareFlags.TrayOnly);
        Assert.Contains("--aspect-mode", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Contains("--fast-forward", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Contains("--hd-packs", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => LauncherCliAndContainment.ParseArgs(["--aspect-mode", "stretched"]));
        Assert.Throws<ArgumentException>(() => LauncherCliAndContainment.ParseArgs(["--fast-forward=maybe"]));
    }

    [Fact]
    public void SmartIsometricViewportPolicy_EnforcesOutdoorWide_IndoorClamp_480iModal_And4By3HudPin()
    {
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, new SoftwareCpuRenderBackend());
        var guard = new IsometricVramGuard();
        var policy = guard.ViewportPolicy;
        policy.ApplyControlOptions(new Dictionary<string, string> { ["indoorWidthClampPx"] = "320", ["isHudPinned4By3"] = "true" });

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 0U);
        SmartIsometricFramingDecision outdoor = policy.EvaluateFraming(cpu, guard, 1920, 1080, sceneWidthPx: 640);
        Assert.True(outdoor.AllowWidescreen);
        Assert.Equal(new HudSafeRect(240, 0, 1440, 1080, true), outdoor.HudSafeZone);

        SmartIsometricFramingDecision indoorExplicit = policy.EvaluateFraming(cpu, guard, 1920, 1080, sceneWidthPx: 320);
        Assert.False(indoorExplicit.AllowWidescreen);
        Assert.True(indoorExplicit.IsCompactIndoorRoom);

        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 2U);
        Assert.False(policy.IsWidescreenAllowed(cpu, guard, out string subReason));
        Assert.Equal("compact-indoor-room", subReason);
        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 0U);

        cpu.Write32(SmartIsometricViewportPolicy.FadeStateAddr, 1U);
        Assert.False(policy.IsWidescreenAllowed(cpu, guard, out string fadeReason));
        Assert.Equal("fade-transition", fadeReason);
        cpu.Write32(SmartIsometricViewportPolicy.FadeStateAddr, 0U);

        cpu.Write8(Slus01115ModuleConstants.DialogueActiveAddr, 1);
        Assert.False(policy.IsWidescreenAllowed(cpu, guard, out string dlgReason));
        Assert.Equal("modal-or-dialogue", dlgReason);
        cpu.Write8(Slus01115ModuleConstants.DialogueActiveAddr, 0);

        cpu.Gpu.WriteGp1(0x08000024U); // 480i interlaced display mode
        Assert.False(guard.IsActiveTrueWidescreenSupported(cpu));
    }

    [Fact]
    public void SubTickHook_InterpolatesCameraFarmerCoopAndBarn_With480iAndFastForwardGuards_AndZeroRamViolations()
    {
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, new SoftwareCpuRenderBackend());
        var guard = new IsometricVramGuard();
        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(Slus01115ModuleConstants.CorePart11ExeId);
        var host = new MutableHost { TargetFps = 120, IsEnhancedFrameRateEnabled = true, IsFastForwardEnabled = false };
        using var hook = new Slus01115SubTickHook(host, guard, tracker, enableLiveSubTickExecution: true) { DeterministicPacing = true };
        hook.AttachCpu(cpu);
        cpu.R[28] = Slus01115ModuleConstants.VSyncStrideAddr;
        cpu.Write8(Slus01115ModuleConstants.VSyncStrideAddr, 2);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);

        // Fast-Forward suppresses sub-tick smoothing; 480i respects ShouldSuppress480iSmoothing
        host.IsFastForwardEnabled = true;
        Assert.False(hook.IsSubTickAllowed(cpu, out string ffReason, out _));
        Assert.Equal("fast-forward", ffReason);
        host.IsFastForwardEnabled = false;

        cpu.Gpu.WriteGp1(0x08000024U);
        Assert.False(hook.IsSubTickAllowed(cpu, out string iReason, out _));
        Assert.Equal("480i-interlace", iReason);
        cpu.Gpu.WriteGp1(0x08000000U);
        Assert.True(hook.IsSubTickAllowed(cpu, out _, out int subFrames));
        Assert.Equal(4, subFrames);

        // Frame 1 baseline -> Frame 2 delta across camera, farmer, coop slot 0, and barn/NPC slot 0 (plus teleport slot 1)
        uint coop0 = Slus01115ModuleConstants.CoopAnimalsAddr;
        uint npc0 = Slus01115ModuleConstants.BarnNpcActorsAddr;
        uint npc1 = npc0 + Slus01115EntityInterpBuffer.BarnNpcStrideBytes;
        cpu.Write32(Slus01115SubTickHook.CameraIsoStateAddr, 1000);
        cpu.Write32(Slus01115ModuleConstants.FarmerPosAddr, 2000);
        cpu.Write16(coop0 + Slus01115EntityInterpBuffer.CoopFlagsOffset, 1);
        cpu.Write32(coop0 + Slus01115EntityInterpBuffer.CoopPosOffset, 3000);
        cpu.Write16(npc0 + Slus01115EntityInterpBuffer.BarnNpcFlagsOffset, 1);
        cpu.Write32(npc0 + Slus01115EntityInterpBuffer.BarnNpcPosOffset, 4000);
        cpu.Write16(npc1 + Slus01115EntityInterpBuffer.BarnNpcFlagsOffset, 1);
        cpu.Write32(npc1 + Slus01115EntityInterpBuffer.BarnNpcPosOffset, 5000);

        hook.OnSubTickBegin(cpu, 0U, 2U);
        hook.OnSubTickEnd(cpu, 0U, true);

        cpu.Write32(Slus01115SubTickHook.CameraIsoStateAddr, 1100);
        cpu.Write32(Slus01115ModuleConstants.FarmerPosAddr, 2100);
        cpu.Write32(coop0 + Slus01115EntityInterpBuffer.CoopPosOffset, 3100);
        cpu.Write32(npc0 + Slus01115EntityInterpBuffer.BarnNpcPosOffset, 4100);
        cpu.Write32(npc1 + Slus01115EntityInterpBuffer.BarnNpcPosOffset, 500_000); // > 65536 teleport

        hook.OnSubTickBegin(cpu, 0U, 2U);
        Assert.Equal(1050U, cpu.Read32(Slus01115SubTickHook.CameraIsoStateAddr));
        Assert.Equal(2050U, cpu.Read32(Slus01115ModuleConstants.FarmerPosAddr));
        Assert.Equal(3050U, cpu.Read32(coop0 + Slus01115EntityInterpBuffer.CoopPosOffset));
        Assert.Equal(4050U, cpu.Read32(npc0 + Slus01115EntityInterpBuffer.BarnNpcPosOffset));
        Assert.Equal(500_000U, cpu.Read32(npc1 + Slus01115EntityInterpBuffer.BarnNpcPosOffset));
        hook.OnSubTickEnd(cpu, 0U, true);

        // Baseline restored cleanly with 0 RAM write violations, and transient stack writes roll back via dirty-page tracking
        Assert.Equal(1100U, cpu.Read32(Slus01115SubTickHook.CameraIsoStateAddr));
        Assert.Equal(2100U, cpu.Read32(Slus01115ModuleConstants.FarmerPosAddr));
        Assert.Equal(0L, hook.SubTickRamWriteViolationCount);

        cpu.R[29] = 0x801FFF00U;
        cpu.Write32(0x801FFEF0U, 0xCAFE1234U);
        hook.CaptureProtectedRamSnapshot(cpu);
        cpu.InSubTickRender = true;
        cpu.Write32(0x801FFEF0U, 0xDEAD5678U);
        cpu.InSubTickRender = false;
        hook.OnSubTickEnd(cpu, 0U, true);
        Assert.Equal(0xCAFE1234U, cpu.Read32(0x801FFEF0U));
        Assert.Equal(0L, hook.SubTickRamWriteViolationCount);
    }

    [Fact]
    public async Task CutsceneSkipHook_SkipsIntroAndEventScript_WhileProtectingFreeRoamDiaryAndTitleMenu()
    {
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, new SoftwareCpuRenderBackend());
        var host = new MutableHost();
        using var module = new HMBackToNatureGameModule();
        await module.InitializeAsync(new FakeModuleHost(cpu, Path.Combine(_tempRoot, "gamedata"), Path.Combine(_tempRoot, "saves")));
        Assert.IsAssignableFrom<ISkipCutsceneHook>(module);
        Assert.IsAssignableFrom<ISkipCutsceneHook>(module.SubTickHook);
        Assert.True(module.SubTickHook!.EnableLiveSubTickExecution);

        // Live NativeGameActionContext.ModuleOptions propagates to ViewportPolicy
        var optCtx = new NativeGameActionContext(0f, 0f, 0f, 0f, "quickActions", "cropGrid", 0f, 0f, false)
        {
            ModuleOptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["indoorWidthClampPx"] = "384",
                ["isHudPinned4By3"] = "false",
                ["shouldSuppress480iSmoothing"] = "false"
            }
        };
        module.ApplyNativeActions(cpu, [], [], in optCtx, gameplayActive: true, out _);
        Assert.Equal(384, module.ViewportPolicy.IndoorWidthClampPx);
        Assert.False(module.ViewportPolicy.IsHudPinned4By3);
        Assert.False(module.ViewportPolicy.ShouldSuppress480iSmoothing);

        // Protected: free-roam gameplay, diary/memcard/calendar/minigame overlays (0x07, 0x08, 0x09, 0x0A, 0x10), Title Menu Select (0x0D && phase 7)
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
        Assert.False(module.TrySkipCutscene(cpu, host));
        foreach (uint ovl in new[] { 0x07U, 0x08U, 0x09U, 0x0AU, 0x10U })
        {
            cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, ovl);
            cpu.Write32(Slus01115ModuleConstants.EventScriptCtxAddr + 0x04U, 1U);
            Assert.False(module.TrySkipCutscene(cpu, host));
        }
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, Slus01115NativeActionHook.TitleOverlayId);
        cpu.Write16(Slus01115ModuleConstants.TitlePhaseAddr, Slus01115NativeActionHook.TitlePhaseMenuSelect);
        Assert.False(module.TrySkipCutscene(cpu, host));

        // Skippable: Title intro (phase < 7), splash/intro overlays, and active event script
        cpu.Write16(Slus01115ModuleConstants.TitlePhaseAddr, 2);
        Assert.True(module.TrySkipCutscene(cpu, host));
        Assert.Equal(Slus01115NativeActionHook.TitlePhasePressStart, cpu.Read16(Slus01115ModuleConstants.TitlePhaseAddr));

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x04U);
        Assert.True(module.SubTickHook!.TrySkipCutscene(cpu, host));

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);
        cpu.Write32(Slus01115ModuleConstants.EventScriptCtxAddr + 0x04U, 0x10U);
        cpu.Write32(Slus01115ModuleConstants.EventScriptCtxAddr + 0x118U, 3U);
        Assert.True(module.TrySkipCutscene(cpu, host));
        Assert.Equal(0U, cpu.Read32(Slus01115ModuleConstants.EventScriptCtxAddr + 0x04U));
        Assert.Equal(0U, cpu.Read32(Slus01115ModuleConstants.EventScriptCtxAddr + 0x118U));
    }

    [Fact]
    public void HdTexturePackShield_EnforcesContainmentAndShieldsDynamicP11AnimlUploads()
    {
        string dataDir = Path.Combine(_tempRoot, "hd_data");
        string packsDir = Path.Combine(dataDir, "hdpacks");
        Directory.CreateDirectory(packsDir);
        ushort[] clut = [0x7C00, 0x03E0, 0x001F, 0x7FFF];
        ushort[] vram = [1, 2, 3, 4];
        string clutHex = HdTexturePackShield.ComputeClutSha256Hex(clut);
        string rectHex = HdTexturePackShield.ComputeVramRectSha256Hex(vram);
        byte[] rgba = [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 0, 255];
        RgbaPngWriter.WritePng(Path.Combine(packsDir, $"{clutHex}_{rectHex}.png"), 2, 2, rgba);

        using var module = new HMBackToNatureGameModule();
        HdTexturePackShield shield = module.ConfigureHdPackShield(dataDir, isEnabled: true);
        Assert.Equal(1, shield.IndexedCount);

        // Shielded dynamic p11_animl (x >= 0x140 or texPage >= 5)
        Assert.False(shield.TryResolveOverride(0x140, 0, clutHex, rectHex, out _, out _, out _));
        Assert.False(shield.TryResolveOverride(new VramRect(64, 0, 32, 32), 5, clutHex, rectHex, out _, out _, out _));
        Assert.Equal(2L, shield.ShieldedDynamicUploadCount);

        // Static world region (x < 0x140 and texPage < 5) resolves cleanly
        Assert.True(shield.TryResolveOverride(64, 1, clutHex, rectHex, out byte[] resolved, out int w, out int h));
        Assert.Equal(2, w);
        Assert.Equal(2, h);
        Assert.Equal(rgba, resolved);

        // Traversal inside manifest fails closed
        string travDir = Path.Combine(_tempRoot, "trav_hd");
        Directory.CreateDirectory(Path.Combine(travDir, "hdpacks"));
        File.WriteAllText(Path.Combine(travDir, "hdpacks", "hdpack.manifest.json"),
            $$"""{"entries":[{"clutSha256Hex":"{{clutHex}}","rectSha256Hex":"{{rectHex}}","relativeFilePath":"..\\escape.png"}]}""");
        Assert.Throws<InvalidOperationException>(() => HdTexturePackShield.FromDataDirectory(travDir, true));
    }

    [Fact]
    public void PsxSpu_FastForward4x_MaintainsZeroXaDrops()
    {
        var spu = new PsxSpu(new RecompSettings { MasterVolume = 1.0, IsFastForwardEnabled = true, FastForwardMultiplier = 4.0 });
        spu.Write16(0x1F801DAA, 0xC001);
        byte[] xaGroups = new byte[18 * 128];
        float[] drain = new float[735 * 2];

        for (int hostFrame = 0; hostFrame < 60; hostFrame++)
        {
            for (int tick = 0; tick < 4; tick++)
            {
                if ((tick & 1) == 0) spu.SubmitXaSectors(xaGroups, codingInfo: 0x01);
                spu.RenderFrames(735);
            }
            _ = spu.Output.Read(drain.AsSpan(0, Math.Min(drain.Length, spu.Output.BufferedSamples) & ~1));
        }

        Assert.Equal(0L, spu.XaDrops);
        Assert.Equal(0L, spu.OutputOverflows);
    }

    private sealed class MutableHost : IReStationHostEx
    {
        public RecompHostOptions Options { get; } = new();
        public IRecompRenderBackend RenderBackend { get; } = new SoftwareCpuRenderBackend();
        public IReStationModuleManifest ModuleManifest { get; } = Slus01115ModuleConstants.CreateDefaultManifest();
        public string GameDataDirectory => string.Empty;
        public string SaveDirectory => string.Empty;
        public IReStationCpu Cpu => throw new NotImplementedException();
        public bool HasPendingCapture { get; set; }
        public int TargetFps { get; set; } = 120;
        public bool IsEnhancedFrameRateEnabled { get; set; } = true;
        public bool IsModernMouseLookActive => false;
        public float MouseSensitivity => 1.0f;
        public bool IsFastForwardEnabled { get; set; }
        public double FastForwardMultiplier => 2.0;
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

    private sealed class FakeModuleHost(IReStationCpu cpu, string gameDataDir, string saveDir) : IReStationHost
    {
        public RecompHostOptions Options { get; } = new();
        public IRecompRenderBackend RenderBackend { get; } = new SoftwareCpuRenderBackend();
        public IReStationModuleManifest ModuleManifest { get; } = Slus01115ModuleConstants.CreateDefaultManifest();
        public string GameDataDirectory => gameDataDir;
        public string SaveDirectory => saveDir;
        public IReStationCpu Cpu => cpu;
        public void RegisterModule(IRecompModule module) { }
        public void SetFramePatch(IGameFramePatch? patch) { }
        public bool LoadExecutable(string exeRelativePath, int exeId) => false;
        public void RunFrame() { }
        public Task StepModuleFrameAsync(IRecompGameModule module, CancellationToken ct) => Task.CompletedTask;
        public PsxTelemetrySnapshot GetTelemetry() => PsxTelemetrySnapshot.Empty;
        public RecompFrameStats GetFrameStats() => new(0, 0, 60.0, 0, 0, 0);
        public void SetTargetFps(double targetFps, bool unlock = false) { }
    }
}
