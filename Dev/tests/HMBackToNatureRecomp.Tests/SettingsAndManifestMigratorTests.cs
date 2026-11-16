// @module: HMBackToNatureRecomp.Tests.SettingsAndManifestMigratorTests
// @purpose: Verifies SettingsMigrator (useGlobalFormatRules=true, 3-tier profile persistence) and DiscManifestMigrator (data/rom containment).
// @depends-on: Xunit, System.Text.Json.Nodes, Foundation.Core, HMBackToNatureRecomp.Module
// @exports: SettingsAndManifestMigratorTests

using System.Text.Json.Nodes;
using Foundation.Core;
using HMBackToNatureRecomp.Module.Manifests;
using HMBackToNatureRecomp.Module.Settings;
using Xunit;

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
}
