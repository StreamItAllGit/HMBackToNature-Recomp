// @module: HMBackToNatureRecomp.Launcher.LauncherContainmentAndModule
// @purpose: Clean-room .recomp validation, aot-recipe checks, preload ROM discovery, BYO media verification, settings seeding, and player argument assembly.
// @depends-on: System.IO.Compression, System.Reflection, System.Text, System.Text.Json.Nodes, Foundation.Core, reEngine.Core.Aot, reEngine.Core.Manifests, reStation.Contracts
// @exports: LauncherContainmentAndModule

using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Foundation.Core;
using reEngine.Core.Aot;
using reEngine.Core.Manifests;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherContainmentAndModule
{
    private const string SettingsExampleResource = "HMBackToNatureRecomp.Launcher.SettingsExample.json";
    private static readonly string[] MediaExtensions = [".cue", ".bin", ".chd", ".iso", ".img", ".pbp", ".zip", ".7z"];

    internal static string ResolveModulePackagePath(string baseDir, string? explicitModulePath)
    {
        if (!string.IsNullOrWhiteSpace(explicitModulePath))
        {
            string full = Path.GetFullPath(explicitModulePath);
            if (!File.Exists(full)) throw new FileNotFoundException($"Module package not found: '{full}'.", full);
            return full;
        }
        string root = Path.GetFullPath(baseDir);
        string[] candidates =
        {
            Path.Combine(root, "app", "MeadowValley-BackToEarth-SlateOne-04.recomp"),
            Path.Combine(root, "MeadowValley-BackToEarth-SlateOne-04.recomp"),
            Path.Combine(root, "app", "HMBackToNatureRecomp.recomp"),
            Path.Combine(root, "HMBackToNatureRecomp.recomp"),
            Path.Combine(root, "app", "module.recomp.json"),
            Path.Combine(root, "module.recomp.json")
        };
        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException("Could not locate MeadowValley-BackToEarth-SlateOne-04.recomp, HMBackToNatureRecomp.recomp, or module.recomp.json.", candidates[0]);
    }

    internal static ReStationModuleManifest ValidateCleanRoomAndLoadManifest(
        string modulePath, string baseDir, AppEnvironment env, LauncherCliOptions options, LauncherLogSession log)
    {
        Directory.CreateDirectory(Path.Combine(env.DataDirectory, "cache"));
        string romDir = Path.Combine(env.DataDirectory, "rom");
        Directory.CreateDirectory(romDir);
        string keepPath = Path.Combine(romDir, ".keep");
        if (!File.Exists(keepPath)) File.WriteAllText(keepPath, "# Place legally dumped SLUS-01115 disc image here.\n");

        CleanRoomRecompCheckResult cleanCheck = new AotCacheManager(env.DataDirectory).ValidateCleanRoomRecompPackage(modulePath);
        if (!cleanCheck.IsClean)
            throw new InvalidDataException($"Clean-room package check failed for '{modulePath}': {cleanCheck.Summary}");

        ReStationModuleManifest manifest = ReStationModuleManifest.LoadFromFile(modulePath);
        EnsureAotRecipePresent(modulePath, manifest);
        if (!options.VerifyOnly && !env.DryRun) SeedAndApplyLauncherSettings(env, baseDir, options, log);

        log.Info("CLEANROOM", $"Verified clean-room module '{manifest.ModuleId}' v{manifest.Version} (recipe='{manifest.AotRecipe ?? ReStationEngineInfo.DefaultAotRecipePath}').");
        return manifest;
    }

    internal static string? SelectPrimaryPreloadMediaFile(string dataDir, string baseDir, string? modulePath = null)
    {
        string moduleDir = string.IsNullOrWhiteSpace(modulePath) ? baseDir : (RecompPackageReader.ResolveModuleRootDirectory(modulePath) ?? baseDir);
        foreach (string dir in new[] { Path.Combine(dataDir, "rom"), Path.Combine(baseDir, "data", "rom"), Path.Combine(moduleDir, "data", "rom") })
        {
            if (!Directory.Exists(dir)) continue;
            string? selected = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                .Where(f => MediaExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .OrderBy(f => f.EndsWith(".cue", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (selected is not null) return Path.GetFullPath(selected);
        }
        return null;
    }

    internal static void ValidateByoMediaAvailability(LauncherCliOptions options, AppEnvironment env, string? preloadMedia)
    {
        if (!string.IsNullOrWhiteSpace(options.DiscPath))
        {
            string fullDisc = Path.GetFullPath(options.DiscPath);
            if (!File.Exists(fullDisc))
                throw new FileNotFoundException($"Explicit --disc SLUS-01115 image not found: '{fullDisc}'.", fullDisc);
        }
        if (!string.IsNullOrWhiteSpace(options.PreloadMediaPath))
        {
            string fullMedia = Path.GetFullPath(options.PreloadMediaPath);
            bool validDir = Directory.Exists(fullMedia) && Directory.EnumerateFiles(fullMedia, "*", SearchOption.AllDirectories)
                .Any(f => MediaExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));
            if (!File.Exists(fullMedia) && !validDir)
                throw new FileNotFoundException($"Explicit --preload-media target contains no disc image: '{fullMedia}'.", fullMedia);
        }
        if (options.VerifyOnly && string.IsNullOrWhiteSpace(options.DiscPath) && string.IsNullOrWhiteSpace(options.PreloadMediaPath) &&
            string.IsNullOrWhiteSpace(preloadMedia) && !File.Exists(Path.Combine(env.DataDirectory, "gamedata", "disc_manifest.json")))
        {
            throw new FileNotFoundException(
                "BYO SLUS-01115 retail disc media missing. Place your legally dumped disc image in data\\rom\\ or pass --disc <path>.",
                Path.Combine(env.DataDirectory, "rom"));
        }
    }

    internal static string[] BuildEffectiveForwardedArgs(LauncherCliOptions options, AppEnvironment env, string resolvedModulePath, string? preloadMediaPath)
    {
        var args = new List<string>(options.PlayerForwardedArgs.Length + 10)
        {
            "--module", resolvedModulePath, "--data-dir", env.DataDirectory, "--config", env.ConfigFilePath, "--log-dir", env.LogDirectory
        };
        if (string.IsNullOrWhiteSpace(options.DiscPath) && string.IsNullOrWhiteSpace(options.PreloadMediaPath) && !string.IsNullOrWhiteSpace(preloadMediaPath))
        {
            args.Add("--preload-media");
            args.Add(preloadMediaPath);
        }
        foreach (string item in options.PlayerForwardedArgs)
            args.Add(item);
        return args.ToArray();
    }

    internal static void TryRunOptInLegacyMigration(string dataDir, LauncherCliOptions options, LauncherLogSession log) =>
        LauncherLegacyMigrationHelper.Run(dataDir, options, log);

    private static void EnsureAotRecipePresent(string modulePath, ReStationModuleManifest manifest)
    {
        string relRecipe = string.IsNullOrWhiteSpace(manifest.AotRecipe) ? ReStationEngineInfo.DefaultAotRecipePath : manifest.AotRecipe.Replace('\\', '/');
        if (File.Exists(modulePath) && Path.GetExtension(modulePath).Equals(".recomp", StringComparison.OrdinalIgnoreCase))
        {
            using ZipArchive zip = ZipFile.OpenRead(modulePath);
            if (zip.Entries.Any(e => e.FullName.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Clean-room package check failed: unexpected generated C# inside '{modulePath}'.");
            if (zip.Entries.Any(e => string.Equals(e.FullName.Replace('\\', '/'), relRecipe, StringComparison.OrdinalIgnoreCase))) return;
            throw new InvalidDataException($"Clean-room package '{modulePath}' is missing required '{relRecipe}'.");
        }
        string fullRecipe = Path.Combine(Path.GetDirectoryName(modulePath) ?? ".", relRecipe);
        if (!File.Exists(fullRecipe)) throw new FileNotFoundException($"Missing clean-room AOT recipe: '{fullRecipe}'.", fullRecipe);
    }

    private static void SeedAndApplyLauncherSettings(AppEnvironment env, string baseDir, LauncherCliOptions options, LauncherLogSession log)
    {
        bool exists = File.Exists(env.ConfigFilePath);
        if (exists && options.InstallProfile is null && options.ExecutionTierMode is null) return;
        JsonObject? root = exists ? TryParseObject(File.ReadAllText(env.ConfigFilePath, Encoding.UTF8)) : TryLoadExampleTemplate(baseDir);
        root ??= new JsonObject { ["schemaVersion"] = 2, ["appId"] = LauncherCliAndContainment.AppId, ["isWidescreen16By9"] = false, ["controllerDpadMode"] = "quickActions", ["isometricMoveMode"] = "cropGrid" };
        if (options.InstallProfile is not null) root["installProfile"] = options.InstallProfile;
        if (options.ExecutionTierMode is not null) root["executionTierMode"] = options.ExecutionTierMode;
        if (options.SuiteDir is not null) root["suiteInstallDir"] = Path.GetFullPath(options.SuiteDir);
        if (options.ReEngineDir is not null) root["reEngineInstallDir"] = Path.GetFullPath(options.ReEngineDir);
        Directory.CreateDirectory(Path.GetDirectoryName(env.ConfigFilePath) ?? env.DataDirectory);
        File.WriteAllText(env.ConfigFilePath, root.ToJsonString(new() { WriteIndented = true }), new UTF8Encoding(false));
        log.Info("CONFIG", exists ? "Updated settings overrides cleanly." : "Seeded clean-room settings defaults.");
    }

    private static JsonObject? TryLoadExampleTemplate(string baseDir)
    {
        string diskPath = Path.Combine(Path.GetFullPath(baseDir), "settings.example.json");
        if (File.Exists(diskPath)) return TryParseObject(File.ReadAllText(diskPath, Encoding.UTF8));
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(SettingsExampleResource);
        if (stream is null) return null;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return TryParseObject(reader.ReadToEnd());
    }

    internal static (string? ReEngineDir, string? SuiteDir) ReadPersistedSuiteDirs(string? cfgPath)
    {
        if (string.IsNullOrWhiteSpace(cfgPath) || !File.Exists(cfgPath)) return (null, null);
        try { return TryParseObject(File.ReadAllText(cfgPath, Encoding.UTF8)) is { } r ? (r["reEngineInstallDir"]?.GetValue<string>(), r["suiteInstallDir"]?.GetValue<string>()) : (null, null); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { return (null, null); }
    }

    internal static string? TryExpandAllowedRoot(string? raw, bool isolated, string? boundary, bool alwaysAllow)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string exp = Path.GetFullPath(Environment.ExpandEnvironmentVariables(raw.Trim()));
        SandboxResolution sb = SandboxEnvironmentSeam.ResolveCurrent();
        if (sb.IsSandboxActive && !isolated && !SandboxEnvironmentSeam.IsPathWithinSandbox(exp, sb)) return null;
        if (!isolated || alwaysAllow) return exp;
        if (string.IsNullOrWhiteSpace(boundary)) return null;
        try { _ = AppEnvironment.AssertPathContained(exp, boundary); return exp; } catch (InvalidOperationException) { return null; }
    }

    private static JsonObject? TryParseObject(string raw) { try { return JsonNode.Parse(raw) as JsonObject; } catch (Exception ex) when (ex is System.Text.Json.JsonException) { return null; } }
}
