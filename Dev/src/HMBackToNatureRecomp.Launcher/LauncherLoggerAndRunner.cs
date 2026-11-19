// @module: HMBackToNatureRecomp.Launcher.LauncherLoggerAndRunner
// @purpose: Suite/engine discovery (reEngine + reSlate v0.3.x with .ready gating & reStation fallback), runtime launching, and missing-engine guidance.
// @depends-on: System.Diagnostics, System.Runtime.InteropServices, System.Text.Json, Foundation.Core, reEngine.Core, reStation.Contracts, reStation.Core
// @exports: LauncherLoggerAndRunner

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Foundation.Core;
using reEngine.Core.Bootstrap;
using reEngine.Core.Manifests;
using reEngine.Core.Resolution;
using reStation.Contracts;
using reStation.Core;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherLoggerAndRunner
{
    internal static Func<ProcessStartInfo, int>? LaunchSeamForTests { get; set; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    internal static string? ResolvePlayerExecutable(
        string baseDir, LauncherCliOptions options, ReStationModuleManifest manifest, out string diagnostic, string? configPath = null)
    {
        string minVerStr = string.IsNullOrWhiteSpace(manifest.EngineVersion) ? ReStationEngineInfo.Version : manifest.EngineVersion;
        string track = string.IsNullOrWhiteSpace(manifest.CompatibleEngineTrack) ? ReStationEngineInfo.CompatibleEngineTrack : manifest.CompatibleEngineTrack;

        if (!string.IsNullOrWhiteSpace(options.EngineDir))
        {
            string? explicitExe = TryResolveExplicitEnginePath(options.EngineDir, manifest.EngineId, track, minVerStr);
            diagnostic = explicitExe is not null
                ? $"Resolved via --engine-dir: {explicitExe}"
                : $"--engine-dir '{options.EngineDir}' does not contain a compatible {manifest.EngineId} ({track} >= {minVerStr}) player.";
            return explicitExe;
        }

        var recompManifest = new RecompPackageManifest
        {
            ModuleId = manifest.ModuleId, Title = manifest.Title, EngineId = manifest.EngineId,
            EngineVersion = minVerStr, CompatibleEngineTrack = track, SupportedEngineTracks = manifest.SupportedEngineTracks?.ToList()
        };
        var resolver = new EngineVersionResolver();
        bool isolated = LauncherCliAndContainment.IsIsolatedTestEnabled();
        string? isolatedBoundary = isolated && !string.IsNullOrWhiteSpace(options.DataDir) ? LauncherCliAndContainment.ResolveIsolatedBoundary(options.DataDir) : null;

        foreach (string enginesRoot in EnumerateEnginesRoots(baseDir, options, configPath, isolated, isolatedBoundary))
        {
            if (!Directory.Exists(enginesRoot)) continue;
            EngineResolutionResult res = resolver.ResolveForManifest(enginesRoot, recompManifest);
            if (res.Found && res.SelectedEngine is { } c) { diagnostic = $"Resolved {c.EngineId} v{c.Version} at '{c.ExecutablePath}'."; return c.ExecutablePath; }
            string? leaf = TryResolveSideBySideLeaf(enginesRoot, manifest.EngineId, track, minVerStr);
            if (leaf is not null) { diagnostic = $"Resolved {manifest.EngineId} player at '{leaf}'."; return leaf; }
        }

        diagnostic = $"Unable to locate compatible {manifest.EngineId} ({track} >= {minVerStr}) runtime offline. " +
                     "Install reEngine v0.3.x + reSlate v0.3.x under %LOCALAPPDATA%\\Programs\\StreamItAll\\reEngine\\, " +
                     "or pass --engine-dir <dir>, --engines-root <dir>, --reengine-dir <dir>, or --suite-dir <dir>.";
        return null;
    }

    internal static int LaunchPlayer(string playerExe, string[] forwardedArgs, string workingDir, LauncherCliOptions options, LauncherLogSession log, bool? suppressWindowOverride = null)
    {
        bool suppressWindow = suppressWindowOverride ?? options.TrayOnly;
        var psi = new ProcessStartInfo { FileName = playerExe, WorkingDirectory = Directory.Exists(workingDir) ? workingDir : Path.GetDirectoryName(playerExe) ?? AppContext.BaseDirectory, UseShellExecute = false, CreateNoWindow = suppressWindow };
        foreach (string arg in forwardedArgs) psi.ArgumentList.Add(arg);

        log.Info("LAUNCH", $"Starting '{playerExe}' ({forwardedArgs.Length} args).");
        if (LaunchSeamForTests is { } seam) return seam(psi);

        using Process proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to launch '{playerExe}'.");
        if (!ShouldWaitForPlayerExit(options, suppressWindow)) return 0;
        proc.WaitForExit();
        log.Info("EXIT", $"Player exited with code {proc.ExitCode}.");
        return proc.ExitCode;
    }

    internal static bool ShouldWaitForPlayerExit(LauncherCliOptions options, bool suppressWindow = false) =>
        options.WaitForExit || suppressWindow || options.TrayOnly || options.DryRun || options.JitBringup || options.VerifyOnly || options.RunDoctor ||
        options.AutomationPort.HasValue || !string.IsNullOrWhiteSpace(options.RequireBackendId) || !string.IsNullOrWhiteSpace(options.FixturePath) ||
        !string.IsNullOrWhiteSpace(options.DumpAudioPath) || !string.IsNullOrWhiteSpace(options.DumpScreenshotPath) ||
        LauncherCliAndContainment.IsIsolatedTestEnabled();

    internal static void ReportMissingEngine(LauncherCliOptions options, string message, LauncherLogSession log)
    {
        log.Error("ENGINE", message);
        Console.Error.WriteLine(message);
        bool suppressModal = options.TrayOnly || options.DryRun || options.VerifyOnly || LauncherCliAndContainment.IsIsolatedTestEnabled() ||
                             SandboxEnvironmentSeam.ResolveCurrent().IsSandboxActive || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FOUNDATION_SUPPRESS_MODALS"));
        if (!suppressModal && Environment.UserInteractive && OperatingSystem.IsWindows())
            _ = MessageBoxW(IntPtr.Zero, message, $"MeadowValley BackToEarth (SlateOne) 04 v{LauncherCliAndContainment.ProductVersion} — Missing reSlate Engine", 0x00000030);
    }

    private static IEnumerable<string> EnumerateEnginesRoots(string baseDir, LauncherCliOptions options, string? configPath, bool isolated, string? boundary)
    {
        string? dataCfg = options.DataDir is { } d ? (File.Exists(SettingsMigrationHelper.ResolveCanonicalSettingsPath(d)) ? SettingsMigrationHelper.ResolveCanonicalSettingsPath(d) : Path.Combine(d, "settings.json")) : null;
        string? cfgFile = configPath ?? options.ConfigPath ?? dataCfg;
        (string? cfgRe, string? cfgSuite) = LauncherContainmentAndModule.ReadPersistedSuiteDirs(cfgFile);
        if (!string.IsNullOrWhiteSpace(options.EnginesRootDir)) yield return Path.GetFullPath(options.EnginesRootDir);
        foreach ((string? rawRe, bool allow) in new[] { (options.ReEngineDir, true), (cfgRe, false), (Environment.GetEnvironmentVariable("REENGINE_HOME"), false) })
        {
            if (LauncherContainmentAndModule.TryExpandAllowedRoot(rawRe, isolated, boundary, allow) is not { } reDir) continue;
            yield return ReEngineBootstrapHelper.ResolveEnginesRootDir(reDir);
            yield return Path.Combine(reDir, "engines");
        }
        string fullBase = Path.GetFullPath(baseDir);
        yield return Path.Combine(fullBase, "engines");
        string? suiteFromGame = Directory.GetParent(fullBase)?.Parent?.FullName;
        SandboxResolution sb = SandboxEnvironmentSeam.ResolveCurrent();
        string? defaultSuite = isolated ? null : (sb.IsSandboxActive ? KnownFolderPaths.MapHostPathToSandbox(ReEngineBootstrapHelper.ResolveDefaultSuiteInstallDir(), sb) : ReEngineBootstrapHelper.ResolveDefaultSuiteInstallDir());
        foreach ((string? rawS, bool allow) in new[] { (options.SuiteDir, true), (suiteFromGame, true), (cfgSuite, false), (defaultSuite, true) })
        {
            if (LauncherContainmentAndModule.TryExpandAllowedRoot(rawS, isolated, boundary, allow) is not { } suite) continue;
            yield return Path.Combine(suite, "engines");
            yield return Path.Combine(suite, ReEnginePackagingConstants.SuiteName, "engines");
        }
    }

    private static string? TryResolveExplicitEnginePath(string rawPath, string engineId, string track, string minVerStr)
    {
        string full = Path.GetFullPath(rawPath);
        if (File.Exists(full) && full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return full;
        if (!Directory.Exists(full)) return null;
        string? direct = FindPlayerExeInLeaf(full);
        if (direct is not null && !Directory.EnumerateFiles(full, "*.part", SearchOption.TopDirectoryOnly).Any() && MatchesManifestVersion(full, track, minVerStr))
            return direct;
        return TryResolveSideBySideLeaf(full, engineId, track, minVerStr);
    }

    private static string? TryResolveSideBySideLeaf(string rootDir, string engineId, string track, string minVerStr)
    {
        if (!SemVer.TryParse(minVerStr, out SemVer minVer)) return null;
        string? bestExe = null;
        SemVer? bestVer = null;
        bool bestCanonical = false;
        foreach (string id in EngineAliasCatalog.GetEquivalentIds(engineId))
        {
            string idDir = Directory.Exists(Path.Combine(rootDir, id)) ? Path.Combine(rootDir, id) : rootDir;
            if (!Directory.Exists(idDir)) continue;
            bool isCanonical = string.Equals(id, ReStationEngineInfo.EngineId, StringComparison.OrdinalIgnoreCase);
            foreach (string sub in Directory.EnumerateDirectories(idDir))
            {
                string folder = Path.GetFileName(sub);
                if (folder.StartsWith(".staging-", StringComparison.OrdinalIgnoreCase) || !SemVer.TryParse(folder, out SemVer v)) continue;
                if (!EngineTrackMatcher.IsTrackCompatible(track, v) || v.CompareTo(minVer) < 0 || !IsReadyEngineDir(sub, v)) continue;
                string? exe = FindPlayerExeInLeaf(sub);
                if (exe is null) continue;
                int cmp = bestVer is null ? 1 : v.CompareTo(bestVer.Value);
                if (cmp > 0 || (cmp == 0 && isCanonical && !bestCanonical)) { bestVer = v; bestExe = exe; bestCanonical = isCanonical; }
            }
        }
        return bestExe;
    }

    private static bool IsReadyEngineDir(string dir, SemVer version) =>
        File.Exists(Path.Combine(dir, ".ready")) ||
        (!Directory.EnumerateFiles(dir, "*.part", SearchOption.TopDirectoryOnly).Any() && version.CompareTo(SemVer.Track030Threshold) < 0);

    private static string? FindPlayerExeInLeaf(string leafDir) =>
        new[]
        {
            Path.Combine(leafDir, "reSlate.Player.exe"), Path.Combine(leafDir, "app", "reSlate.Player.exe"),
            Path.Combine(leafDir, "reSlate.exe"), Path.Combine(leafDir, "app", "reSlate.exe"),
            Path.Combine(leafDir, "reStation.Player.exe"), Path.Combine(leafDir, "app", "reStation.Player.exe"),
            Path.Combine(leafDir, "reStation.exe"), Path.Combine(leafDir, "app", "reStation.exe")
        }.FirstOrDefault(File.Exists);

    private static bool MatchesManifestVersion(string leafDir, string track, string minVerStr)
    {
        string manifestPath = Path.Combine(leafDir, "engine.manifest.json");
        if (!File.Exists(manifestPath) || !SemVer.TryParse(minVerStr, out SemVer minVer)) return true;
        try { using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath)); return doc.RootElement.TryGetProperty("version", out JsonElement p) && SemVer.TryParse(p.GetString(), out SemVer v) && EngineTrackMatcher.IsTrackCompatible(track, v) && v.CompareTo(minVer) >= 0; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }
}
