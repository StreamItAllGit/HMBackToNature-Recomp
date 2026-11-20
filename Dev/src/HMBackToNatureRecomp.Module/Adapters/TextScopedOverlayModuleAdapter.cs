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
/// from <see cref="Slus01115ModuleConstants.Binaries"/>, implementing <see cref="ITextScopedOverlayRecompModule"/>
/// so <c>reSlate v0.3.0-hf.3+</c> restricts overlay hash checks strictly to immutable executable code.
/// </summary>
public sealed class TextScopedOverlayModuleAdapter : ITextScopedOverlayRecompModule, IRecompCompiledEntryLookup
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
    public uint VerifiedTextStart => _spec.TextStartAddress;

    /// <inheritdoc />
    public int VerifiedTextSizeBytes => _spec.TextSizeBytes;

    /// <inheritdoc />
    public string TextSha256Hex => _spec.TextSha256Hex;

    /// <inheritdoc />
    public bool TryExecuteFunction(IReStationCpu cpu, uint pc) => _inner.TryExecuteFunction(cpu, pc);

    /// <inheritdoc />
    public bool ContainsCompiledEntry(uint pc) => _inner is IRecompCompiledEntryLookup lookup
        ? lookup.ContainsCompiledEntry(pc)
        : pc >= TextStart && pc < TextEnd;
}
