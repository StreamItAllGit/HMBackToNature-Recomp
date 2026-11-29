// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115SubTickRamGuard
// @purpose: Enforces read-only guest RAM protection while InSubTickRender == true and manages baseline rollback, register backup, and camera + actor interpolation.
// @depends-on: System.Buffers.Binary, reStation.Contracts, reStation.Core.Cpu
// @exports: Slus01115SubTickRamGuard

using System.Buffers.Binary;
using System.Numerics;
using reStation.Contracts;
using reStation.Core.Cpu;

namespace HMBackToNatureRecomp.Module.Hooks;

/// <summary>
/// Manages pre-subtick RAM/CPU snapshots, enforces read-only guest RAM writes during
/// <see cref="IReStationCpu.InSubTickRender"/>, and interpolates <c>HmCameraIsoState</c> plus Farmer/Coop/Barn actors.
/// </summary>
internal sealed class Slus01115SubTickRamGuard : IDisposable
{
    public const uint CameraIsoStateAddr = 0x80061DE8U;
    private const int CameraInterpInt32Count = 7; // eye[3] + target[3] + roll
    private const uint PsxRamMask = 0x001F_FFFFU;
    private const uint PsxRamLimit = 0x0020_0000U;
    private const int DirtyPageShift = 12;
    private const int DirtyPageSize = 1 << DirtyPageShift;
    private const int DirtyMaskWords = (int)(PsxRamLimit >> (DirtyPageShift + 6));
    private const uint StackGuardFloorPhys = 0x001E_0000U;
    private const int MaxCameraTeleportDelta = 65536;

    private readonly int[] _prevCamera = new int[CameraInterpInt32Count];
    private readonly int[] _currCamera = new int[CameraInterpInt32Count];
    private readonly Slus01115EntityInterpBuffer _entities = new();
    private readonly uint[] _savedGpr = new uint[32];
    private readonly ulong[] _dirtyPageMask = new ulong[DirtyMaskWords];

    private PsxCpu? _attachedCpu;
    private byte[]? _ramSnapshot;
    private bool _hasBaselineSnapshot;
    private bool _hasPrevCamera;
    private bool _suppressRamGuard;
    private bool _hasDirtyPages;
    private uint _savedHi, _savedLo, _savedPc, _savedCop0Sr;

    public long WriteViolationCount { get; private set; }
    public uint LastViolationGuestAddress { get; private set; }

    public void AttachCpu(IReStationCpu cpu)
    {
        if (cpu is not PsxCpu psxCpu || ReferenceEquals(_attachedCpu, psxCpu))
            return;
        DetachCpu();
        _attachedCpu = psxCpu;
        psxCpu.Bus.OnRamWriteRange += HandleBusRamWrite;
    }

    public void DetachCpu()
    {
        if (_attachedCpu is null) return;
        _attachedCpu.Bus.OnRamWriteRange -= HandleBusRamWrite;
        _attachedCpu = null;
    }

    public void Dispose() => DetachCpu();

    public void Reset()
    {
        _hasPrevCamera = false;
        _entities.Reset();
        _hasBaselineSnapshot = false;
        _suppressRamGuard = false;
        _hasDirtyPages = false;
        Array.Clear(_dirtyPageMask);
        WriteViolationCount = 0;
        LastViolationGuestAddress = 0U;
    }

    public void ResetCameraHistory()
    {
        _hasPrevCamera = false;
        _entities.Reset();
    }

    public bool PrepareFrameCameraHistory(Span<byte> ram)
    {
        ReadCameraIsoState(ram, _currCamera);
        _entities.CaptureCurrentFrame(ram);
        if (!_hasPrevCamera || IsCameraJump(_prevCamera, _currCamera))
        {
            Array.Copy(_currCamera, _prevCamera, CameraInterpInt32Count);
            _entities.CommitCurrentAsPrevious();
            _hasPrevCamera = true;
            return false;
        }
        return true;
    }

    public void CommitCurrentCameraAsPrevious()
    {
        Array.Copy(_currCamera, _prevCamera, CameraInterpInt32Count);
        _entities.CommitCurrentAsPrevious();
    }

    public void CaptureBaseline(IReStationCpuEx cpuEx)
    {
        if (_ramSnapshot is null || _ramSnapshot.Length != cpuEx.Ram.Length)
            _ramSnapshot = new byte[cpuEx.Ram.Length];
        cpuEx.Ram.CopyTo(_ramSnapshot);
        _hasBaselineSnapshot = true;
        if (_hasDirtyPages)
        {
            Array.Clear(_dirtyPageMask);
            _hasDirtyPages = false;
        }
    }

    public void EnsureSubTickBaseline(IReStationCpuEx cpu, uint subFrameIndex)
    {
        AttachCpu(cpu);
        if (subFrameIndex == 0U || !_hasBaselineSnapshot)
        {
            ReadCameraIsoState(cpu.Ram, _currCamera);
            _entities.CaptureCurrentFrame(cpu.Ram);
            if (!_hasPrevCamera)
            {
                Array.Copy(_currCamera, _prevCamera, CameraInterpInt32Count);
                _entities.CommitCurrentAsPrevious();
                _hasPrevCamera = true;
            }
            CaptureBaseline(cpu);
        }
        else
        {
            RestoreBaseline(cpu);
        }
    }

    public void ApplyInterpolatedCamera(IReStationCpuEx cpu, uint subFrameIndex, uint totalSubFrames)
    {
        uint clampedTotal = Math.Max(1U, totalSubFrames);
        double alpha = Math.Clamp((double)(subFrameIndex + 1U) / clampedTotal, 0.0, 1.0);
        _suppressRamGuard = true;
        try
        {
            Span<byte> ram = cpu.Ram;
            int baseOff = (int)(CameraIsoStateAddr & PsxRamMask);
            if (baseOff + CameraInterpInt32Count * 4 <= ram.Length && !IsCameraSameOrJump(_prevCamera, _currCamera))
            {
                for (int i = 0; i < CameraInterpInt32Count; i++)
                {
                    int interp = _prevCamera[i] + (int)Math.Round((_currCamera[i] - _prevCamera[i]) * alpha, MidpointRounding.AwayFromZero);
                    BinaryPrimitives.WriteInt32LittleEndian(ram.Slice(baseOff + i * 4, 4), interp);
                }
                MarkDirtyRange((uint)baseOff, CameraInterpInt32Count * 4U);
            }
            _entities.ApplyInterpolatedEntities(ram, alpha, _dirtyPageMask, ref _hasDirtyPages);
        }
        finally
        {
            _suppressRamGuard = false;
        }
    }

    public void RestoreBaseline(IReStationCpuEx cpuEx)
    {
        if (!_hasBaselineSnapshot || _ramSnapshot is null || _ramSnapshot.Length != cpuEx.Ram.Length)
            return;

        if (_attachedCpu is null)
        {
            _suppressRamGuard = true;
            try { _ramSnapshot.CopyTo(cpuEx.Ram); }
            finally
            {
                _suppressRamGuard = false;
                if (_hasDirtyPages) { Array.Clear(_dirtyPageMask); _hasDirtyPages = false; }
            }
            return;
        }

        if (!_hasDirtyPages) return;

        _suppressRamGuard = true;
        try
        {
            Span<byte> dest = cpuEx.Ram;
            ReadOnlySpan<byte> src = _ramSnapshot;
            for (int w = 0; w < _dirtyPageMask.Length; w++)
            {
                ulong bits = _dirtyPageMask[w];
                if (bits == 0UL) continue;
                _dirtyPageMask[w] = 0UL;
                int pageBase = w << 6;
                while (bits != 0UL)
                {
                    int tz = BitOperations.TrailingZeroCount(bits);
                    bits &= bits - 1UL;
                    int offset = (pageBase + tz) << DirtyPageShift;
                    int count = Math.Min(DirtyPageSize, dest.Length - offset);
                    if (count > 0)
                        src.Slice(offset, count).CopyTo(dest.Slice(offset, count));
                }
            }
            _hasDirtyPages = false;
        }
        finally
        {
            _suppressRamGuard = false;
        }
    }

    public void SaveCpuRegisters(IReStationCpuEx cpuEx)
    {
        for (int i = 0; i < 32; i++) _savedGpr[i] = cpuEx.R[i];
        _savedHi = cpuEx.Hi; _savedLo = cpuEx.Lo; _savedPc = cpuEx.Pc; _savedCop0Sr = cpuEx.Cop0Sr;
    }

    public void RestoreCpuRegisters(IReStationCpuEx cpuEx)
    {
        for (int i = 1; i < 32; i++) cpuEx.R[i] = _savedGpr[i];
        cpuEx.Hi = _savedHi; cpuEx.Lo = _savedLo; cpuEx.Pc = _savedPc; cpuEx.Cop0Sr = _savedCop0Sr;
    }

    private void HandleBusRamWrite(uint physAddr, uint length)
    {
        if (_attachedCpu is null || !_attachedCpu.InSubTickRender || _suppressRamGuard || length == 0U)
            return;
        if (IsTransientCallStackWrite(_attachedCpu.R[29], physAddr, length))
        {
            MarkDirtyRange(physAddr, length);
            return;
        }

        WriteViolationCount++;
        LastViolationGuestAddress = 0x8000_0000U | physAddr;
        _attachedCpu.ShouldUnwind = true;
        if (_hasBaselineSnapshot && _ramSnapshot is not null && physAddr + length <= (uint)_ramSnapshot.Length)
            _ramSnapshot.AsSpan((int)physAddr, (int)length).CopyTo(_attachedCpu.Bus.Ram.AsSpan((int)physAddr, (int)length));
    }

    private void MarkDirtyRange(uint physAddr, uint length)
    {
        if (length == 0U || physAddr >= PsxRamLimit) return;
        uint end = Math.Min(PsxRamLimit - 1U, physAddr + length - 1U);
        int firstPage = (int)(physAddr >> DirtyPageShift);
        int lastPage = (int)(end >> DirtyPageShift);
        for (int p = firstPage; p <= lastPage; p++)
            _dirtyPageMask[p >> 6] |= 1UL << (p & 63);
        _hasDirtyPages = true;
    }

    private static bool IsTransientCallStackWrite(uint spRegister, uint physAddr, uint length)
    {
        uint spPhys = spRegister & PsxRamMask;
        if (spRegister < 0x8000_0000U || spPhys < StackGuardFloorPhys || spPhys >= PsxRamLimit)
            return false;
        uint writeEnd = physAddr + length;
        uint windowStart = spPhys >= 0x4000U ? spPhys - 0x4000U : StackGuardFloorPhys;
        uint windowEnd = Math.Min(PsxRamLimit, spPhys + 0x0400U);
        return physAddr >= windowStart && writeEnd <= windowEnd;
    }

    private static void ReadCameraIsoState(Span<byte> ram, int[] dest)
    {
        int baseOff = (int)(CameraIsoStateAddr & PsxRamMask);
        if (baseOff + CameraInterpInt32Count * 4 > ram.Length) return;
        for (int i = 0; i < CameraInterpInt32Count; i++)
            dest[i] = BinaryPrimitives.ReadInt32LittleEndian(ram.Slice(baseOff + i * 4, 4));
    }

    private static bool IsCameraJump(int[] prev, int[] curr)
    {
        for (int i = 0; i < 6; i++)
            if (Math.Abs((long)curr[i] - prev[i]) > MaxCameraTeleportDelta) return true;
        return false;
    }

    private static bool IsCameraSameOrJump(int[] prev, int[] curr)
    {
        bool same = true;
        for (int i = 0; i < CameraInterpInt32Count; i++)
        {
            long delta = (long)curr[i] - prev[i];
            if (delta != 0L)
            {
                same = false;
                if (i < 6 && Math.Abs(delta) > MaxCameraTeleportDelta) return true;
            }
        }
        return same;
    }
}
