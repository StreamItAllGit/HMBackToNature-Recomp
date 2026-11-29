// @module: HMBackToNatureRecomp.Module.Overlays.DualSlotOverlayTracker
// @purpose: Tracks concurrent Slot A (0x800B7E20) and Slot B (0x8012DDE8) overlays via .text-scoped SHA-256, Part 11 56-byte .bss overlap protection, and OVLY RSTX state serialization.
// @depends-on: System.Buffers.Binary, System.Security.Cryptography, reStation.Core.Saves, HMBackToNatureRecomp.Module.Contracts
// @exports: OverlayRamWriteImpact, DualSlotVerificationResult, DualSlotOverlayTracker

using System.Buffers.Binary;
using System.Security.Cryptography;
using HMBackToNatureRecomp.Module.Contracts;
using reStation.Core.Saves;

namespace HMBackToNatureRecomp.Module.Overlays;

/// <summary>Classifies whether a guest RAM write intersects protected dual-slot overlay text or the benign 56-byte .bss overlap window.</summary>
public enum OverlayRamWriteImpact
{
    None = 0,
    ProtectedSlotBBssOverlap = 1,
    ResidentTextOverwritten = 2,
    SlotATextOverwritten = 3,
    SlotBTextOverwritten = 4,
}

/// <summary>Result of verifying active Slot A and Slot B overlay .text regions against expected SHA-256 digests.</summary>
public sealed record DualSlotVerificationResult(
    bool IsValid,
    bool? SlotAValid,
    bool? SlotBValid,
    bool OverlapWindowExcluded,
    string? SlotAActualSha256,
    string? SlotBActualSha256,
    string Error);

/// <summary>
/// Tracks Slot A (<c>0x800B7E20</c>) and Slot B (<c>0x8012DDE8</c>) PS1 overlays independently,
/// protects the 56-byte Part 11 <c>.bss</c> tail overlap (<c>0x8012DDE8..0x8012DE20</c>) from false-positive corruption alerts,
/// and delegates <c>"OVLY"</c> RSTX save-state serialization to <see cref="DualSlotOverlayChunkCodec"/>.
/// </summary>
public sealed class DualSlotOverlayTracker
{
    /// <summary>Canonical RSTX trailer chunk identifier for overlay state ("OVLY").</summary>
    public const string RstxChunkTag = DualSlotOverlayChunkCodec.RstxChunkTag;

    /// <summary>Magic header ("HMOV") identifying Harvest Moon dual-slot overlay RSTX payloads.</summary>
    public const uint ChunkMagic = DualSlotOverlayChunkCodec.ChunkMagic;

    /// <summary>Current binary version of the serialized "OVLY" chunk payload.</summary>
    public const ushort ChunkFormatVersion = DualSlotOverlayChunkCodec.ChunkFormatVersion;

    /// <summary>Fixed byte length of a serialized v1 "OVLY" chunk payload.</summary>
    public const int ChunkSizeBytes = DualSlotOverlayChunkCodec.ChunkSizeBytes;

    private const uint PsxRamMask = 0x001F_FFFFU;
    private const uint ResidentPhysStart = Slus01115ModuleConstants.ResidentTextStart & PsxRamMask;
    private const uint ResidentPhysEnd = Slus01115ModuleConstants.ResidentTextEnd & PsxRamMask;
    private const uint MinOverlayPhysStart = Slus01115ModuleConstants.SlotARamBase & PsxRamMask;
    private const uint MaxProtectedPhysEnd = 0x0013_8000U;

    /// <summary>Gets the active Slot A overlay specification, or null if Slot A is unloaded.</summary>
    public Slus01115BinarySpec? ActiveSlotASpec { get; private set; }

    /// <summary>Gets the active Slot B overlay specification, or null if Slot B is unloaded.</summary>
    public Slus01115BinarySpec? ActiveSlotBSpec { get; private set; }

    /// <summary>Gets the active Slot A executable ID, or null if Slot A is empty.</summary>
    public int? ActiveSlotAExeId => ActiveSlotASpec?.ExeId;

    /// <summary>Gets the active Slot B executable ID, or null if Slot B is empty.</summary>
    public int? ActiveSlotBExeId => ActiveSlotBSpec?.ExeId;

    /// <summary>Gets the game-reported active overlay dispatch ID (from <c>ActiveOverlayIdAddr</c> or synced on activation).</summary>
    public byte ActiveGameOverlayId { get; private set; }

    /// <summary>Gets whether Slot A .text has been marked dirty by a write outside the protected overlap window.</summary>
    public bool IsSlotATextDirty { get; private set; }

    /// <summary>Gets whether Slot B .text has been marked dirty by a write outside the protected overlap window.</summary>
    public bool IsSlotBTextDirty { get; private set; }

    /// <summary>Gets how many writes inside the Part 11 Slot B .bss tail window (0x8012DDE8..0x8012DE20) were safely ignored.</summary>
    public long ProtectedOverlapWritesIgnored { get; private set; }

    /// <summary>Gets whether Part 11 (ExeId 3) in Slot A and a Slot B overlay are simultaneously co-resident.</summary>
    public bool IsPart11CoResidentWithSlotB => ActiveSlotASpec?.ExeId == 3 && ActiveSlotBSpec is not null;

    /// <summary>Resets tracked Slot A and Slot B residency state.</summary>
    public void Reset()
    {
        ActiveSlotASpec = null;
        ActiveSlotBSpec = null;
        ActiveGameOverlayId = 0;
        IsSlotATextDirty = false;
        IsSlotBTextDirty = false;
        ProtectedOverlapWritesIgnored = 0;
    }

    /// <summary>Activates an overlay by <paramref name="exeId"/> into its designated slot ("A" or "B") without clobbering the sibling slot.</summary>
    public Slus01115BinarySpec ActivateOverlay(int exeId)
    {
        Slus01115BinarySpec? spec = Slus01115ModuleConstants.TryGetBinaryByExeId(exeId);
        if (spec is null)
            throw new ArgumentOutOfRangeException(nameof(exeId), exeId, $"Unknown SLUS-01115 binary ExeId {exeId}.");
        if (!spec.IsOverlay)
            throw new ArgumentException($"Binary '{spec.PartName}' (ExeId {exeId}) is resident, not an overlay.", nameof(exeId));

        string normalizedSlot = DualSlotOverlayChunkCodec.NormalizeSlotTag(spec.Slot);
        if (string.Equals(normalizedSlot, "A", StringComparison.Ordinal))
        {
            ActiveSlotASpec = spec;
            IsSlotATextDirty = false;
        }
        else if (string.Equals(normalizedSlot, "B", StringComparison.Ordinal))
        {
            ActiveSlotBSpec = spec;
            IsSlotBTextDirty = false;
        }
        else
        {
            throw new InvalidOperationException($"Overlay '{spec.PartName}' has unsupported slot '{spec.Slot}'.");
        }

        ActiveGameOverlayId = spec.OverlayId;
        return spec;
    }

    /// <summary>Clears either Slot A ("A") or Slot B ("B") independently.</summary>
    public void ClearSlot(string slot)
    {
        string normalizedSlot = DualSlotOverlayChunkCodec.NormalizeSlotTag(slot);
        if (string.Equals(normalizedSlot, "A", StringComparison.Ordinal))
        {
            ActiveSlotASpec = null;
            IsSlotATextDirty = false;
        }
        else if (string.Equals(normalizedSlot, "B", StringComparison.Ordinal))
        {
            ActiveSlotBSpec = null;
            IsSlotBTextDirty = false;
        }
        else
        {
            throw new ArgumentException($"Slot must be 'A' or 'B', got '{slot}'.", nameof(slot));
        }
    }

    /// <summary>Synchronizes the tracked game overlay dispatch ID from guest RAM (<see cref="Slus01115ModuleConstants.ActiveOverlayIdAddr"/>).</summary>
    public byte SyncGameOverlayIdFromRam(ReadOnlySpan<byte> ram)
    {
        int phys = ToPhysicalRamOffset(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        if (phys + 4 <= ram.Length)
            ActiveGameOverlayId = unchecked((byte)BinaryPrimitives.ReadInt32LittleEndian(ram.Slice(phys, 4)));
        return ActiveGameOverlayId;
    }

    /// <summary>Returns true if [guestAddress, guestAddress + length) intersects the 56-byte Part 11 .bss / Slot B overlap window (0x8012DDE8..0x8012DE20).</summary>
    public static bool IsInSlotBBssOverlapWindow(uint guestAddress, int length = 1)
    {
        if (length <= 0)
            return false;
        uint physStart = guestAddress & PsxRamMask;
        uint physEnd = physStart + (uint)length;
        uint winStart = Slus01115ModuleConstants.Part11BssTailOverlapStart & PsxRamMask;
        uint winEnd = Slus01115ModuleConstants.Part11BssTailOverlapEnd & PsxRamMask;
        return physStart < winEnd && physEnd > winStart;
    }

    /// <summary>
    /// Classifies a guest RAM write and marks an overlay dirty only when its <c>.text</c> range is actually overwritten,
    /// explicitly ignoring writes inside the 56-byte Part 11 <c>.bss</c> / Slot B boundary window.
    /// </summary>
    public OverlayRamWriteImpact RecordGuestRamWrite(uint guestAddress, int length)
        => length <= 0 ? OverlayRamWriteImpact.None : RecordPhysicalRamWrite(guestAddress & PsxRamMask, (uint)length);

    /// <summary>Fast-path physical RAM write classifier avoiding redundant checks outside protected code segments.</summary>
    public OverlayRamWriteImpact RecordPhysicalRamWrite(uint physAddr, uint length)
    {
        if (length == 0U || physAddr >= MaxProtectedPhysEnd)
            return OverlayRamWriteImpact.None;
        uint physEnd = physAddr + length;
        if (physEnd <= ResidentPhysStart || (physAddr >= ResidentPhysEnd && physEnd <= MinOverlayPhysStart))
            return OverlayRamWriteImpact.None;

        int len = unchecked((int)length);
        if (physAddr < ResidentPhysEnd)
            return OverlayRamWriteImpact.ResidentTextOverwritten;

        uint guestAddress = 0x8000_0000U | physAddr;
        if (ActiveSlotASpec is { } slotA && RangesOverlap(guestAddress, len, slotA.TextStartAddress, slotA.TextSizeBytes))
        {
            IsSlotATextDirty = true;
            return OverlayRamWriteImpact.SlotATextOverwritten;
        }
        if (ActiveSlotBSpec is { } slotB && RangesOverlap(guestAddress, len, slotB.TextStartAddress, slotB.TextSizeBytes))
        {
            IsSlotBTextDirty = true;
            return OverlayRamWriteImpact.SlotBTextOverwritten;
        }
        if (IsInSlotBBssOverlapWindow(guestAddress, len))
        {
            ProtectedOverlapWritesIgnored++;
            return OverlayRamWriteImpact.ProtectedSlotBBssOverlap;
        }

        return OverlayRamWriteImpact.None;
    }

    /// <summary>Computes the lowercase SHA-256 digest strictly across <paramref name="spec"/>'s <c>.text</c> byte range in guest RAM.</summary>
    public static bool TryComputeTextSha256Hex(ReadOnlySpan<byte> ram, Slus01115BinarySpec spec, out string sha256Hex)
    {
        ArgumentNullException.ThrowIfNull(spec);
        int offset = ToPhysicalRamOffset(spec.TextStartAddress);
        if (spec.TextSizeBytes <= 0 || offset < 0 || offset + spec.TextSizeBytes > ram.Length ||
            (spec.IsOverlay && IsInSlotBBssOverlapWindow(spec.TextStartAddress, spec.TextSizeBytes)))
        {
            sha256Hex = string.Empty;
            return false;
        }

        Span<byte> digest = stackalloc byte[32];
        SHA256.HashData(ram.Slice(offset, spec.TextSizeBytes), digest);
        sha256Hex = Convert.ToHexString(digest).ToLowerInvariant();
        return true;
    }

    /// <summary>Identifies which Slot A or Slot B overlay from <see cref="Slus01115ModuleConstants.Binaries"/> currently matches guest RAM <c>.text</c> SHA-256.</summary>
    public static Slus01115BinarySpec? IdentifyOverlayInSlotFromRam(ReadOnlySpan<byte> ram, string slot)
    {
        string normalizedSlot = DualSlotOverlayChunkCodec.NormalizeSlotTag(slot);
        foreach (Slus01115BinarySpec spec in Slus01115ModuleConstants.Binaries)
        {
            if (spec.IsOverlay &&
                string.Equals(DualSlotOverlayChunkCodec.NormalizeSlotTag(spec.Slot), normalizedSlot, StringComparison.Ordinal) &&
                TryComputeTextSha256Hex(ram, spec, out string actual) &&
                string.Equals(actual, spec.TextSha256Hex, StringComparison.OrdinalIgnoreCase))
            {
                return spec;
            }
        }
        return null;
    }

    /// <summary>Verifies active Slot A and Slot B overlays in RAM strictly over their <c>.text</c> ranges, excluding the 56-byte <c>.bss</c> overlap.</summary>
    public DualSlotVerificationResult VerifyActiveSlotsInRam(ReadOnlySpan<byte> ram)
    {
        bool? slotAValid = VerifySlotText(ram, ActiveSlotASpec, out string? shaA);
        bool? slotBValid = VerifySlotText(ram, ActiveSlotBSpec, out string? shaB);
        bool overlapExcluded = ActiveSlotASpec?.ExeId == 3 || ActiveSlotBSpec is not null;

        if (slotAValid == false)
        {
            return new DualSlotVerificationResult(false, slotAValid, slotBValid, overlapExcluded, shaA, shaB,
                $"Slot A overlay '{ActiveSlotASpec!.PartName}' .text SHA-256 mismatch (expected {ActiveSlotASpec.TextSha256Hex}, got {shaA ?? "<out-of-range>"}).");
        }
        if (slotBValid == false)
        {
            return new DualSlotVerificationResult(false, slotAValid, slotBValid, overlapExcluded, shaA, shaB,
                $"Slot B overlay '{ActiveSlotBSpec!.PartName}' .text SHA-256 mismatch (expected {ActiveSlotBSpec.TextSha256Hex}, got {shaB ?? "<out-of-range>"}).");
        }

        IsSlotATextDirty = false;
        IsSlotBTextDirty = false;
        return new DualSlotVerificationResult(true, slotAValid, slotBValid, overlapExcluded, shaA, shaB, string.Empty);
    }

    /// <summary>Serializes active Slot A and Slot B overlay IDs into a deterministic 24-byte <c>"OVLY"</c> RSTX chunk payload.</summary>
    public byte[] SerializeOverlayChunk()
        => DualSlotOverlayChunkCodec.Serialize(ActiveGameOverlayId, ActiveSlotASpec, ActiveSlotBSpec);

    /// <summary>Creates a chunk dictionary containing <see cref="QuickSaveTrailer.ChunkOverlay"/> for <see cref="QuickSaveManager.Save"/>.</summary>
    public Dictionary<string, byte[]> CreateQuickSaveExtraChunks()
        => new(StringComparer.Ordinal) { [RstxChunkTag] = SerializeOverlayChunk() };

    /// <summary>Validates and parses a serialized <c>"OVLY"</c> RSTX chunk payload fail-closed.</summary>
    public static bool TryDeserializeOverlayChunk(ReadOnlySpan<byte> payload, out DualSlotOverlaySnapshot snapshot, out string error)
        => DualSlotOverlayChunkCodec.TryDeserialize(payload, out snapshot, out error);

    /// <summary>Restores active Slot A and Slot B overlay state atomically from a validated <c>"OVLY"</c> RSTX chunk.</summary>
    public bool TryRestoreFromOverlayChunk(ReadOnlySpan<byte> payload, out string error)
    {
        if (!DualSlotOverlayChunkCodec.TryDeserialize(payload, out DualSlotOverlaySnapshot snapshot, out error))
            return false;

        ActiveSlotASpec = snapshot.SlotAExeId is int aId ? Slus01115ModuleConstants.TryGetBinaryByExeId(aId) : null;
        ActiveSlotBSpec = snapshot.SlotBExeId is int bId ? Slus01115ModuleConstants.TryGetBinaryByExeId(bId) : null;
        ActiveGameOverlayId = snapshot.ActiveGameOverlayId;
        IsSlotATextDirty = false;
        IsSlotBTextDirty = false;
        return true;
    }

    /// <summary>Extracts and restores the <c>"OVLY"</c> chunk from a <see cref="QuickSaveManager.Load"/> chunk map.</summary>
    public bool TryRestoreFromQuickSaveChunks(IReadOnlyDictionary<string, byte[]> chunks, out string error)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        if (!chunks.TryGetValue(RstxChunkTag, out byte[]? ovlyBytes) || ovlyBytes is null)
        {
            error = $"Save-state trailer is missing required '{RstxChunkTag}' chunk.";
            return false;
        }
        return TryRestoreFromOverlayChunk(ovlyBytes, out error);
    }

    private static bool? VerifySlotText(ReadOnlySpan<byte> ram, Slus01115BinarySpec? spec, out string? actualSha)
    {
        actualSha = null;
        if (spec is null)
            return null;
        bool computed = TryComputeTextSha256Hex(ram, spec, out string actual);
        actualSha = computed ? actual : null;
        return computed && string.Equals(actual, spec.TextSha256Hex, StringComparison.OrdinalIgnoreCase);
    }

    private static int ToPhysicalRamOffset(uint guestAddress) => (int)(guestAddress & PsxRamMask);

    private static bool RangesOverlap(uint addrA, int lenA, uint addrB, int lenB)
    {
        if (lenA <= 0 || lenB <= 0)
            return false;
        uint aStart = addrA & PsxRamMask;
        uint aEnd = aStart + (uint)lenA;
        uint bStart = addrB & PsxRamMask;
        uint bEnd = bStart + (uint)lenB;
        return aStart < bEnd && aEnd > bStart;
    }
}
