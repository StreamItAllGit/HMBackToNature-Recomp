// @module: HMBackToNatureRecomp.Module.Audio.Part9SoundbankInspector
// @purpose: Clean-room validator for Part 9 pBAV/pQES headers, 2,336-byte CD-ROM Mode 2 Form 2 XA sector headers, and the 0x180..0x1AA SPU/XA fade window.
// @depends-on: System.Buffers.Binary, reStation.Contracts, reStation.Core.Cpu
// @exports: PBavHeader, PQesHeader, XaForm2SectorHeader, XaFadeDirection, SpuStreamTelemetrySnapshot, Part9SoundbankInspector

using System.Buffers.Binary;
using reStation.Contracts;
using reStation.Core.Cpu;

namespace HMBackToNatureRecomp.Module.Audio;

/// <summary>Parsed header for a PS1 <c>pBAV</c> (VAB) soundbank located inside A_FILE Part 9.</summary>
public readonly record struct PBavHeader(
    uint Version,
    uint VabId,
    uint TotalSizeBytes,
    uint WaveformSizeBytes,
    ushort ProgramCount,
    ushort ToneCount,
    ushort VagCount,
    bool HasExtendedCounts);

/// <summary>Parsed header for a PS1 <c>pQES</c> (SEQ) sequence located inside A_FILE Part 9.</summary>
public readonly record struct PQesHeader(
    uint Version,
    ushort ResolutionPpqn,
    uint TempoMicrosecondsPerBeat,
    byte RhythmNumerator,
    byte RhythmDenominator);

/// <summary>Decoded 8-byte subheader and coding flags for a 2,336-byte CD-ROM Mode 2 Form 2 XA sector.</summary>
public readonly record struct XaForm2SectorHeader(
    byte FileNumber,
    byte ChannelNumber,
    byte Submode,
    byte CodingInfo,
    bool IsForm2,
    bool IsRealTime,
    bool IsAudioSector,
    bool IsEndOfFile,
    bool IsTrigger,
    int Channels,
    int SampleRateHz,
    int BitsPerSample,
    bool HasEmphasis);

/// <summary>Direction of observed main-volume envelope movement inside the <c>0x180..0x1AA</c> SPU window.</summary>
public enum XaFadeDirection
{
    Holding = 0,
    FadingIn = 1,
    FadingOut = 2,
    Muted = 3,
}

/// <summary>Snapshot of SPU <c>0x180..0x1AA</c> fade registers and live XA/SPU stream telemetry.</summary>
public sealed record SpuStreamTelemetrySnapshot(
    ushort MainVolumeLeftRaw,
    ushort MainVolumeRightRaw,
    ushort ReverbVolumeLeftRaw,
    ushort ReverbVolumeRightRaw,
    ushort SpuControlRaw,
    int PeakMainVolume,
    XaFadeDirection FadeDirection,
    bool IsSpuEnabled,
    bool IsSpuUnmuted,
    bool IsCdAudioEnabled,
    int ActiveVoiceCount,
    int PendingXaFrames,
    long XaFramesDecoded,
    long XaDrops,
    long OutputOverflows,
    double AudioFillRatio,
    long AudioUnderruns,
    long XaSectorsDelivered,
    IReadOnlyList<ushort> WindowRegisters);

/// <summary>
/// Inspects clean-room Part 9 <c>pBAV</c>/<c>pQES</c> audio headers, 2,336-byte CD-ROM Mode 2 Form 2 XA sectors,
/// and the PS1 SPU <c>0x180..0x1AA</c> XA fade register window alongside live stream counters.
/// </summary>
public sealed class Part9SoundbankInspector
{
    /// <summary>ASCII "pBAV" magic encoded as little-endian uint32.</summary>
    public const uint PBavMagicLittleEndian = 0x56414270U;

    /// <summary>ASCII "pQES" magic encoded as little-endian uint32.</summary>
    public const uint PQesMagicLittleEndian = 0x53455170U;

    /// <summary>Maximum sane SPU waveform size in PS1 VAB headers (2 MiB safety cap).</summary>
    public const uint MaxWaveformBytes = 0x0020_0000U;

    /// <summary>Exact Mode 2 Form 2 XA sector payload size in bytes (without 16-byte sync/address header).</summary>
    public const int XaForm2SectorSizeBytes = 2336;

    /// <summary>PS1 SPU MMIO base guest address.</summary>
    public const uint SpuIoBaseAddress = 0x1F801C00U;

    /// <summary>Start offset within SPU MMIO space for the main-volume / XA fade register window (0x1F801D80).</summary>
    public const uint SpuWindowStartOffset = 0x180U;

    /// <summary>Inclusive end offset within SPU MMIO space for the SPU control register window (0x1F801DAA).</summary>
    public const uint SpuWindowEndOffset = 0x1AAU;

    /// <summary>Number of 16-bit registers spanning 0x180..0x1AA inclusive.</summary>
    public const int SpuWindowRegisterCount = ((int)(SpuWindowEndOffset - SpuWindowStartOffset) / 2) + 1;

    private readonly ushort[] _lastRegs = new ushort[SpuWindowRegisterCount];
    private int? _lastPeakVolume;

    /// <summary>Gets the most recently captured SPU/XA telemetry snapshot.</summary>
    public SpuStreamTelemetrySnapshot? LastSnapshot { get; private set; }

    /// <summary>Gets how many fade transitions (fade-in or fade-out volume changes) have been observed.</summary>
    public int ObservedFadeTransitions { get; private set; }

    /// <summary>Resets tracked fade history and cached telemetry.</summary>
    public void Reset()
    {
        _lastPeakVolume = null;
        LastSnapshot = null;
        ObservedFadeTransitions = 0;
        Array.Clear(_lastRegs);
    }

    /// <summary>Returns true if <paramref name="guestAddress"/> lies within SPU window <c>0x1F801D80..0x1F801DAB</c> (<c>0x180..0x1AA</c>).</summary>
    public static bool IsAddressInSpuFadeWindow(uint guestAddress)
    {
        uint phys = guestAddress & 0x1FFF_FFFFU;
        uint start = (SpuIoBaseAddress & 0x1FFF_FFFFU) + SpuWindowStartOffset;
        uint end = (SpuIoBaseAddress & 0x1FFF_FFFFU) + SpuWindowEndOffset + 2U;
        return phys >= start && phys < end;
    }

    /// <summary>Validates a clean-room <c>pBAV</c> (VAB) soundbank header without mutating caller memory.</summary>
    public static bool TryValidatePBavHeader(ReadOnlySpan<byte> data, out PBavHeader header, out string error)
    {
        header = default;
        if (data.Length < 20)
        {
            error = $"pBAV header requires at least 20 bytes, found {data.Length}.";
            return false;
        }
        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(data[0x00..0x04]);
        if (magic != PBavMagicLittleEndian)
        {
            error = $"Invalid pBAV magic 0x{magic:X8}; expected 0x{PBavMagicLittleEndian:X8}.";
            return false;
        }

        uint version = BinaryPrimitives.ReadUInt32LittleEndian(data[0x04..0x08]);
        if (version is < 5U or > 7U)
        {
            error = $"Unsupported pBAV VAB version {version}; expected 5..7.";
            return false;
        }

        uint vabId = BinaryPrimitives.ReadUInt32LittleEndian(data[0x08..0x0C]);
        uint totalSize = BinaryPrimitives.ReadUInt32LittleEndian(data[0x0C..0x10]);
        uint waveformBytes = BinaryPrimitives.ReadUInt32LittleEndian(data[0x10..0x14]);
        if (waveformBytes >= MaxWaveformBytes)
        {
            error = $"pBAV waveform size 0x{waveformBytes:X} exceeds PS1 SPU limit 0x{MaxWaveformBytes:X}.";
            return false;
        }

        bool hasExtended = data.Length >= 26;
        ushort programs = hasExtended ? BinaryPrimitives.ReadUInt16LittleEndian(data[0x14..0x16]) : (ushort)0;
        ushort tones = hasExtended ? BinaryPrimitives.ReadUInt16LittleEndian(data[0x16..0x18]) : (ushort)0;
        ushort vags = hasExtended ? BinaryPrimitives.ReadUInt16LittleEndian(data[0x18..0x1A]) : (ushort)0;
        if (hasExtended && (programs > 128 || vags > 255))
        {
            error = $"pBAV counts out of PS1 bounds (programs={programs}, vags={vags}).";
            return false;
        }

        header = new PBavHeader(version, vabId, totalSize, waveformBytes, programs, tones, vags, hasExtended);
        error = string.Empty;
        return true;
    }

    /// <summary>Validates a clean-room <c>pQES</c> (SEQ) music sequence header with big-endian fields.</summary>
    public static bool TryValidatePQesHeader(ReadOnlySpan<byte> data, out PQesHeader header, out string error)
    {
        header = default;
        if (data.Length < 15)
        {
            error = $"pQES header requires at least 15 bytes, found {data.Length}.";
            return false;
        }
        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(data[0x00..0x04]);
        if (magic != PQesMagicLittleEndian)
        {
            error = $"Invalid pQES magic 0x{magic:X8}; expected 0x{PQesMagicLittleEndian:X8}.";
            return false;
        }

        uint version = BinaryPrimitives.ReadUInt32BigEndian(data[0x04..0x08]);
        ushort resolution = BinaryPrimitives.ReadUInt16BigEndian(data[0x08..0x0A]);
        uint tempo = ((uint)data[0x0A] << 16) | ((uint)data[0x0B] << 8) | data[0x0C];
        if (version > 16U)
        {
            error = $"Unsupported pQES SEQ version {version}.";
            return false;
        }
        if (resolution == 0 || tempo == 0)
        {
            error = $"Invalid pQES timing values (resolution={resolution}, tempo={tempo}).";
            return false;
        }

        header = new PQesHeader(version, resolution, tempo, data[0x0D], data[0x0E]);
        error = string.Empty;
        return true;
    }

    /// <summary>Validates a 2,336-byte CD-ROM Mode 2 Form 2 XA sector and decodes its 8-byte duplicate subheader.</summary>
    public static bool TryInspectXaForm2Sector(ReadOnlySpan<byte> sectorBytes, out XaForm2SectorHeader header, out string error)
    {
        header = default;
        if (sectorBytes.Length != XaForm2SectorSizeBytes)
        {
            error = $"Mode 2 Form 2 XA sector must be {XaForm2SectorSizeBytes} bytes, found {sectorBytes.Length}.";
            return false;
        }

        if (!sectorBytes[0..4].SequenceEqual(sectorBytes[4..8]))
        {
            error = "CD-ROM XA 8-byte subheader duplicate mismatch between bytes [0..3] and [4..7].";
            return false;
        }

        byte file = sectorBytes[0];
        byte channel = sectorBytes[1];
        byte submode = sectorBytes[2];
        byte coding = sectorBytes[3];

        bool isForm2 = (submode & 0x20) != 0;
        if (!isForm2)
        {
            error = $"CD-ROM sector submode 0x{submode:X2} does not have Form 2 bit (0x20) set.";
            return false;
        }

        bool isRealTime = (submode & 0x40) != 0;
        bool isAudio = (submode & 0x44) == 0x44;
        int channelMode = coding & 0x03;
        int rateMode = (coding & 0x0C) >> 2;
        int bpsMode = (coding & 0x30) >> 4;

        if (isAudio && (channelMode > 1 || rateMode > 1 || bpsMode > 1))
        {
            error = $"Unsupported XA-ADPCM coding info byte 0x{coding:X2} (channelMode={channelMode}, rateMode={rateMode}, bpsMode={bpsMode}).";
            return false;
        }

        int channels = channelMode == 1 ? 2 : 1;
        int sampleRate = rateMode == 1 ? 18900 : 37800;
        int bitsPerSample = bpsMode == 1 ? 8 : 4;

        header = new XaForm2SectorHeader(
            FileNumber: file,
            ChannelNumber: channel,
            Submode: submode,
            CodingInfo: coding,
            IsForm2: isForm2,
            IsRealTime: isRealTime,
            IsAudioSector: isAudio,
            IsEndOfFile: (submode & 0x80) != 0,
            IsTrigger: (submode & 0x10) != 0,
            Channels: channels,
            SampleRateHz: sampleRate,
            BitsPerSample: bitsPerSample,
            HasEmphasis: (coding & 0x40) != 0);
        error = string.Empty;
        return true;
    }

    /// <summary>Snapshots the <c>0x180..0x1AA</c> SPU XA fade register window and live SPU/CD-XA telemetry from <paramref name="cpu"/>.</summary>
    public SpuStreamTelemetrySnapshot CaptureTelemetry(IReStationCpu cpu)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        Span<ushort> regSpan = stackalloc ushort[SpuWindowRegisterCount];
        PsxCpu? psxCpu = cpu as PsxCpu;
        for (int i = 0; i < regSpan.Length; i++)
        {
            uint offset = SpuWindowStartOffset + (uint)(i * 2);
            regSpan[i] = psxCpu is not null ? psxCpu.Spu.Read16(offset) : cpu.Read16(SpuIoBaseAddress + offset);
        }

        int activeVoices = psxCpu?.Spu.ActiveVoiceCount ?? 0;
        int pendingXa = psxCpu?.Spu.PendingXaFrames ?? 0;
        long xaDecoded = psxCpu?.Spu.XaFramesDecoded ?? 0;
        long xaDrops = psxCpu?.Spu.XaDrops ?? 0;
        long overflows = psxCpu?.Spu.OutputOverflows ?? 0;
        double fillRatio = psxCpu?.Spu.AudioFillRatio ?? 0.0;
        long underruns = psxCpu?.Spu.AudioUnderruns ?? 0;
        long xaSectors = psxCpu?.CdRom.XaSectorsDelivered ?? 0;

        if (LastSnapshot is { } prevSnap &&
            prevSnap.FadeDirection is XaFadeDirection.Holding or XaFadeDirection.Muted &&
            _lastRegs.AsSpan().SequenceEqual(regSpan) &&
            prevSnap.ActiveVoiceCount == activeVoices &&
            prevSnap.PendingXaFrames == pendingXa &&
            prevSnap.XaFramesDecoded == xaDecoded &&
            prevSnap.XaDrops == xaDrops &&
            prevSnap.OutputOverflows == overflows &&
            prevSnap.AudioFillRatio == fillRatio &&
            prevSnap.AudioUnderruns == underruns &&
            prevSnap.XaSectorsDelivered == xaSectors)
        {
            return prevSnap;
        }

        regSpan.CopyTo(_lastRegs);
        ushort[] regs = regSpan.ToArray();
        ushort mvolL = regs[0];
        ushort mvolR = regs[1];
        ushort rvolL = regs[2];
        ushort rvolR = regs[3];
        ushort spuCnt = regs[SpuWindowRegisterCount - 1];

        int leftMag = DecodeFixedVolumeMagnitude(mvolL);
        int rightMag = DecodeFixedVolumeMagnitude(mvolR);
        int peakVol = Math.Max(leftMag, rightMag);

        bool spuEnabled = (spuCnt & 0x8000) != 0;
        bool spuUnmuted = (spuCnt & 0x4000) != 0;
        bool cdAudioEnabled = (spuCnt & 0x0001) != 0;

        XaFadeDirection fadeDir;
        if (!spuUnmuted || peakVol == 0)
        {
            fadeDir = XaFadeDirection.Muted;
        }
        else if (_lastPeakVolume is int prev && peakVol < prev)
        {
            fadeDir = XaFadeDirection.FadingOut;
            ObservedFadeTransitions++;
        }
        else if (_lastPeakVolume is int prevIn && peakVol > prevIn)
        {
            fadeDir = XaFadeDirection.FadingIn;
            ObservedFadeTransitions++;
        }
        else
        {
            fadeDir = XaFadeDirection.Holding;
        }
        _lastPeakVolume = peakVol;

        var snapshot = new SpuStreamTelemetrySnapshot(
            MainVolumeLeftRaw: mvolL,
            MainVolumeRightRaw: mvolR,
            ReverbVolumeLeftRaw: rvolL,
            ReverbVolumeRightRaw: rvolR,
            SpuControlRaw: spuCnt,
            PeakMainVolume: peakVol,
            FadeDirection: fadeDir,
            IsSpuEnabled: spuEnabled,
            IsSpuUnmuted: spuUnmuted,
            IsCdAudioEnabled: cdAudioEnabled,
            ActiveVoiceCount: activeVoices,
            PendingXaFrames: pendingXa,
            XaFramesDecoded: xaDecoded,
            XaDrops: xaDrops,
            OutputOverflows: overflows,
            AudioFillRatio: fillRatio,
            AudioUnderruns: underruns,
            XaSectorsDelivered: xaSectors,
            WindowRegisters: regs);

        LastSnapshot = snapshot;
        return snapshot;
    }

    private static int DecodeFixedVolumeMagnitude(ushort raw)
    {
        // PS1 SPU main volume: bit 15 = 0 for fixed 15-bit signed volume, bit 15 = 1 for sweep mode (low 7 bits level).
        if ((raw & 0x8000) != 0)
            return (raw & 0x007F) << 8;
        int signed = unchecked((short)((raw << 1)));
        return Math.Abs(signed >> 1);
    }
}
