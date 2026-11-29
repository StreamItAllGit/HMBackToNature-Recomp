// @module: HMBackToNatureRecomp.Launcher.Program
// @purpose: Slim offline MeadowValley BackToEarth (SlateOne) 04 Recomp v0.5.0 launcher resolving .recomp cartridge, canonical config/settings.json, save migration, and reSlate 0.4.x runtime.
// @depends-on: System.Reflection, System.Runtime.InteropServices, Foundation.Core, reStation.Contracts, reStation.Core
// @exports: Program

using System.Reflection;
using System.Runtime.InteropServices;
using Foundation.Core;
using HMBackToNatureRecomp.Launcher.Manifests;
using HMBackToNatureRecomp.Launcher.Saves;
using HMBackToNatureRecomp.Launcher.Settings;
using reStation.Contracts;
using reStation.Core;

namespace HMBackToNatureRecomp.Launcher;

internal static class Program
{
    private const string EmbeddedPrefix = "HMBackToNatureRecomp.Launcher.Assemblies.";
    private const int AttachParentProcess = -1;

    static Program() => AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbeddedAssembly;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && !Console.IsOutputRedirected && !Console.IsErrorRedirected && OperatingSystem.IsWindows())
        {
            try { _ = AttachConsole(AttachParentProcess); } catch (EntryPointNotFoundException ex) { _ = ex; }
        }
        try { return Run(args); }
        finally { Console.Out.Flush(); Console.Error.Flush(); }
    }

    internal static int Run(string[] args, CancellationToken ct) =>
        ct.IsCancellationRequested ? 130 : Run(args, baseDirOverride: null);

    internal static int Run(string[] args, string? baseDirOverride = null)
    {
        args ??= Array.Empty<string>();
        LauncherCliOptions options;
        try { options = LauncherCliAndContainment.ParseArgs(args); }
        catch (ArgumentException ex) { Console.Error.WriteLine($"Launcher argument error: {ex.Message}"); return 2; }

        if (options.ShowHelp) { Console.WriteLine(LauncherHelpText.Usage); return 0; }
        if (options.ShowVersion) { Console.WriteLine($"MeadowValley-BackToEarth-SlateOne-04 {LauncherCliAndContainment.ProductVersion}"); return 0; }

#if !DEBUG && !HMBTN_TEST_AUTOMATION
        if (options.AutomationPort.HasValue || !string.IsNullOrWhiteSpace(options.AutomationToken))
        {
            Console.Error.WriteLine("Automation loopback (--automation-port/--automation-token) is disabled in Release builds (ExitCode=2).");
            return 2;
        }
#endif

        string baseDir = string.IsNullOrWhiteSpace(baseDirOverride) ? AppContext.BaseDirectory : Path.GetFullPath(baseDirOverride);
        AppEnvironment env;
        try
        {
            env = new AppEnvironment(LauncherCliAndContainment.AppId, args, baseDir, SettingsMigrationHelper.CanonicalRelativePath);
            LauncherCliAndContainment.EnforceIsolatedContainment(options, env);
        }
        catch (Exception ex) when (ex is InvalidOperationException || SandboxEnvironmentSeam.IsContainmentViolation(ex))
        {
            Console.Error.WriteLine(ex.Message);
            return 3;
        }

        bool isolated = LauncherCliAndContainment.IsIsolatedTestEnabled();
        bool suppressWindow = env.PresentationMode == UiPresentationMode.TrayOrBackground || options.TrayOnly;
        using var log = new LauncherLogSession(env.LogDirectory, options.EnableLogs || isolated || options.TrayOnly || options.VerifyOnly);
        if (options.AutoStartIgnored)
            log.Warn("CLI", "--autostart ignored because AllowAutoStart is false.");

        CrashBundleService.RegisterGlobalHandlers(env.LogDirectory, LauncherCliAndContainment.AppId, LauncherCliAndContainment.ProductVersion, () => log.RecentLines);
        log.Info("BOOT", $"MeadowValley-BackToEarth-SlateOne-04 v{LauncherCliAndContainment.ProductVersion} isolated={isolated} mode={env.PresentationMode} dryRun={env.DryRun} verify={options.VerifyOnly}");

        try
        {
            if (!options.VerifyOnly && !env.DryRun)
            {
                string fullDataDir = Path.GetFullPath(env.DataDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (Path.GetFullPath(env.ConfigFilePath).StartsWith(fullDataDir, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        SettingsMigrationResult cfgMig = SettingsMigrationHelper.MigrateForConfigPathIfNeeded(env.ConfigFilePath);
                        if (cfgMig.Migrated) log.Info("MIGRATE", $"Migrated '{cfgMig.LegacyPath}' -> '{cfgMig.CanonicalPath}'.");
                        SettingsMigrator.MigrateAllIfNeeded(env.DataDirectory, env.ConfigFilePath, m => log.Info("MIGRATE", m), m => log.Warn("MIGRATE", m));
                    }
                    catch (Exception mex) when (mex is IOException or UnauthorizedAccessException or InvalidOperationException) { log.Warn("MIGRATE", mex.Message); }
                }
                try { DiscManifestMigrator.MigrateIfNeeded(env.DataDirectory, m => log.Info("MIGRATE", m), m => log.Warn("MIGRATE", m)); }
                catch (Exception dex) when (dex is IOException or UnauthorizedAccessException or InvalidOperationException) { log.Warn("MIGRATE", dex.Message); }
                SaveMigrationHelper.MigrateLegacySavesAndMemcardsIfNeeded(env.DataDirectory, options.SaveDir, m => log.Info("MIGRATE", m), m => log.Warn("MIGRATE", m));
                LauncherContainmentAndModule.TryRunOptInLegacyMigration(env.DataDirectory, options, log);
            }

            string modulePath = LauncherContainmentAndModule.ResolveModulePackagePath(baseDir, options.ModulePath);
            ReStationModuleManifest manifest = LauncherContainmentAndModule.ValidateCleanRoomAndLoadManifest(modulePath, baseDir, env, options, log);

            bool hasExistingDisc = File.Exists(Path.Combine(env.DataDirectory, "gamedata", "disc_manifest.json"));
            string? preloadMedia = (!hasExistingDisc || options.VerifyOnly) &&
                                   string.IsNullOrWhiteSpace(options.DiscPath) &&
                                   string.IsNullOrWhiteSpace(options.PreloadMediaPath)
                ? LauncherContainmentAndModule.SelectPrimaryPreloadMediaFile(env.DataDirectory, baseDir, modulePath)
                : null;
            LauncherContainmentAndModule.ValidateByoMediaAvailability(options, env, preloadMedia);

            string? playerExe = LauncherLoggerAndRunner.ResolvePlayerExecutable(baseDir, options, manifest, out string engineDiag, env.ConfigFilePath);
            if (playerExe is null)
            {
                if (LauncherLoggerAndRunner.LaunchSeamForTests is not null &&
                    string.IsNullOrWhiteSpace(options.EngineDir) && string.IsNullOrWhiteSpace(options.EnginesRootDir) &&
                    string.IsNullOrWhiteSpace(options.ReEngineDir) && string.IsNullOrWhiteSpace(options.SuiteDir))
                {
                    playerExe = Path.Combine(baseDir, "reSlate.Player.exe");
                    log.Warn("ENGINE", $"LaunchSeamForTests active without on-disk engine; using synthetic target '{playerExe}'.");
                }
                else
                {
                    LauncherLoggerAndRunner.ReportMissingEngine(options, engineDiag, log);
                    return 4;
                }
            }
            else
            {
                log.Info("ENGINE", engineDiag);
            }

            string[] forwarded = LauncherContainmentAndModule.BuildEffectiveForwardedArgs(options, env, modulePath, preloadMedia);
            return LauncherLoggerAndRunner.LaunchPlayer(playerExe, forwarded, baseDir, options, log, suppressWindow);
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Launch canceled.");
            return 130;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Containment Violation", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("Isolation Violation", StringComparison.OrdinalIgnoreCase) || SandboxEnvironmentSeam.IsContainmentViolation(ex))
        {
            log.Error("CONTAINMENT", ex.Message);
            Console.Error.WriteLine(ex.Message);
            return 3;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or InvalidDataException)
        {
            log.Error("PACKAGE", ex.Message);
            Console.Error.WriteLine(ex.Message);
            return 4;
        }
        catch (Exception ex)
        {
            log.Error("FATAL", $"{ex.GetType().Name}: {ex.Message}");
            CrashBundleService.TryWriteCrashBundle(env.LogDirectory, LauncherCliAndContainment.AppId, LauncherCliAndContainment.ProductVersion, ex, log.RecentLines);
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static Assembly? ResolveEmbeddedAssembly(object? sender, ResolveEventArgs args)
    {
        string? simpleName = new AssemblyName(args.Name).Name;
        if (string.IsNullOrWhiteSpace(simpleName)) return null;
        string resourceName = $"{EmbeddedPrefix}{simpleName}.dll";
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (stream is null) return null;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return Assembly.Load(ms.ToArray());
    }
}
