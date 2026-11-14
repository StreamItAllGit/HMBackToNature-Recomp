// @module: HMBackToNatureRecomp.Tests.LauncherAndInstallerContractTests
// @purpose: Verifies Launcher CLI parsing, exit codes, containment checks, and 4-pillar Installer AllowAutoStart=false contracts.
// @depends-on: Xunit, Foundation.Installer, HMBackToNatureRecomp.Launcher, HMBackToNatureRecomp.Installer
// @exports: LauncherAndInstallerContractTests

using Foundation.Core;
using Foundation.Installer;
using HMBackToNatureRecomp.Installer;
using HMBackToNatureRecomp.Launcher;
using InstallerProgram = HMBackToNatureRecomp.Installer.Program;
using LauncherProgram = HMBackToNatureRecomp.Launcher.Program;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class LauncherAndInstallerContractTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-host-{Guid.NewGuid():N}");

    public LauncherAndInstallerContractTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        LauncherProgram.BaseDirectoryOverrideForTests = null;
        LauncherExecutionHost.LaunchSeamForTests = null;
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public void LauncherCliParser_ParsesAllSupportedFlagsAndPositionalTargets()
    {
        bool ok = LauncherCliParser.TryParse(
        [
            "--engine-dir", "engine",
            "--engines-root=engines",
            "--reengine-dir", "reengine",
            "--module", "module.recomp.json",
            "--disc", "disc.cue",
            "--preload-media", "data/rom",
            "--data-dir", "data",
            "--config", "data/settings.json",
            "--log-dir", "logs",
            "--input-script", "script.json",
            "--visible-test",
            "--test-mode",
            "--headless"
        ], out LauncherCliOptions opts, out string? error);

        Assert.True(ok, error);
        Assert.Equal("engine", opts.EngineDir);
        Assert.Equal("engines", opts.EnginesRootDir);
        Assert.Equal("reengine", opts.ReEngineDir);
        Assert.Equal("module.recomp.json", opts.ModulePath);
        Assert.Equal("disc.cue", opts.DiscPath);
        Assert.Equal("data/rom", opts.PreloadMediaDir);
        Assert.Equal("data", opts.DataDir);
        Assert.Equal("script.json", opts.InputScriptPath);
        Assert.True(opts.VisibleTest && opts.TestMode && opts.Headless);
    }

    [Theory]
    [InlineData("--unknown-flag")]
    [InlineData("--engine-dir")]
    [InlineData("--disc=")]
    public void LauncherCliParser_RejectsUnknownFlagsAndMissingValues(params string[] args)
    {
        bool ok = LauncherCliParser.TryParse(args, out _, out string? error);
        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Launcher_ExitCodes_HelpVersionBadArgsAndCancelMatchContract()
    {
        Assert.Equal(0, LauncherProgram.Run(["--help"]));
        Assert.Equal(0, LauncherProgram.Run(["--version"]));
        Assert.Equal(2, LauncherProgram.Run(["--bogus-flag"]));

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Equal(130, LauncherProgram.Run(["--test-mode"], cts.Token));
    }

    [Theory]
    [InlineData("--engine-dir")]
    [InlineData("--engines-root")]
    [InlineData("--reengine-dir")]
    [InlineData("--data-dir")]
    public void LauncherContainment_BlocksHostProgramsAndEscapesUnderTestMode(string flag)
    {
        string escapedDir = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\", "Programs", "reEngine");
        LauncherProgram.BaseDirectoryOverrideForTests = _tempRoot;

        int exit = LauncherProgram.Run(["--test-mode", flag, escapedDir]);
        Assert.Equal(3, exit);
    }

    [Fact]
    public void Launcher_ReturnsExitCode4WhenMediaMissingAndZeroViaLaunchSeam()
    {
        string moduleJson = Path.Combine(_tempRoot, "module.recomp.json");
        File.WriteAllText(moduleJson, """
        {
          "schemaVersion": 1,
          "moduleId": "hmbacktonature-recomp",
          "title": "Harvest Moon: Back to Nature",
          "displayName": "Harvest Moon: Back to Nature (SLUS-01115)",
          "platformId": "ps1",
          "version": "0.1.1",
          "engineId": "reStation",
          "engineVersion": "0.1.5",
          "compatibleEngineTrack": "0.1.x",
          "preloadRomDir": "data/rom",
          "entryAssembly": "HMBackToNatureRecomp.recomp.dll",
          "moduleTypeName": "HMBackToNatureRecomp.Module.HMBackToNatureGameModule"
        }
        """);

        LauncherProgram.BaseDirectoryOverrideForTests = _tempRoot;
        Assert.Equal(4, LauncherProgram.Run(["--test-mode", "--verify", "--module", moduleJson]));

        IReadOnlyList<string>? capturedArgs = null;
        LauncherExecutionHost.LaunchSeamForTests = (_, args, _) => { capturedArgs = args; return 0; };
        int exit = LauncherProgram.Run(["--test-mode", "--visible-test", "--module", moduleJson]);

        Assert.Equal(0, exit);
        Assert.NotNull(capturedArgs);
        Assert.Contains("--visible-test", capturedArgs!);
        Assert.True(File.Exists(Path.Combine(_tempRoot, "data", "rom", ".keep")));
    }

    [Fact]
    public void InstallerDescriptor_EnforcesZeroAutoStartAndCanonicalMetadata()
    {
        InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
        Assert.Equal("HMBackToNatureRecomp", desc.ProductName);
        Assert.Equal("Stream", desc.Publisher);
        Assert.Equal("0.1.1", desc.Version);
        Assert.Equal("HMBackToNatureRecomp.exe", desc.MainExecutableRelativePath);
        Assert.False(desc.AllowAutoStart);
        Assert.True(desc.DisplayName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
        Assert.DoesNotContain(":", desc.DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public void Launcher_ForwardsRenderTimingAndDumpUiPreviewFlagsToPlayer()
    {
        string moduleJson = Path.Combine(_tempRoot, "module.recomp.json");
        File.WriteAllText(moduleJson, """{"schemaVersion":1,"moduleId":"hmbacktonature-recomp","title":"Harvest Moon","displayName":"Harvest Moon","platformId":"ps1","version":"0.1.1","engineId":"reStation","engineVersion":"0.1.5","compatibleEngineTrack":"0.1.x","preloadRomDir":"data/rom","entryAssembly":"HMBackToNatureRecomp.recomp.dll","moduleTypeName":"HMBackToNatureRecomp.Module.HMBackToNatureGameModule"}""");
        string shotPath = Path.Combine(_tempRoot, "logs", "shot.png");

        IReadOnlyList<string>? capturedArgs = null;
        LauncherProgram.BaseDirectoryOverrideForTests = _tempRoot;
        LauncherExecutionHost.LaunchSeamForTests = (_, args, _) => { capturedArgs = args; return 0; };

        int exit = LauncherProgram.Run(
        [
            "--test-mode", "--visible-test", "--module", moduleJson,
            "--backend", "opengl", "--scale", "4", "--fps-mode", "enhanced",
            "--frames", "120", "--dump-screenshot", shotPath, "--dump-ui-preview"
        ]);

        Assert.Equal(0, exit);
        Assert.NotNull(capturedArgs);
        Assert.Contains("--backend", capturedArgs!);
        Assert.Contains("opengl", capturedArgs!);
        Assert.Contains("--scale", capturedArgs!);
        Assert.Contains("4", capturedArgs!);
        Assert.Contains("--fps-mode", capturedArgs!);
        Assert.Contains("enhanced", capturedArgs!);
        Assert.Contains("--frames", capturedArgs!);
        Assert.Contains("120", capturedArgs!);
        Assert.Contains("--dump-screenshot", capturedArgs!);
        Assert.Contains(Path.GetFullPath(shotPath), capturedArgs!);
        Assert.Contains("--open-settings", capturedArgs!);
        Assert.DoesNotContain("--dump-ui-preview", capturedArgs!);

        int defaultPreviewExit = LauncherProgram.Run(["--test-mode", "--dump-ui-preview", "--module", moduleJson]);
        Assert.Equal(0, defaultPreviewExit);
        Assert.Contains("--open-settings", capturedArgs!);
        Assert.Contains("60", capturedArgs!);
    }

    [Fact]
    public void Launcher_DiscoversNestedPreloadMediaFromDataRomAndRunsVerify()
    {
        string moduleJson = Path.Combine(_tempRoot, "module.recomp.json");
        File.WriteAllText(moduleJson, """{"schemaVersion":1,"moduleId":"hmbacktonature-recomp","title":"Harvest Moon","displayName":"Harvest Moon","platformId":"ps1","version":"0.1.1","engineId":"reStation","engineVersion":"0.1.5","compatibleEngineTrack":"0.1.x","preloadRomDir":"data/rom","entryAssembly":"HMBackToNatureRecomp.recomp.dll","moduleTypeName":"HMBackToNatureRecomp.Module.HMBackToNatureGameModule"}""");

        string subRomDir = Path.Combine(_tempRoot, "data", "rom", "Harvest Moon - Back to Nature (USA)");
        Directory.CreateDirectory(subRomDir);
        string binFile = Path.Combine(subRomDir, "disc.bin");
        string cueFile = Path.Combine(subRomDir, "disc.cue");
        File.WriteAllBytes(binFile, [0x00]);
        File.WriteAllText(cueFile, "FILE \"disc.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");

        IReadOnlyList<string>? capturedArgs = null;
        LauncherProgram.BaseDirectoryOverrideForTests = _tempRoot;
        LauncherExecutionHost.LaunchSeamForTests = (_, args, _) => { capturedArgs = args; return 0; };

        int exit = LauncherProgram.Run(["--test-mode", "--verify", "--module", moduleJson]);
        Assert.Equal(0, exit);
        Assert.NotNull(capturedArgs);
        int idx = capturedArgs!.ToList().IndexOf("--preload-media");
        Assert.True(idx >= 0 && idx + 1 < capturedArgs!.Count);
        Assert.Equal(Path.GetFullPath(cueFile), capturedArgs![idx + 1]);
    }

    [Fact]
    public void InstallerArgsAndContainment_NormalizesDirAndEqualsFlagsAndRejectsUnknowns()
    {
        Assert.True(InstallerArgsAndContainment.TryParseAndNormalize(
            ["--dir=target-app", "--data-dir", "data", "--silent", "--visible-test", "--test-mode"],
            out ParsedInstallerCli cli,
            out string? err), err);

        Assert.Equal("target-app", cli.InstallDir);
        Assert.Contains("--install-dir", cli.NormalizedArgs);
        Assert.True(cli.Silent && cli.VisibleTest && cli.TestMode);

        Assert.False(InstallerArgsAndContainment.TryParseAndNormalize(["--dir"], out _, out _));
        Assert.False(InstallerArgsAndContainment.TryParseAndNormalize(["--nope"], out _, out _));
    }

    [Fact]
    public void InstallerArgsAndContainment_BlocksEscapingInstallAndDataDirectories()
    {
        string sandboxRoot = Path.Combine(_tempRoot, "Sandbox");
        Directory.CreateDirectory(sandboxRoot);
        string appBase = Path.Combine(sandboxRoot, "stage");
        Directory.CreateDirectory(appBase);

        Assert.True(InstallerArgsAndContainment.TryParseAndNormalize(
            ["--test-mode", "--dir", Path.Combine(_tempRoot, "escaped-dir")],
            out ParsedInstallerCli escapedCli,
            out _));

        Assert.False(InstallerArgsAndContainment.TryValidateContainment(escapedCli, appBase, out string? msg));
        Assert.Contains("blocked", msg!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Installer_ReturnsExitCode2OnParseErrorAndZeroOnHelpAndVersion()
    {
        Assert.Equal(2, InstallerProgram.Run(["--bogus-installer-flag"]));
        Assert.Equal(0, InstallerProgram.Run(["--help"]));
        Assert.Equal(0, InstallerProgram.Run(["--version"]));
    }
}
