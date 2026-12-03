// @module: HMBackToNatureRecomp.Module.Video.HdPackRecipeBridge
// @purpose: Clean-room assets.catalog.json, deterministic hd_recipe.json, and .reTexture/.reSub pack bridge over contained <dataDir>\hdpacks\.
// @depends-on: System, System.Collections.Generic, System.IO, System.IO.Compression, System.Security.Cryptography, System.Text, System.Text.Json, Foundation.Core
// @exports: AssetCatalogEntry, AssetCatalogDocument, HdRecipeTarget, HdRecipeDocument, CleanRoomPackDescriptor, HdPackRecipeBridge

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Foundation.Core;

namespace HMBackToNatureRecomp.Module.Video;

public sealed record AssetCatalogEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("partition")] string Partition,
    [property: JsonPropertyName("vramXMin")] int VramXMin,
    [property: JsonPropertyName("vramXMax")] int VramXMax,
    [property: JsonPropertyName("isDynamicShielded")] bool IsDynamicShielded);

public sealed record AssetCatalogDocument(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("moduleId")] string ModuleId,
    [property: JsonPropertyName("serialNumber")] string SerialNumber,
    [property: JsonPropertyName("assets")] IReadOnlyList<AssetCatalogEntry> Assets);

public sealed record HdRecipeTarget(
    [property: JsonPropertyName("catalogId")] string CatalogId,
    [property: JsonPropertyName("outputFormat")] string OutputFormat,
    [property: JsonPropertyName("preserveNearestEdges")] bool PreserveNearestEdges);

public sealed record HdRecipeDocument(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("moduleId")] string ModuleId,
    [property: JsonPropertyName("upscaler")] string Upscaler,
    [property: JsonPropertyName("scaleFactor")] int ScaleFactor,
    [property: JsonPropertyName("shieldDynamicAnimlVramX")] int ShieldDynamicAnimlVramX,
    [property: JsonPropertyName("deterministicSeed")] int DeterministicSeed,
    [property: JsonPropertyName("targets")] IReadOnlyList<HdRecipeTarget> Targets);

public sealed record CleanRoomPackDescriptor(
    string PackId,
    string Kind,
    string SourcePath,
    int LoadPriority,
    bool IsArchive);

/// <summary>
/// Validates clean-room <c>assets.catalog.json</c> and <c>hd_recipe.json</c>, computes deterministic
/// recipe fingerprints, and hot-reloads clean-room <c>.reTexture</c>/<c>.reSub</c> packs from <c>hdpacks\</c>.
/// </summary>
public sealed class HdPackRecipeBridge
{
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] s_forbiddenPackTokens =
    [
        "encodedScriptBody",
        "binaryResidualDiff",
        "retailRomBytes"
    ];

    private readonly string _hdPacksRoot;
    private readonly List<CleanRoomPackDescriptor> _loadedPacks = [];

    private HdPackRecipeBridge(
        string hdPacksRoot,
        AssetCatalogDocument catalog,
        HdRecipeDocument recipe)
    {
        _hdPacksRoot = hdPacksRoot;
        Catalog = catalog;
        Recipe = recipe;
    }

    public string HdPacksRoot => _hdPacksRoot;

    public AssetCatalogDocument Catalog { get; }

    public HdRecipeDocument Recipe { get; }

    public IReadOnlyList<CleanRoomPackDescriptor> LoadedPacks => _loadedPacks;

    public int ReloadCount { get; private set; }

    public static HdPackRecipeBridge FromDataDirectory(
        string dataDirectory,
        string? manifestBaseDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        string resolvedDataDir = Path.GetFullPath(dataDirectory);
        string hdPacksRoot = Path.GetFullPath(Path.Combine(resolvedDataDir, "hdpacks"));
        _ = AppEnvironment.AssertPathContained(hdPacksRoot, resolvedDataDir);
        AssertNotReparsePoint(hdPacksRoot);

        string? probeDir = string.IsNullOrWhiteSpace(manifestBaseDirectory)
            ? Path.GetDirectoryName(typeof(HdPackRecipeBridge).Assembly.Location)
            : Path.GetFullPath(manifestBaseDirectory);

        AssetCatalogDocument catalog = LoadCatalogOrDefault(probeDir);
        HdRecipeDocument recipe = LoadRecipeOrDefault(probeDir);
        ValidateCatalogAndRecipe(catalog, recipe);

        var bridge = new HdPackRecipeBridge(hdPacksRoot, catalog, recipe);
        bridge.ReloadPacks();
        return bridge;
    }

    public string ComputeRecipeFingerprintHex()
    {
        var sb = new StringBuilder();
        sb.Append(Recipe.SchemaVersion).Append('|')
            .Append(Recipe.ModuleId).Append('|')
            .Append(Recipe.Upscaler).Append('|')
            .Append(Recipe.ScaleFactor).Append('|')
            .Append(Recipe.ShieldDynamicAnimlVramX).Append('|')
            .Append(Recipe.DeterministicSeed);

        foreach (HdRecipeTarget target in Recipe.Targets)
        {
            sb.Append('|')
                .Append(target.CatalogId).Append(':')
                .Append(target.OutputFormat).Append(':')
                .Append(target.PreserveNearestEdges ? '1' : '0');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public int ReloadPacks()
    {
        _loadedPacks.Clear();
        ReloadCount++;

        if (!Directory.Exists(_hdPacksRoot))
        {
            return 0;
        }

        AssertNotReparsePoint(_hdPacksRoot);
        ScanLooseDirectories();
        ScanPackArchives();

        _loadedPacks.Sort((a, b) =>
        {
            int cmp = b.LoadPriority.CompareTo(a.LoadPriority);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.PackId, b.PackId);
        });
        return _loadedPacks.Count;
    }

    private void ScanLooseDirectories()
    {
        foreach (string dir in Directory.EnumerateDirectories(_hdPacksRoot, "*", SearchOption.TopDirectoryOnly))
        {
            string fullDir = Path.GetFullPath(dir);
            _ = AppEnvironment.AssertPathContained(fullDir, _hdPacksRoot);
            AssertNotReparsePoint(fullDir);

            TryAddManifest(Path.Combine(fullDir, "pack.reTexture.json"), "reTexture", fullDir, isArchive: false);
            TryAddManifest(Path.Combine(fullDir, "pack.reSub.json"), "reSub", fullDir, isArchive: false);
        }
    }

    private void ScanPackArchives()
    {
        foreach (string file in Directory.EnumerateFiles(_hdPacksRoot, "*.zip", SearchOption.TopDirectoryOnly))
        {
            string fullZip = Path.GetFullPath(file);
            _ = AppEnvironment.AssertPathContained(fullZip, _hdPacksRoot);

            using ZipArchive archive = ZipFile.OpenRead(fullZip);
            foreach (string entryName in new[] { "pack.reTexture.json", "pack.reSub.json" })
            {
                ZipArchiveEntry? entry = archive.GetEntry(entryName);
                if (entry is null)
                {
                    continue;
                }

                using StreamReader reader = new(entry.Open(), Encoding.UTF8);
                string json = reader.ReadToEnd();
                string kind = entryName.Contains("reSub", StringComparison.OrdinalIgnoreCase) ? "reSub" : "reTexture";
                _loadedPacks.Add(ParseAndValidateManifest(json, kind, fullZip, isArchive: true));
            }
        }
    }

    private void TryAddManifest(string manifestPath, string kind, string sourceDir, bool isArchive)
    {
        if (!File.Exists(manifestPath))
        {
            return;
        }

        _ = AppEnvironment.AssertPathContained(manifestPath, _hdPacksRoot);
        string json = File.ReadAllText(manifestPath, Encoding.UTF8);
        _loadedPacks.Add(ParseAndValidateManifest(json, kind, sourceDir, isArchive));
    }

    private static CleanRoomPackDescriptor ParseAndValidateManifest(
        string json,
        string kind,
        string sourcePath,
        bool isArchive)
    {
        foreach (string forbidden in s_forbiddenPackTokens)
        {
            if (json.Contains(forbidden, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Clean-room pack violation in '{sourcePath}': forbidden token '{forbidden}'.");
            }
        }

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"Pack manifest in '{sourcePath}' must be a JSON object.");
        }

        string packId = root.TryGetProperty("packId", out JsonElement idEl)
            ? idEl.GetString() ?? Path.GetFileName(sourcePath)
            : Path.GetFileName(sourcePath);

        int priority = root.TryGetProperty("loadPriority", out JsonElement priEl) && priEl.TryGetInt32(out int p)
            ? p
            : 0;

        return new CleanRoomPackDescriptor(packId, kind, sourcePath, priority, isArchive);
    }

    private static AssetCatalogDocument LoadCatalogOrDefault(string? probeDir)
    {
        if (!string.IsNullOrWhiteSpace(probeDir))
        {
            string path = Path.Combine(probeDir, "assets.catalog.json");
            if (File.Exists(path))
            {
                AssetCatalogDocument? parsed = JsonSerializer.Deserialize<AssetCatalogDocument>(File.ReadAllText(path), s_jsonOptions);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
        }

        return new AssetCatalogDocument(
            1,
            "meadowvalley-backtoearth-slateone-04",
            "SLUS-01115",
            [
                new AssetCatalogEntry("world-tiles-outdoor", "texture", "A_FILE", 0, 319, false),
                new AssetCatalogEntry("dynamic-animl-sprites", "texture", "p11_animl", 320, 1023, true)
            ]);
    }

    private static HdRecipeDocument LoadRecipeOrDefault(string? probeDir)
    {
        if (!string.IsNullOrWhiteSpace(probeDir))
        {
            string path = Path.Combine(probeDir, "hd_recipe.json");
            if (File.Exists(path))
            {
                HdRecipeDocument? parsed = JsonSerializer.Deserialize<HdRecipeDocument>(File.ReadAllText(path), s_jsonOptions);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
        }

        return new HdRecipeDocument(
            1,
            "meadowvalley-backtoearth-slateone-04",
            "xbrz",
            4,
            HdTexturePackShield.DynamicAnimlVramXThreshold,
            0,
            [new HdRecipeTarget("world-tiles-outdoor", "rgba8", false)]);
    }

    private static void ValidateCatalogAndRecipe(AssetCatalogDocument catalog, HdRecipeDocument recipe)
    {
        if (catalog.Assets is null || catalog.Assets.Count == 0)
        {
            throw new InvalidDataException("assets.catalog.json must declare at least one asset entry.");
        }

        if (recipe.ShieldDynamicAnimlVramX < HdTexturePackShield.DynamicAnimlVramXThreshold)
        {
            throw new InvalidDataException(
                $"hd_recipe.json must shield dynamic p11_animl VRAM X >= {HdTexturePackShield.DynamicAnimlVramXThreshold}.");
        }

        var knownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AssetCatalogEntry asset in catalog.Assets)
        {
            if (string.IsNullOrWhiteSpace(asset.Id))
            {
                throw new InvalidDataException("Catalog asset entry cannot have an empty id.");
            }

            knownIds.Add(asset.Id);
        }

        foreach (HdRecipeTarget target in recipe.Targets)
        {
            if (!knownIds.Contains(target.CatalogId))
            {
                throw new InvalidDataException($"hd_recipe.json target '{target.CatalogId}' missing from assets.catalog.json.");
            }
        }
    }

    private static void AssertNotReparsePoint(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException($"Fail-Closed Path Containment Violation: '{path}' cannot be a reparse point.");
            }
        }
    }
}
