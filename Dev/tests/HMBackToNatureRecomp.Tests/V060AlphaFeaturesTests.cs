// @module: HMBackToNatureRecomp.Tests.V060AlphaFeaturesTests
// @purpose: Verifies v0.6.0-alpha.1 Clean-Room Manual, Farm Notebook, Save Vault / 1-Step Undo, and HD Pack Recipe Bridge.
// @depends-on: Xunit, System.IO.Compression, HMBackToNatureRecomp.Module
// @exports: V060AlphaFeaturesTests

using System.IO.Compression;
using System.Text;
using HMBackToNatureRecomp.Module;
using HMBackToNatureRecomp.Module.Companion;
using HMBackToNatureRecomp.Module.Saves;
using HMBackToNatureRecomp.Module.Video;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class V060AlphaFeaturesTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(),
        "hmbtn_v060a1_tests_" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void CleanRoomManualProvider_LoadsAdjacentJsonAndSupportsNavigationAndSearch()
    {
        CleanRoomManualProvider manual = CleanRoomManualProvider.LoadAdjacentOrDefault();
        Assert.True(manual.SectionCount >= 5);
        Assert.Equal("quick-start", manual.CurrentSection.Id);

        CleanRoomManualSection next = manual.MoveNext();
        Assert.Equal("farming-seasons", next.Id);

        CleanRoomManualSection prev = manual.MovePrevious();
        Assert.Equal("quick-start", prev.Id);

        Assert.True(manual.JumpToSection("saves-vaults"));
        Assert.Equal("saves-vaults", manual.CurrentSection.Id);
        Assert.False(manual.JumpToSection("does-not-exist"));

        IReadOnlyList<CleanRoomManualSection> hits = manual.Search("QuickSave");
        Assert.Contains(hits, s => s.Id == "saves-vaults");
    }

    [Fact]
    public void FarmNotebookTracker_TogglesNotesFiltersAndSavesAtomicallyWithBak()
    {
        Directory.CreateDirectory(_tempRoot);
        FarmNotebookTracker tracker = FarmNotebookTracker.LoadFromDataDirectory(_tempRoot);
        Assert.NotEmpty(tracker.Entries);

        Assert.True(tracker.ToggleCompleted("crop-spring-turnip"));
        Assert.True(tracker.SetNote("crop-spring-turnip", "Planted 3x3 plot on Day 2"));
        tracker.Save();

        Assert.True(File.Exists(tracker.NotebookFilePath));
        Assert.Contains("crop-spring-turnip", tracker.CompletedIds);

        tracker.ToggleCompleted("goal-year3-evaluation");
        tracker.Save();
        Assert.True(File.Exists(tracker.NotebookFilePath + ".bak"));

        FarmNotebookTracker reloaded = FarmNotebookTracker.LoadFromDataDirectory(_tempRoot);
        Assert.Contains("crop-spring-turnip", reloaded.CompletedIds);
        Assert.Contains("goal-year3-evaluation", reloaded.CompletedIds);
        Assert.Single(reloaded.FilterByCategory("villagers"));
    }

    [Fact]
    public void SaveVaultManager_EnforcesRollingRetentionAndOneStepUndo()
    {
        string saveBase = Path.Combine(_tempRoot, "saves");
        Directory.CreateDirectory(saveBase);
        SaveVaultManager vault = SaveVaultManager.FromBaseSaveDirectory(saveBase);

        string slotPath = Path.Combine(saveBase, "slot0.rst");
        byte[] stateV1 = Encoding.UTF8.GetBytes("RST1_STATE_V1");
        byte[] stateV2 = Encoding.UTF8.GetBytes("RST1_STATE_V2");

        for (int i = 1; i <= 5; i++)
        {
            File.WriteAllBytes(slotPath, Encoding.UTF8.GetBytes($"RST1_SNAP_{i}"));
            SaveVaultEntry snap = vault.CreateVaultSnapshot(slotPath, maxRetained: 3);
            Assert.True(File.Exists(snap.BackupPath));
            Assert.True(File.Exists(snap.BackupPath + ".sha256"));
        }

        IReadOnlyList<SaveVaultEntry> retained = vault.ListSnapshots("slot0.rst");
        Assert.Equal(3, retained.Count);

        File.WriteAllBytes(slotPath, stateV1);
        string? prevPath = vault.BackupQuickSaveBeforeOverwrite(slotPath);
        Assert.NotNull(prevPath);
        File.WriteAllBytes(slotPath, stateV2);

        Assert.True(vault.TryUndoLastQuickSave(slotPath, out string restoredPath));
        Assert.Equal(slotPath, restoredPath);
        Assert.Equal(stateV1, File.ReadAllBytes(slotPath));
        Assert.False(vault.TryUndoLastQuickSave(slotPath, out _));

        _ = vault.CapturePreQuickLoadSnapshot(slotPath, stateV2);
        Assert.True(vault.TryUndoLastQuickLoad(slotPath, out byte[] restoredMem));
        Assert.Equal(stateV2, restoredMem);
        Assert.False(vault.TryUndoLastQuickLoad(slotPath, out _));
    }

    [Fact]
    public void SaveVaultManager_FailsClosedOnEscapedSlotPath()
    {
        string saveBase = Path.Combine(_tempRoot, "saves");
        Directory.CreateDirectory(saveBase);
        SaveVaultManager vault = SaveVaultManager.FromBaseSaveDirectory(saveBase);

        string escapedPath = Path.Combine(_tempRoot, "outside.rst");
        File.WriteAllText(escapedPath, "outside");

        _ = Assert.Throws<InvalidOperationException>(() => vault.CreateVaultSnapshot(escapedPath));
        _ = Assert.Throws<InvalidOperationException>(() => vault.BackupQuickSaveBeforeOverwrite(escapedPath));
    }

    [Fact]
    public void HdPackRecipeBridge_ValidatesCatalogRecipeHotReloadsAndRejectsIllegalTokens()
    {
        Directory.CreateDirectory(_tempRoot);
        string hdPacks = Path.Combine(_tempRoot, "hdpacks");
        string loosePack = Path.Combine(hdPacks, "clean-farm-pack");
        Directory.CreateDirectory(loosePack);
        File.WriteAllText(
            Path.Combine(loosePack, "pack.reTexture.json"),
            """{"packId":"clean-farm-hd","loadPriority":10,"author":"StreamItAll"}""");

        string zipPack = Path.Combine(hdPacks, "clean-subs.zip");
        using (ZipArchive zip = ZipFile.Open(zipPack, ZipArchiveMode.Create))
        {
            ZipArchiveEntry entry = zip.CreateEntry("pack.reSub.json");
            using StreamWriter writer = new(entry.Open());
            writer.Write("""{"packId":"clean-subs-en","loadPriority":5}""");
        }

        HdPackRecipeBridge bridge = HdPackRecipeBridge.FromDataDirectory(_tempRoot);
        Assert.True(bridge.Catalog.Assets.Count >= 6);
        Assert.True(bridge.Recipe.ShieldDynamicAnimlVramX >= HdTexturePackShield.DynamicAnimlVramXThreshold);
        Assert.Equal(64, bridge.ComputeRecipeFingerprintHex().Length);
        Assert.Equal(bridge.ComputeRecipeFingerprintHex(), bridge.ComputeRecipeFingerprintHex());
        Assert.Equal(2, bridge.LoadedPacks.Count);
        Assert.Equal("clean-farm-hd", bridge.LoadedPacks[0].PackId);
        Assert.Equal("clean-subs-en", bridge.LoadedPacks[1].PackId);

        int reloaded = bridge.ReloadPacks();
        Assert.Equal(2, reloaded);
        Assert.Equal(2, bridge.ReloadCount);

        string badPackDir = Path.Combine(hdPacks, "illegal-pack");
        Directory.CreateDirectory(badPackDir);
        File.WriteAllText(
            Path.Combine(badPackDir, "pack.reSub.json"),
            """{"packId":"bad","encodedScriptBody":"forbidden"}""");
        Assert.Throws<InvalidDataException>(() => bridge.ReloadPacks());
    }

    [Fact]
    public void GameModule_InitializesCompanionServicesUnderContainedDataDir()
    {
        Directory.CreateDirectory(_tempRoot);
        using var module = new HMBackToNatureGameModule();
        module.InitializeCompanionServices(_tempRoot);

        Assert.True(module.ManualProvider.SectionCount >= 5);
        Assert.NotNull(module.NotebookTracker);
        Assert.NotNull(module.SaveVault);
        Assert.NotNull(module.HdRecipeBridge);
    }
}
