// @module: HMBackToNatureRecomp.Tests.SettingsAndManifestMigratorTests
// @purpose: Verifies SettingsMigrator (useGlobalFormatRules=true, 3-tier profile persistence) and DiscManifestMigrator (data/rom containment).
// @depends-on: Xunit, System.Text.Json.Nodes, Foundation.Core, HMBackToNatureRecomp.Module
// @exports: SettingsAndManifestMigratorTests

using System.Text.Json.Nodes;
using Foundation.Core;
using HMBackToNatureRecomp.Module.Manifests;
using HMBackToNatureRecomp.Module.Saves;
using HMBackToNatureRecomp.Module.Settings;
using Xunit;
using LauncherDiscManifestMigrator = HMBackToNatureRecomp.Launcher.Manifests.DiscManifestMigrator;
using LauncherSaveMigrationHelper = HMBackToNatureRecomp.Launcher.Saves.SaveMigrationHelper;
using LauncherSettingsMigrator = HMBackToNatureRecomp.Launcher.Settings.SettingsMigrator;

namespace HMBackToNatureRecomp.Tests;

public sealed class SettingsAndManifestMigratorTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-mig-{Guid.NewGuid():N}");

    public SettingsAndManifestMigratorTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public void SettingsMigrator_UpgradesLegacyKeysDefaultsTo4By3AndSetsV2SchemaFields()
    {
        string configPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(configPath, """
        {
          "pgxpEnabled": false,
          "fullscreen": true,
          "controlMode": 1,
          "keyBindings": { "interact": 29, "pause": 41 }
        }
        """);

        SettingsMigrationReport report = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, configPath);

        Assert.True(report.Migrated);
        Assert.NotNull(report.BackupPath);
        Assert.True(File.Exists(report.BackupPath));

        JsonObject migrated = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        Assert.Equal(2, migrated["schemaVersion"]!.GetValue<int>());
        Assert.Equal("reslate", migrated["appId"]!.GetValue<string>());
        Assert.True(migrated["useGlobalFormatRules"]!.GetValue<bool>());
        Assert.False(migrated["isWidescreen16By9"]!.GetValue<bool>());
        Assert.False(migrated["isPgxpEnabled"]!.GetValue<bool>());
        Assert.True(migrated["isFullscreen"]!.GetValue<bool>());
        Assert.Equal("classicTank", migrated["controlMode"]!.GetValue<string>());
        Assert.Equal("perGameModern", migrated["inputProfileMode"]!.GetValue<string>());
        Assert.Equal("quickActions", migrated["controllerDpadMode"]!.GetValue<string>());
        Assert.Equal("cropGrid", migrated["isometricMoveMode"]!.GetValue<string>());
        Assert.Equal("original", migrated["frameRateMode"]!.GetValue<string>());
        Assert.Equal(29, migrated["keyBindings"]!["bindings"]!["Cross"]!.GetValue<int>());
        Assert.Equal(41, migrated["keyBindings"]!["bindings"]!["Start"]!.GetValue<int>());
    }

    [Fact]
    public void SettingsMigrator_RemapsV1ModernActionsAndNormalizesMultiSlotArrays()
    {
        string configPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(configPath, """
        {
          "useGlobalFormatRules": false,
          "widescreen16By9": true,
          "frameRateMode": "enhanced",
          "inputProfileMode": "perGameController",
          "controllerDpadMode": "dpadWalkStickRun",
          "isometricMoveMode": "screenSpace",
          "keyBindings": { "bindings": { "Cross": 15, "Circle": 16 } },
          "modernActionBindings": { "TOOLACTION": 24, "whistleHorse": [1004, 1006, 1007] },
          "modernControllerBindings": { "primaryAttack": [2003, 2022], "cyclePrev": 2009 }
        }
        """);

        SettingsMigrationReport report = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, configPath);
        Assert.True(report.Migrated);

        JsonObject migrated = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        Assert.False(migrated["useGlobalFormatRules"]!.GetValue<bool>());
        Assert.True(migrated["isWidescreen16By9"]!.GetValue<bool>());
        Assert.Equal("enhanced", migrated["frameRateMode"]!.GetValue<string>());
        Assert.Equal("perGameController", migrated["inputProfileMode"]!.GetValue<string>());
        Assert.Equal("dpadWalkStickRun", migrated["controllerDpadMode"]!.GetValue<string>());
        Assert.Equal("screenSpace", migrated["isometricMoveMode"]!.GetValue<string>());
        Assert.Equal(15, migrated["keyBindings"]!["bindings"]!["Cross"]!.GetValue<int>());

        JsonArray primaryAttack = migrated["modernActionBindings"]!["primaryAttack"]!.AsArray();
        Assert.Equal([24], primaryAttack.Select(n => n!.GetValue<int>()).ToArray());

        JsonArray callMount = migrated["modernActionBindings"]!["callMount"]!.AsArray();
        Assert.Equal([1004, 1006, 1007], callMount.Select(n => n!.GetValue<int>()).ToArray());

        JsonArray padPrimary = migrated["modernControllerBindings"]!["primaryAttack"]!.AsArray();
        Assert.Equal([2003, 2022], padPrimary.Select(n => n!.GetValue<int>()).ToArray());

        JsonArray padPrev = migrated["modernControllerBindings"]!["cyclePrev"]!.AsArray();
        Assert.Equal([2009], padPrev.Select(n => n!.GetValue<int>()).ToArray());
    }

    [Fact]
    public void SettingsMigrator_IsIdempotentOnCanonicalV2Config()
    {
        string configPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(configPath, """{ "widescreen16By9": true }""");
        SettingsMigrationReport first = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, configPath);
        Assert.True(first.Migrated);

        SettingsMigrationReport second = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, configPath);
        Assert.False(second.Migrated);
        Assert.Null(second.BackupPath);
    }

    [Fact]
    public void SettingsMigrator_ToleratesCorruptJsonWithWarningWithoutThrowing()
    {
        string configPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(configPath, "{ not-valid-json ");

        SettingsMigrationReport report = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, configPath);
        Assert.False(report.Migrated);
        Assert.Single(report.Warnings);
        Assert.Contains("SETTINGS_CORRUPT", report.Warnings[0], StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsMigrator_RejectsConfigPathEscapingDataDirectory()
    {
        string escaped = Path.GetFullPath(Path.Combine(_tempRoot, "..", "outside-settings.json"));
        Assert.Throws<InvalidOperationException>(() =>
            SettingsMigrator.MigrateAllIfNeeded(_tempRoot, escaped));
    }

    [Fact]
    public void DiscManifestMigrator_NormalizesPreloadPathsWithoutDoublingDataSegment()
    {
        string dataRoot = Path.Combine(_tempRoot, "data");
        Directory.CreateDirectory(dataRoot);

        string resolved = DiscManifestMigrator.ResolveContainedPreloadRomDir(dataRoot, "./data\\rom/");
        Assert.Equal(Path.Combine(dataRoot, "rom"), resolved);
        Assert.DoesNotContain(Path.Combine("data", "data"), resolved, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("SLUS_011.15", DiscManifestMigrator.NormalizePreloadRelativePath("./SLUS_011.15;1"));
    }

    [Fact]
    public void DiscManifestMigrator_UpgradesLegacyKeysAndWarnsWhenMediaAbsent()
    {
        string gameData = Path.Combine(_tempRoot, "gamedata");
        Directory.CreateDirectory(gameData);
        string manifestPath = Path.Combine(gameData, "disc_manifest.json");
        File.WriteAllText(manifestPath, """
        {
          "productCode": "SLUS-01115",
          "ingestedAtUtc": "2026-11-14T00:00:00Z",
          "preloadRomDir": "./data\\rom/",
          "files": [
            { "discPath": "\\SUB\\SLUS_011.15;1", "sha256": "ABCDEF01" }
          ],
          "customExtension": "preserved"
        }
        """);

        DiscManifestMigrationResult result = DiscManifestMigrator.MigrateIfNeeded(_tempRoot);
        Assert.True(result.Migrated);
        Assert.True(result.NormalizedPathCount >= 1);
        Assert.Contains(result.Warnings, w => w.Contains("DISC_REINGEST_REQUIRED", StringComparison.Ordinal));

        JsonObject upgraded = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        Assert.Equal("SLUS-01115", upgraded["serialNumber"]!.GetValue<string>());
        Assert.Equal("data/rom", upgraded["preloadRomDir"]!.GetValue<string>());
        Assert.Equal("SUB/SLUS_011.15", upgraded["files"]![0]!["relativeFile"]!.GetValue<string>());
        Assert.Equal("abcdef01", upgraded["files"]![0]!["sha256Hex"]!.GetValue<string>());
        Assert.Equal("preserved", upgraded["customExtension"]!.GetValue<string>());
    }

    [Fact]
    public void DiscManifestMigrator_RejectsDirectoryTraversalInPreloadPath()
    {
        Assert.Throws<InvalidOperationException>(() =>
            DiscManifestMigrator.NormalizePreloadRelativePath("../escape/rom"));
    }

    [Fact]
    public void SettingsMigrator_MigratesLegacyRootPathToConfigDir_NormalizesModesAndPreservesMetadataJson()
    {
        string legacyPath = Path.Combine(_tempRoot, "settings.json");
        string canonicalPath = Path.Combine(_tempRoot, "config", "settings.json");
        const string legacyJson = """
        {
          "schemaVersion": 2,
          "appId": "restation",
          "useGlobalFormatRules": true,
          "frameRateMode": "unlocked",
          "inputProfileMode": "perGameModern",
          "controllerDpadMode": "DPADWALKSTICKRUN",
          "isometricMoveMode": "SCREENSPACE",
          "keyBindings": { "bindings": { "Cross": 44 } },
          "metadataJson": {
            "controllerDpadMode": "stickwalkdpadrun",
            "isometricMoveMode": "screenspace",
            "customFlag": "preserved"
          }
        }
        """;
        File.WriteAllText(legacyPath, legacyJson);
        File.WriteAllText(legacyPath + ".bak", legacyJson);

        List<string> infos = [];
        SettingsMigrationReport report = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, canonicalPath, infos.Add);

        Assert.True(report.Migrated);
        Assert.True(File.Exists(legacyPath));
        Assert.True(File.Exists(canonicalPath));
        Assert.True(File.Exists(canonicalPath + ".bak"));
        Assert.Contains(infos, m => m.Contains("[SETTINGS_MIGRATED]", StringComparison.Ordinal));

        JsonObject upgraded = JsonNode.Parse(File.ReadAllText(canonicalPath))!.AsObject();
        Assert.Equal("reslate", upgraded["appId"]!.GetValue<string>());
        Assert.Equal("enhanced", upgraded["frameRateMode"]!.GetValue<string>());
        Assert.Equal("dpadWalkStickRun", upgraded["controllerDpadMode"]!.GetValue<string>());
        Assert.Equal("screenSpace", upgraded["isometricMoveMode"]!.GetValue<string>());

        JsonObject meta = upgraded["metadataJson"]!.AsObject();
        Assert.Equal("stickWalkDpadRun", meta["controllerDpadMode"]!.GetValue<string>());
        Assert.Equal("screenSpace", meta["isometricMoveMode"]!.GetValue<string>());
        Assert.Equal("preserved", meta["customFlag"]!.GetValue<string>());

        SettingsMigrationReport second = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, canonicalPath);
        Assert.False(second.Migrated);

        string moduleCompatPath = Path.Combine(_tempRoot, "compat.json");
        File.WriteAllText(moduleCompatPath, """
        {
          "schemaVersion": 2,
          "appId": "meadowvalley-backtoearth-slateone-04",
          "useGlobalFormatRules": true,
          "frameRateMode": "original",
          "inputProfileMode": "perGameModern",
          "controllerDpadMode": "quickActions",
          "isometricMoveMode": "cropGrid",
          "keyBindings": { "bindings": { "Cross": 44 } }
        }
        """);
        var compatReport = LauncherSettingsMigrator.MigrateAllIfNeeded(_tempRoot, moduleCompatPath);
        Assert.False(compatReport.Migrated);

        string playerSavedPath = Path.Combine(_tempRoot, "player_saved.json");
        File.WriteAllText(playerSavedPath, """
        {
          "schemaVersion": 2,
          "appId": "meadowvalley-backtoearth-slateone-04",
          "useGlobalFormatRules": true,
          "backendId": "opengl",
          "isWidescreen16By9": true,
          "aspectRatioMode": "horPlus16By9",
          "overscanCropPx": { "top": 0, "bottom": 0, "left": 0, "right": 0 },
          "fastForwardMultiplier": 3.0,
          "frameRateMode": "original",
          "inputProfileMode": "perGameModern",
          "controllerDpadMode": "quickActions",
          "isometricMoveMode": "cropGrid",
          "keyBindings": { "bindings": { "Cross": 44 } },
          "metadataJson": { "controllerDpadMode": "quickActions" }
        }
        """);
        Assert.False(LauncherSettingsMigrator.MigrateAllIfNeeded(_tempRoot, playerSavedPath).Migrated);
    }

    [Fact]
    public void DiscManifestMigrator_NormalizesLegacyModuleIdAndLauncherDefaultModuleId()
    {
        string gameData = Path.Combine(_tempRoot, "gamedata");
        Directory.CreateDirectory(gameData);
        string discBin = Path.Combine(gameData, "game.bin");
        File.WriteAllText(discBin, "disc");

        string manifestPath = Path.Combine(gameData, "disc_manifest.json");
        File.WriteAllText(manifestPath, $$"""
        {
          "schemaVersion": 1,
          "moduleId": "hmbacktonature-recomp",
          "serialNumber": "SLUS-01115",
          "primaryImagePath": "{{discBin.Replace("\\", "\\\\")}}",
          "files": []
        }
        """);

        DiscManifestMigrationResult result = DiscManifestMigrator.MigrateIfNeeded(_tempRoot);
        Assert.True(result.Migrated);

        JsonObject upgraded = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        Assert.Equal("meadowvalley-backtoearth-slateone-04", upgraded["moduleId"]!.GetValue<string>());

        var second = LauncherDiscManifestMigrator.MigrateIfNeeded(_tempRoot);
        Assert.False(second.Migrated);

        File.WriteAllText(manifestPath, $$"""
        {
          "schemaVersion": 1,
          "serialNumber": "SLUS-01115",
          "primaryImagePath": "{{discBin.Replace("\\", "\\\\")}}",
          "files": []
        }
        """);
        var launcherDefaultResult = LauncherDiscManifestMigrator.MigrateIfNeeded(_tempRoot);
        Assert.True(launcherDefaultResult.Migrated);
        JsonObject launcherUpgraded = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        Assert.Equal("meadowvalley-backtoearth-slateone-04", launcherUpgraded["moduleId"]!.GetValue<string>());
    }

    [Fact]
    public void SaveMigrationHelper_CopiesLegacyMemcardsByPriorityAndQuickSavesNonDestructively()
    {
        string memcardsDir = Path.Combine(_tempRoot, "memcards");
        string savesDir = Path.Combine(_tempRoot, "saves");
        Directory.CreateDirectory(memcardsDir);
        Directory.CreateDirectory(savesDir);

        // Slot 1: empty 0-byte hmbacktonature-recomp candidate must be skipped in favor of valid SLUS-01115 over memcard_slot1
        string emptySlot1 = Path.Combine(memcardsDir, "memcard_hmbacktonature-recomp_slot1.mcr");
        string slusSlot1 = Path.Combine(savesDir, "memcard_SLUS-01115_slot1.mcr");
        string bareSlot1 = Path.Combine(memcardsDir, "memcard_slot1.mcr");
        File.WriteAllBytes(emptySlot1, Array.Empty<byte>());
        File.WriteAllText(slusSlot1, "slus-slot1-card");
        File.WriteAllText(bareSlot1, "bare-slot1-card");

        // Slot 2: valid hmbacktonature-recomp beats SLUS-01115
        string legacySlot2 = Path.Combine(savesDir, "memcard_hmbacktonature-recomp_slot2.mcr");
        string slusSlot2 = Path.Combine(memcardsDir, "memcard_SLUS-01115_slot2.mcr");
        File.WriteAllText(legacySlot2, "legacy-slot2-card");
        File.WriteAllText(slusSlot2, "slus-slot2-card");

        // Quick-saves: hmbacktonature-recomp beats SLUS-01115; existing canonical slot1 is never overwritten
        string legacyRst0 = Path.Combine(savesDir, "hmbacktonature-recomp_slot0.rst");
        string slusRst0 = Path.Combine(savesDir, "SLUS-01115_slot0.rst");
        string canonicalRst1 = Path.Combine(savesDir, "meadowvalley-backtoearth-slateone-04_slot1.rst");
        string slusRst1 = Path.Combine(savesDir, "SLUS-01115_slot1.rst");
        string slusRst2 = Path.Combine(savesDir, "SLUS-01115_slot2.rst");
        File.WriteAllText(legacyRst0, "legacy-rst-0");
        File.WriteAllText(slusRst0, "slus-rst-0");
        File.WriteAllText(canonicalRst1, "existing-canonical-rst-1");
        File.WriteAllText(slusRst1, "slus-rst-1-should-not-overwrite");
        File.WriteAllText(slusRst2, "slus-rst-2");

        List<string> infos = [];
        SaveMigrationReport report = SaveMigrationHelper.MigrateLegacySavesAndMemcardsIfNeeded(_tempRoot, infos.Add);

        Assert.Equal(2, report.CopiedMemcards);
        Assert.Equal(2, report.CopiedQuickSaves);
        Assert.Empty(report.Warnings);
        Assert.Equal(4, infos.Count(m => m.Contains("[SAVE_MIGRATED]", StringComparison.Ordinal)));

        string canonSlot1 = Path.Combine(memcardsDir, "memcard_meadowvalley-backtoearth-slateone-04_slot1.mcr");
        string canonSlot2 = Path.Combine(memcardsDir, "memcard_meadowvalley-backtoearth-slateone-04_slot2.mcr");
        Assert.Equal("slus-slot1-card", File.ReadAllText(canonSlot1));
        Assert.Equal("legacy-slot2-card", File.ReadAllText(canonSlot2));
        Assert.True(File.Exists(slusSlot1));
        Assert.True(File.Exists(legacySlot2));

        Assert.Equal("legacy-rst-0", File.ReadAllText(Path.Combine(savesDir, "meadowvalley-backtoearth-slateone-04_slot0.rst")));
        Assert.Equal("existing-canonical-rst-1", File.ReadAllText(canonicalRst1));
        Assert.Equal("slus-rst-2", File.ReadAllText(Path.Combine(savesDir, "meadowvalley-backtoearth-slateone-04_slot2.rst")));
        Assert.True(File.Exists(legacyRst0));
        Assert.True(File.Exists(slusRst2));

        // Idempotent re-run via Launcher SaveMigrationHelper must not overwrite or duplicate
        var second = LauncherSaveMigrationHelper.MigrateLegacySavesAndMemcardsIfNeeded(_tempRoot);
        Assert.Equal(0, second.CopiedMemcards);
        Assert.Equal(0, second.CopiedQuickSaves);
        Assert.Empty(Directory.GetFiles(_tempRoot, "*.tmp", SearchOption.AllDirectories));
    }
}
