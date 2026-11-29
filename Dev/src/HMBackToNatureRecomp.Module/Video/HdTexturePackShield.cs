// @module: HMBackToNatureRecomp.Module.Video.HdTexturePackShield
// @purpose: Clean-room <dataDir>\hdpacks\ wrapper with AppEnvironment containment and dynamic p11_animl (x >= 0x140 / texPage >= 5) VRAM shielding.
// @depends-on: System, Foundation.Core, reStation.Core.Enhancement
// @exports: HdTexturePackShield

using Foundation.Core;
using reStation.Core.Enhancement;

namespace HMBackToNatureRecomp.Module.Video;

/// <summary>
/// Wraps <see cref="HdTexturePackStore"/> strictly inside <c>&lt;dataDir&gt;\hdpacks\</c> via
/// <see cref="AppEnvironment.AssertPathContained"/> while shielding dynamic <c>p11_animl</c> character/portrait
/// VRAM transfers (<c>rect.X &gt;= 0x140</c> or <c>(texPage &amp; 0x0F) * 64 &gt;= 0x140</c>) from static overrides.
/// </summary>
public sealed class HdTexturePackShield
{
    /// <summary>Halfword VRAM X threshold separating static world textures from dynamic <c>p11_animl</c> uploads (<c>0x140 = 320</c>).</summary>
    public const int DynamicAnimlVramXThreshold = 0x140;

    private readonly HdTexturePackStore _store;
    private long _shieldedDynamicUploadCount;

    private HdTexturePackShield(HdTexturePackStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>Gets whether HD texture pack override lookup is enabled.</summary>
    public bool IsEnabled => _store.IsEnabled;

    /// <summary>Gets the contained <c>&lt;dataDir&gt;\hdpacks\</c> root directory, if configured.</summary>
    public string? PackRootDirectory => _store.PackRootDirectory;

    /// <summary>Gets the number of indexed override entries discovered inside <c>hdpacks\</c>.</summary>
    public int IndexedCount => _store.IndexedCount;

    /// <summary>Gets the number of decoded RGBA overrides currently cached in memory.</summary>
    public int CachedCount => _store.CachedCount;

    /// <summary>Gets the count of dynamic <c>p11_animl</c> VRAM lookups shielded from static override matching.</summary>
    public long ShieldedDynamicUploadCount => Interlocked.Read(ref _shieldedDynamicUploadCount);

    /// <summary>Gets the underlying <see cref="HdTexturePackStore"/> instance.</summary>
    public HdTexturePackStore Store => _store;

    /// <summary>Constructs a fail-closed <see cref="HdTexturePackShield"/> strictly contained inside <paramref name="dataDirectory"/>.</summary>
    public static HdTexturePackShield FromDataDirectory(string dataDirectory, bool isEnabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        string resolvedDataDir = Path.GetFullPath(dataDirectory);
        string hdPacksRoot = Path.GetFullPath(Path.Combine(resolvedDataDir, "hdpacks"));
        _ = AppEnvironment.AssertPathContained(hdPacksRoot, resolvedDataDir);
        if (Directory.Exists(hdPacksRoot) && (File.GetAttributes(hdPacksRoot) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException($"Fail-Closed Path Containment Violation: '{hdPacksRoot}' cannot be a reparse point.");

        return new HdTexturePackShield(HdTexturePackStore.FromDataDirectory(resolvedDataDir, isEnabled));
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="vramX"/> falls in the dynamic <c>p11_animl</c> non-display region (<c>&gt;= 0x140</c>).</summary>
    public static bool IsDynamicAnimlRegion(int vramX) => vramX >= DynamicAnimlVramXThreshold;

    /// <summary>Returns <see langword="true"/> when <paramref name="rect"/> starts in the dynamic <c>p11_animl</c> VRAM region (<c>X &gt;= 0x140</c>).</summary>
    public static bool IsDynamicAnimlRect(VramRect rect) => rect.X >= DynamicAnimlVramXThreshold;

    /// <summary>Returns <see langword="true"/> when <paramref name="texPage"/> addresses VRAM page <c>X &gt;= 0x140</c> (<c>(texPage &amp; 0x0F) * 64 &gt;= 0x140</c>).</summary>
    public static bool IsDynamicAnimlTexPage(ushort texPage) => ((texPage & 0x0F) * 64) >= DynamicAnimlVramXThreshold;

    /// <summary>Computes canonical lowercase SHA-256 hex digest for a 15-bit PS1 CLUT palette span.</summary>
    public static string ComputeClutSha256Hex(ReadOnlySpan<ushort> palette15)
        => HdTexturePackStore.ComputeClutSha256Hex(palette15);

    /// <summary>Computes canonical lowercase SHA-256 hex digest for a 15-bit PS1 VRAM texture rectangle span.</summary>
    public static string ComputeVramRectSha256Hex(ReadOnlySpan<ushort> pixels15)
        => HdTexturePackStore.ComputeVramRectSha256Hex(pixels15);

    /// <summary>Resets shield telemetry and clears decoded RGBA texture cache.</summary>
    public void Reset()
    {
        Interlocked.Exchange(ref _shieldedDynamicUploadCount, 0L);
        _store.ClearCache();
    }

    /// <summary>
    /// Attempts to resolve a decoded RGBA8 override for (<paramref name="clutSha256Hex"/>, <paramref name="rectSha256Hex"/>),
    /// returning <see langword="false"/> without mutating VRAM when the lookup targets a dynamic <c>p11_animl</c> region.
    /// </summary>
    public bool TryResolveOverride(
        int vramX,
        ushort texPage,
        string clutSha256Hex,
        string rectSha256Hex,
        out byte[] rgbaPixels,
        out int width,
        out int height)
    {
        if (IsDynamicAnimlRegion(vramX) || IsDynamicAnimlTexPage(texPage))
        {
            Interlocked.Increment(ref _shieldedDynamicUploadCount);
            rgbaPixels = Array.Empty<byte>();
            width = 0;
            height = 0;
            return false;
        }

        return _store.TryResolveRgba(clutSha256Hex, rectSha256Hex, out rgbaPixels, out width, out height);
    }

    /// <summary>Rect-based overload of <see cref="TryResolveOverride(int, ushort, string, string, out byte[], out int, out int)"/>.</summary>
    public bool TryResolveOverride(
        VramRect rect,
        ushort texPage,
        string clutSha256Hex,
        string rectSha256Hex,
        out byte[] rgbaPixels,
        out int width,
        out int height)
        => TryResolveOverride(rect.X, texPage, clutSha256Hex, rectSha256Hex, out rgbaPixels, out width, out height);
}
