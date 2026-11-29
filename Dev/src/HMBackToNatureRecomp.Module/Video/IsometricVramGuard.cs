// @module: HMBackToNatureRecomp.Module.Video.IsometricVramGuard
// @purpose: Validates 0x0E 5-table sprite banks, guards PS1 1024x512 VRAM sprite/display slots, detects 480i interlace mode, and gates widescreen projection for 4:3 default presentation.
// @depends-on: System.Buffers.Binary, reStation.Contracts, reStation.Core.Cpu, reStation.Core.Gpu
// @exports: VramRect, SpriteBank0EHeader, VramSpriteSlotRecord, GpuInterlaceState, IsometricVramGuard

using System.Buffers.Binary;
using reStation.Contracts;
using reStation.Core.Cpu;
using reStation.Core.Gpu;

namespace HMBackToNatureRecomp.Module.Video;

/// <summary>Axis-aligned PS1 VRAM region in 1024x512 halfword coordinate space.</summary>
public readonly record struct VramRect(int X, int Y, int Width, int Height)
{
    /// <summary>Gets whether this rectangle falls strictly inside PS1 1024x512 VRAM bounds with positive area.</summary>
    public bool IsWithinPsxVram =>
        Width > 0 && Height > 0 &&
        X >= 0 && Y >= 0 &&
        X + Width <= PsxGpu.VramWidth &&
        Y + Height <= PsxGpu.VramHeight;

    /// <summary>Returns true if this rectangle shares at least one texel with <paramref name="other"/>.</summary>
    public bool Intersects(VramRect other)
        => X < other.X + other.Width && X + Width > other.X &&
           Y < other.Y + other.Height && Y + Height > other.Y;
}

/// <summary>Parsed clean-room header for an HMBTN <c>0x0E</c> 5-table VRAM sprite bank.</summary>
public readonly record struct SpriteBank0EHeader(
    uint MagicType,
    ushort Section0Count,
    ushort Section1Count,
    ushort Section2Count,
    ushort Section3Count,
    ushort Section4Count,
    ushort HeaderFlags,
    uint Section0Offset,
    uint Section1Offset,
    uint Section2Offset,
    uint Section3Offset,
    uint Section4Offset,
    int TotalLengthBytes);

/// <summary>Registered VRAM allocation for a tracked <c>0x0E</c> sprite slot.</summary>
public sealed record VramSpriteSlotRecord(int SlotIndex, VramRect TextureRect, VramRect? ClutRect, uint SpriteMagic);

/// <summary>Decoded GPU scanout resolution and interlace flags from <c>GPUSTAT</c> / <see cref="PsxGpu"/>.</summary>
public readonly record struct GpuInterlaceState(
    uint RawGpuStat,
    int DisplayWidth,
    int DisplayHeight,
    bool IsInterlaced,
    bool IsVertical480,
    bool Is480i);

/// <summary>
/// Enforces clean-room bounds on HMBTN <c>0x0E</c> 5-table VRAM sprite packages, protects active display buffers
/// inside PS1 <c>1024x512</c> VRAM, tracks <c>480i</c> interlace transitions, and delegates Smart Isometric
/// <c>16:9</c>/<c>21:9</c> vs. <c>4:3</c> framing decisions to <see cref="SmartIsometricViewportPolicy"/>.
/// </summary>
public sealed class IsometricVramGuard : IRecompWidescreenProvider
{
    /// <summary>Magic type identifier for HMBTN 5-table sprite banks (<c>0x0E</c>).</summary>
    public const uint SpriteBank0EMagic = 0x0EU;

    /// <summary>Fixed byte size of <c>HmLzSpriteHeader</c> before section 0.</summary>
    public const int SpriteBankHeaderSizeBytes = 0x24;

    /// <summary>Expected stride (bytes) for table 0..3 entries inside a <c>0x0E</c> 5-table sprite pack.</summary>
    public const int Section0StrideBytes = 8;
    public const int Section1StrideBytes = 4;
    public const int Section2StrideBytes = 12;
    public const int Section3StrideBytes = 4;

    /// <summary>PS1 GPUSTAT MMIO register guest address.</summary>
    public const uint GpuStatAddress = 0x1F801814U;

    /// <summary>GPUSTAT bit 22: interlaced scanout active.</summary>
    public const uint GpuStatInterlaceBit = 0x0040_0000U;

    /// <summary>GPUSTAT bit 19: 480-line vertical resolution flag.</summary>
    public const uint GpuStatVertical480Bit = 0x0008_0000U;

    /// <summary>GPUSTAT bit 16: horizontal resolution selector bit (0/1/2/3 => 256/320/512/640).</summary>
    private const uint GpuStatHRes2Bit = 0x0001_0000U;
    private const uint GpuStatHResLowMask = 0x0006_0000U;

    private readonly Dictionary<int, VramSpriteSlotRecord> _spriteSlots = new();

    /// <summary>Gets the Smart Isometric widescreen and <c>4:3</c> HUD pinning policy.</summary>
    public SmartIsometricViewportPolicy ViewportPolicy { get; } = new();

    /// <summary>Gets the most recently observed GPU scanout and interlace state.</summary>
    public GpuInterlaceState CurrentDisplayState { get; private set; } = new(0U, 320, 240, false, false, false);

    /// <summary>Gets whether the GPU is currently operating in <c>480i</c> interlace mode.</summary>
    public bool Is480i => CurrentDisplayState.Is480i;

    /// <summary>Gets whether GPU interlace scanout (GPUSTAT bit 22) is active.</summary>
    public bool IsInterlaced => CurrentDisplayState.IsInterlaced;

    /// <summary>Gets the count of validated <c>0x0E</c> sprite banks seen by this guard.</summary>
    public int ValidatedSpriteBankCount { get; private set; }

    /// <summary>Gets the count of rejected VRAM or sprite-slot operations.</summary>
    public int GuardViolationCount { get; private set; }

    /// <summary>Gets active tracked VRAM sprite slots keyed by slot index.</summary>
    public IReadOnlyDictionary<int, VramSpriteSlotRecord> SpriteSlots => _spriteSlots;

    /// <summary>Clears tracked VRAM sprite slots and resets counters and display state to 320x240p.</summary>
    public void Reset()
    {
        _spriteSlots.Clear();
        ValidatedSpriteBankCount = 0;
        GuardViolationCount = 0;
        CurrentDisplayState = new GpuInterlaceState(0U, 320, 240, false, false, false);
    }

    /// <summary>Updates interlace and display geometry state from a live <see cref="IReStationCpu"/> (prefers <see cref="PsxCpu.Gpu"/> when available).</summary>
    public GpuInterlaceState UpdateFromCpu(IReStationCpu cpu)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        if (cpu is PsxCpu psxCpu)
            return UpdateFromGpu(psxCpu.Gpu);

        uint stat = cpu.Read32(GpuStatAddress);
        int width = DecodeHorizontalWidth(stat);
        int height = (stat & GpuStatInterlaceBit) != 0 && (stat & GpuStatVertical480Bit) != 0 ? 480 : 240;
        return UpdateFromGpuStat(stat, width, height);
    }

    /// <summary>Updates interlace and display geometry state directly from <see cref="PsxGpu"/>.</summary>
    public GpuInterlaceState UpdateFromGpu(PsxGpu gpu)
    {
        ArgumentNullException.ThrowIfNull(gpu);
        uint stat = gpu.ReadGpuStat();
        bool interlaced = gpu.IsInterlaced || (stat & GpuStatInterlaceBit) != 0;
        bool vertical480 = gpu.DisplayHeight >= 480 || (stat & GpuStatVertical480Bit) != 0;
        bool is480i = interlaced && vertical480;
        CurrentDisplayState = new GpuInterlaceState(stat, gpu.DisplayWidth, gpu.DisplayHeight, interlaced, vertical480, is480i);
        return CurrentDisplayState;
    }

    /// <summary>Evaluates raw <c>GPUSTAT</c> flags and optional dimensions into <see cref="CurrentDisplayState"/>.</summary>
    public GpuInterlaceState UpdateFromGpuStat(uint gpuStat, int? displayWidth = null, int? displayHeight = null)
    {
        bool interlaced = (gpuStat & GpuStatInterlaceBit) != 0;
        int width = displayWidth ?? DecodeHorizontalWidth(gpuStat);
        int height = displayHeight ?? (interlaced && (gpuStat & GpuStatVertical480Bit) != 0 ? 480 : 240);
        bool vertical480 = (gpuStat & GpuStatVertical480Bit) != 0 || height >= 480;
        bool is480i = interlaced && vertical480;
        CurrentDisplayState = new GpuInterlaceState(gpuStat, width, height, interlaced, vertical480, is480i);
        return CurrentDisplayState;
    }

    /// <summary>Parses and structurally validates an HMBTN <c>0x0E</c> 5-table sprite package header.</summary>
    public bool TryValidateSpriteBank0E(ReadOnlySpan<byte> packBytes, out SpriteBank0EHeader header, out string error)
    {
        header = default;
        if (packBytes.Length < SpriteBankHeaderSizeBytes)
        {
            GuardViolationCount++;
            error = $"0x0E sprite pack header requires at least {SpriteBankHeaderSizeBytes} bytes, found {packBytes.Length}.";
            return false;
        }

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(packBytes[0x00..0x04]);
        if (magic != SpriteBank0EMagic)
        {
            GuardViolationCount++;
            error = $"Invalid sprite bank magic 0x{magic:X8}; expected 0x{SpriteBank0EMagic:X8}.";
            return false;
        }

        ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(packBytes[0x04..0x06]);
        ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(packBytes[0x06..0x08]);
        ushort c2 = BinaryPrimitives.ReadUInt16LittleEndian(packBytes[0x08..0x0A]);
        ushort c3 = BinaryPrimitives.ReadUInt16LittleEndian(packBytes[0x0A..0x0C]);
        ushort c4 = BinaryPrimitives.ReadUInt16LittleEndian(packBytes[0x0C..0x0E]);
        ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(packBytes[0x0E..0x10]);

        uint off0 = BinaryPrimitives.ReadUInt32LittleEndian(packBytes[0x10..0x14]);
        uint off1 = BinaryPrimitives.ReadUInt32LittleEndian(packBytes[0x14..0x18]);
        uint off2 = BinaryPrimitives.ReadUInt32LittleEndian(packBytes[0x18..0x1C]);
        uint off3 = BinaryPrimitives.ReadUInt32LittleEndian(packBytes[0x1C..0x20]);
        uint off4 = BinaryPrimitives.ReadUInt32LittleEndian(packBytes[0x20..0x24]);

        uint expectedOff1 = off0 + (uint)c0 * Section0StrideBytes;
        uint expectedOff2 = off1 + (uint)c1 * Section1StrideBytes;
        uint expectedOff3 = off2 + (uint)c2 * Section2StrideBytes;
        uint expectedOff4 = off3 + (uint)c3 * Section3StrideBytes;

        if (off0 != SpriteBankHeaderSizeBytes ||
            off1 != expectedOff1 ||
            off2 != expectedOff2 ||
            off3 != expectedOff3 ||
            off4 != expectedOff4 ||
            off4 > (uint)packBytes.Length)
        {
            GuardViolationCount++;
            error = $"0x0E 5-table offset layout mismatch inside {packBytes.Length}-byte pack " +
                    $"(offs=[0x{off0:X},0x{off1:X},0x{off2:X},0x{off3:X},0x{off4:X}], expected=[0x24,0x{expectedOff1:X},0x{expectedOff2:X},0x{expectedOff3:X},0x{expectedOff4:X}]).";
            return false;
        }

        header = new SpriteBank0EHeader(magic, c0, c1, c2, c3, c4, flags, off0, off1, off2, off3, off4, packBytes.Length);
        ValidatedSpriteBankCount++;
        error = string.Empty;
        return true;
    }

    /// <summary>Validates VRAM rectangle bounds and protects active display scanout buffers from sprite texture overwrites.</summary>
    public bool TryValidateSpriteVramRect(VramRect textureRect, out string error, VramRect? clutRect = null, bool allowDisplayOverlap = false)
    {
        if (!textureRect.IsWithinPsxVram)
        {
            GuardViolationCount++;
            error = $"Sprite VRAM rect ({textureRect.X},{textureRect.Y},{textureRect.Width}x{textureRect.Height}) exceeds PS1 {PsxGpu.VramWidth}x{PsxGpu.VramHeight} VRAM bounds.";
            return false;
        }
        if (clutRect is { } clut && !clut.IsWithinPsxVram)
        {
            GuardViolationCount++;
            error = $"Sprite CLUT rect ({clut.X},{clut.Y},{clut.Width}x{clut.Height}) exceeds PS1 {PsxGpu.VramWidth}x{PsxGpu.VramHeight} VRAM bounds.";
            return false;
        }
        if (!allowDisplayOverlap && OverlapsProtectedDisplayRegion(textureRect))
        {
            GuardViolationCount++;
            error = $"Sprite VRAM rect ({textureRect.X},{textureRect.Y},{textureRect.Width}x{textureRect.Height}) overlaps active display framebuffer.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    /// <summary>Validates and registers a VRAM sprite slot record, guarding display scanout buffers and VRAM limits.</summary>
    public bool TryRegisterSpriteSlot(int slotIndex, VramRect textureRect, out string error, VramRect? clutRect = null, bool allowDisplayOverlap = false)
    {
        if (slotIndex < 0)
        {
            GuardViolationCount++;
            error = $"Sprite slot index ({slotIndex}) must be non-negative.";
            return false;
        }
        if (!TryValidateSpriteVramRect(textureRect, out error, clutRect, allowDisplayOverlap))
            return false;

        _spriteSlots[slotIndex] = new VramSpriteSlotRecord(slotIndex, textureRect, clutRect, SpriteBank0EMagic);
        return true;
    }

    /// <summary>Releases a tracked VRAM sprite slot by index.</summary>
    public bool ReleaseSpriteSlot(int slotIndex) => _spriteSlots.Remove(slotIndex);

    /// <summary>
    /// Gets whether Smart Isometric <c>16:9</c>/<c>21:9</c> framing is enabled in the current release track (<c>true</c> in v0.4.0+).
    /// </summary>
    public static bool IsTrueWidescreenSupportedInCurrentRelease => true;

    /// <inheritdoc />
    public bool IsActiveTrueWidescreenSupported(IReStationCpu cpu)
        => ViewportPolicy.IsWidescreenAllowed(cpu, this, out _);

    private bool OverlapsProtectedDisplayRegion(VramRect rect)
    {
        int dispW = Math.Clamp(CurrentDisplayState.DisplayWidth, 256, PsxGpu.VramWidth);
        if (CurrentDisplayState.Is480i || CurrentDisplayState.DisplayHeight >= 480)
        {
            var interlacedFb = new VramRect(0, 0, dispW, Math.Clamp(CurrentDisplayState.DisplayHeight, 480, PsxGpu.VramHeight));
            return rect.Intersects(interlacedFb);
        }

        int dispH = Math.Clamp(CurrentDisplayState.DisplayHeight, 240, 256);
        var buffer0 = new VramRect(0, 0, dispW, dispH);
        var buffer1 = new VramRect(0, dispH, dispW, Math.Min(dispH, PsxGpu.VramHeight - dispH));
        return rect.Intersects(buffer0) || (buffer1.Height > 0 && rect.Intersects(buffer1));
    }

    private static int DecodeHorizontalWidth(uint gpuStat)
    {
        if ((gpuStat & GpuStatHRes2Bit) != 0)
            return 368;
        return ((gpuStat & GpuStatHResLowMask) >> 17) switch
        {
            0 => 256,
            1 => 320,
            2 => 512,
            _ => 640,
        };
    }
}
