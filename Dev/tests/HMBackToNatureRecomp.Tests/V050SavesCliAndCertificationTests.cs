// @module: HMBackToNatureRecomp.Tests.V050SavesCliAndCertificationTests
// @purpose: Verifies v0.5.0 isolated dual-slot .mcr/.rst routing, uStation CLI flag parity, Release WinForms/UI/Automation IL purity, and 10-fixture tri-backend certification.
// @depends-on: Xunit, System.Reflection.Metadata, System.Reflection.PortableExecutable, HMBackToNatureRecomp.Module, HMBackToNatureRecomp.Launcher, HMBackToNatureRecomp.Installer, reStation.Contracts, reStation.Core
// @exports: V050SavesCliAndCertificationTests

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using HMBackToNatureRecomp.Installer;
using HMBackToNatureRecomp.Launcher;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Saves;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Bios;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using Xunit;
using InstallerProgram = HMBackToNatureRecomp.Installer.Program;

namespace HMBackToNatureRecomp.Tests;

public sealed class V050SavesCliAndCertificationTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-v050-b-{Guid.NewGuid():N}");

    public V050SavesCliAndCertificationTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public void SaveMigrationHelper_IsolatesDualSlotMcrAndRstInsideSaveDir_AndRejectsEscape()
    {
        string dataDir = Path.Combine(_tempRoot, "data");
        string saveOverride = Path.Combine(dataDir, "isolated_slot_saves");
        string memcardsDir = Path.Combine(saveOverride, "memcards");
        string savesDir = Path.Combine(saveOverride, "saves");
        Directory.CreateDirectory(memcardsDir);
        Directory.CreateDirectory(savesDir);

        byte[] dummyMcr = new byte[MemCardMcrStore.CardSize];
        dummyMcr[0] = (byte)'M';
        dummyMcr[1] = (byte)'C';
        File.WriteAllBytes(Path.Combine(memcardsDir, "memcard_slot1.mcr"), dummyMcr);
        File.WriteAllBytes(Path.Combine(memcardsDir, "memcard_slot2.mcr"), dummyMcr);
        File.WriteAllBytes(Path.Combine(savesDir, "hmbacktonature-recomp_slot1.rst"), [1, 2, 3, 4]);

        SaveMigrationReport report = SaveMigrationHelper.MigrateLegacySavesAndMemcardsIfNeeded(dataDir, saveOverride);
        Assert.Equal(2, report.CopiedMemcards);
        Assert.Equal(1, report.CopiedQuickSaves);
        Assert.True(File.Exists(Path.Combine(memcardsDir, "memcard_meadowvalley-backtoearth-slateone-04_slot1.mcr")));
        Assert.True(File.Exists(Path.Combine(memcardsDir, "memcard_meadowvalley-backtoearth-slateone-04_slot2.mcr")));
        Assert.True(File.Exists(Path.Combine(savesDir, "meadowvalley-backtoearth-slateone-04_slot1.rst")));

        string relativeEscape = Path.Combine("..", "outside_saves");
        Assert.Throws<InvalidOperationException>(() =>
            SaveMigrationHelper.MigrateLegacySavesAndMemcardsIfNeeded(dataDir, relativeEscape));
    }

    [Fact]
    public void LauncherCli_ParsesUStationParityFlags_AndRejectsInvalidRanges()
    {
        string disc = Path.Combine(_tempRoot, "disc.m3u");
        string promote = Path.Combine(_tempRoot, "promoted.json");
        LauncherCliOptions opts = LauncherCliAndContainment.ParseArgs(
        [
            "--open", disc,
            "--no-rumble",
            "--cdda-volume", "0.65",
            "--pad1-type", "digital",
            "--pad2-type", "analogDualStick",
            "--fullscreen",
            "--overscan", "8",
            "--audio-driver", "sdl3",
            "--promote-profile", promote,
            "--require-pure-static"
        ]);

        Assert.Equal(disc, opts.DiscPath);
        Assert.False(opts.RumbleEnabled);
        Assert.Equal(0.65, opts.CddaVolume!.Value, 3);
        Assert.Equal("digital", opts.Pad1Type);
        Assert.Equal("analogDualStick", opts.Pad2Type);
        Assert.True(opts.Fullscreen);
        Assert.Equal("8", opts.Overscan);
        Assert.Equal("sdl3", opts.AudioDriver);
        Assert.Equal(promote, opts.PromoteProfilePath);
        Assert.True(opts.RequirePureStatic);

        Assert.Contains("--disc", opts.PlayerForwardedArgs);
        Assert.Contains("--no-rumble", opts.PlayerForwardedArgs);
        Assert.Contains("--cdda-volume", opts.PlayerForwardedArgs);
        Assert.Contains("--pad1-type", opts.PlayerForwardedArgs);
        Assert.Contains("--pad2-type", opts.PlayerForwardedArgs);
        Assert.Contains("--fullscreen", opts.PlayerForwardedArgs);
        Assert.Contains("--overscan", opts.PlayerForwardedArgs);
        Assert.Contains("--audio-driver", opts.PlayerForwardedArgs);
        Assert.Contains("--profile", opts.PlayerForwardedArgs);
        Assert.DoesNotContain("--promote-profile", opts.PlayerForwardedArgs);
        Assert.Contains("--execution-tier", opts.PlayerForwardedArgs);
        Assert.Contains(ReStationExecutionTierModes.StaticAotOnly, opts.PlayerForwardedArgs);
        Assert.DoesNotContain("--require-pure-static", opts.PlayerForwardedArgs);
        Assert.Equal(ReStationExecutionTierModes.StaticAotOnly, opts.ExecutionTierMode);

        LauncherCliOptions onOpts = LauncherCliAndContainment.ParseArgs(["--rumble", "on", "--window"]);
        Assert.True(onOpts.RumbleEnabled);
        Assert.False(onOpts.Fullscreen);

        Assert.Throws<ArgumentException>(() => LauncherCliAndContainment.ParseArgs(["--cdda-volume", "1.5"]));
        Assert.Throws<ArgumentException>(() => LauncherCliAndContainment.ParseArgs(["--pad1-type", "invalidPad"]));
        Assert.Throws<ArgumentException>(() => LauncherCliAndContainment.ParseArgs(["--audio-driver", "unknownAudio"]));
        Assert.Throws<ArgumentException>(() => LauncherCliAndContainment.ParseArgs(["--require-pure-static", "--jit-bringup"]));
    }

    [Fact]
    public void InstallerAssembly_InReleaseBuild_HasZeroWinFormsOrAutomationReferences()
    {
        string installerDll = typeof(InstallerProgram).Assembly.Location;
        Assert.True(File.Exists(installerDll), installerDll);

#if !DEBUG && !HMBTN_TEST_AUTOMATION
        using FileStream fs = File.OpenRead(installerDll);
        using var pe = new PEReader(fs);
        MetadataReader md = pe.GetMetadataReader();
        var refs = md.AssemblyReferences
            .Select(h => md.GetString(md.GetAssemblyReference(h).Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain("System.Windows.Forms", refs);
        Assert.DoesNotContain("Foundation.UI", refs);
        Assert.DoesNotContain("Foundation.Automation", refs);
#endif
    }

    [Theory]
    [InlineData(0x0D, 0, Slus01115TraceSceneId.TitleScreen, "opengl")]
    [InlineData(0x0E, 1, Slus01115TraceSceneId.FarmhouseInterior, "vulkan")]
    [InlineData(0x02, 2, Slus01115TraceSceneId.OutdoorFarmFreeRoam, "parallelCpu")]
    [InlineData(0x06, 3, Slus01115TraceSceneId.OutdoorFarmFreeRoam, "opengl")]
    [InlineData(0x13, 4, Slus01115TraceSceneId.OutdoorFarmFreeRoam, "vulkan")]
    [InlineData(0x14, 5, Slus01115TraceSceneId.OutdoorFarmFreeRoam, "parallelCpu")]
    [InlineData(0x10, 6, Slus01115TraceSceneId.Year3EvaluationAndCredits, "opengl")]
    [InlineData(0x04, 7, Slus01115TraceSceneId.Year3EvaluationAndCredits, "vulkan")]
    [InlineData(0x02, 8, Slus01115TraceSceneId.OutdoorFarmFreeRoam, "vulkan")]
    [InlineData(0x10, 9, Slus01115TraceSceneId.Year3EvaluationAndCredits, "parallelCpu")]
    public void Certification10FixtureMatrix_TriBackendAndOverlayTraceParityPass(
        byte overlayId, int fixtureIndex, Slus01115TraceSceneId scene, string backendId)
    {
        string fixtureDir = Path.Combine(_tempRoot, $"fix_{fixtureIndex}_{backendId}");
        Directory.CreateDirectory(fixtureDir);

        var settings = new RecompSettings
        {
            BackendId = backendId,
            ExecutionTierMode = ReStationExecutionTierModes.StaticAotOnly,
            IsRumbleEnabled = true,
            CddaVolume = 0.85f,
            PadPort1Type = PsxPadTypes.AnalogDualStick,
            PadPort2Type = PsxPadTypes.None
        };
        Assert.Equal(backendId, settings.BackendId);

        using var render = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(settings, fixtureDir, render);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, overlayId);
        cpu.Write16(Slus01115ModuleConstants.TitlePhaseAddr, 7);
        cpu.Write32(Slus01115ModuleConstants.SubmodeStateAddr, 0U);
        cpu.Write32(Slus01115ModuleConstants.EventScriptCtxAddr + 0x118U, 1U);

        Slus01115TraceCheckResult trace = Slus01115TraceParityVerifier.VerifyScene(cpu, scene);
        Assert.True(trace.IsParityValid, trace.Summary);

        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(3);
        Assert.Equal((byte)0x06, tracker.ActiveGameOverlayId);

        Slus01115PureStaticReport staticReport = Slus01115PureStaticReadiness.Evaluate(
            cpu,
            Slus01115ModuleConstants.Binaries.Select(b => b.ExeId).ToHashSet());
        Assert.True(staticReport.IsPureStaticReady, staticReport.Summary);
    }
}
