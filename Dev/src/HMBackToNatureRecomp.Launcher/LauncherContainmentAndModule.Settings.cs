// @module: HMBackToNatureRecomp.Launcher.LauncherContainmentAndModule.Settings
// @purpose: Settings seeding, persisted suite path resolution, and sandbox-checked root expansion for LauncherContainmentAndModule.
// @depends-on: System.Reflection, System.Text, System.Text.Json.Nodes, Foundation.Core
// @exports: LauncherContainmentAndModule

using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Foundation.Core;

namespace HMBackToNatureRecomp.Launcher;

internal static partial class LauncherContainmentAndModule
{
    private const string SettingsExampleResource = "HMBackToNatureRecomp.Launcher.SettingsExample.json";

    private static void SeedAndApplyLauncherSettings(AppEnvironment env, string baseDir, LauncherCliOptions options, LauncherLogSession log)
    {
        bool exists = File.Exists(env.ConfigFilePath);
        if (exists && options.InstallProfile is null && options.ExecutionTierMode is null) return;
        JsonObject? root = exists ? TryParseObject(File.ReadAllText(env.ConfigFilePath, Encoding.UTF8)) : TryLoadExampleTemplate(baseDir);
        root ??= new JsonObject
        {
            ["schemaVersion"] = 2,
            ["appId"] = LauncherCliAndContainment.AppId,
            ["isWidescreen16By9"] = false,
            ["controllerDpadMode"] = "quickActions",
            ["isometricMoveMode"] = "cropGrid"
        };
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
        try
        {
            return TryParseObject(File.ReadAllText(cfgPath, Encoding.UTF8)) is { } r
                ? (r["reEngineInstallDir"]?.GetValue<string>(), r["suiteInstallDir"]?.GetValue<string>())
                : (null, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return (null, null);
        }
    }

    internal static string? TryExpandAllowedRoot(string? raw, bool isolated, string? boundary, bool alwaysAllow)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string exp = Path.GetFullPath(Environment.ExpandEnvironmentVariables(raw.Trim()));
        SandboxResolution sb = SandboxEnvironmentSeam.ResolveCurrent();
        if (sb.IsSandboxActive && !isolated && !SandboxEnvironmentSeam.IsPathWithinSandbox(exp, sb)) return null;
        if (!isolated || alwaysAllow) return exp;
        if (string.IsNullOrWhiteSpace(boundary)) return null;
        try { _ = AppEnvironment.AssertPathContained(exp, boundary); return exp; }
        catch (InvalidOperationException) { return null; }
    }

    private static JsonObject? TryParseObject(string raw)
    {
        try { return JsonNode.Parse(raw) as JsonObject; }
        catch (Exception ex) when (ex is System.Text.Json.JsonException) { return null; }
    }
}
