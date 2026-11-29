// @module: HMBackToNatureRecomp.Module.Settings.SettingsMigrator
// @purpose: Schema v2 settings.json migrator preserving all 4 backends, aspectRatioMode, overscanCropPx, HD packs, Fast-Forward, metadataJson keys, and Schema B bindings.
// @depends-on: System, System.Globalization, System.IO, System.Text.Json, System.Text.Json.Nodes, Foundation.Core, reStation.Contracts, reStation.Core
// @exports: SettingsMigrationReport, SettingsMigrator

using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Foundation.Core;
using reStation.Contracts;
using reStation.Core;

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
/// Upgrades legacy or v1 <c>settings.json</c> files into the canonical v2 schema (<c>schemaVersion: 2</c>),
/// preserving all 4 render backends, normalizing <c>aspectRatioMode</c>/<c>fastForwardMultiplier</c>/<c>metadataJson</c> keys,
/// and migrating scalar bindings to multi-bind Schema B arrays.
/// </summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
static partial class SettingsMigrator
{
    internal const int CurrentSchemaVersion = 2;
    private const int MaxBindingsPerDevice = 3;
    private const string DefaultAppId = "reslate";
    internal static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private static readonly string[] LegacyAliases = ["widescreen16By9", "pgxpEnabled", "fullscreen", "fastLoadEnabled", "isRuntimeLoggingEnabled"];
    private static readonly (string LegacyKey, string TargetAction)[] FlatKeyMap = [
        ("moveForward", "DPadUp"), ("up", "DPadUp"), ("moveBackward", "DPadDown"), ("down", "DPadDown"), ("turnLeft", "DPadLeft"), ("left", "DPadLeft"),
        ("turnRight", "DPadRight"), ("right", "DPadRight"), ("interact", "Cross"), ("confirm", "Cross"), ("run", "Circle"), ("cancel", "Circle"),
        ("attack", "Square"), ("tool", "Square"), ("magic", "Triangle"), ("whistle", "Triangle"), ("strafeLeft", "L1"), ("strafeRight", "R1"),
        ("lookUp", "L2"), ("lookDown", "R2"), ("pause", "Start"), ("menu", "Select"), ("map", "Select")
    ];
    private static readonly (string Action, int Code)[] DefaultBindings = [
        ("DPadUp", 26), ("DPadDown", 22), ("DPadLeft", 4), ("DPadRight", 7), ("Cross", 44), ("Circle", 225), ("Square", 9), ("Triangle", 21),
        ("L1", 20), ("R1", 8), ("L2", 29), ("R2", 6), ("Start", 40), ("Select", 43), ("QuickSave", 62), ("QuickLoad", 66)
    ];
    private static readonly string[] ModernActionIds = [
        "moveUp", "moveDown", "moveLeft", "moveRight", "primaryAttack", "interact", "useItem", "secondaryAction", "sprint", "cyclePrev",
        "cycleNext", "callMount", "callCompanion", "inventory", "journal", "map", "pause", "menuConfirm", "menuCancel", "quickSave", "quickLoad"
    ];
    private static readonly Dictionary<string, string> LegacyActionRemap = new(StringComparer.OrdinalIgnoreCase) {
        ["toolAction"] = "primaryAttack", ["interactTalk"] = "interact", ["runCancel"] = "sprint", ["whistleHorse"] = "callMount",
        ["dogWhistle"] = "callCompanion", ["toolPrev"] = "cyclePrev", ["toolNext"] = "cycleNext", ["showMap"] = "map", ["farmMap"] = "map", ["statusMenu"] = "journal"
    };
    private static readonly HashSet<string> KnownCanonicalKeys = new(StringComparer.OrdinalIgnoreCase) {
        "schemaVersion", "appId", "updatedAtUtc", "useGlobalFormatRules", "resolutionScale", "backendId", "aspectRatioMode", "overscanCropPx",
        "isWidescreen16By9", "isHdTexturePackEnabled", "isFastForwardEnabled", "fastForwardMultiplier", "isPgxpEnabled", "isFullscreen",
        "controlMode", "mouseSensitivity", "shouldFastLoadData", "masterVolume", "lastDiscPath", "lastModulePath", "isFpsOverlayEnabled",
        "shouldEnableRuntimeLogs", "frameRateMode", "targetFps", "isVsyncEnabled", "controllerDpadMode", "isometricMoveMode",
        "keyBindings", "inputProfileMode", "modernActionBindings", "modernControllerBindings", "metadataJson"
    };

    /// <summary>Migrates legacy root settings path and upgrades <paramref name="configFilePath"/> atomically inside <paramref name="dataDir"/>.</summary>
    public static SettingsMigrationReport MigrateAllIfNeeded(
        string dataDir, string configFilePath, Action<string>? logInfo = null, Action<string>? logWarn = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(configFilePath);
        string resolvedDataDir = Path.GetFullPath(dataDir), resolvedConfig = Path.GetFullPath(configFilePath);
        AppEnvironment.AssertPathContained(resolvedConfig, resolvedDataDir);
        SettingsMigrationResult pathMig = SettingsMigrationHelper.MigrateForConfigPathIfNeeded(resolvedConfig);
        if (pathMig.Migrated) logInfo?.Invoke($"[SETTINGS_MIGRATED] Copied legacy settings '{pathMig.LegacyPath}' -> '{pathMig.CanonicalPath}'.");

        if (!File.Exists(resolvedConfig)) return new SettingsMigrationReport(false, resolvedConfig, null, Array.Empty<string>());
        List<string> warnings = [];
        byte[] rawBytes = File.ReadAllBytes(resolvedConfig);
        int bomOffset = rawBytes.AsSpan().StartsWith("\xEF\xBB\xBF"u8) ? 3 : 0;
        if (!TryCheckNeedsMigrationUtf8(rawBytes, bomOffset, out bool needsMigration, out string? parseWarn))
        {
            if (parseWarn is not null) { warnings.Add(parseWarn); logWarn?.Invoke(parseWarn); }
            return new SettingsMigrationReport(false, resolvedConfig, null, warnings);
        }
        if (!needsMigration) return new SettingsMigrationReport(pathMig.Migrated, resolvedConfig, null, Array.Empty<string>());

        string rawJson = Encoding.UTF8.GetString(rawBytes.AsSpan(bomOffset));
        if (!TryParseObject(rawJson, "settings.json", out JsonObject? root, out string? domWarn))
        {
            if (domWarn is not null) { warnings.Add(domWarn); logWarn?.Invoke(domWarn); }
            return new SettingsMigrationReport(false, resolvedConfig, null, warnings);
        }

        string backupPath = WriteHistoryBackup(resolvedDataDir, "settings.v1", rawJson);
        WriteFileAtomically(resolvedConfig, BuildCanonical(root!).ToJsonString(WriteOptions));
        logInfo?.Invoke($"[SETTINGS_MIGRATED] Migrated '{resolvedConfig}' -> v{CurrentSchemaVersion} (backup: '{backupPath}').");
        return new SettingsMigrationReport(true, resolvedConfig, backupPath, warnings);
    }

    private static bool TryCheckNeedsMigrationUtf8(byte[] rawBytes, int bomOffset, out bool needsMigration, out string? warning)
    {
        needsMigration = false;
        ReadOnlySpan<byte> utf8 = rawBytes.AsSpan(bomOffset);
        if (IsUtf8WhitespaceOnly(utf8)) { warning = "[SETTINGS_CORRUPT] settings.json is empty."; return false; }
        try
        {
            using JsonDocument doc = JsonDocument.Parse(rawBytes.AsMemory(bomOffset));
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                warning = "[SETTINGS_CORRUPT] settings.json root is not a JSON object.";
                return false;
            }
            needsMigration = NeedsMigrationElement(doc.RootElement);
            warning = null;
            return true;
        }
        catch (JsonException ex)
        {
            warning = $"[SETTINGS_CORRUPT] Failed to parse settings.json: {ex.Message}";
            return false;
        }
    }

    private static bool IsUtf8WhitespaceOnly(ReadOnlySpan<byte> utf8)
    {
        foreach (byte b in utf8)
            if (b is not (byte)' ' and not (byte)'\t' and not (byte)'\r' and not (byte)'\n') return false;
        return true;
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

    private static bool NeedsMigrationElement(JsonElement root)
    {
        foreach (string alias in LegacyAliases)
            if (TryFindElement(root, alias, out _)) return true;
        int schemaVer = TryFindElement(root, "schemaVersion", out JsonElement sv) && sv.ValueKind == JsonValueKind.Number && sv.TryGetInt32(out int svi) ? svi : 0;
        if (schemaVer < CurrentSchemaVersion) return true;
        string? appId = GetTrimmedString(root, "appId");
        if (string.IsNullOrWhiteSpace(appId) || string.Equals(appId, "restation", StringComparison.OrdinalIgnoreCase)) return true;
        if (!TryFindElement(root, "useGlobalFormatRules", out JsonElement ug) || ug.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return true;
        if (TryFindElement(root, "backendId", out _) && !IsExactElementString(root, "backendId", NormalizeBackendId)) return true;
        if (TryFindElement(root, "aspectRatioMode", out _) && !IsExactElementString(root, "aspectRatioMode", s => NormalizeAspectRatioMode(s))) return true;
        if (TryFindElement(root, "isWidescreen16By9", out JsonElement ws) && ws.ValueKind == JsonValueKind.True &&
            !string.Equals(GetTrimmedString(root, "aspectRatioMode"), "horPlus16By9", StringComparison.Ordinal)) return true;
        if (TryFindElement(root, "fastForwardMultiplier", out JsonElement ffEl) && ffEl.ValueKind == JsonValueKind.Number &&
            ffEl.TryGetDouble(out double ff) && double.IsFinite(ff) && (ff < 2.0 || ff > 4.0)) return true;
        if (ElementOverscanNeedsNormalization(root)) return true;
        if (!TryFindElement(root, "inputProfileMode", out _) || !IsExactElementString(root, "frameRateMode", s => NormalizeFrameRateMode(s))) return true;
        if (!IsExactElementString(root, "controllerDpadMode", NativeInputModeIds.NormalizeControllerDpadMode) ||
            !IsExactElementString(root, "isometricMoveMode", NativeInputModeIds.NormalizeIsometricMoveMode)) return true;
        if (ElementMetadataNeedsNormalization(root) ||
            !TryFindElement(root, "keyBindings", out JsonElement kb) ||
            kb.ValueKind != JsonValueKind.Object ||
            !TryFindElement(kb, "bindings", out _)) return true;
        return ElementBindingsMapNeedsMigration(root, "modernActionBindings", false) ||
               ElementBindingsMapNeedsMigration(root, "modernControllerBindings", true);
    }

    private static bool ElementBindingsMapNeedsMigration(JsonElement root, string prop, bool isCtrl)
    {
        if (!TryFindElement(root, prop, out JsonElement map) || map.ValueKind != JsonValueKind.Object) return false;
        foreach (JsonProperty kv in map.EnumerateObject())
        {
            if (ResolveModernActionKey(kv.Name) != kv.Name || kv.Value.ValueKind != JsonValueKind.Array || kv.Value.GetArrayLength() > MaxBindingsPerDevice)
                return true;
            foreach (JsonElement item in kv.Value.EnumerateArray())
                if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out int code) || !IsValidSlotCode(code, isCtrl))
                    return true;
        }
        return false;
    }

    private static JsonObject BuildCanonical(JsonObject root)
    {
        int rawScale = GetInt(root, "resolutionScale") ?? 4, rawFps = GetInt(root, "targetFps") ?? 60;
        string? ctrl = GetString(root, "controlMode"), mode = GetString(root, "frameRateMode"), rawAppId = GetString(root, "appId");
        int? ctrlNum = GetInt(root, "controlMode"), modeNum = GetInt(root, "frameRateMode");
        bool classic = string.Equals(ctrl, "classicTank", StringComparison.OrdinalIgnoreCase) || ctrl == "1" || ctrlNum == 1;
        bool legacyWide = GetBool(root, "isWidescreen16By9") ?? GetBool(root, "widescreen16By9") ?? false;
        string aspectRatioMode = NormalizeAspectRatioMode(GetString(root, "aspectRatioMode"), legacyWide);
        JsonObject metadata = BuildMetadataJson(root);
        var output = new JsonObject
        {
            ["schemaVersion"] = Math.Max(CurrentSchemaVersion, GetInt(root, "schemaVersion") ?? CurrentSchemaVersion),
            ["appId"] = string.IsNullOrWhiteSpace(rawAppId) || string.Equals(rawAppId, "restation", StringComparison.OrdinalIgnoreCase) ? DefaultAppId : rawAppId,
            ["updatedAtUtc"] = GetString(root, "updatedAtUtc") ?? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            ["useGlobalFormatRules"] = GetBool(root, "useGlobalFormatRules") ?? true,
            ["resolutionScale"] = rawScale switch { <= 1 => 1, 2 => 2, <= 4 => 4, _ => 8 },
            ["backendId"] = NormalizeBackendId(GetString(root, "backendId")),
            ["aspectRatioMode"] = aspectRatioMode,
            ["overscanCropPx"] = NormalizeOverscanCrop(root),
            ["isWidescreen16By9"] = string.Equals(aspectRatioMode, "horPlus16By9", StringComparison.Ordinal),
            ["isHdTexturePackEnabled"] = GetBool(root, "isHdTexturePackEnabled") ?? false,
            ["isFastForwardEnabled"] = GetBool(root, "isFastForwardEnabled") ?? false,
            ["fastForwardMultiplier"] = NormalizeFastForwardMultiplier(GetDouble(root, "fastForwardMultiplier")),
            ["isPgxpEnabled"] = GetBool(root, "isPgxpEnabled") ?? GetBool(root, "pgxpEnabled") ?? true,
            ["isFullscreen"] = GetBool(root, "isFullscreen") ?? GetBool(root, "fullscreen") ?? false,
            ["controlMode"] = classic ? "classicTank" : "modernWasdMouse",
            ["mouseSensitivity"] = Math.Clamp(GetDouble(root, "mouseSensitivity") ?? 1.0, 0.1, 10.0),
            ["shouldFastLoadData"] = GetBool(root, "shouldFastLoadData") ?? GetBool(root, "fastLoadEnabled") ?? true,
            ["masterVolume"] = Math.Clamp(GetDouble(root, "masterVolume") ?? 0.85, 0.0, 1.0),
            ["isFpsOverlayEnabled"] = GetBool(root, "isFpsOverlayEnabled") ?? false,
            ["shouldEnableRuntimeLogs"] = GetBool(root, "shouldEnableRuntimeLogs") ?? GetBool(root, "isRuntimeLoggingEnabled") ?? false,
            ["frameRateMode"] = NormalizeFrameRateMode(mode, modeNum),
            ["targetFps"] = rawFps <= 0 ? 0 : Math.Clamp(rawFps, 30, 500),
            ["isVsyncEnabled"] = GetBool(root, "isVsyncEnabled") ?? false,
            ["controllerDpadMode"] = NativeInputModeIds.NormalizeControllerDpadMode(GetString(root, "controllerDpadMode") ?? GetString(metadata, "controllerDpadMode")),
            ["isometricMoveMode"] = NativeInputModeIds.NormalizeIsometricMoveMode(GetString(root, "isometricMoveMode") ?? GetString(metadata, "isometricMoveMode")),
            ["keyBindings"] = MigrateKeyBindingsObject(root, classic),
            ["inputProfileMode"] = NormalizeInputProfileMode(GetString(root, "inputProfileMode"), GetInt(root, "inputProfileMode"))
        };
        if (GetString(root, "lastDiscPath") is { } lastDisc) output["lastDiscPath"] = lastDisc;
        if (GetString(root, "lastModulePath") is { } lastModule) output["lastModulePath"] = lastModule;
        if (MigrateModernBindings(root, "modernActionBindings", false) is { } kbm) output["modernActionBindings"] = kbm;
        if (MigrateModernBindings(root, "modernControllerBindings", true) is { } pad) output["modernControllerBindings"] = pad;
        output["metadataJson"] = metadata;
        foreach ((string k, JsonNode? v) in root)
            if (!KnownCanonicalKeys.Contains(k) && !LegacyAliases.Contains(k, StringComparer.OrdinalIgnoreCase)) output[k] = v?.DeepClone();
        return output;
    }

    private static string NormalizeFrameRateMode(string? raw, int? numeric = null) =>
        string.Equals(raw?.Trim(), "enhanced", StringComparison.OrdinalIgnoreCase) || string.Equals(raw?.Trim(), "unlocked", StringComparison.OrdinalIgnoreCase) || raw?.Trim() == "1" || numeric == 1 ? "enhanced" : "original";

    private static JsonObject BuildMetadataJson(JsonObject root)
    {
        JsonObject? meta = TryFindProperty(root, "metadataJson", out JsonNode? node) && node is JsonObject obj ? obj : null;
        JsonObject preserved = new();
        if (meta is not null)
        {
            foreach ((string key, JsonNode? val) in meta)
            {
                if (string.IsNullOrWhiteSpace(key) || val is null) continue;
                string k = key.Trim();
                if (k.Equals("indoorWidthClampPx", StringComparison.OrdinalIgnoreCase) ||
                    k.Equals("isHudPinned4By3", StringComparison.OrdinalIgnoreCase) ||
                    k.Equals("shouldSuppress480iSmoothing", StringComparison.OrdinalIgnoreCase))
                    continue;
                preserved[k] = k.Equals("controllerDpadMode", StringComparison.OrdinalIgnoreCase)
                    ? NativeInputModeIds.NormalizeControllerDpadMode(GetString(meta, key))
                    : k.Equals("isometricMoveMode", StringComparison.OrdinalIgnoreCase)
                        ? NativeInputModeIds.NormalizeIsometricMoveMode(GetString(meta, key))
                        : val.DeepClone();
            }
        }
        JsonObject sourceMeta = meta ?? new JsonObject();
        preserved["indoorWidthClampPx"] = NormalizeIndoorWidthClampPx(sourceMeta);
        preserved["isHudPinned4By3"] = NormalizeBoolString(sourceMeta, "isHudPinned4By3", true);
        preserved["shouldSuppress480iSmoothing"] = NormalizeBoolString(sourceMeta, "shouldSuppress480iSmoothing", true);
        return preserved;
    }

    private static string NormalizeInputProfileMode(string? raw, int? numeric) => raw?.ToLowerInvariant() switch
    {
        "globalcontroller" or "0" => "globalController", "pergamecontroller" or "1" => "perGameController", "pergamemodern" or "2" => "perGameModern",
        _ => numeric switch { 0 => "globalController", 1 => "perGameController", _ => "perGameModern" }
    };

    private static JsonObject MigrateKeyBindingsObject(JsonObject root, bool classic)
    {
        var result = new JsonObject { ["bindings"] = MigrateKeyBindings(root, classic) };
        if (TryFindProperty(root, "keyBindings", out JsonNode? kb) && kb is JsonObject kbObj &&
            TryFindProperty(kbObj, "controllerBindings", out JsonNode? ctrlNode) && ctrlNode is JsonObject ctrlObj)
        {
            var ctrl = new JsonObject();
            foreach ((string k, JsonNode? v) in ctrlObj)
                if (TryGetInt(v, out int c) && (c == 0 || IsValidSlotCode(c, isCtrl: true))) ctrl[k] = c;
            result["controllerBindings"] = ctrl;
        }
        return result;
    }

    private static JsonObject MigrateKeyBindings(JsonObject root, bool classic)
    {
        JsonObject bindings = new();
        foreach ((string action, int code) in DefaultBindings)
            bindings[action] = classic ? action switch { "DPadUp" => 82, "DPadDown" => 81, "DPadLeft" => 80, "DPadRight" => 79, _ => code } : code;
        if (!TryFindProperty(root, "keyBindings", out JsonNode? kb) || kb is not JsonObject kbObj) return bindings;
        if (TryFindProperty(kbObj, "bindings", out JsonNode? nested) && nested is JsonObject nestedObj)
        {
            foreach ((string k, JsonNode? v) in nestedObj) if (TryGetInt(v, out int c) && (c == 0 || IsValidBindingCode(c))) bindings[k] = c;
            return bindings;
        }
        foreach ((string legacy, string target) in FlatKeyMap)
            if (GetInt(kbObj, legacy) is int code && (code == 0 || IsValidBindingCode(code))) bindings[target] = code;
        return bindings;
    }

    private static JsonObject? MigrateModernBindings(JsonObject root, string propName, bool isCtrl)
    {
        if (!TryFindProperty(root, propName, out JsonNode? node) || node is not JsonObject obj) return null;
        JsonObject migrated = new();
        foreach ((string rawKey, JsonNode? rawVal) in obj)
        {
            if (string.IsNullOrWhiteSpace(rawKey)) continue;
            string key = ResolveModernActionKey(rawKey);
            bool hasExisting = migrated.TryGetPropertyValue(key, out JsonNode? existingNode) && existingNode is JsonArray;
            if (!hasExisting && rawVal is not JsonArray && !TryGetInt(rawVal, out _) && rawVal is not null) continue;
            List<int> slots = new(MaxBindingsPerDevice);
            if (hasExisting) CollectValidCodes(existingNode, slots, isCtrl);
            CollectValidCodes(rawVal, slots, isCtrl);
            JsonArray arr = new();
            foreach (int code in slots) arr.Add(JsonValue.Create(code));
            migrated[key] = arr;
        }
        return migrated;
    }

    private static void CollectValidCodes(JsonNode? source, List<int> dest, bool isCtrl)
    {
        if (TryGetInt(source, out int scalar)) { if (IsValidSlotCode(scalar, isCtrl) && !dest.Contains(scalar) && dest.Count < MaxBindingsPerDevice) dest.Add(scalar); return; }
        if (source is not JsonArray arr) return;
        foreach (JsonNode? entry in arr) if (TryGetInt(entry, out int code) && IsValidSlotCode(code, isCtrl) && !dest.Contains(code) && dest.Count < MaxBindingsPerDevice) dest.Add(code);
    }

    private static string ResolveModernActionKey(string key)
    {
        if (LegacyActionRemap.TryGetValue(key, out string? remapped)) return remapped;
        foreach (string id in ModernActionIds)
            if (id.Equals(key, StringComparison.OrdinalIgnoreCase)) return id;
        return key;
    }
    private static bool IsValidSlotCode(int c, bool isCtrl) => isCtrl ? c is >= 2001 and <= 2032 : IsValidBindingCode(c);
    private static bool IsValidBindingCode(int c) => c is >= 4 and <= 511 || c is >= 1001 and <= 1007;

    internal static string WriteHistoryBackup(string resolvedDataDir, string prefix, string rawContent)
    {
        string historyDir = Path.Combine(resolvedDataDir, "config_history");
        AppEnvironment.AssertPathContained(historyDir, resolvedDataDir);
        Directory.CreateDirectory(historyDir);
        string stamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ", CultureInfo.InvariantCulture);
        string backupPath = Path.Combine(historyDir, $"{prefix}.{stamp}.bak.json");
        for (int n = 1; File.Exists(backupPath); n++) backupPath = Path.Combine(historyDir, $"{prefix}.{stamp}.{n}.bak.json");
        AppEnvironment.AssertPathContained(backupPath, historyDir);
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
        foreach ((string key, JsonNode? val) in obj) if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) { value = val; return true; }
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
