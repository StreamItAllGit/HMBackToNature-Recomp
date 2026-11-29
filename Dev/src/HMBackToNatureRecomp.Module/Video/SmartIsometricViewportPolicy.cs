// @module: HMBackToNatureRecomp.Module.Video.SmartIsometricViewportPolicy
// @purpose: Scene-aware Smart Isometric 16:9/21:9 framing policy with <=320 px compact indoor clamp, 480i/modal 4:3 fallback, and centered 4:3 HUD safe zone.
// @depends-on: System, System.Globalization, HMBackToNatureRecomp.Module.Contracts, reStation.Contracts
// @exports: HudSafeRect, SmartIsometricFramingDecision, SmartIsometricViewportPolicy

using System.Globalization;
using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Module.Video;

/// <summary>Centered <c>4:3</c> safe HUD/dialogue region computed inside a widescreen host viewport.</summary>
public readonly record struct HudSafeRect(int X, int Y, int Width, int Height, bool IsPinned4By3);

/// <summary>Result of evaluating Smart Isometric widescreen framing for the active guest frame.</summary>
public readonly record struct SmartIsometricFramingDecision(
    bool AllowWidescreen,
    string Reason,
    HudSafeRect HudSafeZone,
    bool IsCompactIndoorRoom);

/// <summary>
/// Evaluates <see cref="IReStationCpu"/> and <see cref="IsometricVramGuard"/> to allow Hor+ <c>16:9</c>/<c>21:9</c>
/// framing on wide outdoor isometric gameplay scenes while clamping compact <c>&lt;= 320 px</c> indoor rooms,
/// <c>480i</c> frames, area loading, fades, and modal UI overlays to <c>4:3</c>.
/// </summary>
public sealed class SmartIsometricViewportPolicy
{
    public const int DefaultIndoorWidthClampPx = 320;
    public const int MinIndoorWidthClampPx = 256;
    public const int MaxIndoorWidthClampPx = 640;
    public const uint FadeStateAddr = 0x8005E3C4U;

    private int _indoorWidthClampPx = DefaultIndoorWidthClampPx;

    /// <summary>Gets or sets the indoor room width threshold in native pixels (clamped <c>256..640</c>, default <c>320</c>).</summary>
    public int IndoorWidthClampPx
    {
        get => _indoorWidthClampPx;
        set => _indoorWidthClampPx = Math.Clamp(value, MinIndoorWidthClampPx, MaxIndoorWidthClampPx);
    }

    /// <summary>Gets or sets whether HUD, dialogue boxes, and portraits stay pinned inside the centered <c>4:3</c> safe zone.</summary>
    public bool IsHudPinned4By3 { get; set; } = true;

    /// <summary>Gets or sets whether sub-tick camera/actor smoothing is suppressed during <c>480i</c> interlace screens.</summary>
    public bool ShouldSuppress480iSmoothing { get; set; } = true;

    /// <summary>Optional active scene pixel width hint supplied by scene/tilemap detectors (<c>null</c> uses submode heuristics).</summary>
    public int? ActiveSceneWidthPx { get; set; }

    /// <summary>Applies normalized Standard 18 <c>metadataJson</c> module options onto this policy.</summary>
    public void ApplyControlOptions(IReadOnlyDictionary<string, string>? options)
    {
        if (options is null || options.Count == 0) return;
        if (options.TryGetValue("indoorWidthClampPx", out string? rawClamp) &&
            rawClamp is not null &&
            int.TryParse(rawClamp.AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int clampPx))
        {
            IndoorWidthClampPx = clampPx;
        }
        if (options.TryGetValue("isHudPinned4By3", out string? rawHud) && TryParseBool(rawHud, out bool hudPin))
        {
            IsHudPinned4By3 = hudPin;
        }
        if (options.TryGetValue("shouldSuppress480iSmoothing", out string? raw480i) && TryParseBool(raw480i, out bool suppress480i))
        {
            ShouldSuppress480iSmoothing = suppress480i;
        }
    }

    /// <summary>Evaluates whether true widescreen framing is safe for the current CPU/GPU frame state.</summary>
    public bool IsWidescreenAllowed(IReStationCpu cpu, IsometricVramGuard vramGuard, out string reason, int? sceneWidthPx = null)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        ArgumentNullException.ThrowIfNull(vramGuard);

        GpuInterlaceState display = vramGuard.UpdateFromCpu(cpu);
        if (display.Is480i || display.DisplayHeight >= 480)
        {
            reason = "480i-or-highres";
            return false;
        }

        uint activeOverlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        if (activeOverlayId is not (0x02U or 0x06U or 0x0EU or 0x0FU or 0x13U or 0x14U))
        {
            reason = $"non-gameplay-overlay-0x{activeOverlayId:X2}";
            return false;
        }

        uint submodeState = cpu.Read32(Slus01115ModuleConstants.SubmodeStateAddr);
        if (submodeState == 1U)
        {
            reason = "area-loading";
            return false;
        }

        if (cpu.Read32(FadeStateAddr) != 0U)
        {
            reason = "fade-transition";
            return false;
        }

        if (HasActiveModalOrDialogue(cpu))
        {
            reason = "modal-or-dialogue";
            return false;
        }

        int? effectiveWidth = sceneWidthPx ?? ActiveSceneWidthPx;
        if (effectiveWidth is { } w)
        {
            if (w <= IndoorWidthClampPx)
            {
                reason = "compact-indoor-room";
                return false;
            }
        }
        else if (submodeState == 2U && display.DisplayWidth <= IndoorWidthClampPx)
        {
            reason = "compact-indoor-room";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    /// <summary>Evaluates framing and computes the centered <c>4:3</c> HUD safe zone for the given host viewport size.</summary>
    public SmartIsometricFramingDecision EvaluateFraming(
        IReStationCpu cpu, IsometricVramGuard vramGuard, int viewportWidth, int viewportHeight, int? sceneWidthPx = null)
    {
        bool allowWide = IsWidescreenAllowed(cpu, vramGuard, out string reason, sceneWidthPx);
        bool isCompactIndoor = string.Equals(reason, "compact-indoor-room", StringComparison.Ordinal);
        HudSafeRect hudRect = ComputeHudSafeRect4By3(viewportWidth, viewportHeight);
        return new SmartIsometricFramingDecision(allowWide, reason, hudRect, isCompactIndoor);
    }

    /// <summary>Computes the centered <c>4:3</c> safe rectangle inside <paramref name="viewportWidth"/> x <paramref name="viewportHeight"/>.</summary>
    public HudSafeRect ComputeHudSafeRect4By3(int viewportWidth, int viewportHeight)
        => ComputeHudSafeRect4By3(viewportWidth, viewportHeight, IsHudPinned4By3);

    /// <summary>Computes a centered <c>4:3</c> safe HUD rectangle when <paramref name="pinTo4By3"/> is true.</summary>
    public static HudSafeRect ComputeHudSafeRect4By3(int viewportWidth, int viewportHeight, bool pinTo4By3 = true)
    {
        int vw = Math.Max(1, viewportWidth);
        int vh = Math.Max(1, viewportHeight);
        if (!pinTo4By3)
            return new HudSafeRect(0, 0, vw, vh, false);

        int safeW = Math.Clamp((int)Math.Round(vh * (4.0 / 3.0), MidpointRounding.AwayFromZero), 1, vw);
        int safeH = Math.Clamp((int)Math.Round(safeW * (3.0 / 4.0), MidpointRounding.AwayFromZero), 1, vh);
        int x = (vw - safeW) / 2;
        int y = (vh - safeH) / 2;
        return new HudSafeRect(x, y, safeW, safeH, true);
    }

    private static bool HasActiveModalOrDialogue(IReStationCpu cpu) =>
        cpu.Read8(Slus01115ModuleConstants.DialogueActiveAddr) != 0 ||
        (cpu.Read32(Slus01115ModuleConstants.CoreEngineFlags0Addr) & Slus01115ModuleConstants.CoreEngineUiModalMask) != 0U ||
        cpu.Read32(Slus01115ModuleConstants.Part11UiStateAddr) != 0U ||
        cpu.Read16(Slus01115ModuleConstants.Part11MapUiModalAddr) != 0 ||
        cpu.Read32(Slus01115ModuleConstants.Part11UiMenuModeAddr) != 0U ||
        cpu.Read32(Slus01115ModuleConstants.HudInventoryStateAddr) != 0U ||
        cpu.Read32(Slus01115ModuleConstants.ShopMenuStateAddr) != 0U;

    private static bool TryParseBool(string? raw, out bool value)
    {
        if (raw is null) { value = false; return false; }
        ReadOnlySpan<char> span = raw.AsSpan().Trim();
        if (span.Equals("true", StringComparison.OrdinalIgnoreCase) || span.Equals("on", StringComparison.OrdinalIgnoreCase) ||
            span.Equals("yes", StringComparison.OrdinalIgnoreCase) || span.Equals("1", StringComparison.Ordinal))
        {
            value = true;
            return true;
        }
        if (span.Equals("false", StringComparison.OrdinalIgnoreCase) || span.Equals("off", StringComparison.OrdinalIgnoreCase) ||
            span.Equals("no", StringComparison.OrdinalIgnoreCase) || span.Equals("0", StringComparison.Ordinal))
        {
            value = false;
            return true;
        }
        value = false;
        return false;
    }
}
