// @module: HMBackToNatureRecomp.Tests.AFileAndMediaPipelineTests
// @purpose: Verifies A_FILE.HDT partition parsing, 0x0E VRAM/480i guards, Part 9 pBAV/pQES/XA/fade inspection, and sub-tick $gp + RO RAM guards.
// @depends-on: Xunit, reStation.Contracts, reStation.Core, HMBackToNatureRecomp.Module
// @exports: AFileAndMediaPipelineTests

using System.Buffers.Binary;
using Foundation.Retro;
using HMBackToNatureRecomp.Module.Audio;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Partitions;
using HMBackToNatureRecomp.Module.Video;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class AFileAndMediaPipelineTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"hmbtn-med-{Guid.NewGuid():N}");

    public AFileAndMediaPipelineTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    private sealed class MockSubTickHost : IReStationHostEx
    {
        public RecompHostOptions Options { get; } = new() { TargetFps = 120.0 };
        public IRecompRenderBackend RenderBackend { get; } = new SoftwareCpuRenderBackend();
        public IReStationCpu Cpu => throw new NotSupportedException();
        public IReStationModuleManifest ModuleManifest { get; } = Slus01115ModuleConstants.CreateDefaultManifest();
        public string GameDataDirectory => string.Empty;
        public string SaveDirectory => string.Empty;
        public bool HasPendingCapture => false;
        public int TargetFps { get; set; } = 120;
        public bool IsEnhancedFrameRateEnabled { get; set; } = true;
        public bool IsModernMouseLookActive => false;
        public float MouseSensitivity => 1.0f;

        public void RegisterModule(IRecompModule module) { }
        public void SetFramePatch(IGameFramePatch? patch) { }
        public bool LoadExecutable(string exeRelativePath, int exeId) => true;
        public void RunFrame() { }
        public PsxTelemetrySnapshot GetTelemetry() => PsxTelemetrySnapshot.Empty;
        public RecompFrameStats GetFrameStats() => new(0, 8.3, 120.0, 8.4, 0.5, 0);
        public void SetTargetFps(double targetFps, bool unlock = false) { }
        public List<long> WaitedTargets { get; } = [];
        public void WaitUntilTimestamp(long targetStopwatchTicks) => WaitedTargets.Add(targetStopwatchTicks);
        public (float MouseDx, float MouseDy, float StickX, float StickY) PollSubTickLook() => (0, 0, 0, 0);
        public void PresentSubTickFrame() { }
    }

    private static byte[] BuildSyntheticHdt(bool bigEndian, uint[]? customOffsets = null)
    {
        uint[] offsets = customOffsets ?? new uint[33];
        if (customOffsets is null)
        {
            uint step = 65_398U / 32U;
            for (int i = 0; i < 32; i++)
                offsets[i] = (uint)i * step;
            offsets[32] = 65_398U; // 65,398 * 2048 = 133,935,104 bytes
        }

        byte[] bytes = new byte[132];
        for (int i = 0; i < 33; i++)
        {
            Span<byte> slice = bytes.AsSpan(i * 4, 4);
            if (bigEndian) BinaryPrimitives.WriteUInt32BigEndian(slice, offsets[i]);
            else BinaryPrimitives.WriteUInt32LittleEndian(slice, offsets[i]);
        }
        return bytes;
    }

    [Fact]
    public void AFilePartitionTable_ParsesLittleEndianAndBigEndian132ByteHdt()
    {
        AFilePartitionTable le = AFilePartitionTable.Parse(BuildSyntheticHdt(bigEndian: false));
        Assert.Equal(32, le.PartitionCount);
        Assert.Equal(133_935_104L, le.TotalByteLength);
        Assert.Equal(65_398U, le.TotalSectorCount);
        Assert.Equal(AFileEndianness.LittleEndian, le.DetectedEndianness);

        AFilePartitionTable be = AFilePartitionTable.Parse(BuildSyntheticHdt(bigEndian: true));
        Assert.Equal(32, be.PartitionCount);
        Assert.Equal(133_935_104L, be.TotalByteLength);
        Assert.Equal(AFileEndianness.BigEndian, be.DetectedEndianness);
    }

    [Fact]
    public void AFilePartitionTable_MapsOverlayPartitionsAndRejectsMalformedHeaders()
    {
        AFilePartitionTable table = AFilePartitionTable.Parse(BuildSyntheticHdt(bigEndian: false));
        Assert.True(table.TryGetPartitionForOverlay(Slus01115ModuleConstants.CorePart11ExeId, out AFilePartitionEntry entry));
        Assert.Equal(11, entry.Index);
        Assert.Equal("OVL_part11_id06.EXE", entry.OverlaySpec!.PartName);
        Assert.False(table.TryGetPartitionForOverlay(0, out _));

        byte[] nonMonotonic = BuildSyntheticHdt(bigEndian: false);
        BinaryPrimitives.WriteUInt32LittleEndian(nonMonotonic.AsSpan(20, 4), 100U);
        BinaryPrimitives.WriteUInt32LittleEndian(nonMonotonic.AsSpan(24, 4), 50U);
        Assert.False(AFilePartitionTable.TryParse(nonMonotonic, out _, out _));
        Assert.False(AFilePartitionTable.TryParse(new byte[64], out _, out _));
    }

    [Fact]
    public void AFilePartitionTable_ValidatePartitionRange_EnforcesSectorBounds()
    {
        AFilePartitionTable table = AFilePartitionTable.Parse(BuildSyntheticHdt(bigEndian: false));
        AFilePartitionEntry p11 = table.GetPartition(11);

        Assert.True(table.ValidatePartitionRange(11, 0L, Math.Min(2048L, p11.ByteLength), out string okErr), okErr);
        Assert.False(table.ValidatePartitionRange(11, p11.ByteLength, 16L, out _));
        Assert.False(table.ValidatePartitionRange(99, 0L, 4L, out _));
    }

    [Fact]
    public void IsometricVramGuard_Validates0E5TableSpriteBankAndRejectsBadStrides()
    {
        var guard = new IsometricVramGuard();
        byte[] pack = new byte[0x24 + (2 * 8) + (1 * 4) + (1 * 12) + (3 * 4) + 16];
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(0x00, 4), 0x0EU);
        BinaryPrimitives.WriteUInt16LittleEndian(pack.AsSpan(0x04, 2), 2); // c0 (8B) -> +16
        BinaryPrimitives.WriteUInt16LittleEndian(pack.AsSpan(0x06, 2), 1); // c1 (4B) -> +4
        BinaryPrimitives.WriteUInt16LittleEndian(pack.AsSpan(0x08, 2), 1); // c2 (12B) -> +12
        BinaryPrimitives.WriteUInt16LittleEndian(pack.AsSpan(0x0A, 2), 3); // c3 (4B) -> +12
        BinaryPrimitives.WriteUInt16LittleEndian(pack.AsSpan(0x0C, 2), 1); // c4
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(0x10, 4), 0x24U);
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(0x14, 4), 0x24U + 16U);
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(0x18, 4), 0x24U + 20U);
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(0x1C, 4), 0x24U + 32U);
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(0x20, 4), 0x24U + 44U);

        Assert.True(guard.TryValidateSpriteBank0E(pack, out SpriteBank0EHeader hdr, out string err), err);
        Assert.Equal((ushort)2, hdr.Section0Count);
        Assert.Equal(1, guard.ValidatedSpriteBankCount);

        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(0x18, 4), 0x999U);
        Assert.False(guard.TryValidateSpriteBank0E(pack, out _, out _));
        Assert.Equal(1, guard.GuardViolationCount);
    }

    [Fact]
    public void IsometricVramGuard_ProtectsDisplayBuffersAndDetects480iInterlace()
    {
        var guard = new IsometricVramGuard();
        Assert.False(guard.TryRegisterSpriteSlot(0, new VramRect(64, 64, 64, 64), out _));
        Assert.True(guard.TryRegisterSpriteSlot(1, new VramRect(512, 0, 64, 64), out string err, new VramRect(512, 480, 16, 1)), err);

        uint gpustat480i = IsometricVramGuard.GpuStatInterlaceBit | IsometricVramGuard.GpuStatVertical480Bit;
        GpuInterlaceState state = guard.UpdateFromGpuStat(gpustat480i, 640, 480);
        Assert.True(state.Is480i);
        Assert.True(guard.Is480i);
        Assert.True(guard.IsInterlaced);
    }

    [Fact]
    public void Part9SoundbankInspector_ValidatesPBavAndPQesHeaders()
    {
        byte[] pbav = new byte[26];
        BinaryPrimitives.WriteUInt32LittleEndian(pbav.AsSpan(0x00, 4), Part9SoundbankInspector.PBavMagicLittleEndian);
        BinaryPrimitives.WriteUInt32LittleEndian(pbav.AsSpan(0x04, 4), 7U);
        BinaryPrimitives.WriteUInt32LittleEndian(pbav.AsSpan(0x0C, 4), 4096U);
        BinaryPrimitives.WriteUInt32LittleEndian(pbav.AsSpan(0x10, 4), 2048U);
        BinaryPrimitives.WriteUInt16LittleEndian(pbav.AsSpan(0x14, 2), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(pbav.AsSpan(0x16, 2), 32);
        BinaryPrimitives.WriteUInt16LittleEndian(pbav.AsSpan(0x18, 2), 24);

        Assert.True(Part9SoundbankInspector.TryValidatePBavHeader(pbav, out PBavHeader vab, out string vabErr), vabErr);
        Assert.Equal(7U, vab.Version);
        Assert.Equal((ushort)16, vab.ProgramCount);

        byte[] pqes = new byte[15];
        BinaryPrimitives.WriteUInt32LittleEndian(pqes.AsSpan(0x00, 4), Part9SoundbankInspector.PQesMagicLittleEndian);
        BinaryPrimitives.WriteUInt32BigEndian(pqes.AsSpan(0x04, 4), 1U);
        BinaryPrimitives.WriteUInt16BigEndian(pqes.AsSpan(0x08, 2), 480);
        pqes[0x0A] = 0x07; pqes[0x0B] = 0xA1; pqes[0x0C] = 0x20;
        pqes[0x0D] = 4; pqes[0x0E] = 4;

        Assert.True(Part9SoundbankInspector.TryValidatePQesHeader(pqes, out PQesHeader seq, out string seqErr), seqErr);
        Assert.Equal((ushort)480, seq.ResolutionPpqn);
        Assert.Equal(500_000U, seq.TempoMicrosecondsPerBeat);
    }

    [Fact]
    public void Part9SoundbankInspector_Decodes2336ByteMode2Form2XaSectors()
    {
        byte[] sector = new byte[Part9SoundbankInspector.XaForm2SectorSizeBytes];
        sector[0] = 1; sector[1] = 2; sector[2] = 0x64; sector[3] = 0x05; // Form2|RealTime|Audio, Stereo 18.9kHz 4-bit
        sector.AsSpan(0, 4).CopyTo(sector.AsSpan(4, 4));

        Assert.True(Part9SoundbankInspector.TryInspectXaForm2Sector(sector, out XaForm2SectorHeader xa, out string err), err);
        Assert.True(xa.IsForm2 && xa.IsRealTime && xa.IsAudioSector);
        Assert.Equal(2, xa.Channels);
        Assert.Equal(18_900, xa.SampleRateHz);
        Assert.Equal(4, xa.BitsPerSample);

        sector[6] = 0xFF;
        Assert.False(Part9SoundbankInspector.TryInspectXaForm2Sector(sector, out _, out _));
    }

    [Fact]
    public void Part9SoundbankInspector_Tracks0x180To0x1AAFadeTransitions()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        var inspector = new Part9SoundbankInspector();

        Assert.True(Part9SoundbankInspector.IsAddressInSpuFadeWindow(0x1F801D80U));
        Assert.True(Part9SoundbankInspector.IsAddressInSpuFadeWindow(0x1F801DAAU));
        Assert.False(Part9SoundbankInspector.IsAddressInSpuFadeWindow(0x1F801DACU));

        cpu.Spu.Write16(0x1AAU, 0xC001); // SPU enabled, unmuted, CD audio enabled
        cpu.Spu.Write16(0x180U, 0x3000);
        cpu.Spu.Write16(0x182U, 0x3000);
        SpuStreamTelemetrySnapshot s1 = inspector.CaptureTelemetry(cpu);
        Assert.True(s1.IsSpuEnabled && s1.IsSpuUnmuted && s1.IsCdAudioEnabled);
        Assert.Equal(XaFadeDirection.Holding, s1.FadeDirection);

        cpu.Spu.Write16(0x180U, 0x1000);
        cpu.Spu.Write16(0x182U, 0x1000);
        SpuStreamTelemetrySnapshot s2 = inspector.CaptureTelemetry(cpu);
        Assert.Equal(XaFadeDirection.FadingOut, s2.FadeDirection);
        Assert.Equal(1, inspector.ObservedFadeTransitions);
    }

    [Fact]
    public void Slus01115SubTickHook_ReadsGpVSyncStrideAndInhibitsSmoothingIn480iOrModal()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        var vram = new IsometricVramGuard();
        var tracker = new DualSlotOverlayTracker();
        tracker.ActivateOverlay(Slus01115ModuleConstants.CorePart11ExeId);
        var host = new MockSubTickHost();
        using var hook = new Slus01115SubTickHook(host, vram, tracker);

        cpu.R[28] = Slus01115ModuleConstants.VSyncStrideAddr;
        cpu.Write8(Slus01115ModuleConstants.VSyncStrideAddr, 2);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 2U);

        Assert.Equal((byte)2, Slus01115SubTickHook.ReadVSyncStride(cpu));
        Assert.True(hook.IsSubTickAllowed(cpu, out _, out int subFrames));
        Assert.Equal(4, subFrames);

        cpu.Gpu.WriteGp1(0x0800_0000U | 0x26U); // interlace + 480 vertical
        Assert.False(hook.IsSubTickAllowed(cpu, out string reason480i, out _));
        Assert.Equal("480i-interlace", reason480i);

        cpu.Gpu.WriteGp1(0x0800_0000U | 0x01U); // restore progressive
        cpu.Write32(Slus01115ModuleConstants.DialogueActiveAddr, 1U);
        Assert.False(hook.IsSubTickAllowed(cpu, out string modalReason, out _));
        Assert.Equal("modal-or-dialogue", modalReason);
    }

    [Fact]
    public void Slus01115SubTickHook_BlocksNonStackGuestRamWritesDuringSubTickRender()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        using var hook = new Slus01115SubTickHook();
        hook.AttachCpu(cpu);

        cpu.Write32(0x80090000U, 0xCAFEBABEU);
        hook.CaptureProtectedRamSnapshot(cpu);

        cpu.InSubTickRender = true;
        cpu.R[29] = 0x801F8000U;

        cpu.Write32(0x801F7FF0U, 0x11223344U);
        Assert.Equal(0L, hook.SubTickRamWriteViolationCount);
        Assert.False(cpu.ShouldUnwind);

        cpu.Write32(0x80090000U, 0xDEAD0001U);
        Assert.Equal(1L, hook.SubTickRamWriteViolationCount);
        Assert.True(cpu.ShouldUnwind);
        Assert.Equal(0x80090000U, hook.LastViolationGuestAddress);
        Assert.Equal(0xCAFEBABEU, cpu.Read32(0x80090000U));
    }

    private sealed class StubSubTickTargetModule : IRecompModule
    {
        public int ExeId => 0;
        public string ExeName => "SLUS_011.15";
        public uint TextStart => Slus01115SubTickHook.HmGpuSwapBuffersAndDrawOtPc;
        public uint TextEnd => Slus01115SubTickHook.HmGpuSwapBuffersAndDrawOtPc + 0x100U;
        public bool TryExecuteFunction(IReStationCpu cpu, uint pc)
        {
            if (pc != Slus01115SubTickHook.HmGpuSwapBuffersAndDrawOtPc) return false;
            cpu.Pc = cpu.R[31];
            return true;
        }
    }

    [Fact]
    public void Slus01115SubTickHook_RejectsTitleAndClockOverlaysAndClampsStallPacing()
    {
        using var backend = new SoftwareCpuRenderBackend();
        using var cpu = new PsxCpu(new RecompSettings { BackendId = PsxRenderBackendIds.Software }, _tempRoot, backend);
        cpu.RegisterModule(new StubSubTickTargetModule());
        var vram = new IsometricVramGuard();
        var tracker = new DualSlotOverlayTracker();
        var host = new MockSubTickHost();

        long now = 0L;
        using var hook = new Slus01115SubTickHook(host, vram, tracker, timestampProvider: () => now, tickFrequency: 1_000_000L, enableLiveSubTickExecution: true);
        cpu.R[28] = Slus01115ModuleConstants.VSyncStrideAddr;
        cpu.Write8(Slus01115ModuleConstants.VSyncStrideAddr, 2);

        // Slot A non-gameplay overlay 0x05 must block smoothing even when RAM overlay id is 0
        tracker.ActivateOverlay(Slus01115ModuleConstants.TitlePart10ExeId);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0U);
        Assert.False(hook.IsSubTickAllowed(cpu, out string slotAReason, out _));
        Assert.Equal("non-gameplay-overlay-0x05", slotAReason);

        // Activate Part 11 (0x06) in Slot A, then verify RAM overlays 0x0D and 0x0C are rejected
        tracker.ActivateOverlay(Slus01115ModuleConstants.CorePart11ExeId);
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x0DU);
        Assert.False(hook.IsSubTickAllowed(cpu, out string titleReason, out _));
        Assert.Equal("non-gameplay-overlay-0x0D", titleReason);

        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x0CU);
        Assert.False(hook.IsSubTickAllowed(cpu, out string clockReason, out _));
        Assert.Equal("non-gameplay-overlay-0x0C", clockReason);

        // First gameplay frame at 0x06 primes camera history and records _lastFrameTicks = 0
        cpu.Write32(Slus01115ModuleConstants.ActiveOverlayIdAddr, 0x06U);
        Assert.False(hook.TryInterceptCall(cpu, Slus01115SubTickHook.HmGpuSwapBuffersAndDrawOtPc));

        // Simulate a 10-second stall before next sub-tick invocation; budget must clamp to <= 2/60s and skip sleeping on last sub-frame
        now = 10_000_000L;
        host.WaitedTargets.Clear();
        Assert.False(hook.TryInterceptCall(cpu, Slus01115SubTickHook.HmGpuSwapBuffersAndDrawOtPc));
        Assert.Equal(4, hook.LastSubFramesPresented);
        Assert.Equal(3, host.WaitedTargets.Count);
        long maxBudget = (1_000_000L * 2L) / 60L;
        Assert.All(host.WaitedTargets, target => Assert.InRange(target - now, 1L, maxBudget));
    }
}
