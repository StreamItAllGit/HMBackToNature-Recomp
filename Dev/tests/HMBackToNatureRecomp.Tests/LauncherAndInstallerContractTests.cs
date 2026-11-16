// @module: HMBackToNatureRecomp.Tests.LauncherAndInstallerContractTests
// @purpose: Verifies v0.2.0 Launcher/Installer APP_ISOLATED_TEST=1 fail-closed containment, --tray-only/--dry-run forwarding, Foundation v0.4.1-hf.1 wizard bitmap, and SDK pin integrity.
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
using reStation.Contracts;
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
    public void LauncherCli_ParsesValidFlagsRejectsUnknownAndBlocksIsolatedEscapes()
    {
        LauncherCliOptions parsed = LauncherCliAndContainment.ParseArgs(
        [
            "--tray-only", "--dry-run", "--data-dir", _tempRoot, "--port", "18080", "--backend", "opengl",
            "--scale", "4", "--fps-mode", "lockedCap", "--execution-tier", "aotWithJitFallback", "--jit-bringup", "--dump-ui-preview"
        ]);
        Assert.True(parsed.TrayOnly);
        Assert.True(parsed.DryRun);
        Assert.True(parsed.OpenSettings);
        Assert.True(parsed.JitBringup);
        Assert.Equal("aotWithJitFallback", parsed.ExecutionTierMode);

        Assert.Equal(2, LauncherProgram.Run(["--unknown-invalid-switch"], _tempRoot));
        Assert.Equal(0, LauncherProgram.Run(["--version"], _tempRoot));
        Assert.Equal(0, LauncherProgram.Run(["--help"], _tempRoot));

        WithIsolatedTestEnv(() =>
        {
            Assert.Equal(3, LauncherProgram.Run(["--tray-only"], _tempRoot));

            string outsideDir = Path.Combine(Path.GetTempPath(), "hmbtn_outside_" + Guid.NewGuid().ToString("N"));
            Assert.Equal(3, LauncherProgram.Run(["--tray-only", "--data-dir", _tempRoot, "--log-dir", outsideDir], _tempRoot));
        });
    }

    [Fact]
    public void Launcher_ForwardsTrayOnlyAndDryRunArgsCleanlyWithAppEnvironment()
    {
        string modulePath = Path.Combine(_tempRoot, "app", "HMBackToNatureRecomp.recomp");
        Directory.CreateDirectory(Path.GetDirectoryName(modulePath)!);

        string[] raw = ["--tray-only", "--dry-run", "--data-dir", _tempRoot, "--frames", "30"];
        LauncherCliOptions cli = LauncherCliAndContainment.ParseArgs(raw);
        var env = new AppEnvironment("hmbacktonature-recomp", raw, _tempRoot, "settings.json");
        Assert.True(env.TrayOnly);
        Assert.True(env.DryRun);
        Assert.Equal(UiPresentationMode.TrayOrBackground, env.PresentationMode);

        string[] forwarded = LauncherContainmentAndModule.BuildEffectiveForwardedArgs(cli, env, modulePath, null);
        Assert.Contains("--tray-only", forwarded);
        Assert.Contains("--dry-run", forwarded);
        Assert.Contains("--data-dir", forwarded);
        Assert.Contains(_tempRoot, forwarded);
    }

    [Fact]
    public void LauncherExecutionHost_LaunchesViaSeamWithIsolatedContainmentArgs()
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
            WithIsolatedTestEnv(() =>
            {
                int rc = LauncherProgram.Run(
                    ["--tray-only", "--data-dir", dataDir, "--engine-dir", engineDir, "--frames", "10"],
                    _tempRoot);

                Assert.Equal(0, rc);
                Assert.NotNull(capturedPsi);
                Assert.Contains("--tray-only", capturedPsi!.ArgumentList);
                Assert.Contains("--data-dir", capturedPsi.ArgumentList);
                Assert.True(capturedPsi.CreateNoWindow);
            });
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
        Assert.True(LauncherLoggerAndRunner.ShouldWaitForPlayerExit(bringupOnly));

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
            WithIsolatedTestEnv(() =>
            {
                int rc = LauncherProgram.Run(
                    ["--jit-bringup", "--tray-only", "--data-dir", dataDir, "--engine-dir", engineDir],
                    bringupRoot);

                Assert.Equal(5, rc);
                Assert.NotNull(capturedPsi);
                Assert.Contains("--jit-bringup", capturedPsi!.ArgumentList);
                Assert.Contains("--tray-only", capturedPsi.ArgumentList);
            });
        }
        finally { LauncherLoggerAndRunner.LaunchSeamForTests = null; }
    }

    [Fact]
    public void Launcher_ResolvesNestedSuiteReEngineAndPersistedSettingsWithoutExplicitReEngineDir()
    {
        string isoRoot = Path.Combine(_tempRoot, "iso_suite");
        string gameDir = Path.Combine(isoRoot, "games", "HMBackToNatureRecomp");
        string customGameDir = Path.Combine(isoRoot, "custom_app");
        string dataDir = Path.Combine(isoRoot, "data");
        string reEngineDir = Path.Combine(isoRoot, "reEngine");
        string stationDir = Path.Combine(reEngineDir, "engines", "reStation", "v0.2.7");
        foreach (string dir in new[] { gameDir, customGameDir, Path.Combine(dataDir, "rom"), stationDir })
            Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(stationDir, "reStation.Player.exe"), "stub");
        File.WriteAllText(Path.Combine(stationDir, "engine.manifest.json"), """{"engineId":"reStation","version":"0.2.7","compatibleEngineTrack":"0.2.x"}""");

        string repoRoot = ArchitectureAndHygieneTests.FindRepoRoot();
        string modPath = Path.Combine(repoRoot, "Dev", "module.recomp.json");
        var manifest = ReStationModuleManifest.LoadFromFile(modPath);
        File.Copy(modPath, Path.Combine(customGameDir, "module.recomp.json"), true);
        File.Copy(Path.Combine(repoRoot, "Dev", "src", "HMBackToNatureRecomp.Module", "Manifests", "aot-recipe.json"), Path.Combine(customGameDir, "aot-recipe.json"), true);
        File.WriteAllText(Path.Combine(dataDir, "rom", "synthetic.cue"), "FILE \"synthetic.bin\" BINARY\n");

        WithIsolatedTestEnv(() =>
        {
            var siblingOpts = LauncherCliAndContainment.ParseArgs(["--verify", "--data-dir", dataDir]);
            string? siblingExe = LauncherLoggerAndRunner.ResolvePlayerExecutable(gameDir, siblingOpts, manifest, out _);
            Assert.NotNull(siblingExe);
            Assert.Contains("v0.2.7", siblingExe, StringComparison.OrdinalIgnoreCase);

            var suiteOpts = LauncherCliAndContainment.ParseArgs(["--verify", "--data-dir", dataDir, "--suite-dir", isoRoot]);
            Assert.Equal(siblingExe, LauncherLoggerAndRunner.ResolvePlayerExecutable(customGameDir, suiteOpts, manifest, out _));

            InstallerLegacyMigrationHelper.PersistInstallProfileSettings(dataDir, gameDir, "full", reEngineDir, isoRoot, new InstallerRuntimeContext(dataDir, null, Path.Combine(isoRoot, "logs"), false, "HMBTN_"));
            Assert.Equal(siblingExe, LauncherLoggerAndRunner.ResolvePlayerExecutable(customGameDir, siblingOpts, manifest, out _, Path.Combine(dataDir, "settings.json")));
            LauncherLoggerAndRunner.LaunchSeamForTests = psi => { Assert.Equal(siblingExe, psi.FileName); return 0; };
            try { Assert.Equal(0, LauncherProgram.Run(["--verify", "--data-dir", dataDir], customGameDir)); }
            finally { LauncherLoggerAndRunner.LaunchSeamForTests = null; }
        });
    }

    [Fact]
    public void InstallerArgsAndContainment_EnforcesDescriptorContainmentAndTrampolineFlags()
    {
        InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
        Assert.Equal("HMBackToNatureRecomp", desc.ProductName);
        Assert.Equal("Harvest Moon - Back to Nature Recompiled", desc.DisplayName);
        Assert.Equal("StreamItAll", desc.Publisher);
        Assert.Equal("0.2.0-hf.1", desc.Version);
        Assert.False(desc.AllowAutoStart);

        HostCliOptions host = InstallerArgsAndContainment.ExtractHostArgs(
            ["--dry-run", "--profile", "Full", "--data-dir", _tempRoot, "--install-dir", Path.Combine(_tempRoot, "app")]);
        Assert.True(host.DryRun);
        Assert.Equal("full", host.ProfileId);
        int profIdx = Array.IndexOf(host.ForwardedArgs, "--profile");
        Assert.True(profIdx >= 0 && profIdx + 1 < host.ForwardedArgs.Length);
        Assert.Equal("full", host.ForwardedArgs[profIdx + 1]);

        WithIsolatedTestEnv(() =>
        {
            Assert.Throws<InvalidOperationException>(() =>
                InstallerArgsAndContainment.ValidateContainmentSync(desc, ["--silent"], typeof(InstallerProgram).Assembly));

            string escapeDir = Path.Combine(Path.GetTempPath(), "hmbtn_escape_" + Guid.NewGuid().ToString("N"));
            Assert.Throws<InvalidOperationException>(() =>
                InstallerArgsAndContainment.ValidateContainmentSync(
                    desc,
                    ["--data-dir", _tempRoot, "--install-dir", escapeDir],
                    typeof(InstallerProgram).Assembly));
        });

        Assert.False(InstallerTrampolineHelper.TryHandleInPlaceUninstallTrampoline(desc, ["--silent"], typeof(InstallerProgram).Assembly, out _));
    }

    [Fact]
    public void InstallerWizard_RendersNonEmptyPreviewBitmap()
    {
        WithIsolatedTestEnv(() =>
        {
            RunOnStaThread(() =>
            {
                InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
                string dataDir = Path.Combine(_tempRoot, "wiz_data");
                string installDir = Path.Combine(dataDir, "installed");
                string logDir = Path.Combine(dataDir, "logs");
                Directory.CreateDirectory(dataDir);
                Directory.CreateDirectory(logDir);

                var ctx = new InstallerRuntimeContext(dataDir, null, logDir, true, desc.EnvPrefix);
                Assert.True(ctx.IsIsolatedTestProcess);

                using InstallerWizardForm wizard = InstallerProgram.CreateConfiguredWizard(
                    desc, ctx, installDir, null, "lightweight", null, false, null);
                wizard.ShowInTaskbar = false;
                wizard.StartPosition = FormStartPosition.Manual;
                wizard.Location = new Point(-32000, -32000);
                wizard.Show();
                wizard.CreateControl();
                wizard.UpdateLayoutBounds();
                using var bmp = new Bitmap(wizard.Width, wizard.Height);
                wizard.DrawToBitmap(bmp, new Rectangle(0, 0, wizard.Width, wizard.Height));
                wizard.Close();
                Assert.True(bmp.Width >= 600);
                Assert.True(bmp.Height >= 400);
            });
        });
    }

    [Fact]
    public async Task InstallerWizard_SupportsIsolatedDataRootShortcutsAndNonOverlappingHeaderBadge()
    {
        string isoRoot = Path.Combine(_tempRoot, "iso");
        string dataDir = Path.Combine(isoRoot, "data");
        string installDir = Path.Combine(isoRoot, "app");
        string logDir = Path.Combine(isoRoot, "logs");
        string reEngineDir = Path.Combine(isoRoot, "reEngine");
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(logDir);

        InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
        string? prevIso = Environment.GetEnvironmentVariable("APP_ISOLATED_TEST");
        Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", "1");
        try
        {
            var ctx = new InstallerRuntimeContext(dataDir, null, logDir, false, desc.EnvPrefix);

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
            Assert.Equal(isoRoot, settingsDoc.RootElement.GetProperty("suiteInstallDir").GetString());
            Assert.Equal(reEngineDir, settingsDoc.RootElement.GetProperty("reEngineInstallDir").GetString());

            RunOnStaThread(() =>
            {
                var visCtx = new InstallerRuntimeContext(dataDir, null, logDir, true, desc.EnvPrefix);
                using InstallerWizardForm wizard = InstallerProgram.CreateConfiguredWizard(
                    desc, visCtx, installDir, payloadZip, "full", reEngineDir, false, null);
                wizard.CreateControl();
                wizard.UpdateLayoutBounds();

                Label? titleLbl = wizard.HeaderPanel.Controls.OfType<Label>()
                    .FirstOrDefault(l => !ReferenceEquals(l, wizard.ModeBadgeLabel) && l.Top < 30);
                Assert.NotNull(titleLbl);
                Assert.True(titleLbl!.Right <= wizard.ModeBadgeLabel.Left - 8,
                    $"Header title Right ({titleLbl.Right}) overlaps ModeBadgeLabel Left ({wizard.ModeBadgeLabel.Left}).");
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prevIso);
        }
    }

    [Fact]
    public void SdkManifestPinsCurrentVersionsAndRepoContainsZeroNestedSetupExecutables()
    {
        string repoRoot = FindRepoRoot();
        string sdkManifestPath = Path.Combine(repoRoot, "Dev", "lib", "sdk-manifest.json");
        Assert.True(File.Exists(sdkManifestPath), $"Missing {sdkManifestPath}");

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(sdkManifestPath));
        JsonElement sdks = doc.RootElement.GetProperty("sdks");
        Assert.Equal("0.4.1-hf.1", sdks.GetProperty("Foundation").GetProperty("version").GetString());
        Assert.Equal("0.2.1-hf.1", sdks.GetProperty("reEngine").GetProperty("version").GetString());
        Assert.Equal("0.2.7", sdks.GetProperty("reStation").GetProperty("version").GetString());

        string[] forbiddenDirs = [Path.Combine(repoRoot, "Dev", "lib"), Path.Combine(repoRoot, "Dev", "assets")];
        foreach (string dir in forbiddenDirs)
        {
            var nestedSetups = Directory.EnumerateFiles(dir, "*Setup*.exe", SearchOption.AllDirectories).ToList();
            Assert.Empty(nestedSetups);
        }
    }

    private static void WithIsolatedTestEnv(Action action)
    {
        string? prev = Environment.GetEnvironmentVariable("APP_ISOLATED_TEST");
        Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", "1");
        try { action(); }
        finally { Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prev); }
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
