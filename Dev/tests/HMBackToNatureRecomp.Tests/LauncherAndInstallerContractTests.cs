// @module: HMBackToNatureRecomp.Tests.LauncherAndInstallerContractTests
// @purpose: Verifies v0.2.0 Launcher/Installer fail-closed containment, visible-by-default --test-mode normalization, Foundation v0.4.1 wizard bitmap capture, and SDK pin integrity.
// @depends-on: xunit, Foundation.Core, Foundation.Installer, HMBackToNatureRecomp.Launcher, HMBackToNatureRecomp.Installer
// @exports: LauncherAndInstallerContractTests

using System.Diagnostics;
using System.Drawing;
using System.IO.Compression;
using System.Text.Json;
using System.Windows.Forms;
using Foundation.Core;
using Foundation.Installer;
using HMBackToNatureRecomp.Installer;
using HMBackToNatureRecomp.Launcher;
using Xunit;
using InstallerProgram = HMBackToNatureRecomp.Installer.Program;
using LauncherProgram = HMBackToNatureRecomp.Launcher.Program;

namespace HMBackToNatureRecomp.Tests;

public sealed class LauncherAndInstallerContractTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "hmbtn_host_tests_" + Guid.NewGuid().ToString("N"));

    public LauncherAndInstallerContractTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try
        {
            LauncherLoggerAndRunner.LaunchSeamForTests = null;
        }
        finally
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void LauncherCli_ParsesValidFlagsRejectsUnknownAndBlocksTestModeEscapes()
    {
        LauncherCliOptions parsed = LauncherCliAndContainment.ParseArgs(
        [
            "--test-mode", "--data-dir", _tempRoot, "--backend", "opengl", "--scale", "4",
            "--fps-mode", "lockedCap", "--execution-tier", "aotWithJitFallback", "--jit-bringup", "--dump-ui-preview"
        ]);
        Assert.True(parsed.TestMode);
        Assert.True(parsed.OpenSettings);
        Assert.True(parsed.JitBringup);
        Assert.Equal("aotWithJitFallback", parsed.ExecutionTierMode);

        Assert.Equal(2, LauncherProgram.Run(["--unknown-invalid-switch"], _tempRoot));
        Assert.Equal(3, LauncherProgram.Run(["--test-mode"], _tempRoot));

        string outsideDir = Path.Combine(Path.GetTempPath(), "hmbtn_outside_" + Guid.NewGuid().ToString("N"));
        Assert.Equal(3, LauncherProgram.Run(["--test-mode", "--data-dir", _tempRoot, "--log-dir", outsideDir], _tempRoot));
        Assert.Equal(0, LauncherProgram.Run(["--version"], _tempRoot));
        Assert.Equal(0, LauncherProgram.Run(["--help"], _tempRoot));
    }

    [Fact]
    public void Launcher_NormalizesTestModeToVisibleTestByDefaultAndOmitsWhenHeadless()
    {
        string modulePath = Path.Combine(_tempRoot, "app", "HMBackToNatureRecomp.recomp");
        Directory.CreateDirectory(Path.GetDirectoryName(modulePath)!);

        // 1. Bare --test-mode (without --headless) -> forwards --visible-test (visible-by-default)
        string[] visibleRaw = ["--test-mode", "--data-dir", _tempRoot, "--frames", "30"];
        LauncherCliOptions visibleCli = LauncherCliAndContainment.ParseArgs(visibleRaw);
        var visibleSandbox = new SandboxEnvironment("hmbacktonature-recomp", visibleRaw);
        Assert.True(visibleSandbox.EffectiveVisibleTest);

        string[] visibleForwarded = LauncherContainmentAndModule.BuildEffectiveForwardedArgs(visibleCli, visibleSandbox, modulePath, null);
        Assert.Contains("--test-mode", visibleForwarded);
        Assert.Contains("--visible-test", visibleForwarded);
        Assert.DoesNotContain("--headless", visibleForwarded);

        // 2. --test-mode --headless (or explicit --visible-test + --headless) -> keeps --headless, OMITS --visible-test
        string[] headlessRaw = ["--test-mode", "--visible-test", "--headless", "--data-dir", _tempRoot, "--frames", "30"];
        LauncherCliOptions headlessCli = LauncherCliAndContainment.ParseArgs(headlessRaw);
        var headlessSandbox = new SandboxEnvironment("hmbacktonature-recomp", headlessRaw);
        Assert.False(headlessSandbox.EffectiveVisibleTest);

        string[] headlessForwarded = LauncherContainmentAndModule.BuildEffectiveForwardedArgs(headlessCli, headlessSandbox, modulePath, null);
        Assert.Contains("--test-mode", headlessForwarded);
        Assert.Contains("--headless", headlessForwarded);
        Assert.DoesNotContain("--visible-test", headlessForwarded);
    }

    [Fact]
    public void LauncherExecutionHost_LaunchesViaSeamWithNormalizedVisibleTestArgs()
    {
        string appDir = Path.Combine(_tempRoot, "app");
        string dataDir = Path.Combine(_tempRoot, "data");
        string engineDir = Path.Combine(_tempRoot, "reStation");
        Directory.CreateDirectory(appDir);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(engineDir);
        string repoRoot = ArchitectureAndHygieneTests.FindRepoRoot();
        string recompPath = Path.Combine(appDir, "HMBackToNatureRecomp.recomp");
        using (ZipArchive zip = ZipFile.Open(recompPath, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(Path.Combine(repoRoot, "Dev", "module.recomp.json"), "module.recomp.json");
            zip.CreateEntryFromFile(Path.Combine(repoRoot, "Dev", "src", "HMBackToNatureRecomp.Module", "Manifests", "aot-recipe.json"), "aot-recipe.json");
        }
        File.WriteAllText(Path.Combine(engineDir, "reStation.Player.exe"), "stub");

        ProcessStartInfo? capturedPsi = null;
        LauncherLoggerAndRunner.LaunchSeamForTests = psi => { capturedPsi = psi; return 0; };
        try
        {
            int rc = LauncherProgram.Run(
                ["--test-mode", "--data-dir", dataDir, "--engine-dir", engineDir, "--frames", "10"],
                _tempRoot);

            Assert.Equal(0, rc);
            Assert.NotNull(capturedPsi);
            Assert.Contains("--test-mode", capturedPsi!.ArgumentList);
            Assert.Contains("--visible-test", capturedPsi.ArgumentList);
            Assert.DoesNotContain("--headless", capturedPsi.ArgumentList);
            Assert.False(capturedPsi.CreateNoWindow);
        }
        finally
        {
            LauncherLoggerAndRunner.LaunchSeamForTests = null;
        }
    }

    [Fact]
    public void LauncherExecutionHost_WaitsSynchronouslyAndPreservesExitCode5OnJitBringup()
    {
        LauncherCliOptions bringupOnly = LauncherCliAndContainment.ParseArgs(["--jit-bringup"]);
        Assert.True(bringupOnly.JitBringup);
        Assert.True(LauncherLoggerAndRunner.ShouldWaitForPlayerExit(bringupOnly, headless: false));

        string bringupRoot = Path.Combine(_tempRoot, "bringup");
        string appDir = Path.Combine(bringupRoot, "app");
        string dataDir = Path.Combine(bringupRoot, "data");
        string engineDir = Path.Combine(bringupRoot, "reStation");
        Directory.CreateDirectory(appDir);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(engineDir);
        string repoRoot = ArchitectureAndHygieneTests.FindRepoRoot();
        string recompPath = Path.Combine(appDir, "HMBackToNatureRecomp.recomp");
        using (ZipArchive zip = ZipFile.Open(recompPath, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(Path.Combine(repoRoot, "Dev", "module.recomp.json"), "module.recomp.json");
            zip.CreateEntryFromFile(Path.Combine(repoRoot, "Dev", "src", "HMBackToNatureRecomp.Module", "Manifests", "aot-recipe.json"), "aot-recipe.json");
        }
        File.WriteAllText(Path.Combine(engineDir, "reStation.Player.exe"), "stub");

        ProcessStartInfo? capturedPsi = null;
        LauncherLoggerAndRunner.LaunchSeamForTests = psi => { capturedPsi = psi; return 5; };
        try
        {
            int rc = LauncherProgram.Run(
                ["--jit-bringup", "--test-mode", "--headless", "--data-dir", dataDir, "--engine-dir", engineDir],
                bringupRoot);

            Assert.Equal(5, rc);
            Assert.NotNull(capturedPsi);
            Assert.Contains("--jit-bringup", capturedPsi!.ArgumentList);
            Assert.Contains("--test-mode", capturedPsi.ArgumentList);
        }
        finally
        {
            LauncherLoggerAndRunner.LaunchSeamForTests = null;
        }
    }

    [Fact]
    public void InstallerArgsAndContainment_EnforcesDescriptorSandboxAndTrampolineFlags()
    {
        InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
        Assert.Equal("HMBackToNatureRecomp", desc.ProductName);
        Assert.Equal("Harvest Moon - Back to Nature Recompiled", desc.DisplayName);
        Assert.Equal("StreamItAll", desc.Publisher);
        Assert.Equal("0.2.0", desc.Version);
        Assert.False(desc.AllowAutoStart);

        HostCliOptions host = InstallerArgsAndContainment.ExtractHostArgs(
            ["--test-mode", "--data-dir", _tempRoot, "--install-dir", Path.Combine(_tempRoot, "app")]);
        Assert.True(host.TestMode);
        Assert.False(host.Headless);

        Assert.Throws<InvalidOperationException>(() =>
            InstallerArgsAndContainment.ValidateContainmentSync(desc, ["--test-mode"], typeof(InstallerProgram).Assembly));

        string escapeDir = Path.Combine(Path.GetTempPath(), "hmbtn_escape_" + Guid.NewGuid().ToString("N"));
        Assert.Throws<InvalidOperationException>(() =>
            InstallerArgsAndContainment.ValidateContainmentSync(
                desc,
                ["--test-mode", "--data-dir", _tempRoot, "--install-dir", escapeDir],
                typeof(InstallerProgram).Assembly));

        // --visible-test must NOT cause in-place trampoline bypass when --uninstall is passed
        Assert.False(InstallerTrampolineHelper.TryHandleInPlaceUninstallTrampoline(desc, ["--visible-test"], typeof(InstallerProgram).Assembly, out _));
    }

    [Fact]
    public void InstallerWizard_RendersNonEmptyPreviewBitmapAndAcceptsVisibleTestMode()
    {
        RunOnStaThread(() =>
        {
            InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
            string dataDir = Path.Combine(_tempRoot, "wiz_data");
            string installDir = Path.Combine(dataDir, "installed");
            string logDir = Path.Combine(dataDir, "logs");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(logDir);

            var ctx = new InstallerSandboxContext(dataDir, null, logDir, true, true, false, desc.EnvPrefix, installDir, false, dataDir);
            Assert.True(ctx.EffectiveVisibleTest);

            using InstallerWizardForm wizard = InstallerProgram.CreateConfiguredWizard(
                desc, ctx, installDir, null, "lightweight", null, false, 0, null, autoRunVisibleTest: true);
            wizard.CreateControl();
            using Bitmap bmp = wizard.CaptureWizardPreviewBitmap();
            Assert.True(bmp.Width >= 600);
            Assert.True(bmp.Height >= 400);
        });
    }

    [Fact]
    public async Task InstallerWizard_SupportsSiblingSandboxRootShortcutsAndNonOverlappingHeaderBadge()
    {
        string sbxRoot = Path.Combine(_tempRoot, "sbx");
        string dataDir = Path.Combine(sbxRoot, "data");
        string installDir = Path.Combine(sbxRoot, "app");
        string logDir = Path.Combine(sbxRoot, "logs");
        string reEngineDir = Path.Combine(sbxRoot, "reEngine");
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(logDir);

        InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
        var ctx = new InstallerSandboxContext(dataDir, null, logDir, true, false, true, desc.EnvPrefix, installDir, false, sbxRoot);

        string payloadZip = Path.Combine(dataDir, "payload.zip");
        using (ZipArchive zip = ZipFile.Open(payloadZip, ZipArchiveMode.Create))
        {
            ZipArchiveEntry exeEntry = zip.CreateEntry("HMBackToNatureRecomp.exe");
            await using var writer = new StreamWriter(exeEntry.Open());
            await writer.WriteAsync("stub");
        }

        InstallerOperationResult result = await new InstallerEngine(desc, ctx, typeof(InstallerProgram).Assembly)
            .InstallAsync(installDir, createShortcuts: true, registerAutoStart: false, externalPayloadPath: payloadZip);
        Assert.True(result.Success, result.Message);
        Assert.Contains(Directory.EnumerateFiles(Path.Combine(dataDir, "shortcuts"), "*.lnk", SearchOption.AllDirectories),
            f => Path.GetFileName(f).Equals("Harvest Moon - Back to Nature Recompiled.lnk", StringComparison.OrdinalIgnoreCase));

        InstallerLegacyMigrationHelper.PersistInstallProfileSettings(dataDir, installDir, "full", reEngineDir, null, ctx);
        using JsonDocument settingsDoc = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(dataDir, "settings.json")));
        Assert.Equal(sbxRoot, settingsDoc.RootElement.GetProperty("suiteInstallDir").GetString());
        Assert.Equal(reEngineDir, settingsDoc.RootElement.GetProperty("reEngineInstallDir").GetString());

        RunOnStaThread(() =>
        {
            var visCtx = new InstallerSandboxContext(dataDir, null, logDir, true, true, false, desc.EnvPrefix, installDir, true, sbxRoot);
            using InstallerWizardForm wizard = InstallerProgram.CreateConfiguredWizard(
                desc, visCtx, installDir, payloadZip, "full", reEngineDir, false, 0, null, autoRunVisibleTest: true);
            wizard.CreateControl();
            wizard.UpdateLayoutBounds();

            Label? titleLbl = wizard.HeaderPanel.Controls.OfType<Label>()
                .FirstOrDefault(l => !ReferenceEquals(l, wizard.ModeBadgeLabel) && l.Top < 30);
            Assert.NotNull(titleLbl);
            Assert.True(titleLbl!.Right <= wizard.ModeBadgeLabel.Left - 8,
                $"Header title Right ({titleLbl.Right}) overlaps ModeBadgeLabel Left ({wizard.ModeBadgeLabel.Left}).");
        });
    }

    [Fact]
    public void SdkManifestPinsCurrentVersionsAndRepoContainsZeroNestedSetupExecutables()
    {
        string repoRoot = FindRepoRoot();
        string sdkManifestPath = Path.Combine(repoRoot, "Dev", "lib", "sdk-manifest.json");
        Assert.True(File.Exists(sdkManifestPath), $"Missing {sdkManifestPath}");

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(sdkManifestPath));
        JsonElement sdks = doc.RootElement.GetProperty("sdks");
        Assert.Equal("0.4.1", sdks.GetProperty("Foundation").GetProperty("version").GetString());
        Assert.Equal("0.2.0", sdks.GetProperty("reEngine").GetProperty("version").GetString());
        Assert.Equal("0.2.3", sdks.GetProperty("reStation").GetProperty("version").GetString());

        string[] forbiddenDirs = [Path.Combine(repoRoot, "Dev", "lib"), Path.Combine(repoRoot, "Dev", "assets")];
        foreach (string dir in forbiddenDirs)
        {
            var nestedSetups = Directory.EnumerateFiles(dir, "*Setup*.exe", SearchOption.AllDirectories).ToList();
            Assert.Empty(nestedSetups);
        }
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
            throw new InvalidOperationException("STA UI test action failed.", failure);
    }

    private static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "Dev")))
                return dir.FullName;
        }
        throw new DirectoryNotFoundException("Unable to locate HMBackToNature-Recomp repository root.");
    }
}
