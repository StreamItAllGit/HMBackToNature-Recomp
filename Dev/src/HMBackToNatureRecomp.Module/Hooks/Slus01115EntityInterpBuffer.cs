// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115EntityInterpBuffer
// @purpose: Clean-room previous/current snapshot and teleport-safe sub-tick interpolation for Farmer, Chicken Coop, and Barn/NPC actors.
// @depends-on: System.Buffers.Binary, HMBackToNatureRecomp.Module.Contracts
// @exports: Slus01115EntityInterpBuffer

using System.Buffers.Binary;
using HMBackToNatureRecomp.Module.Contracts;

namespace HMBackToNatureRecomp.Module.Hooks;

/// <summary>
/// Captures previous and current <c>s32[3]</c> positions for Farmer (<c>0x80071B00</c>), Chicken Coop
/// (<c>0x800742EC</c>, 10 x <c>0xB4</c>), and Barn/NPC actors (<c>0x800749F4</c>, 20 x <c>0xB8</c>),
/// applying linear sub-tick interpolation with per-actor teleport rejection.
/// </summary>
internal sealed class Slus01115EntityInterpBuffer
{
    public const int CoopSlotCount = 10;
    public const int CoopStrideBytes = 0xB4;
    public const int CoopFlagsOffset = 0x00;
    public const int CoopPosOffset = 0x30;

    public const int BarnNpcSlotCount = 20;
    public const int BarnNpcStrideBytes = 0xB8;
    public const int BarnNpcFlagsOffset = 0x02;
    public const int BarnNpcPosOffset = 0x10;

    private const uint PsxRamMask = 0x001F_FFFFU;
    private const long MaxTeleportDelta = 65_536L;

    private readonly int[] _prevFarmer = new int[3];
    private readonly int[] _currFarmer = new int[3];
    private readonly ushort[] _prevCoopFlags = new ushort[CoopSlotCount];
    private readonly ushort[] _currCoopFlags = new ushort[CoopSlotCount];
    private readonly int[] _prevCoopPos = new int[CoopSlotCount * 3];
    private readonly int[] _currCoopPos = new int[CoopSlotCount * 3];
    private readonly ushort[] _prevNpcFlags = new ushort[BarnNpcSlotCount];
    private readonly ushort[] _currNpcFlags = new ushort[BarnNpcSlotCount];
    private readonly int[] _prevNpcPos = new int[BarnNpcSlotCount * 3];
    private readonly int[] _currNpcPos = new int[BarnNpcSlotCount * 3];
    private bool _hasPrev;

    public void Reset() => _hasPrev = false;

    public void CaptureCurrentFrame(ReadOnlySpan<byte> ram)
    {
        ReadVec3(ram, (int)(Slus01115ModuleConstants.FarmerPosAddr & PsxRamMask), _currFarmer, 0);
        ReadActorArray(ram, Slus01115ModuleConstants.CoopAnimalsAddr, CoopSlotCount, CoopStrideBytes, CoopFlagsOffset, CoopPosOffset, _currCoopFlags, _currCoopPos);
        ReadActorArray(ram, Slus01115ModuleConstants.BarnNpcActorsAddr, BarnNpcSlotCount, BarnNpcStrideBytes, BarnNpcFlagsOffset, BarnNpcPosOffset, _currNpcFlags, _currNpcPos);
        if (!_hasPrev)
        {
            CopyCurrToPrev();
            _hasPrev = true;
        }
    }

    public void CommitCurrentAsPrevious()
    {
        CopyCurrToPrev();
        _hasPrev = true;
    }

    public void ApplyInterpolatedEntities(Span<byte> ram, double alpha, Span<ulong> dirtyPageMask, ref bool hasDirtyPages)
    {
        if (!_hasPrev) return;

        if (!IsVec3SameOrJump(_prevFarmer, 0, _currFarmer, 0))
            WriteInterpolatedVec3(ram, (int)(Slus01115ModuleConstants.FarmerPosAddr & PsxRamMask), _prevFarmer, 0, _currFarmer, 0, alpha, dirtyPageMask, ref hasDirtyPages);

        ApplyActorArray(ram, Slus01115ModuleConstants.CoopAnimalsAddr, CoopSlotCount, CoopStrideBytes, CoopPosOffset, _prevCoopFlags, _currCoopFlags, _prevCoopPos, _currCoopPos, alpha, dirtyPageMask, ref hasDirtyPages);
        ApplyActorArray(ram, Slus01115ModuleConstants.BarnNpcActorsAddr, BarnNpcSlotCount, BarnNpcStrideBytes, BarnNpcPosOffset, _prevNpcFlags, _currNpcFlags, _prevNpcPos, _currNpcPos, alpha, dirtyPageMask, ref hasDirtyPages);
    }

    private void CopyCurrToPrev()
    {
        Array.Copy(_currFarmer, _prevFarmer, 3);
        Array.Copy(_currCoopFlags, _prevCoopFlags, CoopSlotCount);
        Array.Copy(_currCoopPos, _prevCoopPos, CoopSlotCount * 3);
        Array.Copy(_currNpcFlags, _prevNpcFlags, BarnNpcSlotCount);
        Array.Copy(_currNpcPos, _prevNpcPos, BarnNpcSlotCount * 3);
    }

    private static void ReadActorArray(
        ReadOnlySpan<byte> ram, uint baseGuestAddr, int count, int stride, int flagsOff, int posOff,
        ushort[] flagsDest, int[] posDest)
    {
        int baseOff = (int)(baseGuestAddr & PsxRamMask);
        for (int i = 0; i < count; i++)
        {
            int slotOff = baseOff + i * stride;
            if (slotOff + posOff + 12 > ram.Length) break;
            flagsDest[i] = BinaryPrimitives.ReadUInt16LittleEndian(ram.Slice(slotOff + flagsOff, 2));
            ReadVec3(ram, slotOff + posOff, posDest, i * 3);
        }
    }

    private static void ApplyActorArray(
        Span<byte> ram, uint baseGuestAddr, int count, int stride, int posOff,
        ushort[] prevFlags, ushort[] currFlags, int[] prevPos, int[] currPos, double alpha,
        Span<ulong> dirtyPageMask, ref bool hasDirtyPages)
    {
        int baseOff = (int)(baseGuestAddr & PsxRamMask);
        for (int i = 0; i < count; i++)
        {
            if (prevFlags[i] == 0 || currFlags[i] == 0) continue;
            int idx = i * 3;
            if (IsVec3SameOrJump(prevPos, idx, currPos, idx)) continue;
            WriteInterpolatedVec3(ram, baseOff + i * stride + posOff, prevPos, idx, currPos, idx, alpha, dirtyPageMask, ref hasDirtyPages);
        }
    }

    private static void ReadVec3(ReadOnlySpan<byte> ram, int offset, int[] dest, int destIndex)
    {
        if (offset < 0 || offset + 12 > ram.Length) return;
        dest[destIndex] = BinaryPrimitives.ReadInt32LittleEndian(ram.Slice(offset, 4));
        dest[destIndex + 1] = BinaryPrimitives.ReadInt32LittleEndian(ram.Slice(offset + 4, 4));
        dest[destIndex + 2] = BinaryPrimitives.ReadInt32LittleEndian(ram.Slice(offset + 8, 4));
    }

    private static void WriteInterpolatedVec3(
        Span<byte> ram, int offset, int[] prev, int prevIdx, int[] curr, int currIdx, double alpha,
        Span<ulong> dirtyPageMask, ref bool hasDirtyPages)
    {
        if (offset < 0 || offset + 12 > ram.Length) return;
        for (int axis = 0; axis < 3; axis++)
        {
            int p = prev[prevIdx + axis];
            int c = curr[currIdx + axis];
            int interp = p + (int)Math.Round((c - p) * alpha, MidpointRounding.AwayFromZero);
            BinaryPrimitives.WriteInt32LittleEndian(ram.Slice(offset + axis * 4, 4), interp);
        }
        int firstPage = offset >> 12;
        int lastPage = (offset + 11) >> 12;
        for (int pg = firstPage; pg <= lastPage; pg++)
            dirtyPageMask[pg >> 6] |= 1UL << (pg & 63);
        hasDirtyPages = true;
    }

    private static bool IsVec3SameOrJump(int[] prev, int prevIdx, int[] curr, int currIdx)
    {
        bool same = true;
        for (int axis = 0; axis < 3; axis++)
        {
            long delta = (long)curr[currIdx + axis] - prev[prevIdx + axis];
            if (delta != 0L)
            {
                same = false;
                if (Math.Abs(delta) > MaxTeleportDelta)
                    return true;
            }
        }
        return same;
    }
}
