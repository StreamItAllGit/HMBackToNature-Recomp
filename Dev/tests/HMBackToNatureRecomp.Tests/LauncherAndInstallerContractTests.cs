// @module: HMBackToNatureRecomp.Tests.LauncherAndInstallerContractTests
// @purpose: Verifies v0.3.0 Launcher/Installer declarative installer.manifest.json, .ready discovery, Debug-only automation gate, LastInstallBaseDir + Sandbox seam, and data/config/settings.json.
// @depends-on: xunit, Foundation.Core, Foundation.Installer, HMBackToNatureRecomp.Launcher, HMBackToNatureRecomp.Installer, reStation.Contracts, reStation.Core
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
using reStation.Core;
using Xunit;
using InstallerProgram = HMBackToNatureRecomp.Installer.Program;
using LauncherProgram = HMBackToNatureRecomp.Launcher.Program;

namespace HMBackToNatureRecomp.Tests;

[Collection("EnvIsolation")]
public sealed class LauncherAndInstallerContractTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "hmbtn_host_tests_" + Guid.NewGuid().ToString("N"));

    public LauncherAndInstallerContractTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { LauncherLoggerAndRunner.LaunchSeamForTests = null; }
        finally { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); }
    }

    [Fact]
    public void LauncherCli_ParsesNewFlagsRetiresPreviewAndGatesAutomationByBuild()
    {
        string saveDir = Path.Combine(_tempRoot, "saves");
        string fixture = Path.Combine(_tempRoot, "fix.json");
        string audio = Path.Combine(_tempRoot, "out.wav");
        LauncherCliOptions parsed = LauncherCliAndContainment.ParseArgs(
        [
            "--tray-only", "--dry-run", "--data-dir", _tempRoot, "--save-dir", saveDir, "--fixture", fixture,
            "--dump-audio", audio, "--require-backend", "vulkan", "--doctor", "--port", "18080", "--backend", "opengl",
            "--scale", "4", "--fps-mode", "original", "--execution-tier", "aotWithJitFallback", "--jit-bringup"
        ]);
        Assert.True(parsed.TrayOnly && parsed.DryRun && parsed.RunDoctor && parsed.JitBringup);
        Assert.Equal("vulkan", parsed.RequireBackendId);
        Assert.Equal(saveDir, parsed.SaveDir);
        Assert.Equal(fixture, parsed.FixturePath);
        Assert.Equal(audio, parsed.DumpAudioPath);
        Assert.Contains("--require-backend", parsed.PlayerForwardedArgs);
        Assert.Contains("--doctor", parsed.PlayerForwardedArgs);
        Assert.Contains("--dump-audio", parsed.PlayerForwardedArgs);

        Assert.DoesNotContain("--dump-ui-preview", LauncherHelpText.Usage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("--require-backend", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Contains("--save-dir", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Contains("--fixture", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Contains("--doctor", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Contains("--dump-audio", LauncherHelpText.Usage, StringComparison.Ordinal);
        Assert.Contains("DeferredBackendExitCode", LauncherHelpText.Usage, StringComparison.Ordinal);

        Assert.Equal(2, LauncherProgram.Run(["--unknown-invalid-switch"], _tempRoot));
        Assert.Equal(2, LauncherProgram.Run(["--dump-ui-preview"], _tempRoot));
        Assert.Equal(2, LauncherProgram.Run(["--require-backend", "invalidBackend"], _tempRoot));
        Assert.Equal(0, LauncherProgram.Run(["--version"], _tempRoot));
        Assert.Equal(0, LauncherProgram.Run(["--help"], _tempRoot));

#if DEBUG || HMBTN_TEST_AUTOMATION
        LauncherCliOptions autoCli = LauncherCliAndContainment.ParseArgs(["--automation-port", "5055", "--automation-token", "tok123"]);
        Assert.Equal(5055, autoCli.AutomationPort);
        Assert.Equal("tok123", autoCli.AutomationToken);
        Assert.Contains("--automation-port", autoCli.PlayerForwardedArgs);
        Assert.Contains("--automation-token", autoCli.PlayerForwardedArgs);
#else
        Assert.Equal(2, LauncherProgram.Run(["--automation-port", "5055", "--automation-token", "tok123"], _tempRoot));
        var refs = typeof(LauncherProgram).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Foundation.Automation", refs, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("System.Windows.Forms", refs, StringComparer.OrdinalIgnoreCase);
#endif

        WithIsolatedTestEnv(() =>
        {
            Assert.Equal(3, LauncherProgram.Run(["--tray-only"], _tempRoot));
            string outside = Path.Combine(Path.GetTempPath(), "hmbtn_outside_" + Guid.NewGuid().ToString("N"));
            Assert.Equal(3, LauncherProgram.Run(["--tray-only", "--data-dir", _tempRoot, "--save-dir", outside], _tempRoot));
        });
    }

    [Fact]
    public void Launcher_ForwardsArgsAndUsesCanonicalConfigPath()
    {
        string modulePath = Path.Combine(_tempRoot, "app", "MeadowValley-BackToEarth-SlateOne-04.recomp");
        string saveDir = Path.Combine(_tempRoot, "saves");
        string fixture = Path.Combine(_tempRoot, "fix.json");
        string audio = Path.Combine(_tempRoot, "audio.wav");
        string[] raw = ["--tray-only", "--dry-run", "--data-dir", _tempRoot, "--save-dir", saveDir, "--fixture", fixture, "--dump-audio", audio, "--doctor", "--require-backend", "software", "--frames", "30"];
        LauncherCliOptions cli = LauncherCliAndContainment.ParseArgs(raw);
        var env = new AppEnvironment(LauncherCliAndContainment.AppId, raw, _tempRoot, SettingsMigrationHelper.CanonicalRelativePath);
        Assert.Equal(Path.GetFullPath(Path.Combine(_tempRoot, "config", "settings.json")), Path.GetFullPath(env.ConfigFilePath));

        string[] forwarded = LauncherContainmentAndModule.BuildEffectiveForwardedArgs(cli, env, modulePath, null);
        Assert.Contains("--save-dir", forwarded);
        Assert.Contains("--fixture", forwarded);
        Assert.Contains("--dump-audio", forwarded);
        Assert.Contains("--doctor", forwarded);
        Assert.Contains("--require-backend", forwarded);
        Assert.Contains(Path.Combine(_tempRoot, "config", "settings.json"), forwarded);

        string preload7z = Path.Combine(_tempRoot, "rom", "game.7z");
        string[] coldArgs = LauncherContainmentAndModule.BuildEffectiveForwardedArgs(cli, env, modulePath, preload7z);
        Assert.Contains("--preload-media", coldArgs);

        string gameDataDir = Path.Combine(env.DataDirectory, "gamedata");
        Directory.CreateDirectory(gameDataDir);
        File.WriteAllText(Path.Combine(gameDataDir, "disc_manifest.json"), "{}");
        string[] warmArgs = LauncherContainmentAndModule.BuildEffectiveForwardedArgs(cli, env, modulePath, preload7z);
        Assert.DoesNotContain("--preload-media", warmArgs);
    }

    [Fact]
    public void LauncherExecutionHost_EnforcesReadyMarkerResolvesReSlateAndPreservesExitCodes()
    {
        string isoRoot = Path.Combine(_tempRoot, "iso_suite");
        string gameDir = Path.Combine(isoRoot, "games", "MeadowValley-BackToEarth-SlateOne-04");
        string appDir = Path.Combine(gameDir, "app");
        string dataDir = Path.Combine(isoRoot, "data");
        string reEngineDir = Path.Combine(isoRoot, "reEngine");
        string slateDir = Path.Combine(reEngineDir, "engines", "reSlate", "v0.3.3");
        string legacyDir = Path.Combine(reEngineDir, "engines", "reStation", "v0.2.7");
        foreach (string dir in new[] { appDir, Path.Combine(dataDir, "rom"), slateDir, legacyDir })
            Directory.CreateDirectory(dir);

        string repoRoot = ArchitectureAndHygieneTests.FindRepoRoot();
        string modPath = Path.Combine(repoRoot, "Dev", "module.recomp.json");
        var manifest = ReStationModuleManifest.LoadFromFile(modPath);
        string recompPath = Path.Combine(appDir, "MeadowValley-BackToEarth-SlateOne-04.recomp");
        using (ZipArchive zip = ZipFile.Open(recompPath, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(modPath, "module.recomp.json");
            zip.CreateEntryFromFile(Path.Combine(repoRoot, "Dev", "src", "HMBackToNatureRecomp.Module", "Manifests", "aot-recipe.json"), "aot-recipe.json");
        }
        Assert.Equal(recompPath, LauncherContainmentAndModule.ResolveModulePackagePath(gameDir, null));

        File.WriteAllText(Path.Combine(dataDir, "rom", "synthetic.cue"), "FILE \"synthetic.bin\" BINARY\n");
        string slateExe = Path.Combine(slateDir, "reSlate.exe");
        File.WriteAllText(slateExe, "stub");
        File.WriteAllText(Path.Combine(slateDir, "engine.manifest.json"), """{"engineId":"reSlate","version":"0.3.3","compatibleEngineTrack":"0.3.x"}""");
        File.WriteAllText(Path.Combine(legacyDir, "reStation.Player.exe"), "stub");
        File.WriteAllText(Path.Combine(legacyDir, "engine.manifest.json"), """{"engineId":"reStation","version":"0.2.7","compatibleEngineTrack":"0.2.x"}""");

        WithIsolatedTestEnv(() =>
        {
            var opts = LauncherCliAndContainment.ParseArgs(["--verify", "--data-dir", dataDir]);
            Assert.Null(LauncherLoggerAndRunner.ResolvePlayerExecutable(gameDir, opts, manifest, out _));

            InstallerProgram.WriteReadyMarker(slateDir);
            string? resolved = LauncherLoggerAndRunner.ResolvePlayerExecutable(gameDir, opts, manifest, out _);
            Assert.Equal(Path.GetFullPath(slateExe), Path.GetFullPath(resolved!));

            var bringupOpts = LauncherCliAndContainment.ParseArgs(["--jit-bringup", "--require-backend", "vulkan"]);
            Assert.True(LauncherLoggerAndRunner.ShouldWaitForPlayerExit(bringupOpts));

            ProcessStartInfo? capturedPsi = null;
            LauncherLoggerAndRunner.LaunchSeamForTests = psi => { capturedPsi = psi; return CliOptions.DeferredBackendExitCode; };
            int rc = LauncherProgram.Run(["--tray-only", "--data-dir", dataDir, "--require-backend", "vulkan"], gameDir);
            Assert.Equal(CliOptions.DeferredBackendExitCode, rc);
            Assert.Contains("--require-backend", capturedPsi!.ArgumentList);
            Assert.Contains("vulkan", capturedPsi.ArgumentList);
        });
    }

    [Fact]
    public void InstallerManifest_AndContainment_EnforceDeclarativeConfigAndAutomationGate()
    {
        InstallerMarkupManifest? manifest = InstallerProgram.LoadManifest();
        Assert.NotNull(manifest);
        Assert.Equal(2, manifest!.SchemaVersion);
        Assert.Equal("installer-manifest", manifest.ManifestType);
        Assert.Equal("meadowvalley-backtoearth-slateone-04", manifest.AppId);
        Assert.Equal("MeadowValley BackToEarth (SlateOne) 04 Recomp", manifest.DisplayName);
        Assert.Equal("single-line", manifest.LayoutMode);
        Assert.False(manifest.AllowAutoStart);
        Assert.True(manifest.AllowLegacyMigration);
        Assert.Equal("#5CB85C", manifest.Theme?.Accent);
        Assert.Contains(manifest.SecondaryPickers!, p => p.FlagName == "--reengine-dir");

        InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
        Assert.Equal("MeadowValley-BackToEarth-SlateOne-04", desc.ProductName);
        Assert.Equal("0.4.0", desc.Version);
        Assert.False(desc.AllowAutoStart);
        Assert.True(desc.AllowLegacyMigration);

        Assert.Equal(2, InstallerProgram.Run(["--dump-ui-preview", "preview.png"]));
        Assert.Equal(2, InstallerProgram.Run(["--screenshot-out", "preview.png"]));

#if DEBUG || HMBTN_TEST_AUTOMATION
        HostCliOptions autoHost = InstallerArgsAndContainment.ExtractHostArgs(["--automation-port", "5055", "--automation-token", "tok123"]);
        Assert.Equal(5055, autoHost.AutomationPort);
        Assert.Equal("tok123", autoHost.AutomationToken);
#else
        Assert.Equal(2, InstallerProgram.Run(["--automation-port", "5055"]));
        var refs = typeof(InstallerProgram).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Foundation.Automation", refs, StringComparer.OrdinalIgnoreCase);
#endif

        WithIsolatedTestEnv(() =>
        {
            Assert.Throws<InvalidOperationException>(() =>
                InstallerArgsAndContainment.ValidateContainmentSync(desc, ["--silent"], typeof(InstallerProgram).Assembly));
            string escapeDir = Path.Combine(Path.GetTempPath(), "hmbtn_escape_" + Guid.NewGuid().ToString("N"));
            Assert.Throws<InvalidOperationException>(() =>
                InstallerArgsAndContainment.ValidateContainmentSync(desc, ["--data-dir", _tempRoot, "--install-dir", escapeDir], typeof(InstallerProgram).Assembly));
        });
    }

    [Fact]
    public void InstallerSandbox_HonorsLastInstallBaseDirAndReadyDiscoveryAndLegacyMigration()
    {
        string sbRoot = Path.Combine(_tempRoot, "sb");
        string customBase = Path.Combine(sbRoot, "D", "Games");
        Directory.CreateDirectory(customBase);
        Directory.CreateDirectory(Path.Combine(sbRoot, "registry"));
        Directory.CreateDirectory(Path.Combine(sbRoot, "locks"));
        var sandbox = new SandboxResolution(true, sbRoot, Path.Combine(sbRoot, "C"), Path.Combine(sbRoot, "D"),
            null, null, Path.Combine(sbRoot, "C", "Users", "Sandbox"),
            Path.Combine(sbRoot, "registry", "registry.hive.json"), null, Path.Combine(sbRoot, "locks", "registry.hive.lock"));
        var hive = new JsonHivePlatformRegistry(sandbox.RegistryHivePath!, sbRoot, sandbox.RegistryLockPath);
        hive.EnsureInitialized();
        hive.SetValue(PlatformRegistryHive.CurrentUser, InstallerEngine.SharedStreamItAllRegistrySubKey,
            InstallerEngine.LastInstallBaseDirValueName, customBase, PlatformRegistryValueKind.String);

        string? prevIso = Environment.GetEnvironmentVariable("APP_ISOLATED_TEST");
        Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", null);
        try
        {
            InstallerAppDescriptor desc = InstallerProgram.CreateDescriptor();
            var sbCtx = new InstallerRuntimeContext(null, null, Path.Combine(sbRoot, "logs"), true, desc.EnvPrefix, sandbox, hive);
            string resolved = InstallerArgsAndContainment.ResolveEffectiveInstallDir(InstallerArgsAndContainment.ExtractHostArgs([]), sbCtx, desc);
            Assert.Equal(Path.GetFullPath(Path.Combine(customBase, InstallerArgsAndContainment.UmbrellaSubpath)), resolved);
        }
        finally { Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prevIso); }

        string engRoot = Path.Combine(_tempRoot, "engines");
        string slateVerDir = Path.Combine(engRoot, "reSlate", "v0.3.0");
        string legacyVerDir = Path.Combine(engRoot, "reStation", "v0.2.7");
        Directory.CreateDirectory(slateVerDir);
        Directory.CreateDirectory(legacyVerDir);
        string slateExe = Path.Combine(slateVerDir, "reSlate.Player.exe");
        File.WriteAllText(slateExe, "stub");
        File.WriteAllText(Path.Combine(legacyVerDir, "reStation.Player.exe"), "stub");
        Assert.Null(InstallerSuiteDiscovery.FindBestInstalledReSlate([engRoot]).ExePath);
        InstallerProgram.WriteReadyMarker(slateVerDir);
        Assert.Equal(Path.GetFullPath(slateExe), InstallerSuiteDiscovery.FindBestInstalledReSlate([engRoot]).ExePath);
        InstallerProgram.RemoveReadyMarkerIfPresent(slateVerDir);
        Assert.False(File.Exists(Path.Combine(slateVerDir, ".ready")));
        Assert.Equal(InstallerRuntimeBundleHelper.ReSlateResourceName, "HMBackToNatureRecomp.Installer.Embedded.reSlate-Setup.gz");

        WithIsolatedTestEnv(() =>
        {
            string isoBoundary = Path.Combine(_tempRoot, "mig_iso");
            string legacyDir = Path.Combine(isoBoundary, "legacy", "HMBackToNatureRecomp");
            string targetInstall = Path.Combine(isoBoundary, "games", "MeadowValley-BackToEarth-SlateOne-04");
            string targetData = Path.Combine(targetInstall, "data");
            Directory.CreateDirectory(Path.Combine(legacyDir, "data", "rom"));
            Directory.CreateDirectory(Path.Combine(legacyDir, "data", "memcards"));
            Directory.CreateDirectory(Path.Combine(legacyDir, "data", "saves"));
            Directory.CreateDirectory(Path.Combine(legacyDir, "data", "config"));
            File.WriteAllText(Path.Combine(legacyDir, "data", "rom", "game.bin"), "rom");
            File.WriteAllText(Path.Combine(legacyDir, "data", "memcards", "mc1.mcr"), "mc");
            File.WriteAllText(Path.Combine(legacyDir, "data", "saves", "s1.rst"), "sav");
            File.WriteAllText(Path.Combine(legacyDir, "data", "config", "extra.json"), "{}");
            File.WriteAllText(Path.Combine(legacyDir, "data", "settings.json"), """{"backendId":"opengl"}""");

            var ctx = new InstallerRuntimeContext(targetData, null, Path.Combine(targetInstall, "logs"), false, "MEADOWVALLEY");
            InstallerLegacyMigrationHelper.TryMigrateLegacyInstall(targetData, targetInstall, InstallerArgsAndContainment.ExtractHostArgs(["--migrate-legacy", "--silent"]), ctx);
            InstallerLegacyMigrationHelper.PersistInstallProfileSettings(targetData, targetInstall, "full", Path.Combine(isoBoundary, "reEngine"), isoBoundary, ctx);
            Assert.True(File.Exists(Path.Combine(targetData, "rom", "game.bin")));
            Assert.True(File.Exists(Path.Combine(targetData, "memcards", "mc1.mcr")));
            Assert.True(File.Exists(Path.Combine(targetData, "saves", "s1.rst")));
            Assert.True(File.Exists(Path.Combine(targetData, "config", "extra.json")));
            Assert.True(File.Exists(Path.Combine(targetData, "settings.json")));
            string canonicalCfg = Path.Combine(targetData, "config", "settings.json");
            Assert.True(File.Exists(canonicalCfg));
            using JsonDocument cfgDoc = JsonDocument.Parse(File.ReadAllText(canonicalCfg));
            string? updatedAt = cfgDoc.RootElement.GetProperty("updatedAtUtc").GetString();
            Assert.False(string.IsNullOrWhiteSpace(updatedAt));
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$", updatedAt);
        });
    }

    [Fact]
    public async Task InstallerWizard_RendersNonEmptyBitmapIsolatesShortcutsAndChecksSdkPins()
    {
        string isoRoot = Path.Combine(_tempRoot, "iso_wiz");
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
                await using var writer = new StreamWriter(zip.CreateEntry("MeadowValley-BackToEarth-SlateOne-04.exe").Open());
                await writer.WriteAsync("stub");
            }
            InstallerOperationResult result = await new InstallerEngine(desc, ctx, typeof(InstallerProgram).Assembly)
                .InstallAsync(installDir, createShortcuts: true, registerAutoStart: false, externalPayloadPath: payloadZip);
            Assert.True(result.Success, result.Message);
            Assert.Contains(Directory.EnumerateFiles(Path.Combine(dataDir, "shortcuts"), "*.lnk", SearchOption.AllDirectories),
                f => Path.GetFileName(f).Equals("MeadowValley BackToEarth (SlateOne) 04 Recomp.lnk", StringComparison.OrdinalIgnoreCase));

            RunOnStaThread(() =>
            {
                var visCtx = new InstallerRuntimeContext(dataDir, null, logDir, true, desc.EnvPrefix);
                using InstallerWizardForm wizard = InstallerProgram.CreateConfiguredWizard(desc, visCtx, installDir, payloadZip, "full", reEngineDir, false, null);
#if DEBUG || HMBTN_TEST_AUTOMATION
                using InstallerAutomationHook hook = InstallerAutomationHook.Attach(wizard, 0, "tok123", visCtx);
#endif
                wizard.ShowInTaskbar = false;
                wizard.StartPosition = FormStartPosition.Manual;
                wizard.Location = new Point(-32000, -32000);
                wizard.Show();
                wizard.CreateControl();
                wizard.UpdateLayoutBounds();
#if DEBUG || HMBTN_TEST_AUTOMATION
                Assert.True(hook.WaitUntilListening(TimeSpan.FromSeconds(3)));
                Assert.True(hook.ListeningPort > 0);
#endif
                using var bmp = new Bitmap(wizard.Width, wizard.Height);
                wizard.DrawToBitmap(bmp, new Rectangle(0, 0, wizard.Width, wizard.Height));
                Label? titleLbl = wizard.HeaderPanel.Controls.OfType<Label>().FirstOrDefault(l => !ReferenceEquals(l, wizard.ModeBadgeLabel) && l.Top < 30);
                Assert.NotNull(titleLbl);
                Assert.True(titleLbl!.Right <= wizard.ModeBadgeLabel.Left - 8);
                wizard.Close();
                Assert.True(bmp.Width >= 600 && bmp.Height >= 400);
            });
        }
        finally { Environment.SetEnvironmentVariable("APP_ISOLATED_TEST", prevIso); }

        string repoRoot = ArchitectureAndHygieneTests.FindRepoRoot();
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "Dev", "lib", "sdk-manifest.json")));
        JsonElement sdks = doc.RootElement.GetProperty("sdks");
        Assert.Equal("0.5.5", sdks.GetProperty("Foundation").GetProperty("version").GetString());
        Assert.Equal("0.5.0", sdks.GetProperty("reEngine").GetProperty("version").GetString());
        Assert.Equal("0.3.3", sdks.GetProperty("reSlate").GetProperty("version").GetString());
        foreach (string dir in new[] { Path.Combine(repoRoot, "Dev", "lib"), Path.Combine(repoRoot, "Dev", "assets") })
            Assert.Empty(Directory.EnumerateFiles(dir, "*Setup*.exe", SearchOption.AllDirectories));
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
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new InvalidOperationException("STA UI test action failed.", failure);
    }
}
