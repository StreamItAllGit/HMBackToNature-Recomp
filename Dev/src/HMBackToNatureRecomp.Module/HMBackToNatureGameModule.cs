// @module: HMBackToNatureRecomp.Module.HMBackToNatureGameModule
// @purpose: Clean-room IRecompGameModule and Tier 3 IModuleInputProfileProvider entrypoint for Harvest Moon: Back to Nature (SLUS-01115).
// @depends-on: Foundation.Retro, reStation.Contracts, reStation.Core
// @exports: HMBackToNatureGameModule

using Foundation.Retro;
using HMBackToNatureRecomp.Module.Audio;
using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Hooks;
using HMBackToNatureRecomp.Module.Input;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Partitions;
using HMBackToNatureRecomp.Module.Video;
using reStation.Contracts;
using reStation.Core.Cpu;
using reStation.Core.Saves;

namespace HMBackToNatureRecomp.Module;

/// <summary>
/// Clean-room <see cref="IRecompGameModule"/>, <see cref="IModuleInputProfileProvider"/>, <see cref="INativeGameActionHook"/>,
/// and <see cref="IRecompWidescreenProvider"/> entrypoint wiring clean-room <c>aot-recipe.json</c> runtime AOT discovery,
/// A_FILE partition validation, dual-slot overlay tracking, VRAM/SPU guards, sub-tick camera smoothing, and Schema B controls.
/// </summary>
public sealed partial class HMBackToNatureGameModule : IRecompGameModule, IModuleInputProfileProvider, INativeGameActionHook, IRecompWidescreenProvider, IRecompQuickSaveProvider, ISkipCutsceneHook, IDisposable
{
    private static readonly IReadOnlyList<RecompPatchDescriptor> s_timingPatches =
    [
        new(
            "slus-01115-locked-cap",
            "Authentic Locked PS1 Cadence",
            60.0,
            IsUnlocked: false,
            IsEnabledByDefault: true,
            Description: "Preserves SLUS-01115 native VSync stride timing across isometric gameplay, 480i title screens, and XA audio streams."),
        new(
            "slus-01115-subtick-interpolation",
            "Sub-Tick Isometric Camera Smoothing",
            120.0,
            IsUnlocked: true,
            IsEnabledByDefault: false,
            Description: "Synthesizes read-only sub-tick camera passes around 0x8001B118 while disabling smoothing during 480i interlace and modal transitions.")
    ];

    private readonly ReStationModuleManifest _manifest;
    private readonly Action<uint, uint> _overlayRamWriteHandler;
    private readonly Slus01115NativeActionHook _nativeActionHook = new();
    private readonly Slus01115CutsceneSkipHook _cutsceneSkipHook = new();
    private readonly Slus01115HapticRumbleController _rumbleController = new();
    private readonly HashSet<int> _registeredExeIds = [];
    private IReStationHost? _host;
    private PsxCpu? _attachedBusCpu;

    /// <summary>Initializes a new <see cref="HMBackToNatureGameModule"/> loading <c>module.recomp.json</c> when present.</summary>
    public HMBackToNatureGameModule()
        : this(LoadManifestOrDefault())
    {
    }

    internal HMBackToNatureGameModule(ReStationModuleManifest manifest)
    {
        _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        OverlayTracker = new DualSlotOverlayTracker();
        VramGuard = new IsometricVramGuard();
        SoundbankInspector = new Part9SoundbankInspector();
        _overlayRamWriteHandler = (physAddr, length) =>
            OverlayTracker.RecordPhysicalRamWrite(physAddr, length);
    }

    /// <inheritdoc />
    public IRecompModuleManifest Manifest => _manifest;

    /// <summary>Concrete <c>reStation</c> module manifest exposed by this module.</summary>
    public ReStationModuleManifest ModuleManifest => _manifest;

    /// <inheritdoc />
    public IReadOnlyList<RecompPatchDescriptor> TimingPatches => s_timingPatches;

    /// <inheritdoc />
    public string ProfileDisplayName => Slus01115InputProfile.Instance.ProfileDisplayName;

    /// <inheritdoc />
    public IReadOnlyList<GameActionDescriptor> ModernActions => Slus01115InputProfile.Instance.ModernActions;

    /// <inheritdoc />
    public IReadOnlyList<GameControlOptionDescriptor> ControlOptions => Slus01115InputProfile.Instance.ControlOptions;

    /// <summary>Gets the dual-slot Slot A/Slot B overlay tracker and RSTX codec coordinator.</summary>
    public DualSlotOverlayTracker OverlayTracker { get; }

    /// <summary>Gets the isometric VRAM and 480i interlace guard.</summary>
    public IsometricVramGuard VramGuard { get; }

    /// <summary>Gets the Smart Isometric <c>16:9</c>/<c>21:9</c> framing and <c>4:3</c> HUD pinning policy.</summary>
    public SmartIsometricViewportPolicy ViewportPolicy => VramGuard.ViewportPolicy;

    /// <summary>Gets the Part 9 soundbank and SPU XA fade inspector.</summary>
    public Part9SoundbankInspector SoundbankInspector { get; }

    /// <summary>Gets the parsed <c>A_FILE.HDT</c> partition table when available in extracted gamedata.</summary>
    public AFilePartitionTable? PartitionTable { get; private set; }

    /// <summary>Gets the active sub-tick frame smoothing hook once initialized.</summary>
    public Slus01115SubTickHook? SubTickHook { get; private set; }

    /// <summary>Gets the clean-room cutscene skip hook wired onto both this module and <see cref="SubTickHook"/>.</summary>
    public Slus01115CutsceneSkipHook CutsceneSkipHook => _cutsceneSkipHook;

    /// <summary>Gets the path-contained <c>&lt;dataDir&gt;\hdpacks\</c> resolver with <c>p11_animl</c> VRAM shielding.</summary>
    public HdTexturePackShield? HdPackShield { get; private set; }

    /// <summary>Gets the Schema B context-aware native input action hook.</summary>
    public Slus01115NativeActionHook NativeActionHook => _nativeActionHook;

    /// <summary>Gets the zero-RAM-mutation haptic rumble telemetry observer.</summary>
    public Slus01115HapticRumbleController RumbleController => _rumbleController;

    /// <summary>Evaluates SLUS-01115 pure-static readiness across resident and all 13 overlay binaries.</summary>
    public Slus01115PureStaticReport EvaluatePureStaticReadiness(bool requireAllBinaries = true) =>
        Slus01115PureStaticReadiness.Evaluate(_host?.Cpu, _registeredExeIds, requireAllBinaries);

    /// <inheritdoc />
    public bool IsGameplayContextActive(IReStationCpu cpu)
        => Slus01115InputProfile.Instance.IsGameplayContextActive(cpu);

    /// <inheritdoc />
    public bool IsActiveTrueWidescreenSupported(IReStationCpu cpu)
        => VramGuard.IsActiveTrueWidescreenSupported(cpu);

    /// <summary>Computes the centered <c>4:3</c> HUD safe rectangle for the given host viewport dimensions.</summary>
    public HudSafeRect ComputeHudSafeRect4By3(int viewportWidth, int viewportHeight)
        => ViewportPolicy.ComputeHudSafeRect4By3(viewportWidth, viewportHeight);

    /// <inheritdoc />
    public bool TrySkipCutscene(IReStationCpu cpu, IReStationHost host)
        => _cutsceneSkipHook.TrySkipCutscene(cpu, host);

    /// <summary>Configures <see cref="HdPackShield"/> strictly inside <paramref name="dataDirectory"/>.</summary>
    public HdTexturePackShield ConfigureHdPackShield(string dataDirectory, bool isEnabled)
    {
        HdPackShield = HdTexturePackShield.FromDataDirectory(dataDirectory, isEnabled);
        return HdPackShield;
    }

    /// <inheritdoc />
    public void ApplyNativeActions(
        IReStationCpuEx cpu, ReadOnlySpan<string> activeActions, ReadOnlySpan<string> pressedActions,
        (float MoveX, float MoveY, float LookX, float LookY) axes, bool gameplayActive, out bool releaseMouseCapture)
        => _nativeActionHook.ApplyNativeActions(cpu, activeActions, pressedActions, axes, gameplayActive, out releaseMouseCapture);

    /// <inheritdoc />
    public void ApplyNativeActions(
        IReStationCpuEx cpu, ReadOnlySpan<string> activeActions, ReadOnlySpan<string> pressedActions,
        in NativeGameActionContext context, bool gameplayActive, out bool releaseMouseCapture)
    {
        if (context.ModuleOptions is not null)
            ViewportPolicy.ApplyControlOptions(context.ModuleOptions);
        _nativeActionHook.ApplyNativeActions(cpu, activeActions, pressedActions, in context, gameplayActive, out releaseMouseCapture);
    }

    /// <inheritdoc />
    public async Task InitializeAsync(IRecompHost host, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(host);

        DetachOverlayBusHook();
        _nativeActionHook.Reset();
        _cutsceneSkipHook.Reset();
        _rumbleController.Reset();
        _registeredExeIds.Clear();

        _host = host as IReStationHost
            ?? throw new ArgumentException($"{nameof(HMBackToNatureGameModule)} requires an {nameof(IReStationHost)} implementation.", nameof(host));

        string? resolvedDataDir = ResolveHostDataDirectory(_host);
        if (!string.IsNullOrWhiteSpace(resolvedDataDir))
        {
            _ = ConfigureHdPackShield(resolvedDataDir, Directory.Exists(Path.Combine(resolvedDataDir, "hdpacks")));
            InitializeCompanionServices(resolvedDataDir, _host.SaveDirectory);
        }

        AotRecipeSpec? effectiveRecipe = Slus01115MediaAndAotHelper.TryLoadAdjacentAotRecipe(_manifest);
        _ = Slus01115MediaAndAotHelper.RegisterCompanionAotModules(_host, effectiveRecipe, _registeredExeIds);

        if (!string.IsNullOrWhiteSpace(_host.GameDataDirectory))
        {
            _ = await Slus01115MediaAndAotHelper.EnsureBootMediaStagedAsync(
                _host,
                _manifest,
                _manifest.DefaultBootExecutable,
                ct).ConfigureAwait(false);
            LoadPartitionTableIfPresent(_host.GameDataDirectory);
        }

        SubTickHook?.Dispose();
        SubTickHook = new Slus01115SubTickHook(
            _host as IReStationHostEx,
            VramGuard,
            OverlayTracker,
            pendingPadOverrideProvider: _nativeActionHook.ConsumePendingPadOverride,
            enableLiveSubTickExecution: true,
            cutsceneSkipHook: _cutsceneSkipHook);
        SubTickHook.AttachCpu(_host.Cpu);
        _host.SetFramePatch(SubTickHook);

        if (_host.Cpu is PsxCpu psxCpu)
        {
            _attachedBusCpu = psxCpu;
            psxCpu.Bus.OnRamWriteRange += _overlayRamWriteHandler;
        }

        if (!string.IsNullOrWhiteSpace(_host.GameDataDirectory))
        {
            string bootPath = Path.Combine(
                _host.GameDataDirectory,
                _manifest.DefaultBootExecutable.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(bootPath))
            {
                _ = _host.LoadExecutable(_manifest.DefaultBootExecutable, Slus01115ModuleConstants.SlusExeId);
            }
        }
    }

    /// <inheritdoc />
    public Task StepFrameAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        IReStationHost host = _host ?? throw new InvalidOperationException("Module must be initialized before stepping frames.");
        host.RunFrame();

        if (host.Cpu is IReStationCpuEx cpuEx)
        {
            OverlayTracker.SyncGameOverlayIdFromRam(cpuEx.Ram);
        }

        VramGuard.UpdateFromCpu(host.Cpu);
        _ = SoundbankInspector.CaptureTelemetry(host.Cpu);
        _ = _rumbleController.ObserveTickEnd(host.Cpu, (host.Cpu as PsxCpu)?.Settings.IsRumbleEnabled ?? true);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void CaptureQuickSaveChunks(IDictionary<string, byte[]> chunks)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        chunks[DualSlotOverlayTracker.RstxChunkTag] = OverlayTracker.SerializeOverlayChunk();
    }

    /// <inheritdoc />
    public void OnQuickSaveLoaded(IReadOnlyDictionary<string, byte[]> chunks)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        RestoreQuickSaveChunksCore(chunks, "quick-save chunks", _host?.Cpu);
    }

    /// <summary>Persists an <c>RST1+RSTX</c> snapshot including this module's dual-slot <c>"OVLY"</c> trailer chunk.</summary>
    public void SaveStateToFile(string saveStatePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(saveStatePath);
        IReStationHost host = _host ?? throw new InvalidOperationException("Module must be initialized before saving states.");
        if (host.Cpu is not PsxCpu psxCpu)
            throw new InvalidOperationException("Quick-save persistence requires a concrete PsxCpu runtime host.");

        var chunks = new Dictionary<string, byte[]>(QuickSaveTrailer.CaptureDefaultChunks(psxCpu), StringComparer.Ordinal);
        CaptureQuickSaveChunks(chunks);
        QuickSaveManager.SaveToFileWithTrailer(psxCpu, saveStatePath, _manifest.ModuleId, chunks, psxCpu.Logger);
    }

    /// <inheritdoc />
    public Task LoadSaveStateAsync(string saveStatePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(saveStatePath);
        IReStationHost host = _host ?? throw new InvalidOperationException("Module must be initialized before loading save states.");
        if (host.Cpu is not PsxCpu psxCpu)
            throw new InvalidOperationException("Save-state fixture loading requires a concrete PsxCpu runtime host.");

        QuickSaveLoadResult result = QuickSaveManager.LoadFromFile(psxCpu, saveStatePath, psxCpu.Logger);
        if (!result.Success)
            throw new FileNotFoundException($"Save-state fixture '{saveStatePath}' could not be loaded ({result.Format}).", saveStatePath);

        RestoreQuickSaveChunksCore(result.RstxChunks, $"save state '{saveStatePath}'", psxCpu);
        return Task.CompletedTask;
    }

    private void RestoreQuickSaveChunksCore(IReadOnlyDictionary<string, byte[]>? chunks, string sourceLabel, IReStationCpu? cpu)
    {
        if (chunks is not null && chunks.ContainsKey(DualSlotOverlayTracker.RstxChunkTag))
        {
            if (!OverlayTracker.TryRestoreFromQuickSaveChunks(chunks, out string error))
                throw new InvalidDataException($"Corrupt '{DualSlotOverlayTracker.RstxChunkTag}' trailer in {sourceLabel}: {error}");
        }
        else
        {
            OverlayTracker.Reset();
        }

        _nativeActionHook.Reset();
        SubTickHook?.Reset();
        if (cpu is not null)
            VramGuard.UpdateFromCpu(cpu);
        SoundbankInspector.Reset();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DetachOverlayBusHook();
        _nativeActionHook.Reset();
        _cutsceneSkipHook.Reset();
        _rumbleController.Reset();
        HdPackShield?.Reset();
        SubTickHook?.Dispose();
        SubTickHook = null;
    }

    private static string? ResolveHostDataDirectory(IReStationHost host)
    {
        if (!string.IsNullOrWhiteSpace(host.SaveDirectory))
            return Path.GetDirectoryName(Path.GetFullPath(host.SaveDirectory));
        if (!string.IsNullOrWhiteSpace(host.GameDataDirectory))
            return Path.GetDirectoryName(Path.GetFullPath(host.GameDataDirectory));
        return null;
    }

    private void LoadPartitionTableIfPresent(string gameDataDir)
    {
        PartitionTable = null;
        if (string.IsNullOrWhiteSpace(gameDataDir) || !Directory.Exists(gameDataDir))
            return;

        string hdtPath = Path.Combine(gameDataDir, "A_FILE.HDT");
        if (!File.Exists(hdtPath))
            return;

        string? datPath = File.Exists(Path.Combine(gameDataDir, "A_FILE.DAT"))
            ? Path.Combine(gameDataDir, "A_FILE.DAT")
            : File.Exists(Path.Combine(gameDataDir, "A_FILE.BIN"))
                ? Path.Combine(gameDataDir, "A_FILE.BIN")
                : null;

        PartitionTable = AFilePartitionTable.LoadFromFiles(
            hdtPath,
            datPath,
            expectedTotalDataBytes: datPath is null ? 0L : Slus01115ModuleConstants.AFileTotalSizeBytes);
    }

    private void DetachOverlayBusHook()
    {
        if (_attachedBusCpu is null)
            return;

        _attachedBusCpu.Bus.OnRamWriteRange -= _overlayRamWriteHandler;
        _attachedBusCpu = null;
    }

    private static ReStationModuleManifest LoadManifestOrDefault()
    {
        string? assemblyDir = Path.GetDirectoryName(typeof(HMBackToNatureGameModule).Assembly.Location);
        if (!string.IsNullOrWhiteSpace(assemblyDir))
        {
            string adjacent = Path.Combine(assemblyDir, "module.recomp.json");
            if (File.Exists(adjacent))
                return ReStationModuleManifest.LoadFromFile(adjacent);
        }

        return Slus01115ModuleConstants.CreateDefaultManifest();
    }
}
