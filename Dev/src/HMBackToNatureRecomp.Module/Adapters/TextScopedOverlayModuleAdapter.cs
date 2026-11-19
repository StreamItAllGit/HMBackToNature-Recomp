// @module: HMBackToNatureRecomp.Module.Adapters.TextScopedOverlayModuleAdapter
// @purpose: Restricts IOverlayRecompModule RAM integrity hashing strictly to immutable .text segments so mutable .data/.bss writes never invalidate AOT overlay dispatch.
// @depends-on: reStation.Contracts, reStation.Core.Aot, HMBackToNatureRecomp.Module.Contracts
// @exports: TextScopedOverlayModuleAdapter

using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;
using reStation.Core.Aot;

namespace HMBackToNatureRecomp.Module.Adapters;

/// <summary>
/// Wraps a compiled <see cref="IOverlayRecompModule"/> with immutable <c>.text</c>-scoped RAM verification metadata
/// from <see cref="Slus01115ModuleConstants.Binaries"/>.
/// </summary>
/// <remarks>
/// <c>PsxCpu.IsOverlayRamMatch</c> computes SHA-256 across <c>[LoadRamAddress, LoadRamAddress + ContentSizeBytes)</c>.
/// Raw lifted overlay modules span the full binary (including mutable <c>.data</c> and <c>.bss</c>), so runtime writes
/// such as Part 11 UI/HUD globals (<c>0x80126FE0</c>, <c>0x8012D52C</c>), the 56-byte Part 11 <c>.bss</c> tail
/// overlap (<c>0x8012DDE8..0x8012DE20</c>), and Part 27 mutable state (<c>0x800C4A24</c>) continually invalidate the
/// overlay SHA-256 digest and eject compiled overlays into Tier 3 JIT. Scoping <see cref="LoadRamAddress"/>,
/// <see cref="ContentSizeBytes"/>, and <see cref="ContentSha256Hex"/> strictly to <c>.text</c> keeps AOT overlays
/// resident while preserving exact instruction dispatch.
/// </remarks>
public sealed class TextScopedOverlayModuleAdapter : IOverlayRecompModule, IRecompCompiledEntryLookup
{
    private readonly IOverlayRecompModule _inner;
    private readonly Slus01115BinarySpec _spec;

    /// <summary>Initializes a <c>.text</c>-scoped adapter over <paramref name="inner"/> using <paramref name="spec"/>.</summary>
    public TextScopedOverlayModuleAdapter(IOverlayRecompModule inner, Slus01115BinarySpec spec)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _spec = spec ?? throw new ArgumentNullException(nameof(spec));
        if (!spec.IsOverlay)
            throw new ArgumentException($"Binary '{spec.PartName}' (ExeId {spec.ExeId}) is resident, not an overlay.", nameof(spec));
        if (inner.ExeId != spec.ExeId)
            throw new ArgumentException($"Overlay ExeId mismatch: inner={inner.ExeId}, spec={spec.ExeId} ('{spec.PartName}').", nameof(spec));
        if (spec.TextSizeBytes <= 0 || string.IsNullOrWhiteSpace(spec.TextSha256Hex))
            throw new ArgumentException($"Overlay '{spec.PartName}' requires positive TextSizeBytes and non-empty TextSha256Hex.", nameof(spec));
    }

    /// <summary>Gets the underlying compiled overlay module.</summary>
    public IOverlayRecompModule Inner => _inner;

    /// <summary>Gets the authoritative SLUS-01115 binary specification providing <c>.text</c> bounds and SHA-256.</summary>
    public Slus01115BinarySpec Spec => _spec;

    /// <inheritdoc />
    public int ExeId => _inner.ExeId;

    /// <inheritdoc />
    public string ExeName => _inner.ExeName;

    /// <inheritdoc />
    public uint TextStart => _inner.TextStart;

    /// <inheritdoc />
    public uint TextEnd => _inner.TextEnd;

    /// <inheritdoc />
    public uint LoadRamAddress => _spec.TextStartAddress;

    /// <inheritdoc />
    public int ContentSizeBytes => _spec.TextSizeBytes;

    /// <inheritdoc />
    public string ContentSha256Hex => _spec.TextSha256Hex;

    /// <inheritdoc />
    public bool TryExecuteFunction(IReStationCpu cpu, uint pc) => _inner.TryExecuteFunction(cpu, pc);

    /// <inheritdoc />
    public bool ContainsCompiledEntry(uint pc) => _inner is IRecompCompiledEntryLookup lookup
        ? lookup.ContainsCompiledEntry(pc)
        : pc >= TextStart && pc < TextEnd;
}
