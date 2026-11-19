// @module: HMBackToNatureRecomp.Module.Manifests.DiscManifestMigrator
// @purpose: Clean-room disc_manifest.json migrator normalizing data/rom preload paths and verifying SLUS-01115 metadata without retail hashes.
// @depends-on: System, System.Globalization, System.IO, System.Text.Json.Nodes, Foundation.Core
// @exports: DiscManifestMigrationResult, DiscManifestMigrator

using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using Foundation.Core;

#if HMBTN_LAUNCHER_INTERNAL
using HMBackToNatureRecomp.Launcher.Settings;
namespace HMBackToNatureRecomp.Launcher.Manifests;
#else
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Settings;
namespace HMBackToNatureRecomp.Module.Manifests;
#endif

/// <summary>Summary returned by <see cref="DiscManifestMigrator.MigrateIfNeeded"/>.</summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
sealed record DiscManifestMigrationResult(bool Migrated, string ManifestPath, int NormalizedPathCount, IReadOnlyList<string> Warnings);

/// <summary>
/// Migrates legacy <c>gamedata\disc_manifest.json</c> files, normalizes <c>data/rom</c> preload and ISO relative paths,
/// and validates <c>SLUS-01115</c> disc metadata without embedding retail file hashes.
/// </summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
static class DiscManifestMigrator
{
#if HMBTN_LAUNCHER_INTERNAL
    private const string DefaultModuleId = "meadowvalley-backtoearth-slateone-04";
    private const string DefaultSerialNumber = "SLUS-01115";
    private const string DefaultPreloadRomDir = "data/rom";
#else
    private const string DefaultModuleId = Slus01115ModuleConstants.ModuleId;
    private const string DefaultSerialNumber = Slus01115ModuleConstants.SerialNumber;
    private const string DefaultPreloadRomDir = Slus01115ModuleConstants.PreloadRomDir;
#endif
    private const string LegacyModuleId = "hmbacktonature-recomp";
    private static readonly string[] ImageExtensions = [".cue", ".chd", ".iso", ".bin", ".img"];
    private static readonly HashSet<string> KnownRootKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "schemaVersion", "moduleId", "serialNumber", "productCode", "volumeId",
        "primaryImagePath", "cueSheetPath", "verifiedAtUtc", "ingestedAtUtc", "preloadRomDir", "files"
    };

    /// <summary>Normalizes a relative <c>data/rom</c> or disc entry path and fails closed on root/traversal escapes.</summary>
    public static string NormalizePreloadRelativePath(string rawPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawPath);
        string trimmed = rawPath.Trim().Replace('\\', '/');
        bool hasDrive = trimmed.Length >= 2 && char.IsLetter(trimmed[0]) && trimmed[1] == ':';
        if (hasDrive || trimmed.StartsWith("//", StringComparison.Ordinal) || Path.IsPathFullyQualified(rawPath.Trim()))
            throw new InvalidOperationException($"Fail-Closed Containment Violation: path '{rawPath}' must be relative.");
        while (trimmed.StartsWith("./", StringComparison.Ordinal) || trimmed.StartsWith('/'))
            trimmed = trimmed.StartsWith("./", StringComparison.Ordinal) ? trimmed[2..] : trimmed[1..];
        trimmed = trimmed.Trim('/');
        int semi = trimmed.IndexOf(';');
        if (semi >= 0) trimmed = trimmed[..semi];
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Split('/').Any(seg => seg is ".."))
            throw new InvalidOperationException($"Fail-Closed Containment Violation: invalid relative path '{rawPath}'.");
        return trimmed;
    }

    /// <summary>Resolves the contained preload ROM directory (<c>data/rom</c>) under <paramref name="dataDir"/>.</summary>
    public static string ResolveContainedPreloadRomDir(string dataDir, string? preloadRelativeDir = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDir);
        string resolvedDataDir = Path.GetFullPath(dataDir);
        string rel = NormalizePreloadRelativePath(string.IsNullOrWhiteSpace(preloadRelativeDir) ? DefaultPreloadRomDir : preloadRelativeDir);
        return ResolveUnderDataDir(resolvedDataDir, rel);
    }

    private static string ResolveUnderDataDir(string resolvedDataDir, string normalizedRelative)
    {
        string rel = normalizedRelative;
        if (string.Equals(Path.GetFileName(resolvedDataDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "data", StringComparison.OrdinalIgnoreCase)
            && rel.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
            rel = rel[5..];
        string candidate = Path.GetFullPath(Path.Combine(resolvedDataDir, rel.Replace('/', Path.DirectorySeparatorChar)));
        return AppEnvironment.AssertPathContained(candidate, resolvedDataDir);
    }

    /// <summary>Migrates <c>&lt;dataDir&gt;\gamedata\disc_manifest.json</c> when legacy keys or unnormalized paths exist, and verifies disc metadata.</summary>
    public static DiscManifestMigrationResult MigrateIfNeeded(string dataDir, Action<string>? logInfo = null, Action<string>? logWarn = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDir);
        string resolvedDataDir = Path.GetFullPath(dataDir), gameDataDir = Path.Combine(resolvedDataDir, "gamedata");
        string manifestPath = Path.Combine(gameDataDir, "disc_manifest.json");
        AppEnvironment.AssertPathContained(manifestPath, resolvedDataDir);

        List<string> warnings = [];
        if (!File.Exists(manifestPath)) return new DiscManifestMigrationResult(false, manifestPath, 0, warnings);

        string rawJson = File.ReadAllText(manifestPath);
        if (!SettingsMigrator.TryParseObject(rawJson, "disc_manifest.json", out JsonObject? root, out string? parseWarn))
        {
            if (parseWarn is not null) { warnings.Add(parseWarn); logWarn?.Invoke(parseWarn); }
            return new DiscManifestMigrationResult(false, manifestPath, 0, warnings);
        }

        if (!NeedsMigration(root!))
        {
            VerifyDiscMetadata(root!, resolvedDataDir, gameDataDir, warnings, logWarn);
            return new DiscManifestMigrationResult(false, manifestPath, 0, warnings);
        }

        string backupPath = SettingsMigrator.WriteHistoryBackup(resolvedDataDir, "disc_manifest.v1", rawJson);
        string serial = SettingsMigrator.GetString(root!, "serialNumber") ?? SettingsMigrator.GetString(root!, "productCode") ?? DefaultSerialNumber;
        string moduleId = NormalizeModuleId(SettingsMigrator.GetString(root!, "moduleId"));
        string? primaryImagePath = ResolvePrimaryImagePath(root!, resolvedDataDir, gameDataDir, out int rootNormCount);
        string? cuePath = NormalizeOptionalContainedPath(SettingsMigrator.GetString(root!, "cueSheetPath"), resolvedDataDir, gameDataDir);
        (JsonArray migratedFiles, int entryNormCount) = MigrateEntries(root!);

        JsonObject canonical = new()
        {
            ["schemaVersion"] = 1,
            ["moduleId"] = moduleId,
            ["serialNumber"] = serial,
            ["volumeId"] = SettingsMigrator.GetString(root!, "volumeId") ?? string.Empty,
            ["primaryImagePath"] = primaryImagePath ?? string.Empty,
            ["verifiedAtUtc"] = SettingsMigrator.GetString(root!, "verifiedAtUtc") ?? SettingsMigrator.GetString(root!, "ingestedAtUtc") ?? DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            ["files"] = migratedFiles
        };
        if (!string.IsNullOrWhiteSpace(cuePath)) canonical["cueSheetPath"] = cuePath;
        if (SettingsMigrator.GetString(root!, "preloadRomDir") is { } rawPreload)
        {
            canonical["preloadRomDir"] = NormalizePreloadRelativePath(rawPreload);
            if (!string.Equals(rawPreload, canonical["preloadRomDir"]!.GetValue<string>(), StringComparison.Ordinal)) rootNormCount++;
        }
        foreach ((string k, JsonNode? v) in root!)
            if (!KnownRootKeys.Contains(k)) canonical[k] = v?.DeepClone();

        VerifyDiscMetadata(canonical, resolvedDataDir, gameDataDir, warnings, logWarn);
        SettingsMigrator.WriteFileAtomically(manifestPath, canonical.ToJsonString(SettingsMigrator.WriteOptions));
        int totalNorm = rootNormCount + entryNormCount;
        logInfo?.Invoke($"[DISC_MANIFEST_MIGRATED] Migrated '{manifestPath}' (backup: '{backupPath}', normalized: {totalNorm}).");
        return new DiscManifestMigrationResult(true, manifestPath, totalNorm, warnings);
    }

    private static bool NeedsMigration(JsonObject root)
    {
        string? moduleId = SettingsMigrator.GetString(root, "moduleId");
        if (string.IsNullOrWhiteSpace(moduleId) ||
            string.Equals(moduleId, LegacyModuleId, StringComparison.OrdinalIgnoreCase) ||
            (string.Equals(moduleId, DefaultModuleId, StringComparison.OrdinalIgnoreCase) && !string.Equals(moduleId, DefaultModuleId, StringComparison.Ordinal)) ||
            string.IsNullOrWhiteSpace(SettingsMigrator.GetString(root, "serialNumber")) ||
            SettingsMigrator.TryFindProperty(root, "productCode", out _) ||
            SettingsMigrator.TryFindProperty(root, "ingestedAtUtc", out _) ||
            !SettingsMigrator.TryFindProperty(root, "primaryImagePath", out _)) return true;
        if (SettingsMigrator.GetString(root, "preloadRomDir") is { } pr && !string.Equals(pr, NormalizePreloadRelativePath(pr), StringComparison.Ordinal)) return true;
        if (SettingsMigrator.GetString(root, "primaryImagePath") is { } pip && !Path.IsPathRooted(pip)) return true;
        if (!SettingsMigrator.TryFindProperty(root, "files", out JsonNode? fNode) || fNode is not JsonArray files) return false;
        foreach (JsonNode? item in files)
        {
            if (item is not JsonObject entry) continue;
            if (SettingsMigrator.TryFindProperty(entry, "discPath", out _) || SettingsMigrator.TryFindProperty(entry, "sha256", out _)) return true;
            if (SettingsMigrator.GetString(entry, "relativeFile") is { } r && (r.Contains('\\') || r.StartsWith('/') || r.StartsWith("./", StringComparison.Ordinal) || r.Contains(';'))) return true;
        }
        return false;
    }

    private static void VerifyDiscMetadata(JsonObject root, string resolvedDataDir, string gameDataDir, List<string> warnings, Action<string>? logWarn)
    {
        string? serial = SettingsMigrator.GetString(root, "serialNumber");
        if (!string.Equals(serial, DefaultSerialNumber, StringComparison.OrdinalIgnoreCase))
            AddWarn($"[DISC_SERIAL_MISMATCH] Expected '{DefaultSerialNumber}', got '{serial ?? "<missing>"}'.", warnings, logWarn);
        string? primary = SettingsMigrator.GetString(root, "primaryImagePath");
        if (string.IsNullOrWhiteSpace(primary) || !File.Exists(AppEnvironment.AssertPathContained(Path.GetFullPath(primary), resolvedDataDir)))
            AddWarn($"[DISC_REINGEST_REQUIRED] Manifest ({serial ?? DefaultSerialNumber}) lacks verified raw disc image under '{gameDataDir}' or '{DefaultPreloadRomDir}'; re-ingest {DefaultSerialNumber}.", warnings, logWarn);
        if (!SettingsMigrator.TryFindProperty(root, "files", out JsonNode? fNode) || fNode is not JsonArray files) return;
        foreach (JsonNode? item in files)
        {
            if (item is not JsonObject entry) continue;
            string? sha = SettingsMigrator.GetString(entry, "sha256Hex");
            if (!string.IsNullOrWhiteSpace(sha) && (sha.Length != 64 || !sha.All(Uri.IsHexDigit)))
                AddWarn($"[DISC_METADATA_INVALID] Entry '{SettingsMigrator.GetString(entry, "relativeFile") ?? "?"}' has malformed sha256Hex.", warnings, logWarn);
        }
    }

    private static (JsonArray Files, int NormalizedCount) MigrateEntries(JsonObject root)
    {
        JsonArray output = [];
        int count = 0;
        if (!SettingsMigrator.TryFindProperty(root, "files", out JsonNode? fNode) || fNode is not JsonArray files) return (output, 0);
        foreach (JsonNode? item in files)
        {
            if (item is not JsonObject entry) continue;
            bool legacyKey = SettingsMigrator.TryFindProperty(entry, "discPath", out _) || SettingsMigrator.TryFindProperty(entry, "sha256", out _);
            string rawRel = SettingsMigrator.GetString(entry, "relativeFile") ?? SettingsMigrator.GetString(entry, "discPath") ?? string.Empty;
            string rel = string.IsNullOrWhiteSpace(rawRel) ? string.Empty : NormalizePreloadRelativePath(rawRel);
            if (legacyKey || !string.Equals(rawRel, rel, StringComparison.Ordinal)) count++;
            string hash = (SettingsMigrator.GetString(entry, "sha256Hex") ?? SettingsMigrator.GetString(entry, "sha256") ?? string.Empty).ToLowerInvariant();
            JsonObject next = new() { ["relativeFile"] = rel, ["sha256Hex"] = hash };
            foreach ((string k, JsonNode? v) in entry)
                if (!k.Equals("relativeFile", StringComparison.OrdinalIgnoreCase) && !k.Equals("discPath", StringComparison.OrdinalIgnoreCase) &&
                    !k.Equals("sha256Hex", StringComparison.OrdinalIgnoreCase) && !k.Equals("sha256", StringComparison.OrdinalIgnoreCase))
                    next[k] = v?.DeepClone();
            output.Add(next);
        }
        return (output, count);
    }

    private static string? ResolvePrimaryImagePath(JsonObject root, string resolvedDataDir, string gameDataDir, out int normCount)
    {
        normCount = 0;
        string? rawPrimary = SettingsMigrator.GetString(root, "primaryImagePath");
        string? normalized = NormalizeOptionalContainedPath(rawPrimary, resolvedDataDir, gameDataDir);
        if (normalized is not null && !string.Equals(normalized, rawPrimary, StringComparison.Ordinal)) normCount++;
        if (normalized is not null && File.Exists(normalized)) return normalized;
        string preloadDir = ResolveContainedPreloadRomDir(resolvedDataDir, SettingsMigrator.GetString(root, "preloadRomDir"));
        foreach (string searchRoot in new[] { gameDataDir, preloadDir })
        {
            if (!Directory.Exists(searchRoot)) continue;
            foreach (string ext in ImageExtensions)
            {
                string[] matches = Array.FindAll(Directory.GetFiles(searchRoot, $"*{ext}", SearchOption.AllDirectories), p => !IsExcludedMetaPath(gameDataDir, p));
                Array.Sort(matches, StringComparer.OrdinalIgnoreCase);
                if (matches.Length > 0) return AppEnvironment.AssertPathContained(matches[0], resolvedDataDir);
            }
        }
        return normalized;
    }

    private static string? NormalizeOptionalContainedPath(string? raw, string resolvedDataDir, string gameDataDir)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string contained;
        if (Path.IsPathRooted(raw))
        {
            contained = AppEnvironment.AssertPathContained(Path.GetFullPath(raw), resolvedDataDir);
        }
        else
        {
            string norm = NormalizePreloadRelativePath(raw);
            contained = norm.StartsWith("data/", StringComparison.OrdinalIgnoreCase)
                ? ResolveUnderDataDir(resolvedDataDir, norm)
                : norm.StartsWith("gamedata/", StringComparison.OrdinalIgnoreCase)
                    ? AppEnvironment.AssertPathContained(Path.GetFullPath(Path.Combine(resolvedDataDir, norm.Replace('/', Path.DirectorySeparatorChar))), resolvedDataDir)
                    : AppEnvironment.AssertPathContained(Path.GetFullPath(Path.Combine(gameDataDir, norm.Replace('/', Path.DirectorySeparatorChar))), resolvedDataDir);
        }
        return IsExcludedMetaPath(gameDataDir, contained) ? null : contained;
    }

    private static bool IsExcludedMetaPath(string gameDataDir, string p)
    {
        string rel = Path.GetRelativePath(gameDataDir, p);
        return rel.StartsWith("_meta\\", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("_meta/", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeModuleId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) ||
            string.Equals(raw.Trim(), LegacyModuleId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw.Trim(), DefaultModuleId, StringComparison.OrdinalIgnoreCase))
            return DefaultModuleId;
        return raw.Trim();
    }

    private static void AddWarn(string msg, List<string> warnings, Action<string>? logWarn) { warnings.Add(msg); logWarn?.Invoke(msg); }
}
