// @module: HMBackToNatureRecomp.Module.Companion.CleanRoomManualProvider
// @purpose: Clean-room controller-navigable player manual loader, section navigator, and keyword search (REC-24).
// @depends-on: System, System.Collections.Generic, System.IO, System.Text.Json
// @exports: CleanRoomManualSection, CleanRoomManualDocument, CleanRoomManualProvider

using System.Text.Json;
using System.Text.Json.Serialization;

namespace HMBackToNatureRecomp.Module.Companion;

/// <summary>Represents a single clean-room section inside the bundled game manual.</summary>
public sealed record CleanRoomManualSection(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("controls")] IReadOnlyList<string> Controls,
    [property: JsonPropertyName("guidanceAndTips")] IReadOnlyList<string> GuidanceAndTips,
    [property: JsonPropertyName("goalObjectives")] IReadOnlyList<string> GoalObjectives);

/// <summary>Root JSON document for <c>manual.cleanroom.json</c>.</summary>
public sealed record CleanRoomManualDocument(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("moduleId")] string ModuleId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("sections")] IReadOnlyList<CleanRoomManualSection> Sections);

/// <summary>
/// Loads clean-room manual sections from <c>manual.cleanroom.json</c> (with embedded fallback)
/// and provides deterministic controller-friendly navigation and search without touching guest RAM.
/// </summary>
public sealed class CleanRoomManualProvider
{
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly CleanRoomManualDocument _document;
    private int _currentSectionIndex;

    public CleanRoomManualProvider(CleanRoomManualDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Sections is null || document.Sections.Count == 0)
        {
            throw new ArgumentException("Manual document must contain at least one section.", nameof(document));
        }

        _document = document;
        _currentSectionIndex = 0;
    }

    public CleanRoomManualDocument Document => _document;

    public int CurrentSectionIndex => _currentSectionIndex;

    public int SectionCount => _document.Sections.Count;

    public CleanRoomManualSection CurrentSection => _document.Sections[_currentSectionIndex];

    public static CleanRoomManualProvider LoadAdjacentOrDefault(string? baseDirectory = null)
    {
        string? probeDir = string.IsNullOrWhiteSpace(baseDirectory)
            ? Path.GetDirectoryName(typeof(CleanRoomManualProvider).Assembly.Location)
            : Path.GetFullPath(baseDirectory);

        if (!string.IsNullOrWhiteSpace(probeDir))
        {
            string candidate = Path.Combine(probeDir, "manual.cleanroom.json");
            if (File.Exists(candidate))
            {
                return LoadFromFile(candidate);
            }
        }

        return new CleanRoomManualProvider(CreateDefaultDocument());
    }

    public static CleanRoomManualProvider LoadFromFile(string manualJsonPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manualJsonPath);
        string raw = File.ReadAllText(manualJsonPath);
        CleanRoomManualDocument? doc = JsonSerializer.Deserialize<CleanRoomManualDocument>(raw, s_jsonOptions);
        if (doc is null || doc.Sections is null || doc.Sections.Count == 0)
        {
            throw new InvalidDataException($"Manual file '{manualJsonPath}' is empty or missing sections.");
        }

        return new CleanRoomManualProvider(doc);
    }

    public CleanRoomManualSection MoveNext()
    {
        _currentSectionIndex = (_currentSectionIndex + 1) % _document.Sections.Count;
        return CurrentSection;
    }

    public CleanRoomManualSection MovePrevious()
    {
        _currentSectionIndex = (_currentSectionIndex - 1 + _document.Sections.Count) % _document.Sections.Count;
        return CurrentSection;
    }

    public bool JumpToSection(string sectionId)
    {
        if (string.IsNullOrWhiteSpace(sectionId))
        {
            return false;
        }

        for (int i = 0; i < _document.Sections.Count; i++)
        {
            if (string.Equals(_document.Sections[i].Id, sectionId, StringComparison.OrdinalIgnoreCase))
            {
                _currentSectionIndex = i;
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<CleanRoomManualSection> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _document.Sections;
        }

        string needle = query.Trim();
        var matches = new List<CleanRoomManualSection>();
        foreach (CleanRoomManualSection section in _document.Sections)
        {
            if (ContainsMatch(section, needle))
            {
                matches.Add(section);
            }
        }

        return matches;
    }

    private static bool ContainsMatch(CleanRoomManualSection section, string needle)
    {
        if (section.Title.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
            section.Id.Contains(needle, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (string line in section.Controls)
        {
            if (line.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (string line in section.GuidanceAndTips)
        {
            if (line.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (string line in section.GoalObjectives)
        {
            if (line.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static CleanRoomManualDocument CreateDefaultDocument() => new(
        SchemaVersion: 1,
        ModuleId: "meadowvalley-backtoearth-slateone-04",
        Title: "MeadowValley BackToEarth (SlateOne) 04 — Clean-Room Player Manual",
        Sections:
        [
            new CleanRoomManualSection(
                "quick-start",
                "Quick Start & Controls",
                [
                    "Move: Left Stick / WASD / D-Pad",
                    "Use Tool: Square / Left Click / J",
                    "Interact / Confirm: Cross / Space / Right Click / K",
                    "Settings Drawer: F1 or L3+R3"
                ],
                [
                    "Supply verified SLUS-01115 media inside data\\rom\\ before launching.",
                    "Customize bindings across Modern PC, Global 1:1, and Game 1:1 tiers under F1 -> Keybinds."
                ],
                [
                    "Verify media integrity with --verify.",
                    "Configure display backend and controls before starting Year 1."
                ]),
            new CleanRoomManualSection(
                "saves-vaults",
                "Diary Saves, Memory Cards & Save Vault",
                [
                    "QuickSave: F5",
                    "QuickLoad: F9"
                ],
                [
                    "Use the farmhouse bedside diary for canonical Slot 1 / Slot 2 .mcr checkpoints.",
                    "Save Vault preserves rolling backups and 1-step .prev undo buffers."
                ],
                [
                    "Keep diary saves current across seasons and festivals."
                ])
        ]);
}
