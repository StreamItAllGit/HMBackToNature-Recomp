// @module: HMBackToNatureRecomp.Module.Settings.SettingsMigrator
// @purpose: Schema-versioned settings.json migrator enforcing useGlobalFormatRules=true and preserving 3-tier input profiles and per-action rebinds.
// @depends-on: System, System.Globalization, System.IO, System.Text.Json, System.Text.Json.Nodes, Foundation.Core
// @exports: SettingsMigrationReport, SettingsMigrator

using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Foundation.Core;

#if HMBTN_LAUNCHER_INTERNAL
namespace HMBackToNatureRecomp.Launcher.Settings;
#else
namespace HMBackToNatureRecomp.Module.Settings;
#endif

/// <summary>Summary produced by <see cref="SettingsMigrator.MigrateAllIfNeeded"/>.</summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
sealed record SettingsMigrationReport(bool Migrated, string ConfigFilePath, string? BackupPath, IReadOnlyList<string> Warnings);

/// <summary>
/// Upgrades legacy or incomplete <c>settings.json</c> files into the canonical <c>reStation</c> schema (<c>schemaVersion: 1</c>),
/// enforcing <c>useGlobalFormatRules = true</c> while preserving 3-tier input profiles, user key bindings, and forward extension fields.
/// </summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
static class SettingsMigrator
{
    internal const int CurrentSchemaVersion = 1;
    private const string DefaultAppId = "restation";
    internal static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private static readonly string[] LegacyAliases =
        ["widescreen16By9", "pgxpEnabled", "fullscreen", "fastLoadEnabled", "isRuntimeLoggingEnabled"];

    private static readonly (string LegacyKey, string TargetAction)[] FlatKeyMap =
    [
        ("moveForward", "DPadUp"), ("up", "DPadUp"), ("moveBackward", "DPadDown"), ("down", "DPadDown"),
        ("turnLeft", "DPadLeft"), ("left", "DPadLeft"), ("turnRight", "DPadRight"), ("right", "DPadRight"),
        ("interact", "Cross"), ("confirm", "Cross"), ("run", "Circle"), ("cancel", "Circle"),
        ("attack", "Square"), ("tool", "Square"), ("magic", "Triangle"), ("whistle", "Triangle"),
        ("strafeLeft", "L1"), ("strafeRight", "R1"), ("lookUp", "L2"), ("lookDown", "R2"),
        ("pause", "Start"), ("menu", "Select"), ("map", "Select")
    ];

    private static readonly (string Action, int Code)[] DefaultBindings =
    [
        ("DPadUp", 26), ("DPadDown", 22), ("DPadLeft", 4), ("DPadRight", 7),
        ("Cross", 44), ("Circle", 225), ("Square", 9), ("Triangle", 21),
        ("L1", 20), ("R1", 8), ("L2", 29), ("R2", 6),
        ("Start", 40), ("Select", 43), ("QuickSave", 62), ("QuickLoad", 66)
    ];

    private static readonly string[] ModernActionIds =
    [
        "toolAction", "interactTalk", "runCancel", "whistleHorse", "toolPrev", "toolNext", "dogWhistle", "showMap",
        "moveUp", "moveDown", "moveLeft", "moveRight", "statusMenu", "farmMap", "quickSave", "quickLoad"
    ];

    private static readonly HashSet<string> KnownCanonicalKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "schemaVersion", "appId", "updatedAtUtc", "useGlobalFormatRules", "resolutionScale", "backendId",
        "isWidescreen16By9", "isPgxpEnabled", "isFullscreen", "controlMode", "mouseSensitivity",
        "shouldFastLoadData", "masterVolume", "lastDiscPath", "lastModulePath", "isFpsOverlayEnabled",
        "shouldEnableRuntimeLogs", "frameRateMode", "targetFps", "isVsyncEnabled",
        "keyBindings", "inputProfileMode", "modernActionBindings"
    };

    /// <summary>Migrates <paramref name="configFilePath"/> atomically inside <paramref name="dataDir"/> when legacy keys or schema gaps exist.</summary>
    public static SettingsMigrationReport MigrateAllIfNeeded(
        string dataDir, string configFilePath, Action<string>? logInfo = null, Action<string>? logWarn = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(configFilePath);
        string resolvedDataDir = Path.GetFullPath(dataDir), resolvedConfig = Path.GetFullPath(configFilePath);
        SandboxEnvironment.AssertPathContained(resolvedConfig, resolvedDataDir);

        List<string> warnings = [];
        if (!File.Exists(resolvedConfig)) return new SettingsMigrationReport(false, resolvedConfig, null, warnings);

        string rawJson = File.ReadAllText(resolvedConfig, Encoding.UTF8);
        if (!TryParseObject(rawJson, "settings.json", out JsonObject? root, out string? parseWarn))
        {
            if (parseWarn is not null) { warnings.Add(parseWarn); logWarn?.Invoke(parseWarn); }
            return new SettingsMigrationReport(false, resolvedConfig, null, warnings);
        }

        if (!NeedsMigration(root!)) return new SettingsMigrationReport(false, resolvedConfig, null, warnings);

        string backupPath = WriteHistoryBackup(resolvedDataDir, "settings.v1", rawJson);
        WriteFileAtomically(resolvedConfig, BuildCanonical(root!).ToJsonString(WriteOptions));
        logInfo?.Invoke($"[SETTINGS_MIGRATED] Migrated '{resolvedConfig}' -> v{CurrentSchemaVersion} (backup: '{backupPath}').");
        return new SettingsMigrationReport(true, resolvedConfig, backupPath, warnings);
    }

    internal static bool TryParseObject(string rawJson, string fileLabel, out JsonObject? root, out string? warning)
    {
        root = null;
        string tag = fileLabel.Contains("disc", StringComparison.OrdinalIgnoreCase) ? "DISC_MANIFEST_CORRUPT" : "SETTINGS_CORRUPT";
        if (string.IsNullOrWhiteSpace(rawJson)) { warning = $"[{tag}] {fileLabel} is empty."; return false; }
        try
        {
            if (JsonNode.Parse(rawJson) is JsonObject parsed) { root = parsed; warning = null; return true; }
            warning = $"[{tag}] {fileLabel} root is not a JSON object.";
            return false;
        }
        catch (JsonException ex) { warning = $"[{tag}] Failed to parse {fileLabel}: {ex.Message}"; return false; }
    }

    private static bool NeedsMigration(JsonObject root)
    {
        if (LegacyAliases.Any(k => TryFindProperty(root, k, out _))) return true;
        if ((GetInt(root, "schemaVersion") ?? 0) < CurrentSchemaVersion) return true;
        if (!TryFindProperty(root, "appId", out _) || GetBool(root, "useGlobalFormatRules") is null) return true;
        if (!TryFindProperty(root, "inputProfileMode", out _)) return true;
        if (!TryFindProperty(root, "keyBindings", out JsonNode? kb) || kb is not JsonObject kbObj || !TryFindProperty(kbObj, "bindings", out _)) return true;
        return TryFindProperty(root, "modernActionBindings", out JsonNode? mab) && mab is JsonObject mabObj &&
            mabObj.Any(kv => !ModernActionIds.Contains(kv.Key, StringComparer.Ordinal) &&
                ModernActionIds.Any(id => id.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)));
    }

    private static JsonObject BuildCanonical(JsonObject root)
    {
        int rawScale = GetInt(root, "resolutionScale") ?? 4, rawFps = GetInt(root, "targetFps") ?? 60;
        string? ctrl = GetString(root, "controlMode"), mode = GetString(root, "frameRateMode");
        int? ctrlNum = GetInt(root, "controlMode"), modeNum = GetInt(root, "frameRateMode");
        bool classic = string.Equals(ctrl, "classicTank", StringComparison.OrdinalIgnoreCase) || ctrl == "1" || ctrlNum == 1;
        var output = new JsonObject
        {
            ["schemaVersion"] = Math.Max(CurrentSchemaVersion, GetInt(root, "schemaVersion") ?? CurrentSchemaVersion),
            ["appId"] = GetString(root, "appId") ?? DefaultAppId,
            ["updatedAtUtc"] = GetString(root, "updatedAtUtc") ?? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            ["useGlobalFormatRules"] = GetBool(root, "useGlobalFormatRules") ?? true,
            ["resolutionScale"] = rawScale switch { <= 1 => 1, 2 => 2, <= 4 => 4, _ => 8 },
            ["backendId"] = string.Equals(GetString(root, "backendId"), "software", StringComparison.OrdinalIgnoreCase) ? "software" : "opengl",
            ["isWidescreen16By9"] = GetBool(root, "isWidescreen16By9") ?? GetBool(root, "widescreen16By9") ?? true,
            ["isPgxpEnabled"] = GetBool(root, "isPgxpEnabled") ?? GetBool(root, "pgxpEnabled") ?? true,
            ["isFullscreen"] = GetBool(root, "isFullscreen") ?? GetBool(root, "fullscreen") ?? false,
            ["controlMode"] = classic ? "classicTank" : "modernWasdMouse",
            ["mouseSensitivity"] = Math.Clamp(GetDouble(root, "mouseSensitivity") ?? 1.0, 0.1, 10.0),
            ["shouldFastLoadData"] = GetBool(root, "shouldFastLoadData") ?? GetBool(root, "fastLoadEnabled") ?? true,
            ["masterVolume"] = Math.Clamp(GetDouble(root, "masterVolume") ?? 0.85, 0.0, 1.0),
            ["isFpsOverlayEnabled"] = GetBool(root, "isFpsOverlayEnabled") ?? false,
            ["shouldEnableRuntimeLogs"] = GetBool(root, "shouldEnableRuntimeLogs") ?? GetBool(root, "isRuntimeLoggingEnabled") ?? false,
            ["frameRateMode"] = string.Equals(mode, "original", StringComparison.OrdinalIgnoreCase) || mode == "0" || modeNum == 0 ? "original" : "enhanced",
            ["targetFps"] = rawFps <= 0 ? 0 : Math.Clamp(rawFps, 30, 500),
            ["isVsyncEnabled"] = GetBool(root, "isVsyncEnabled") ?? false,
            ["keyBindings"] = new JsonObject { ["bindings"] = MigrateKeyBindings(root, classic) },
            ["inputProfileMode"] = NormalizeInputProfileMode(GetString(root, "inputProfileMode"), GetInt(root, "inputProfileMode"))
        };
        if (GetString(root, "lastDiscPath") is { } lastDisc) output["lastDiscPath"] = lastDisc;
        if (GetString(root, "lastModulePath") is { } lastModule) output["lastModulePath"] = lastModule;
        if (MigrateModernActionBindings(root) is { } modern) output["modernActionBindings"] = modern;
        foreach ((string k, JsonNode? v) in root)
            if (!KnownCanonicalKeys.Contains(k) && !LegacyAliases.Contains(k, StringComparer.OrdinalIgnoreCase)) output[k] = v?.DeepClone();
        return output;
    }

    private static string NormalizeInputProfileMode(string? raw, int? numeric) => raw?.ToLowerInvariant() switch
    {
        "globalcontroller" or "0" => "globalController",
        "pergamecontroller" or "1" => "perGameController",
        "pergamemodern" or "2" => "perGameModern",
        _ => numeric switch { 0 => "globalController", 1 => "perGameController", _ => "perGameModern" }
    };

    private static JsonObject MigrateKeyBindings(JsonObject root, bool classic)
    {
        JsonObject bindings = new();
        foreach ((string action, int code) in DefaultBindings)
            bindings[action] = classic ? action switch { "DPadUp" => 82, "DPadDown" => 81, "DPadLeft" => 80, "DPadRight" => 79, _ => code } : code;
        if (!TryFindProperty(root, "keyBindings", out JsonNode? kb) || kb is not JsonObject kbObj) return bindings;
        if (TryFindProperty(kbObj, "bindings", out JsonNode? nested) && nested is JsonObject nestedObj)
        {
            foreach ((string k, JsonNode? v) in nestedObj) if (TryGetInt(v, out int c) && IsValidBindingCode(c)) bindings[k] = c;
            return bindings;
        }
        foreach ((string legacy, string target) in FlatKeyMap)
            if (GetInt(kbObj, legacy) is int code && IsValidBindingCode(code)) bindings[target] = code;
        return bindings;
    }

    private static JsonObject? MigrateModernActionBindings(JsonObject root)
    {
        if (!TryFindProperty(root, "modernActionBindings", out JsonNode? node) || node is not JsonObject obj) return null;
        JsonObject migrated = new();
        foreach ((string k, JsonNode? v) in obj)
            if (TryGetInt(v, out int code) && IsValidBindingCode(code))
                migrated[ModernActionIds.FirstOrDefault(id => id.Equals(k, StringComparison.OrdinalIgnoreCase)) ?? k] = code;
        return migrated;
    }

    private static bool IsValidBindingCode(int c) => c == 0 || c is > 0 and <= 511 || c is >= 1001 and <= 1005;

    internal static string WriteHistoryBackup(string resolvedDataDir, string prefix, string rawContent)
    {
        string historyDir = Path.Combine(resolvedDataDir, "config_history");
        SandboxEnvironment.AssertPathContained(historyDir, resolvedDataDir);
        Directory.CreateDirectory(historyDir);
        string stamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ", CultureInfo.InvariantCulture);
        string backupPath = Path.Combine(historyDir, $"{prefix}.{stamp}.bak.json");
        for (int n = 1; File.Exists(backupPath); n++) backupPath = Path.Combine(historyDir, $"{prefix}.{stamp}.{n}.bak.json");
        SandboxEnvironment.AssertPathContained(backupPath, historyDir);
        WriteFileAtomically(backupPath, rawContent);
        return backupPath;
    }

    internal static void WriteFileAtomically(string destinationPath, string content)
    {
        string dir = Path.GetDirectoryName(destinationPath) ?? throw new InvalidOperationException($"Missing parent for '{destinationPath}'.");
        Directory.CreateDirectory(dir);
        string tmp = Path.Combine(dir, $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.tmp");
        try { File.WriteAllText(tmp, content, new UTF8Encoding(false)); File.Move(tmp, destinationPath, overwrite: true); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    internal static bool TryFindProperty(JsonObject obj, string name, out JsonNode? value)
    {
        foreach ((string key, JsonNode? val) in obj)
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) { value = val; return true; }
        value = null;
        return false;
    }

    internal static string? GetString(JsonObject obj, string name) => GetRawString(obj, name) is { Length: > 0 } s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;
    private static string? GetRawString(JsonObject obj, string name) => TryFindProperty(obj, name, out JsonNode? n) && n is JsonValue v && v.TryGetValue(out string? s) ? s : null;
    private static bool? GetBool(JsonObject obj, string name) => TryFindProperty(obj, name, out JsonNode? n) && n is JsonValue v && v.TryGetValue(out bool b) ? b : null;
    private static int? GetInt(JsonObject obj, string name) => TryFindProperty(obj, name, out JsonNode? n) && TryGetInt(n, out int i) ? i : null;
    private static double? GetDouble(JsonObject obj, string name) => TryFindProperty(obj, name, out JsonNode? n) && n is JsonValue v && v.TryGetValue(out double d) && double.IsFinite(d) ? d : null;
    private static bool TryGetInt(JsonNode? node, out int val) { if (node is JsonValue v && v.TryGetValue(out int i)) { val = i; return true; } val = 0; return false; }
}
