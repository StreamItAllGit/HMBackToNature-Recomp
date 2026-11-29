// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115TraceParityVerifier
// @purpose: Clean-room multi-scene structural trace parity checks against read-only SLUS-01115 D4b guest RAM anchors (zero retail files or Corpus copies).
// @depends-on: System, HMBackToNatureRecomp.Module.Contracts, reStation.Contracts
// @exports: Slus01115TraceSceneId, Slus01115TraceCheckResult, Slus01115TraceParityVerifier

using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Module.Hooks;

/// <summary>Canonical SLUS-01115 oracle scenes validated for D4b trace parity.</summary>
public enum Slus01115TraceSceneId
{
    TitleScreen,
    FarmhouseInterior,
    OutdoorFarmFreeRoam,
    Year3EvaluationAndCredits
}

/// <summary>Result of validating guest execution trace invariants for a canonical scene.</summary>
public sealed record Slus01115TraceCheckResult(
    Slus01115TraceSceneId Scene,
    bool IsParityValid,
    uint ActiveOverlayId,
    uint SubmodeState,
    uint CoreEngineFlags0,
    string Summary);

/// <summary>Non-intrusive read-only validator verifying guest RAM trace state for SLUS-01115 oracle scenes.</summary>
public static class Slus01115TraceParityVerifier
{
    private const uint TitleOverlayId = 0x0DU;
    private const uint FarmhouseInteriorOverlayId = 0x0EU;
    private const uint OutdoorMainOverlayId = 0x02U;
    private const uint OutdoorAltOverlayId = 0x06U;
    private const uint MorningOverlayId = 0x13U;
    private const uint PostIntroOverlayId = 0x14U;
    private const uint FestivalCreditsOverlayId = 0x10U;
    private const uint EndingOverlayId = 0x04U;

    private const uint EventScriptStateOffset = 0x118U;
    private const ushort TitlePhaseMin = 2;
    private const ushort TitlePhaseMax = 0x1D;

    /// <summary>Evaluates read-only RAM invariants for <paramref name="scene"/> without mutating guest state.</summary>
    public static Slus01115TraceCheckResult VerifyScene(IReStationCpu cpu, Slus01115TraceSceneId scene)
    {
        ArgumentNullException.ThrowIfNull(cpu);

        uint overlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        uint submode = cpu.Read32(Slus01115ModuleConstants.SubmodeStateAddr);
        uint flags0 = cpu.Read32(Slus01115ModuleConstants.CoreEngineFlags0Addr);
        ushort titlePhase = cpu.Read16(Slus01115ModuleConstants.TitlePhaseAddr);
        uint scriptState = cpu.Read32(Slus01115ModuleConstants.EventScriptCtxAddr + EventScriptStateOffset);

        bool valid = scene switch
        {
            Slus01115TraceSceneId.TitleScreen =>
                overlayId == TitleOverlayId && titlePhase is >= TitlePhaseMin and <= TitlePhaseMax,
            Slus01115TraceSceneId.FarmhouseInterior =>
                overlayId == FarmhouseInteriorOverlayId && submode is 0U or 2U or 4U,
            Slus01115TraceSceneId.OutdoorFarmFreeRoam =>
                overlayId is OutdoorMainOverlayId or OutdoorAltOverlayId or MorningOverlayId or PostIntroOverlayId
                && submode is 0U or 2U or 4U,
            Slus01115TraceSceneId.Year3EvaluationAndCredits =>
                overlayId is FestivalCreditsOverlayId or EndingOverlayId or PostIntroOverlayId or OutdoorMainOverlayId
                && (scriptState != 0U || (flags0 & Slus01115ModuleConstants.CoreEngineUiModalMask) == 0U),
            _ => false
        };

        string summary = $"{scene}: parity={(valid ? "OK" : "MISMATCH")} (ov=0x{overlayId:X2}, submode={submode}, flags0=0x{flags0:X8}, titlePhase={titlePhase}, script={scriptState})";
        return new Slus01115TraceCheckResult(scene, valid, overlayId, submode, flags0, summary);
    }
}
