// @module: HMBackToNatureRecomp.Module.Companion.FarmNotebookTracker
// @purpose: Clean-room Crop, Festival, Villager, and Farm Goal notebook/tracker persisted inside contained saves\ storage (REC-25).
// @depends-on: System, System.Collections.Generic, System.Globalization, System.IO, System.Text, System.Text.Json, Foundation.Core
// @exports: NotebookEntry, NotebookDocument, FarmNotebookTracker

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Foundation.Core;

namespace HMBackToNatureRecomp.Module.Companion;

/// <summary>Single checklist/note entry in the player's clean-room progression notebook.</summary>
public sealed class NotebookEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = "crops";

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("season")]
    public string Season { get; set; } = "All";

    [JsonPropertyName("isCompleted")]
    public bool IsCompleted { get; set; }

    [JsonPropertyName("notes")]
    public string Notes { get; set; } = string.Empty;
}

/// <summary>Persistent JSON document stored in <c>&lt;dataDir&gt;\saves\notebook_*.json</c>.</summary>
public sealed class NotebookDocument
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("moduleId")]
    public string ModuleId { get; set; } = "meadowvalley-backtoearth-slateone-04";

    [JsonPropertyName("updatedAtUtc")]
    public string UpdatedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("completedIds")]
    public List<string> CompletedIds { get; set; } = [];

    [JsonPropertyName("entries")]
    public List<NotebookEntry> Entries { get; set; } = [];
}

/// <summary>
/// Manages clean-room Crop, Villager, Festival, and Farm Goal notes with fail-closed containment
/// and atomic <c>.tmp -&gt; .bak</c> persistence (zero guest simulation mutations).
/// </summary>
public sealed class FarmNotebookTracker
{
    private const string CanonicalFileName = "notebook_meadowvalley-backtoearth-slateone-04.json";

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _notebookFilePath;
    private readonly string _savesRoot;
    private readonly NotebookDocument _document;

    private FarmNotebookTracker(string savesRoot, string notebookFilePath, NotebookDocument document)
    {
        _savesRoot = savesRoot;
        _notebookFilePath = notebookFilePath;
        _document = document;
    }

    public string NotebookFilePath => _notebookFilePath;

    public IReadOnlyList<NotebookEntry> Entries => _document.Entries;

    public IReadOnlyList<string> CompletedIds => _document.CompletedIds;

    public static FarmNotebookTracker LoadFromDataDirectory(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        string resolvedDataDir = Path.GetFullPath(dataDirectory);
        string savesRoot = Path.GetFullPath(Path.Combine(resolvedDataDir, "saves"));
        _ = AppEnvironment.AssertPathContained(savesRoot, resolvedDataDir);
        AssertNotReparsePoint(savesRoot);

        string notebookPath = Path.GetFullPath(Path.Combine(savesRoot, CanonicalFileName));
        _ = AppEnvironment.AssertPathContained(notebookPath, savesRoot);
        AssertNotReparsePoint(notebookPath);

        NotebookDocument doc = File.Exists(notebookPath)
            ? LoadExistingOrDefault(notebookPath)
            : CreateDefaultDocument();

        return new FarmNotebookTracker(savesRoot, notebookPath, doc);
    }

    public bool ToggleCompleted(string entryId)
    {
        if (string.IsNullOrWhiteSpace(entryId))
        {
            return false;
        }

        NotebookEntry? entry = FindEntry(entryId);
        if (entry is null)
        {
            return false;
        }

        entry.IsCompleted = !entry.IsCompleted;
        SyncCompletedIds();
        return true;
    }

    public bool SetNote(string entryId, string note)
    {
        if (string.IsNullOrWhiteSpace(entryId))
        {
            return false;
        }

        NotebookEntry? entry = FindEntry(entryId);
        if (entry is null)
        {
            return false;
        }

        entry.Notes = (note ?? string.Empty).Trim();
        return true;
    }

    public IReadOnlyList<NotebookEntry> FilterByCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category) ||
            string.Equals(category, "all", StringComparison.OrdinalIgnoreCase))
        {
            return _document.Entries;
        }

        var filtered = new List<NotebookEntry>();
        foreach (NotebookEntry entry in _document.Entries)
        {
            if (string.Equals(entry.Category, category, StringComparison.OrdinalIgnoreCase))
            {
                filtered.Add(entry);
            }
        }

        return filtered;
    }

    public void Save()
    {
        Directory.CreateDirectory(_savesRoot);
        AssertNotReparsePoint(_savesRoot);
        _ = AppEnvironment.AssertPathContained(_notebookFilePath, _savesRoot);

        _document.UpdatedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        SyncCompletedIds();

        string json = JsonSerializer.Serialize(_document, s_jsonOptions);
        string tmpPath = _notebookFilePath + ".tmp";
        string bakPath = _notebookFilePath + ".bak";
        _ = AppEnvironment.AssertPathContained(tmpPath, _savesRoot);
        _ = AppEnvironment.AssertPathContained(bakPath, _savesRoot);

        File.WriteAllText(tmpPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (File.Exists(_notebookFilePath))
        {
            File.Copy(_notebookFilePath, bakPath, overwrite: true);
        }

        File.Move(tmpPath, _notebookFilePath, overwrite: true);
    }

    private NotebookEntry? FindEntry(string entryId)
    {
        foreach (NotebookEntry entry in _document.Entries)
        {
            if (string.Equals(entry.Id, entryId, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private void SyncCompletedIds()
    {
        _document.CompletedIds.Clear();
        foreach (NotebookEntry entry in _document.Entries)
        {
            if (entry.IsCompleted)
            {
                _document.CompletedIds.Add(entry.Id);
            }
        }
    }

    private static NotebookDocument LoadExistingOrDefault(string notebookPath)
    {
        string raw = File.ReadAllText(notebookPath);
        NotebookDocument? parsed = JsonSerializer.Deserialize<NotebookDocument>(raw, s_jsonOptions);
        if (parsed is null || parsed.Entries is null || parsed.Entries.Count == 0)
        {
            return CreateDefaultDocument();
        }

        return parsed;
    }

    private static void AssertNotReparsePoint(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            FileAttributes attrs = File.GetAttributes(path);
            if ((attrs & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException($"Fail-Closed Path Containment Violation: '{path}' cannot be a reparse point.");
            }
        }
    }

    public static NotebookDocument CreateDefaultDocument() => new()
    {
        SchemaVersion = 1,
        ModuleId = "meadowvalley-backtoearth-slateone-04",
        UpdatedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        Entries =
        [
            new NotebookEntry { Id = "crop-spring-turnip", Category = "crops", Title = "Spring Turnip Harvest", Season = "Spring" },
            new NotebookEntry { Id = "crop-summer-pineapple", Category = "crops", Title = "Summer Pineapple Plot", Season = "Summer" },
            new NotebookEntry { Id = "crop-autumn-sweet-potato", Category = "crops", Title = "Autumn Sweet Potato Cycle", Season = "Autumn" },
            new NotebookEntry { Id = "festival-spring-goddess", Category = "festivals", Title = "Spring Goddess Festival", Season = "Spring" },
            new NotebookEntry { Id = "festival-autumn-harvest", Category = "festivals", Title = "Autumn Harvest Festival", Season = "Autumn" },
            new NotebookEntry { Id = "villager-gift-log", Category = "villagers", Title = "Townsfolk Gift Preferences", Season = "All" },
            new NotebookEntry { Id = "goal-year3-evaluation", Category = "goals", Title = "Year-3 Farm Evaluation & Credits", Season = "All" }
        ]
    };
}
