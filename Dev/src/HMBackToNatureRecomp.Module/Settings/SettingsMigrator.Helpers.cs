// @module: HMBackToNatureRecomp.Module.Settings.SettingsMigrator.Helpers
// @purpose: Backend, aspect ratio, overscan, fast-forward, and metadataJson module-key normalization helpers for SettingsMigrator.
// @depends-on: System, System.Globalization, System.Text.Json.Nodes, reStation.Contracts
// @exports: SettingsMigrator (partial)

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using reStation.Contracts;
using reStation.Core;

#if HMBTN_LAUNCHER_INTERNAL
namespace HMBackToNatureRecomp.Launcher.Settings;
#else
namespace HMBackToNatureRecomp.Module.Settings;
#endif

#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
static partial class SettingsMigrator
{
    internal const string DefaultIndoorWidthClampPx = "320";
    internal const int MinIndoorWidthClampPx = 256;
    internal const int MaxIndoorWidthClampPx = 640;

    internal static string NormalizeBackendId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return PsxRenderBackendIds.OpenGl;
        ReadOnlySpan<char> s = raw.AsSpan().Trim();
        if (s.Equals(PsxRenderBackendIds.OpenGl, StringComparison.OrdinalIgnoreCase) || s.Equals("gl", StringComparison.OrdinalIgnoreCase))
            return PsxRenderBackendIds.OpenGl;
        if (s.Equals(PsxRenderBackendIds.Vulkan, StringComparison.OrdinalIgnoreCase))
            return PsxRenderBackendIds.Vulkan;
        if (s.Equals(PsxRenderBackendIds.ParallelCpu, StringComparison.OrdinalIgnoreCase) ||
            s.Equals("parallel-cpu", StringComparison.OrdinalIgnoreCase) ||
            s.Equals("parallel_cpu", StringComparison.OrdinalIgnoreCase))
            return PsxRenderBackendIds.ParallelCpu;
        if (s.Equals(PsxRenderBackendIds.Software, StringComparison.OrdinalIgnoreCase))
            return PsxRenderBackendIds.Software;
        return PsxRenderBackendIds.OpenGl;
    }

    internal static string NormalizeAspectRatioMode(string? raw, bool legacyWidescreen = false)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return legacyWidescreen ? "horPlus16By9" : "nativePar";
        ReadOnlySpan<char> s = raw.AsSpan().Trim();
        if (s.Equals("fourByThree", StringComparison.OrdinalIgnoreCase) || s.Equals("4:3", StringComparison.Ordinal) || s.Equals("4x3", StringComparison.OrdinalIgnoreCase))
            return "fourByThree";
        if (s.Equals("squareInteger", StringComparison.OrdinalIgnoreCase) || s.Equals("integer", StringComparison.OrdinalIgnoreCase) || s.Equals("1:1", StringComparison.Ordinal))
            return "squareInteger";
        if (s.Equals("nativeFit", StringComparison.OrdinalIgnoreCase) || s.Equals("fit", StringComparison.OrdinalIgnoreCase))
            return "nativeFit";
        if (s.Equals("horPlus16By9", StringComparison.OrdinalIgnoreCase) || s.Equals("16:9", StringComparison.Ordinal) || s.Equals("widescreen", StringComparison.OrdinalIgnoreCase))
            return "horPlus16By9";
        if (s.Equals("horPlus21By9", StringComparison.OrdinalIgnoreCase) || s.Equals("21:9", StringComparison.Ordinal) || s.Equals("ultrawide", StringComparison.OrdinalIgnoreCase))
            return "horPlus21By9";
        return "nativePar";
    }

    internal static double NormalizeFastForwardMultiplier(double? raw)
        => raw is { } val && double.IsFinite(val) ? Math.Clamp(val, 2.0, 4.0) : 2.0;

    internal static JsonObject NormalizeOverscanCrop(JsonObject root)
    {
        if (!TryFindProperty(root, "overscanCropPx", out JsonNode? node) || node is not JsonObject crop)
            return new JsonObject { ["top"] = 0, ["bottom"] = 0, ["left"] = 0, ["right"] = 0 };

        return new JsonObject
        {
            ["top"] = Math.Clamp(GetInt(crop, "top") ?? 0, 0, 64),
            ["bottom"] = Math.Clamp(GetInt(crop, "bottom") ?? 0, 0, 64),
            ["left"] = Math.Clamp(GetInt(crop, "left") ?? 0, 0, 64),
            ["right"] = Math.Clamp(GetInt(crop, "right") ?? 0, 0, 64)
        };
    }

    internal static string NormalizeIndoorWidthClampPx(JsonObject? meta)
    {
        if (meta is not null && TryFindProperty(meta, "indoorWidthClampPx", out JsonNode? node) && node is JsonValue v)
        {
            if (v.TryGetValue(out int num))
                return Math.Clamp(num, MinIndoorWidthClampPx, MaxIndoorWidthClampPx).ToString(CultureInfo.InvariantCulture);
            if (v.TryGetValue(out string? s) && int.TryParse(s.AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                return Math.Clamp(parsed, MinIndoorWidthClampPx, MaxIndoorWidthClampPx).ToString(CultureInfo.InvariantCulture);
        }
        return DefaultIndoorWidthClampPx;
    }

    internal static string NormalizeBoolString(JsonObject? meta, string key, bool defaultValue)
    {
        if (meta is not null && TryFindProperty(meta, key, out JsonNode? node) && node is JsonValue v)
        {
            if (v.TryGetValue(out bool b)) return b ? "true" : "false";
            if (v.TryGetValue(out int n)) return n != 0 ? "true" : "false";
            if (v.TryGetValue(out string? s))
            {
                ReadOnlySpan<char> t = s.AsSpan().Trim();
                if (t.Equals("true", StringComparison.OrdinalIgnoreCase) || t.Equals("on", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("yes", StringComparison.OrdinalIgnoreCase) || t.Equals("1", StringComparison.Ordinal))
                    return "true";
                if (t.Equals("false", StringComparison.OrdinalIgnoreCase) || t.Equals("off", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("no", StringComparison.OrdinalIgnoreCase) || t.Equals("0", StringComparison.Ordinal))
                    return "false";
            }
        }
        return defaultValue ? "true" : "false";
    }

    internal static string NormalizePadPortType(string? raw, string defaultValue) =>
        string.IsNullOrWhiteSpace(raw) ? defaultValue : PsxPadTypes.Normalize(raw);

    internal static string NormalizePercentString(JsonObject? meta, string key, int min, int max, int defaultValue)
    {
        if (meta is not null && TryFindProperty(meta, key, out JsonNode? node) && node is JsonValue v)
        {
            if (v.TryGetValue(out int num))
                return Math.Clamp(num, min, max).ToString(CultureInfo.InvariantCulture);
            if (v.TryGetValue(out double d) && double.IsFinite(d))
                return Math.Clamp((int)Math.Round(d), min, max).ToString(CultureInfo.InvariantCulture);
            if (v.TryGetValue(out string? s) && double.TryParse(s.AsSpan().Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed))
                return Math.Clamp((int)Math.Round(parsed), min, max).ToString(CultureInfo.InvariantCulture);
        }
        return defaultValue.ToString(CultureInfo.InvariantCulture);
    }

    internal static bool NeedsMigrationElement(JsonElement root)
    {
        JsonElement schemaEl = default, appIdEl = default, ugEl = default, wsEl = default, aspectEl = default;
        JsonElement ffEl = default, overscanEl = default, kbEl = default, metaEl = default, modernKbmEl = default, modernPadEl = default;
        bool hasSchema = false, hasAppId = false, hasUg = false, hasWs = false, hasAspect = false;
        bool hasInputProfile = false, hasFrameRate = false, hasDpadMode = false, hasIsoMode = false;
        bool hasFf = false, hasOverscan = false, hasKb = false, hasMeta = false, hasModernKbm = false, hasModernPad = false;

        foreach (JsonProperty p in root.EnumerateObject())
        {
            if (p.NameEquals("schemaVersion"u8)) { schemaEl = p.Value; hasSchema = true; }
            else if (p.NameEquals("appId"u8)) { appIdEl = p.Value; hasAppId = true; }
            else if (p.NameEquals("useGlobalFormatRules"u8)) { ugEl = p.Value; hasUg = true; }
            else if (p.NameEquals("backendId"u8)) { if (!IsExactBackendId(p.Value)) return true; }
            else if (p.NameEquals("aspectRatioMode"u8)) { aspectEl = p.Value; hasAspect = true; if (!IsExactAspectRatio(p.Value)) return true; }
            else if (p.NameEquals("isWidescreen16By9"u8)) { wsEl = p.Value; hasWs = true; }
            else if (p.NameEquals("fastForwardMultiplier"u8)) { ffEl = p.Value; hasFf = true; }
            else if (p.NameEquals("overscanCropPx"u8)) { overscanEl = p.Value; hasOverscan = true; }
            else if (p.NameEquals("inputProfileMode"u8)) { hasInputProfile = true; }
            else if (p.NameEquals("frameRateMode"u8)) { hasFrameRate = true; if (!IsExactFrameRateMode(p.Value)) return true; }
            else if (p.NameEquals("controllerDpadMode"u8)) { hasDpadMode = true; if (!IsExactDpadMode(p.Value)) return true; }
            else if (p.NameEquals("isometricMoveMode"u8)) { hasIsoMode = true; if (!IsExactIsoMode(p.Value)) return true; }
            else if (p.NameEquals("cddaVolume"u8)) { if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDouble(out double cv) && double.IsFinite(cv) && (cv < 0.0 || cv > 1.0)) return true; }
            else if (p.NameEquals("padPort1Type"u8)) { if (!IsExactPadPort1(p.Value)) return true; }
            else if (p.NameEquals("padPort2Type"u8)) { if (!IsExactPadPort2(p.Value)) return true; }
            else if (p.NameEquals("metadataJson"u8)) { metaEl = p.Value; hasMeta = true; }
            else if (p.NameEquals("keyBindings"u8)) { kbEl = p.Value; hasKb = true; }
            else if (p.NameEquals("modernActionBindings"u8)) { modernKbmEl = p.Value; hasModernKbm = true; }
            else if (p.NameEquals("modernControllerBindings"u8)) { modernPadEl = p.Value; hasModernPad = true; }
            else if (IsKnownPassthroughExactKey(p)) { }
            else
            {
                string n = p.Name;
                if (LegacyAliasSet.Contains(n)) return true;
                if (n.Equals("schemaVersion", StringComparison.OrdinalIgnoreCase)) { schemaEl = p.Value; hasSchema = true; }
                else if (n.Equals("appId", StringComparison.OrdinalIgnoreCase)) { appIdEl = p.Value; hasAppId = true; }
                else if (n.Equals("useGlobalFormatRules", StringComparison.OrdinalIgnoreCase)) { ugEl = p.Value; hasUg = true; }
                else if (n.Equals("backendId", StringComparison.OrdinalIgnoreCase)) { if (!IsExactElementString(p.Value, NormalizeBackendId)) return true; }
                else if (n.Equals("aspectRatioMode", StringComparison.OrdinalIgnoreCase)) { aspectEl = p.Value; hasAspect = true; if (!IsExactElementString(p.Value, s => NormalizeAspectRatioMode(s))) return true; }
                else if (n.Equals("isWidescreen16By9", StringComparison.OrdinalIgnoreCase)) { wsEl = p.Value; hasWs = true; }
                else if (n.Equals("fastForwardMultiplier", StringComparison.OrdinalIgnoreCase)) { ffEl = p.Value; hasFf = true; }
                else if (n.Equals("overscanCropPx", StringComparison.OrdinalIgnoreCase)) { overscanEl = p.Value; hasOverscan = true; }
                else if (n.Equals("inputProfileMode", StringComparison.OrdinalIgnoreCase)) { hasInputProfile = true; }
                else if (n.Equals("frameRateMode", StringComparison.OrdinalIgnoreCase)) { hasFrameRate = true; if (!IsExactElementString(p.Value, s => NormalizeFrameRateMode(s))) return true; }
                else if (n.Equals("controllerDpadMode", StringComparison.OrdinalIgnoreCase)) { hasDpadMode = true; if (!IsExactElementString(p.Value, NativeInputModeIds.NormalizeControllerDpadMode)) return true; }
                else if (n.Equals("isometricMoveMode", StringComparison.OrdinalIgnoreCase)) { hasIsoMode = true; if (!IsExactElementString(p.Value, NativeInputModeIds.NormalizeIsometricMoveMode)) return true; }
                else if (n.Equals("cddaVolume", StringComparison.OrdinalIgnoreCase)) { if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDouble(out double cv) && double.IsFinite(cv) && (cv < 0.0 || cv > 1.0)) return true; }
                else if (n.Equals("padPort1Type", StringComparison.OrdinalIgnoreCase)) { if (!IsExactElementString(p.Value, s => NormalizePadPortType(s, PsxPadTypes.AnalogDualStick))) return true; }
                else if (n.Equals("padPort2Type", StringComparison.OrdinalIgnoreCase)) { if (!IsExactElementString(p.Value, s => NormalizePadPortType(s, PsxPadTypes.None))) return true; }
                else if (n.Equals("metadataJson", StringComparison.OrdinalIgnoreCase)) { metaEl = p.Value; hasMeta = true; }
                else if (n.Equals("keyBindings", StringComparison.OrdinalIgnoreCase)) { kbEl = p.Value; hasKb = true; }
                else if (n.Equals("modernActionBindings", StringComparison.OrdinalIgnoreCase)) { modernKbmEl = p.Value; hasModernKbm = true; }
                else if (n.Equals("modernControllerBindings", StringComparison.OrdinalIgnoreCase)) { modernPadEl = p.Value; hasModernPad = true; }
            }
        }

        if (!hasSchema || schemaEl.ValueKind != JsonValueKind.Number || !schemaEl.TryGetInt32(out int svi) || svi < CurrentSchemaVersion) return true;
        string? appId = hasAppId && appIdEl.ValueKind == JsonValueKind.String ? TrimToNull(appIdEl.GetString()) : null;
        if (appId is null || string.Equals(appId, "restation", StringComparison.OrdinalIgnoreCase)) return true;
        if (!hasUg || ugEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return true;
        if (hasWs && wsEl.ValueKind == JsonValueKind.True &&
            !(hasAspect && aspectEl.ValueKind == JsonValueKind.String && aspectEl.ValueEquals("horPlus16By9"u8)))
        {
            string? aspectStr = hasAspect && aspectEl.ValueKind == JsonValueKind.String ? TrimToNull(aspectEl.GetString()) : null;
            if (!string.Equals(aspectStr, "horPlus16By9", StringComparison.Ordinal)) return true;
        }
        if (hasFf && ffEl.ValueKind == JsonValueKind.Number && ffEl.TryGetDouble(out double ff) && double.IsFinite(ff) && (ff < 2.0 || ff > 4.0)) return true;
        if (hasOverscan && ElementOverscanNeedsNormalization(overscanEl)) return true;
        if (!hasInputProfile || !hasFrameRate || !hasDpadMode || !hasIsoMode) return true;
        if (hasMeta && ElementMetadataNeedsNormalization(metaEl)) return true;
        if (!hasKb || kbEl.ValueKind != JsonValueKind.Object || !TryFindElement(kbEl, "bindings", out _)) return true;
        if (hasModernKbm && ElementBindingsMapNeedsMigration(modernKbmEl, false)) return true;
        return hasModernPad && ElementBindingsMapNeedsMigration(modernPadEl, true);
    }

    private static bool IsKnownPassthroughExactKey(JsonProperty p) =>
        p.NameEquals("updatedAtUtc"u8) || p.NameEquals("resolutionScale"u8) || p.NameEquals("isHdTexturePackEnabled"u8) ||
        p.NameEquals("isFastForwardEnabled"u8) || p.NameEquals("isPgxpEnabled"u8) || p.NameEquals("isFullscreen"u8) ||
        p.NameEquals("controlMode"u8) || p.NameEquals("mouseSensitivity"u8) || p.NameEquals("shouldFastLoadData"u8) ||
        p.NameEquals("masterVolume"u8) || p.NameEquals("isRumbleEnabled"u8) || p.NameEquals("isFpsOverlayEnabled"u8) ||
        p.NameEquals("shouldEnableRuntimeLogs"u8) || p.NameEquals("targetFps"u8) || p.NameEquals("isVsyncEnabled"u8) ||
        p.NameEquals("lastDiscPath"u8) || p.NameEquals("lastModulePath"u8);

    private static string? TrimToNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    internal static bool TryFindElement(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.TryGetProperty(name, out value)) return true;
        foreach (JsonProperty prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    internal static bool IsExactElementString(JsonElement el, Func<string?, string> normalizer)
        => el.ValueKind == JsonValueKind.String && string.Equals(el.GetString(), normalizer(el.GetString()), StringComparison.Ordinal);

    internal static bool ElementOverscanNeedsNormalization(JsonElement crop)
    {
        if (crop.ValueKind != JsonValueKind.Object) return true;
        int seenMask = 0;
        foreach (JsonProperty p in crop.EnumerateObject())
        {
            int bit = p.NameEquals("top"u8) ? 1 : p.NameEquals("bottom"u8) ? 2 : p.NameEquals("left"u8) ? 4 : p.NameEquals("right"u8) ? 8 : 0;
            if (bit == 0)
            {
                string n = p.Name;
                bit = n.Equals("top", StringComparison.OrdinalIgnoreCase) ? 1 : n.Equals("bottom", StringComparison.OrdinalIgnoreCase) ? 2 :
                      n.Equals("left", StringComparison.OrdinalIgnoreCase) ? 4 : n.Equals("right", StringComparison.OrdinalIgnoreCase) ? 8 : 0;
            }
            if (bit != 0)
            {
                if (p.Value.ValueKind != JsonValueKind.Number || !p.Value.TryGetInt32(out int i) || i < 0 || i > 64) return true;
                seenMask |= bit;
            }
        }
        return seenMask != 0b1111;
    }

    internal static bool ElementMetadataNeedsNormalization(JsonElement meta)
    {
        if (meta.ValueKind != JsonValueKind.Object) return false;
        foreach (JsonProperty p in meta.EnumerateObject())
        {
            if (p.NameEquals("controllerDpadMode"u8)) { if (!IsExactElementString(p.Value, NativeInputModeIds.NormalizeControllerDpadMode)) return true; }
            else if (p.NameEquals("isometricMoveMode"u8)) { if (!IsExactElementString(p.Value, NativeInputModeIds.NormalizeIsometricMoveMode)) return true; }
            else if (p.NameEquals("indoorWidthClampPx"u8)) { if (!IsExactIntStringValue(p.Value, MinIndoorWidthClampPx, MaxIndoorWidthClampPx)) return true; }
            else if (p.NameEquals("isHudPinned4By3"u8) || p.NameEquals("shouldSuppress480iSmoothing"u8)) { if (!IsExactBoolStringValue(p.Value)) return true; }
            else if (p.NameEquals("stickDeadzoneInnerPercent"u8)) { if (!IsExactIntStringValue(p.Value, 5, 50)) return true; }
            else if (p.NameEquals("stickDeadzoneOuterPercent"u8)) { if (!IsExactIntStringValue(p.Value, 60, 100)) return true; }
            else
            {
                string n = p.Name;
                if (n.Equals("controllerDpadMode", StringComparison.OrdinalIgnoreCase)) { if (!IsExactElementString(p.Value, NativeInputModeIds.NormalizeControllerDpadMode)) return true; }
                else if (n.Equals("isometricMoveMode", StringComparison.OrdinalIgnoreCase)) { if (!IsExactElementString(p.Value, NativeInputModeIds.NormalizeIsometricMoveMode)) return true; }
                else if (n.Equals("indoorWidthClampPx", StringComparison.OrdinalIgnoreCase)) { if (!IsExactIntStringValue(p.Value, MinIndoorWidthClampPx, MaxIndoorWidthClampPx)) return true; }
                else if (n.Equals("isHudPinned4By3", StringComparison.OrdinalIgnoreCase) || n.Equals("shouldSuppress480iSmoothing", StringComparison.OrdinalIgnoreCase)) { if (!IsExactBoolStringValue(p.Value)) return true; }
                else if (n.Equals("stickDeadzoneInnerPercent", StringComparison.OrdinalIgnoreCase)) { if (!IsExactIntStringValue(p.Value, 5, 50)) return true; }
                else if (n.Equals("stickDeadzoneOuterPercent", StringComparison.OrdinalIgnoreCase)) { if (!IsExactIntStringValue(p.Value, 60, 100)) return true; }
            }
        }
        return false;
    }

    private static bool IsExactIntStringValue(JsonElement el, int min, int max)
    {
        if (el.ValueKind != JsonValueKind.String) return false;
        string? raw = el.GetString();
        if (!int.TryParse(raw.AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int num)) return false;
        Span<char> buf = stackalloc char[16];
        return Math.Clamp(num, min, max).TryFormat(buf, out int written, provider: CultureInfo.InvariantCulture) &&
               raw.AsSpan().SequenceEqual(buf[..written]);
    }

    private static bool IsExactBackendId(JsonElement el) =>
        el.ValueKind == JsonValueKind.String &&
        (el.ValueEquals("openGl"u8) || el.ValueEquals("vulkan"u8) || el.ValueEquals("parallelCpu"u8) || el.ValueEquals("software"u8) ||
         IsExactElementString(el, NormalizeBackendId));

    private static bool IsExactAspectRatio(JsonElement el) =>
        el.ValueKind == JsonValueKind.String &&
        (el.ValueEquals("nativePar"u8) || el.ValueEquals("horPlus16By9"u8) || el.ValueEquals("fourByThree"u8) ||
         el.ValueEquals("squareInteger"u8) || el.ValueEquals("nativeFit"u8) || el.ValueEquals("horPlus21By9"u8) ||
         IsExactElementString(el, s => NormalizeAspectRatioMode(s)));

    private static bool IsExactFrameRateMode(JsonElement el) =>
        el.ValueKind == JsonValueKind.String &&
        (el.ValueEquals("original"u8) || el.ValueEquals("enhanced"u8) || IsExactElementString(el, s => NormalizeFrameRateMode(s)));

    private static bool IsExactDpadMode(JsonElement el) =>
        el.ValueKind == JsonValueKind.String &&
        (el.ValueEquals("quickActions"u8) || el.ValueEquals("dpadWalkStickRun"u8) || el.ValueEquals("stickWalkDpadRun"u8) ||
         IsExactElementString(el, NativeInputModeIds.NormalizeControllerDpadMode));

    private static bool IsExactIsoMode(JsonElement el) =>
        el.ValueKind == JsonValueKind.String &&
        (el.ValueEquals("cropGrid"u8) || el.ValueEquals("screenSpace"u8) ||
         IsExactElementString(el, NativeInputModeIds.NormalizeIsometricMoveMode));

    private static bool IsExactPadPort1(JsonElement el) =>
        el.ValueKind == JsonValueKind.String &&
        (el.ValueEquals("analogDualStick"u8) || IsExactElementString(el, s => NormalizePadPortType(s, PsxPadTypes.AnalogDualStick)));

    private static bool IsExactPadPort2(JsonElement el) =>
        el.ValueKind == JsonValueKind.String &&
        (el.ValueEquals("none"u8) || IsExactElementString(el, s => NormalizePadPortType(s, PsxPadTypes.None)));

    private static bool ElementBindingsMapNeedsMigration(JsonElement map, bool isCtrl)
    {
        if (map.ValueKind != JsonValueKind.Object) return false;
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

    private static bool IsExactBoolStringValue(JsonElement el) =>
        el.ValueKind == JsonValueKind.String && (el.ValueEquals("true"u8) || el.ValueEquals("false"u8));
}
