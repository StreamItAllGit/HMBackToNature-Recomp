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
    public void SettingsMigrator_UpgradesLegacyKeysAndEnforcesUseGlobalFormatRulesTrue()
    {
        string configPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(configPath, """
        {
          "widescreen16By9": true,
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
        Assert.Equal(1, migrated["schemaVersion"]!.GetValue<int>());
        Assert.True(migrated["useGlobalFormatRules"]!.GetValue<bool>());
        Assert.False(migrated["isPgxpEnabled"]!.GetValue<bool>());
        Assert.True(migrated["isFullscreen"]!.GetValue<bool>());
        Assert.Equal("classicTank", migrated["controlMode"]!.GetValue<string>());
        Assert.Equal("perGameModern", migrated["inputProfileMode"]!.GetValue<string>());
        Assert.Equal(29, migrated["keyBindings"]!["bindings"]!["Cross"]!.GetValue<int>());
        Assert.Equal(41, migrated["keyBindings"]!["bindings"]!["Start"]!.GetValue<int>());
    }

    [Fact]
    public void SettingsMigrator_PreservesExplicitInputProfileModeAndModernActionBindings()
    {
        string configPath = Path.Combine(_tempRoot, "settings.json");
        File.WriteAllText(configPath, """
        {
          "useGlobalFormatRules": false,
          "inputProfileMode": "perGameController",
          "keyBindings": { "bindings": { "Cross": 15, "Circle": 16 } },
          "modernActionBindings": { "TOOLACTION": 24, "whistleHorse": 1004 }
        }
        """);

        SettingsMigrationReport report = SettingsMigrator.MigrateAllIfNeeded(_tempRoot, configPath);
        Assert.True(report.Migrated);

        JsonObject migrated = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        Assert.False(migrated["useGlobalFormatRules"]!.GetValue<bool>());
        Assert.Equal("perGameController", migrated["inputProfileMode"]!.GetValue<string>());
        Assert.Equal(15, migrated["keyBindings"]!["bindings"]!["Cross"]!.GetValue<int>());
        Assert.Equal(24, migrated["modernActionBindings"]!["toolAction"]!.GetValue<int>());
        Assert.Equal(1004, migrated["modernActionBindings"]!["whistleHorse"]!.GetValue<int>());
    }

    [Fact]
    public void SettingsMigrator_IsIdempotentOnCanonicalV1Config()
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
