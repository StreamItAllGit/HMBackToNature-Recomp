// @module: HMBackToNatureRecomp.Module.Settings.SettingsMigrator.Helpers
// @purpose: Backend, aspect ratio, overscan, fast-forward, and metadataJson module-key normalization helpers for SettingsMigrator.
// @depends-on: System, System.Globalization, System.Text.Json.Nodes, reStation.Contracts
// @exports: SettingsMigrator (partial)

using System.Globalization;
using System.Text.Json.Nodes;
using reStation.Contracts;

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
    private static readonly string[] OverscanEdges = ["top", "bottom", "left", "right"];

    internal static string NormalizeBackendId(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "gl" or PsxRenderBackendIds.OpenGl => PsxRenderBackendIds.OpenGl,
        PsxRenderBackendIds.Vulkan => PsxRenderBackendIds.Vulkan,
        "parallelcpu" or "parallel-cpu" or "parallel_cpu" => PsxRenderBackendIds.ParallelCpu,
        PsxRenderBackendIds.Software => PsxRenderBackendIds.Software,
        _ => PsxRenderBackendIds.OpenGl
    };

    internal static string NormalizeAspectRatioMode(string? raw, bool legacyWidescreen = false)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return legacyWidescreen ? "horPlus16By9" : "nativePar";

        return raw.Trim().ToLowerInvariant() switch
        {
            "fourbythree" or "4:3" or "4x3" => "fourByThree",
            "squareinteger" or "integer" or "1:1" => "squareInteger",
            "nativefit" or "fit" => "nativeFit",
            "horplus16by9" or "16:9" or "widescreen" => "horPlus16By9",
            "horplus21by9" or "21:9" or "ultrawide" => "horPlus21By9",
            _ => "nativePar"
        };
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

    internal static string NormalizeIndoorWidthClampPx(JsonObject meta)
    {
        if (TryFindProperty(meta, "indoorWidthClampPx", out JsonNode? node) && node is JsonValue v)
        {
            if (v.TryGetValue(out int num))
                return Math.Clamp(num, MinIndoorWidthClampPx, MaxIndoorWidthClampPx).ToString(CultureInfo.InvariantCulture);
            if (v.TryGetValue(out string? s) && int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                return Math.Clamp(parsed, MinIndoorWidthClampPx, MaxIndoorWidthClampPx).ToString(CultureInfo.InvariantCulture);
        }

        return DefaultIndoorWidthClampPx;
    }

    internal static string NormalizeBoolString(JsonObject meta, string key, bool defaultValue)
    {
        if (TryFindProperty(meta, key, out JsonNode? node) && node is JsonValue v)
        {
            if (v.TryGetValue(out bool b))
                return b ? "true" : "false";
            if (v.TryGetValue(out int n))
                return n != 0 ? "true" : "false";
            if (v.TryGetValue(out string? s))
            {
                string trimmed = s?.Trim().ToLowerInvariant() ?? string.Empty;
                if (trimmed is "true" or "on" or "yes" or "1") return "true";
                if (trimmed is "false" or "off" or "no" or "0") return "false";
            }
        }

        return defaultValue ? "true" : "false";
    }

    internal static bool TryFindElement(System.Text.Json.JsonElement obj, string name, out System.Text.Json.JsonElement value)
    {
        if (obj.TryGetProperty(name, out value)) return true;
        foreach (System.Text.Json.JsonProperty prop in obj.EnumerateObject())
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

    internal static string? GetTrimmedString(System.Text.Json.JsonElement obj, string name)
    {
        if (!TryFindElement(obj, name, out System.Text.Json.JsonElement el) || el.ValueKind != System.Text.Json.JsonValueKind.String)
            return null;
        string? s = el.GetString();
        return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }

    internal static bool IsExactElementString(System.Text.Json.JsonElement obj, string prop, Func<string?, string> normalizer)
        => TryFindElement(obj, prop, out System.Text.Json.JsonElement el) &&
           el.ValueKind == System.Text.Json.JsonValueKind.String &&
           string.Equals(el.GetString(), normalizer(el.GetString()), StringComparison.Ordinal);

    internal static bool ElementOverscanNeedsNormalization(System.Text.Json.JsonElement root)
    {
        if (!TryFindElement(root, "overscanCropPx", out System.Text.Json.JsonElement crop)) return false;
        if (crop.ValueKind != System.Text.Json.JsonValueKind.Object) return true;
        foreach (string edge in OverscanEdges)
        {
            if (!TryFindElement(crop, edge, out System.Text.Json.JsonElement val) ||
                val.ValueKind != System.Text.Json.JsonValueKind.Number ||
                !val.TryGetInt32(out int i) || i < 0 || i > 64)
                return true;
        }
        return false;
    }

    internal static bool ElementMetadataNeedsNormalization(System.Text.Json.JsonElement root)
    {
        if (!TryFindElement(root, "metadataJson", out System.Text.Json.JsonElement meta) ||
            meta.ValueKind != System.Text.Json.JsonValueKind.Object)
            return false;
        if (TryFindElement(meta, "controllerDpadMode", out _) &&
            !IsExactElementString(meta, "controllerDpadMode", NativeInputModeIds.NormalizeControllerDpadMode))
            return true;
        if (TryFindElement(meta, "isometricMoveMode", out _) &&
            !IsExactElementString(meta, "isometricMoveMode", NativeInputModeIds.NormalizeIsometricMoveMode))
            return true;
        if (TryFindElement(meta, "indoorWidthClampPx", out System.Text.Json.JsonElement clampEl))
        {
            if (clampEl.ValueKind != System.Text.Json.JsonValueKind.String) return true;
            string? raw = clampEl.GetString();
            if (!int.TryParse(raw.AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int num)) return true;
            string canonical = Math.Clamp(num, MinIndoorWidthClampPx, MaxIndoorWidthClampPx).ToString(CultureInfo.InvariantCulture);
            if (!string.Equals(raw, canonical, StringComparison.Ordinal)) return true;
        }
        if (!IsAbsentOrExactBoolString(meta, "isHudPinned4By3")) return true;
        if (!IsAbsentOrExactBoolString(meta, "shouldSuppress480iSmoothing")) return true;
        return false;
    }

    private static bool IsAbsentOrExactBoolString(System.Text.Json.JsonElement meta, string key)
    {
        if (!TryFindElement(meta, key, out System.Text.Json.JsonElement el)) return true;
        return el.ValueKind == System.Text.Json.JsonValueKind.String &&
               el.GetString() is "true" or "false";
    }
}
