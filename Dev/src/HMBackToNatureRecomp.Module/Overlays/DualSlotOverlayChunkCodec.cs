// @module: HMBackToNatureRecomp.Module.Overlays.DualSlotOverlayChunkCodec
// @purpose: Deterministic v1 binary codec and fail-closed validator for HMBackToNature "OVLY" RSTX save-state chunks (Slot A + Slot B residency).
// @depends-on: System.Buffers.Binary, reStation.Core.Saves, HMBackToNatureRecomp.Module.Contracts
// @exports: DualSlotOverlaySnapshot, DualSlotOverlayChunkCodec

using System.Buffers.Binary;
using HMBackToNatureRecomp.Module.Contracts;
using reStation.Core.Saves;

namespace HMBackToNatureRecomp.Module.Overlays;

/// <summary>Serializable snapshot of active Slot A and Slot B overlay executables and game overlay ID.</summary>
public readonly record struct DualSlotOverlaySnapshot(
    ushort FormatVersion,
    byte ActiveGameOverlayId,
    int? SlotAExeId,
    byte SlotAOverlayId,
    int? SlotBExeId,
    byte SlotBOverlayId);

/// <summary>Serializes and validates <c>"OVLY"</c> RSTX chunks compatible with <see cref="QuickSaveManager"/>.</summary>
public static class DualSlotOverlayChunkCodec
{
    /// <summary>Canonical RSTX trailer chunk identifier for overlay state ("OVLY").</summary>
    public const string RstxChunkTag = QuickSaveTrailer.ChunkOverlay;

    /// <summary>Magic header ("HMOV") identifying Harvest Moon dual-slot overlay RSTX payloads.</summary>
    public const uint ChunkMagic = 0x564F4D48U;

    /// <summary>Current binary version of the serialized "OVLY" chunk payload.</summary>
    public const ushort ChunkFormatVersion = 1;

    /// <summary>Fixed byte length of a serialized v1 "OVLY" chunk payload.</summary>
    public const int ChunkSizeBytes = 24;

    private const byte SlotFlagA = 0x01;
    private const byte SlotFlagB = 0x02;

    /// <summary>Serializes active Slot A and Slot B overlay specs into a deterministic 24-byte <c>"OVLY"</c> payload.</summary>
    public static byte[] Serialize(
        byte activeGameOverlayId,
        Slus01115BinarySpec? slotASpec,
        Slus01115BinarySpec? slotBSpec)
    {
        byte[] buffer = new byte[ChunkSizeBytes];
        Span<byte> span = buffer.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span[0..4], ChunkMagic);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..6], ChunkFormatVersion);
        span[6] = activeGameOverlayId;
        span[7] = (byte)((slotASpec is not null ? SlotFlagA : 0) | (slotBSpec is not null ? SlotFlagB : 0));
        BinaryPrimitives.WriteInt32LittleEndian(span[8..12], slotASpec?.ExeId ?? -1);
        span[12] = slotASpec?.OverlayId ?? 0;
        BinaryPrimitives.WriteInt32LittleEndian(span[16..20], slotBSpec?.ExeId ?? -1);
        span[20] = slotBSpec?.OverlayId ?? 0;
        return buffer;
    }

    /// <summary>Validates and parses a serialized <c>"OVLY"</c> RSTX chunk payload fail-closed.</summary>
    public static bool TryDeserialize(ReadOnlySpan<byte> payload, out DualSlotOverlaySnapshot snapshot, out string error)
    {
        snapshot = default;
        if (payload.Length != ChunkSizeBytes)
        {
            error = $"Invalid OVLY chunk length {payload.Length}; expected {ChunkSizeBytes} bytes.";
            return false;
        }
        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(payload[0..4]);
        if (magic != ChunkMagic)
        {
            error = $"Invalid OVLY chunk magic 0x{magic:X8}; expected 0x{ChunkMagic:X8}.";
            return false;
        }
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(payload[4..6]);
        if (version != ChunkFormatVersion)
        {
            error = $"Unsupported OVLY chunk version {version}; expected {ChunkFormatVersion}.";
            return false;
        }

        byte flags = payload[7];
        if ((flags & ~(SlotFlagA | SlotFlagB)) != 0)
        {
            error = $"Unsupported OVLY slot flags 0x{flags:X2}.";
            return false;
        }

        int rawSlotA = BinaryPrimitives.ReadInt32LittleEndian(payload[8..12]);
        byte slotAOvlId = payload[12];
        int rawSlotB = BinaryPrimitives.ReadInt32LittleEndian(payload[16..20]);
        byte slotBOvlId = payload[20];

        if (!TryValidateSlotEntry(flags, SlotFlagA, "A", rawSlotA, slotAOvlId, out int? validA, out error))
            return false;
        if (!TryValidateSlotEntry(flags, SlotFlagB, "B", rawSlotB, slotBOvlId, out int? validB, out error))
            return false;

        snapshot = new DualSlotOverlaySnapshot(version, payload[6], validA, slotAOvlId, validB, slotBOvlId);
        error = string.Empty;
        return true;
    }

    private static bool TryValidateSlotEntry(
        byte flags,
        byte slotBit,
        string expectedSlot,
        int exeId,
        byte expectedOverlayId,
        out int? resolvedExeId,
        out string error)
    {
        resolvedExeId = null;
        if ((flags & slotBit) == 0)
        {
            if (exeId != -1)
            {
                error = $"OVLY slot {expectedSlot} is marked inactive yet carries ExeId {exeId}.";
                return false;
            }
            error = string.Empty;
            return true;
        }

        Slus01115BinarySpec? spec = Slus01115ModuleConstants.TryGetBinaryByExeId(exeId);
        if (spec is null || !spec.IsOverlay)
        {
            error = $"OVLY slot {expectedSlot} references invalid overlay ExeId {exeId}.";
            return false;
        }
        string actualSlot = NormalizeSlotTag(spec.Slot);
        if (!string.Equals(actualSlot, expectedSlot, StringComparison.Ordinal))
        {
            error = $"OVLY ExeId {exeId} ('{spec.PartName}') belongs to Slot {actualSlot}, not Slot {expectedSlot}.";
            return false;
        }
        if (spec.OverlayId != expectedOverlayId)
        {
            error = $"OVLY slot {expectedSlot} ExeId {exeId} overlay ID mismatch: header has 0x{expectedOverlayId:X2}, expected 0x{spec.OverlayId:X2}.";
            return false;
        }
        resolvedExeId = exeId;
        error = string.Empty;
        return true;
    }

    internal static string NormalizeSlotTag(string? rawSlot) => rawSlot?.Trim().ToUpperInvariant() switch
    {
        "A" or "SLOT A" => "A",
        "B" or "SLOT B" => "B",
        _ => rawSlot?.Trim() ?? string.Empty
    };
}
