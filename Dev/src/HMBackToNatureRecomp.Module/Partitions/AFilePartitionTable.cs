// @module: HMBackToNatureRecomp.Module.Partitions.AFilePartitionTable
// @purpose: Clean-room parser and bounds validator for the 132-byte big/little-endian A_FILE.HDT partition offset table (33 offsets => 32 partitions).
// @depends-on: System.Buffers.Binary, HMBackToNatureRecomp.Module.Contracts
// @exports: AFileEndianness, AFileOffsetUnit, AFilePartitionEntry, AFilePartitionTable

using System.Buffers.Binary;
using HMBackToNatureRecomp.Module.Contracts;

namespace HMBackToNatureRecomp.Module.Partitions;

/// <summary>Byte ordering for A_FILE.HDT 32-bit partition offset tables.</summary>
public enum AFileEndianness
{
    Auto = 0,
    LittleEndian = 1,
    BigEndian = 2,
}

/// <summary>Address unit encoded inside a 33-entry A_FILE.HDT table.</summary>
public enum AFileOffsetUnit
{
    Auto = 0,
    Bytes = 1,
    Sectors = 2,
}

/// <summary>Clean-room metadata descriptor for one of the 32 A_FILE partitions.</summary>
/// <param name="Index">Zero-based partition index in [0..31].</param>
/// <param name="StartSector">Starting 2,048-byte CD-ROM sector offset inside A_FILE.BIN/DAT.</param>
/// <param name="SectorCount">Partition span in 2,048-byte CD-ROM sectors.</param>
/// <param name="ByteOffset">Starting byte offset inside A_FILE.BIN/DAT.</param>
/// <param name="ByteLength">Partition size in bytes.</param>
/// <param name="OverlaySpec">Optional matching overlay specification from <see cref="Slus01115ModuleConstants.Binaries"/>.</param>
public sealed record AFilePartitionEntry(
    int Index,
    uint StartSector,
    uint SectorCount,
    long ByteOffset,
    long ByteLength,
    Slus01115BinarySpec? OverlaySpec)
{
    /// <summary>Gets whether the partition has zero payload bytes.</summary>
    public bool IsEmpty => ByteLength == 0;
}

/// <summary>Validates and queries the 32 partitions indexed by the 132-byte A_FILE.HDT header.</summary>
public sealed class AFilePartitionTable
{
    /// <summary>Standard CD-ROM Mode 1 / Mode 2 Form 1 logical sector payload size in bytes.</summary>
    public const int SectorSizeBytes = 2048;

    private static readonly Dictionary<int, Slus01115BinarySpec> s_overlayByPartition = BuildOverlayLookup();
    private readonly AFilePartitionEntry[] _entries;

    private AFilePartitionTable(
        AFilePartitionEntry[] entries,
        long totalByteLength,
        AFileEndianness detectedEndianness,
        AFileOffsetUnit detectedUnit)
    {
        _entries = entries;
        TotalByteLength = totalByteLength;
        TotalSectorCount = checked((uint)(totalByteLength / SectorSizeBytes));
        DetectedEndianness = detectedEndianness;
        DetectedUnit = detectedUnit;
    }

    /// <summary>Gets all 32 partition descriptors.</summary>
    public IReadOnlyList<AFilePartitionEntry> Partitions => _entries;

    /// <summary>Gets the number of partitions (always 32).</summary>
    public int PartitionCount => _entries.Length;

    /// <summary>Gets the validated byte length of A_FILE.BIN/DAT (133,935,104 bytes on retail disc).</summary>
    public long TotalByteLength { get; }

    /// <summary>Gets the validated 2,048-byte sector count of A_FILE.BIN/DAT (65,398 sectors on retail disc).</summary>
    public uint TotalSectorCount { get; }

    /// <summary>Gets the byte order detected or selected while parsing A_FILE.HDT.</summary>
    public AFileEndianness DetectedEndianness { get; }

    /// <summary>Gets the offset unit (byte offsets vs sector indices) detected or selected while parsing.</summary>
    public AFileOffsetUnit DetectedUnit { get; }

    /// <summary>Parses a 132-byte A_FILE.HDT buffer, throwing <see cref="InvalidDataException"/> on malformed headers.</summary>
    /// <param name="hdtBytes">Raw 132-byte A_FILE.HDT header bytes.</param>
    /// <param name="expectedTotalDataBytes">Expected A_FILE.BIN/DAT total byte length, or 0 to validate any positive sector-aligned total.</param>
    /// <param name="endianness">Explicit or automatic endianness selection.</param>
    /// <param name="unit">Explicit or automatic byte-offset vs sector-index unit selection.</param>
    public static AFilePartitionTable Parse(
        ReadOnlySpan<byte> hdtBytes,
        long expectedTotalDataBytes = Slus01115ModuleConstants.AFileTotalSizeBytes,
        AFileEndianness endianness = AFileEndianness.Auto,
        AFileOffsetUnit unit = AFileOffsetUnit.Auto)
    {
        if (!TryParse(hdtBytes, out AFilePartitionTable? table, out string error, expectedTotalDataBytes, endianness, unit) || table is null)
            throw new InvalidDataException(error);
        return table;
    }

    /// <summary>Attempts to parse and validate a 132-byte A_FILE.HDT header without allocating or copying retail asset data.</summary>
    public static bool TryParse(
        ReadOnlySpan<byte> hdtBytes,
        out AFilePartitionTable? table,
        out string error,
        long expectedTotalDataBytes = Slus01115ModuleConstants.AFileTotalSizeBytes,
        AFileEndianness endianness = AFileEndianness.Auto,
        AFileOffsetUnit unit = AFileOffsetUnit.Auto)
    {
        table = null;
        if (hdtBytes.Length != Slus01115ModuleConstants.AFileHeaderSizeBytes)
        {
            error = $"Expected {Slus01115ModuleConstants.AFileHeaderSizeBytes}-byte A_FILE.HDT header, got {hdtBytes.Length} bytes.";
            return false;
        }
        if (expectedTotalDataBytes > 0 && expectedTotalDataBytes % SectorSizeBytes != 0)
        {
            error = $"Expected A_FILE data size ({expectedTotalDataBytes}) must be {SectorSizeBytes}-byte sector-aligned.";
            return false;
        }

        if (endianness == AFileEndianness.LittleEndian)
            return TryParseCore(hdtBytes, AFileEndianness.LittleEndian, unit, expectedTotalDataBytes, out table, out error);
        if (endianness == AFileEndianness.BigEndian)
            return TryParseCore(hdtBytes, AFileEndianness.BigEndian, unit, expectedTotalDataBytes, out table, out error);

        if (TryParseCore(hdtBytes, AFileEndianness.LittleEndian, unit, expectedTotalDataBytes, out table, out error))
            return true;
        if (TryParseCore(hdtBytes, AFileEndianness.BigEndian, unit, expectedTotalDataBytes, out table, out string beError))
            return true;

        error = $"A_FILE.HDT failed validation in both little-endian ({error}) and big-endian ({beError}).";
        return false;
    }

    /// <summary>Loads and validates A_FILE.HDT from disk and optionally verifies the backing A_FILE.BIN/DAT file length without loading retail bytes.</summary>
    public static AFilePartitionTable LoadFromFiles(
        string hdtPath,
        string? dataFilePath = null,
        long expectedTotalDataBytes = Slus01115ModuleConstants.AFileTotalSizeBytes,
        AFileEndianness endianness = AFileEndianness.Auto,
        AFileOffsetUnit unit = AFileOffsetUnit.Auto)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hdtPath);
        var hdtInfo = new FileInfo(hdtPath);
        if (!hdtInfo.Exists)
            throw new FileNotFoundException($"Missing A_FILE.HDT table at '{hdtPath}'.", hdtPath);
        if (hdtInfo.Length != Slus01115ModuleConstants.AFileHeaderSizeBytes)
            throw new InvalidDataException($"A_FILE.HDT at '{hdtPath}' must be {Slus01115ModuleConstants.AFileHeaderSizeBytes} bytes, found {hdtInfo.Length}.");

        Span<byte> headerBytes = stackalloc byte[Slus01115ModuleConstants.AFileHeaderSizeBytes];
        using (var fs = new FileStream(hdtPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            fs.ReadExactly(headerBytes);
        }

        AFilePartitionTable parsed = Parse(headerBytes, expectedTotalDataBytes, endianness, unit);
        if (!string.IsNullOrWhiteSpace(dataFilePath))
        {
            var dataInfo = new FileInfo(dataFilePath);
            if (!dataInfo.Exists)
                throw new FileNotFoundException($"Missing A_FILE data archive at '{dataFilePath}'.", dataFilePath);
            if (dataInfo.Length != parsed.TotalByteLength)
                throw new InvalidDataException($"A_FILE data size mismatch: expected {parsed.TotalByteLength} bytes from HDT, found {dataInfo.Length} bytes.");
        }
        return parsed;
    }

    /// <summary>Gets the validated partition descriptor for <paramref name="partitionIndex"/> (0..31).</summary>
    public AFilePartitionEntry GetPartition(int partitionIndex)
    {
        if ((uint)partitionIndex >= (uint)_entries.Length)
            throw new ArgumentOutOfRangeException(nameof(partitionIndex), partitionIndex, $"Partition index must be in [0..{_entries.Length - 1}].");
        return _entries[partitionIndex];
    }

    /// <summary>Attempts to retrieve the partition descriptor for <paramref name="partitionIndex"/> (0..31).</summary>
    public bool TryGetPartition(int partitionIndex, out AFilePartitionEntry entry)
    {
        if ((uint)partitionIndex >= (uint)_entries.Length)
        {
            entry = default!;
            return false;
        }
        entry = _entries[partitionIndex];
        return true;
    }

    /// <summary>Resolves the A_FILE partition mapped to an overlay executable ID from <see cref="Slus01115ModuleConstants.Binaries"/>.</summary>
    public bool TryGetPartitionForOverlay(int exeId, out AFilePartitionEntry entry)
    {
        entry = default!;
        Slus01115BinarySpec? spec = Slus01115ModuleConstants.TryGetBinaryByExeId(exeId);
        if (spec is null || spec.PartitionIndex < 0)
            return false;
        return TryGetPartition(spec.PartitionIndex, out entry);
    }

    /// <summary>Validates that a relative read window [offset, offset + length) fits strictly inside the given partition bounds.</summary>
    public bool ValidatePartitionRange(int partitionIndex, long relativeByteOffset, long byteLength, out string error)
    {
        if (!TryGetPartition(partitionIndex, out AFilePartitionEntry entry))
        {
            error = $"Partition index {partitionIndex} is out of bounds [0..{Slus01115ModuleConstants.AFilePartitionCount - 1}].";
            return false;
        }
        if (relativeByteOffset < 0 || byteLength < 0)
        {
            error = $"Partition {partitionIndex} slice offset ({relativeByteOffset}) and length ({byteLength}) must be non-negative.";
            return false;
        }
        if (relativeByteOffset > entry.ByteLength || byteLength > entry.ByteLength - relativeByteOffset)
        {
            error = $"Partition {partitionIndex} read [{relativeByteOffset}..{relativeByteOffset + byteLength}) exceeds size {entry.ByteLength}.";
            return false;
        }
        error = string.Empty;
        return true;
    }

    private static bool TryParseCore(
        ReadOnlySpan<byte> hdtBytes,
        AFileEndianness endianness,
        AFileOffsetUnit requestedUnit,
        long expectedTotalDataBytes,
        out AFilePartitionTable? table,
        out string error)
    {
        table = null;
        Span<uint> rawOffsets = stackalloc uint[Slus01115ModuleConstants.AFileOffsetCount];
        bool bigEndian = endianness == AFileEndianness.BigEndian;
        for (int i = 0; i < rawOffsets.Length; i++)
        {
            ReadOnlySpan<byte> slice = hdtBytes.Slice(i * 4, 4);
            rawOffsets[i] = bigEndian
                ? BinaryPrimitives.ReadUInt32BigEndian(slice)
                : BinaryPrimitives.ReadUInt32LittleEndian(slice);
        }

        if (rawOffsets[0] != 0)
        {
            error = $"First A_FILE.HDT offset must be 0, found 0x{rawOffsets[0]:X8}.";
            return false;
        }

        uint finalRaw = rawOffsets[Slus01115ModuleConstants.AFilePartitionCount];
        AFileOffsetUnit resolvedUnit = requestedUnit;
        if (resolvedUnit == AFileOffsetUnit.Auto)
        {
            if (expectedTotalDataBytes > 0)
            {
                if (finalRaw == (uint)expectedTotalDataBytes)
                    resolvedUnit = AFileOffsetUnit.Bytes;
                else if ((long)finalRaw * SectorSizeBytes == expectedTotalDataBytes)
                    resolvedUnit = AFileOffsetUnit.Sectors;
                else
                {
                    error = $"Final A_FILE.HDT entry ({finalRaw}) matches neither expected byte length ({expectedTotalDataBytes}) nor sector count ({expectedTotalDataBytes / SectorSizeBytes}).";
                    return false;
                }
            }
            else
            {
                bool allSectorAlignedBytes = true;
                for (int i = 0; i < rawOffsets.Length; i++)
                {
                    if (rawOffsets[i] % SectorSizeBytes != 0)
                    {
                        allSectorAlignedBytes = false;
                        break;
                    }
                }
                resolvedUnit = allSectorAlignedBytes && finalRaw >= SectorSizeBytes ? AFileOffsetUnit.Bytes : AFileOffsetUnit.Sectors;
            }
        }

        long totalBytes = resolvedUnit == AFileOffsetUnit.Bytes ? finalRaw : (long)finalRaw * SectorSizeBytes;
        if (totalBytes <= 0 || totalBytes % SectorSizeBytes != 0)
        {
            error = $"Resolved A_FILE total size ({totalBytes}) must be positive and {SectorSizeBytes}-byte sector-aligned.";
            return false;
        }
        if (expectedTotalDataBytes > 0 && totalBytes != expectedTotalDataBytes)
        {
            error = $"Resolved A_FILE total size ({totalBytes}) does not match expected {expectedTotalDataBytes} bytes.";
            return false;
        }

        var entries = new AFilePartitionEntry[Slus01115ModuleConstants.AFilePartitionCount];
        for (int i = 0; i < entries.Length; i++)
        {
            long startByte = resolvedUnit == AFileOffsetUnit.Bytes ? rawOffsets[i] : (long)rawOffsets[i] * SectorSizeBytes;
            long endByte = resolvedUnit == AFileOffsetUnit.Bytes ? rawOffsets[i + 1] : (long)rawOffsets[i + 1] * SectorSizeBytes;
            if (endByte < startByte)
            {
                error = $"Partition {i} offset regression: end {endByte} < start {startByte}.";
                return false;
            }
            if (startByte % SectorSizeBytes != 0 || endByte % SectorSizeBytes != 0)
            {
                error = $"Partition {i} offsets [{startByte}..{endByte}) are not aligned to {SectorSizeBytes}-byte sectors.";
                return false;
            }
            long byteLen = endByte - startByte;
            s_overlayByPartition.TryGetValue(i, out Slus01115BinarySpec? spec);
            entries[i] = new AFilePartitionEntry(
                Index: i,
                StartSector: checked((uint)(startByte / SectorSizeBytes)),
                SectorCount: checked((uint)(byteLen / SectorSizeBytes)),
                ByteOffset: startByte,
                ByteLength: byteLen,
                OverlaySpec: spec);
        }

        error = string.Empty;
        table = new AFilePartitionTable(entries, totalBytes, endianness, resolvedUnit);
        return true;
    }

    private static Dictionary<int, Slus01115BinarySpec> BuildOverlayLookup()
    {
        var map = new Dictionary<int, Slus01115BinarySpec>(Slus01115ModuleConstants.Binaries.Count);
        foreach (Slus01115BinarySpec spec in Slus01115ModuleConstants.Binaries)
        {
            if (spec.PartitionIndex >= 0)
                map[spec.PartitionIndex] = spec;
        }
        return map;
    }
}
