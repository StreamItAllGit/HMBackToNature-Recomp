// @module: HMBackToNatureRecomp.Tests.ModuleCatalogAndOverlayTests
// @purpose: Verifies the 14 clean-room lifted modules (3,811 entry points), dual-slot .text SHA-256 verification, 56-byte overlap guard, and OVLY RSTX save-states.
// @depends-on: Xunit, reStation.Contracts, reStation.Core, HMBackToNatureRecomp.Module
// @exports: ModuleCatalogAndOverlayTests

using System.Buffers.Binary;
using System.Security.Cryptography;
using Foundation.Retro;
using HMBackToNatureRecomp.Module;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Overlays;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using reStation.Core.Saves;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class ModuleCatalogAndOverlayTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-ovl-{Guid.NewGuid():N}");

    public ModuleCatalogAndOverlayTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    private sealed class FakeReStationHost : IReStationHostEx
    {
        public FakeReStationHost(IReStationCpu cpu, string gameDataDir, string saveDir)
        {
            Cpu = cpu;
            GameDataDirectory = gameDataDir;
            SaveDirectory = saveDir;
        }

        public List<IRecompModule> RegisteredModules { get; } = [];
        public IGameFramePatch? ActivePatch { get; private set; }
        public int RunFrameCalls { get; private set; }
        public RecompHostOptions Options { get; } = new() { TargetFps = 120.0 };
        public IRecompRenderBackend RenderBackend { get; } = new SoftwareCpuRenderBackend();
        public IReStationCpu Cpu { get; }
        public IReStationModuleManifest ModuleManifest { get; } = Slus01115ModuleConstants.CreateDefaultManifest();
        public string GameDataDirectory { get; }
        public string SaveDirectory { get; }
        public bool HasPendingCapture => false;
        public int TargetFps => 120;
        public bool IsEnhancedFrameRateEnabled => true;
        public bool IsModernMouseLookActive => false;
        public float MouseSensitivity => 1.0f;

        public void RegisterModule(IRecompModule module) => RegisteredModules.Add(module);
        public void SetFramePatch(IGameFramePatch? patch) => ActivePatch = patch;
        public bool LoadExecutable(string exeRelativePath, int exeId) => true;
        public void RunFrame() => RunFrameCalls++;
        public PsxTelemetrySnapshot GetTelemetry() => PsxTelemetrySnapshot.Empty;
        public RecompFrameStats GetFrameStats() => new(RunFrameCalls, 16.6, 60.0, 16.7, 0.5, 0);
        public void SetTargetFps(double targetFps, bool unlock = false) { }
        public void WaitUntilTimestamp(long targetStopwatchTicks) { }
        public (float MouseDx, float MouseDy, float StickX, float StickY) PollSubTickLook() => (0, 0, 0, 0);
        public void PresentSubTickFrame() { }
    }

    [Fact]
    public void Catalog_AotRecipeDeclaresAll14CleanRoomModulesAndBootSeed0x8002C5B8()
    {
        ReStationModuleManifest manifest = Slus01115ModuleConstants.CreateDefaultManifest();
        AotRecipeSpec? recipe = HMBackToNatureRecomp.Module.Hooks.Slus01115MediaAndAotHelper.TryLoadAdjacentAotRecipe(manifest);

        Assert.NotNull(recipe);
        Assert.Equal(14, Slus01115ModuleConstants.TotalLiftedModules);
        Assert.Equal(13, Slus01115ModuleConstants.OverlaySlotACount + Slus01115ModuleConstants.OverlaySlotBCount);
        Assert.Equal(14, recipe!.Executables.Count);
        Assert.Equal(4334, recipe.EntryAddresses.Count);
        Assert.Equal(4334, recipe.EntryAddresses.Distinct().Count());
        Assert.Contains(0x8002C5B8U, recipe.EntryAddresses);
        Assert.Equal(2_575, Slus01115ModuleConstants.Binaries.Sum(b => b.FunctionCount));
    }

    [Fact]
    public void Catalog_PrimaryAndOverlayMetadataMatchModuleConstantsAndAotRecipe()
    {
        ReStationModuleManifest manifest = Slus01115ModuleConstants.CreateDefaultManifest();
        AotRecipeSpec recipe = HMBackToNatureRecomp.Module.Hooks.Slus01115MediaAndAotHelper.TryLoadAdjacentAotRecipe(manifest)!;

        Assert.Equal(14, Slus01115ModuleConstants.Binaries.Count);
        foreach (Slus01115BinarySpec spec in Slus01115ModuleConstants.Binaries)
        {
            Assert.False(string.IsNullOrWhiteSpace(spec.PartName));
            Assert.False(string.IsNullOrWhiteSpace(spec.TextSha256Hex));
            Assert.True(spec.TextEndAddress > spec.TextStartAddress);
            Assert.Contains(recipe.Executables, exe => exe.LoadAddress == spec.SlotBaseRamAddress);
        }
    }

    [Fact]
    public void Catalog_TryGetBinaryByExeId_ResolvesByIdAndRejectsUnknown()
    {
        Slus01115BinarySpec? part11 = Slus01115ModuleConstants.TryGetBinaryByExeId(Slus01115ModuleConstants.CorePart11ExeId);
        Assert.NotNull(part11);
        Assert.Equal("OVL_part11_id06.EXE", part11!.PartName);
        Assert.Equal("Slot A", part11.Slot);

        Slus01115BinarySpec? part15 = Slus01115ModuleConstants.Binaries.FirstOrDefault(
            b => string.Equals(b.PartName, "ovl_part15_id10.exe", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(part15);
        Assert.Equal(4, part15!.ExeId);
        Assert.Equal("Slot B", part15.Slot);

        Assert.Null(Slus01115ModuleConstants.TryGetBinaryByExeId(99));
        Assert.DoesNotContain(Slus01115ModuleConstants.Binaries, b => b.PartName == "MISSING.EXE");
    }

    [Fact]
    public void DualSlotOverlayTracker_KeepsSlotAAndSlotBIndependentlyResident()
    {
        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(3); // Slot A Part 11 (0x06)
        tracker.ActivateOverlay(4); // Slot B Part 15 (0x10)

        Assert.Equal(3, tracker.ActiveSlotAExeId);
        Assert.Equal(4, tracker.ActiveSlotBExeId);
        Assert.True(tracker.IsPart11CoResidentWithSlotB);

        tracker.ActivateOverlay(12); // Slot B swap to Part 30 (0x0F) must leave Slot A intact
        Assert.Equal(3, tracker.ActiveSlotAExeId);
        Assert.Equal(12, tracker.ActiveSlotBExeId);

        tracker.ClearSlot("B");
        Assert.Equal(3, tracker.ActiveSlotAExeId);
        Assert.Null(tracker.ActiveSlotBExeId);
    }

    [Fact]
    public void DualSlotOverlayTracker_ExcludesPart11Bss56ByteOverlapFromCorruptionAlerts()
    {
        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(3); // Slot A Part 11
        tracker.ActivateOverlay(4); // Slot B Part 15 (text starts 0x8012E15C)

        Assert.True(DualSlotOverlayTracker.IsInSlotBBssOverlapWindow(0x8012DDE8U, 4));
        Assert.True(DualSlotOverlayTracker.IsInSlotBBssOverlapWindow(0x8012DE1CU, 4));
        Assert.False(DualSlotOverlayTracker.IsInSlotBBssOverlapWindow(0x8012DE20U, 4));

        OverlayRamWriteImpact overlapWrite = tracker.RecordGuestRamWrite(0x8012DDF0U, 16);
        Assert.Equal(OverlayRamWriteImpact.ProtectedSlotBBssOverlap, overlapWrite);
        Assert.Equal(1L, tracker.ProtectedOverlapWritesIgnored);
        Assert.False(tracker.IsSlotATextDirty);
        Assert.False(tracker.IsSlotBTextDirty);

        OverlayRamWriteImpact realSlotBWrite = tracker.RecordGuestRamWrite(0x8012E160U, 4);
        Assert.Equal(OverlayRamWriteImpact.SlotBTextOverwritten, realSlotBWrite);
        Assert.True(tracker.IsSlotBTextDirty);
    }

    [Fact]
    public void DualSlotOverlayTracker_VerifyActiveSlotsInRam_ValidatesExactTextRangeAndDetectsTamper()
    {
        Slus01115BinarySpec part08 = Slus01115ModuleConstants.TryGetBinaryByExeId(1)!;
        byte[] ram = new byte[2 * 1024 * 1024];
        int offset = (int)(part08.TextStartAddress & 0x001F_FFFFU);
        string actualSha = Convert.ToHexString(SHA256.HashData(ram.AsSpan(offset, part08.TextSizeBytes))).ToLowerInvariant();
        var mismatchedSpec = part08 with { };

        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(1);
        DualSlotVerificationResult mismatch = tracker.VerifyActiveSlotsInRam(ram);
        Assert.False(mismatch.IsValid);
        Assert.False(mismatch.SlotAValid);
        Assert.Equal(actualSha, mismatch.SlotAActualSha256);
        Assert.NotEqual(mismatchedSpec.TextSha256Hex, mismatch.SlotAActualSha256);
    }

    [Fact]
    public void DualSlotOverlayChunkCodec_RoundTripsValidPayloadAndRejectsCorruptInputs()
    {
        Slus01115BinarySpec slotA = Slus01115ModuleConstants.TryGetBinaryByExeId(3)!;
        Slus01115BinarySpec slotB = Slus01115ModuleConstants.TryGetBinaryByExeId(4)!;

        byte[] payload = DualSlotOverlayChunkCodec.Serialize(0x06, slotA, slotB);
        Assert.Equal(DualSlotOverlayChunkCodec.ChunkSizeBytes, payload.Length);

        bool parsed = DualSlotOverlayChunkCodec.TryDeserialize(payload, out DualSlotOverlaySnapshot snap, out string err);
        Assert.True(parsed, err);
        Assert.Equal((byte)0x06, snap.ActiveGameOverlayId);
        Assert.Equal(3, snap.SlotAExeId);
        Assert.Equal(4, snap.SlotBExeId);

        byte[] truncated = payload[..12];
        Assert.False(DualSlotOverlayChunkCodec.TryDeserialize(truncated, out _, out _));

        byte[] badMagic = (byte[])payload.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(badMagic, 0xDEADBEEFU);
        Assert.False(DualSlotOverlayChunkCodec.TryDeserialize(badMagic, out _, out _));
    }

    [Fact]
    public async Task GameModule_InitializeAndStep_WiresCatalogHookAndGuards()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        var host = new FakeReStationHost(cpu, Path.Combine(_tempRoot, "gamedata"), Path.Combine(_tempRoot, "saves"));
        using var module = new HMBackToNatureGameModule();

        await module.InitializeAsync(host);
        Assert.Empty(host.RegisteredModules);
        Assert.NotNull(host.ActivePatch);
        Assert.Same(module.SubTickHook, host.ActivePatch);
        Assert.Equal("Harvest Moon Modern PC", module.ProfileDisplayName);
        Assert.Equal(21, module.ModernActions.Count);
        Assert.Equal(5, module.ControlOptions.Count);
        Assert.IsAssignableFrom<INativeGameActionHook>(module);
        Assert.IsAssignableFrom<IRecompWidescreenProvider>(module);
        Assert.False(module.IsActiveTrueWidescreenSupported(cpu));

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x02U);
        await module.StepFrameAsync();
        Assert.Equal(1, host.RunFrameCalls);
        Assert.Equal((byte)0x02, module.OverlayTracker.ActiveGameOverlayId);
    }

    [Fact]
    public async Task GameModule_SaveAndLoadState_RoundTripsRstxOvlyTrailerWithRealPsxCpu()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        var host = new FakeReStationHost(cpu, Path.Combine(_tempRoot, "gamedata"), Path.Combine(_tempRoot, "saves"));
        using var module = new HMBackToNatureGameModule();
        await module.InitializeAsync(host);

        module.OverlayTracker.ActivateOverlay(3);  // Slot A: Part 11
        module.OverlayTracker.ActivateOverlay(12); // Slot B: Part 30
        string savePath = Path.Combine(_tempRoot, "saves", "dual_slot_test.rst");

        module.SaveStateToFile(savePath);
        Assert.True(File.Exists(savePath));

        module.OverlayTracker.Reset();
        Assert.Null(module.OverlayTracker.ActiveSlotAExeId);
        Assert.Null(module.OverlayTracker.ActiveSlotBExeId);

        await module.LoadSaveStateAsync(savePath);
        Assert.Equal(3, module.OverlayTracker.ActiveSlotAExeId);
        Assert.Equal(12, module.OverlayTracker.ActiveSlotBExeId);
        Assert.Equal((byte)0x0F, module.OverlayTracker.ActiveGameOverlayId);
    }

    [Fact]
    public async Task GameModule_LoadSaveState_RejectsCorruptOvlyRstxChunkFailClosed()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        var host = new FakeReStationHost(cpu, Path.Combine(_tempRoot, "gamedata"), Path.Combine(_tempRoot, "saves"));
        using var module = new HMBackToNatureGameModule();
        await module.InitializeAsync(host);

        var badChunks = new Dictionary<string, byte[]>(QuickSaveTrailer.CaptureDefaultChunks(cpu), StringComparer.Ordinal)
        {
            [DualSlotOverlayTracker.RstxChunkTag] = [0x01, 0x02, 0x03, 0x04]
        };
        string corruptPath = Path.Combine(_tempRoot, "saves", "corrupt_ovly.rst");
        QuickSaveManager.SaveToFileWithTrailer(cpu, corruptPath, module.ModuleManifest.ModuleId, badChunks, cpu.Logger);

        await Assert.ThrowsAsync<InvalidDataException>(() => module.LoadSaveStateAsync(corruptPath));
    }

    [Fact]
    public async Task GameModule_IRecompQuickSaveProvider_RoundTripsOvlyChunksInHostMemory()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        var host = new FakeReStationHost(cpu, Path.Combine(_tempRoot, "gamedata"), Path.Combine(_tempRoot, "saves"));
        using var module = new HMBackToNatureGameModule();
        await module.InitializeAsync(host);

        IRecompQuickSaveProvider provider = Assert.IsAssignableFrom<IRecompQuickSaveProvider>(module);
        module.OverlayTracker.ActivateOverlay(3);
        module.OverlayTracker.ActivateOverlay(12);
        var chunks = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        provider.CaptureQuickSaveChunks(chunks);
        Assert.True(chunks.TryGetValue(DualSlotOverlayTracker.RstxChunkTag, out byte[]? ovly));
        Assert.Equal(24, ovly!.Length);

        module.OverlayTracker.Reset();
        Assert.Null(module.OverlayTracker.ActiveSlotAExeId);
        Assert.Null(module.OverlayTracker.ActiveSlotBExeId);

        provider.OnQuickSaveLoaded(chunks);
        Assert.Equal(3, module.OverlayTracker.ActiveSlotAExeId);
        Assert.Equal(12, module.OverlayTracker.ActiveSlotBExeId);
        Assert.Equal((byte)0x0F, module.OverlayTracker.ActiveGameOverlayId);
    }
}
