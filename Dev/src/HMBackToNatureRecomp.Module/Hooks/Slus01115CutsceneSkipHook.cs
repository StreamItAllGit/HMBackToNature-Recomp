// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115CutsceneSkipHook
// @purpose: Clean-room ISkipCutsceneHook for SLUS-01115 splash/intro screens and g_core_event_script_ctx cutscenes while protecting free-roam, diary/memcard, and Title Menu Select.
// @depends-on: HMBackToNatureRecomp.Module.Contracts, HMBackToNatureRecomp.Module.Input, reStation.Contracts, reStation.Core.Cpu
// @exports: Slus01115CutsceneSkipHook

using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Input;
using reStation.Contracts;
using reStation.Core.Cpu;

namespace HMBackToNatureRecomp.Module.Hooks;

/// <summary>
/// Implements <see cref="ISkipCutsceneHook"/> for Harvest Moon: Back to Nature (<c>SLUS-01115</c>).
/// Safely skips splash/intro overlays and active <c>g_core_event_script_ctx</c> (<c>0x800A0378</c>) cutscenes
/// while never firing during free-roam gameplay, diary/memory card overlays, or Title Menu Select.
/// </summary>
public sealed class Slus01115CutsceneSkipHook : ISkipCutsceneHook
{
    public const uint EventSceneFlagsOffset = 0x04U;
    public const uint EventScriptStateOffset = 0x118U;
    private const ushort PadStart = 0x0008;

    /// <summary>Gets total successful cutscene or intro skip transitions executed.</summary>
    public int SkippedCount { get; private set; }

    /// <summary>Gets a short diagnostic reason for the most recent <see cref="TrySkipCutscene"/> call.</summary>
    public string LastOutcomeReason { get; private set; } = string.Empty;

    /// <summary>Resets tracked skip telemetry counters.</summary>
    public void Reset()
    {
        SkippedCount = 0;
        LastOutcomeReason = string.Empty;
    }

    /// <summary>Returns <see langword="true"/> when the current guest RAM state is safe to skip.</summary>
    public bool CanSkipCutscene(IReStationCpu cpu, out string reason)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        uint overlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);

        if (overlayId is 0x07U or 0x08U or 0x10U)
        {
            reason = $"protected-diary-memcard-0x{overlayId:X2}";
            return false;
        }

        if (overlayId == Slus01115NativeActionHook.TitleOverlayId)
        {
            ushort phase = cpu.Read16(Slus01115ModuleConstants.TitlePhaseAddr);
            if (phase == Slus01115NativeActionHook.TitlePhaseMenuSelect)
            {
                reason = "protected-title-menu-select";
                return false;
            }
            if (phase < Slus01115NativeActionHook.TitlePhaseMenuSelect ||
                phase == Slus01115NativeActionHook.TitlePhasePressStartAlt)
            {
                reason = "skippable-title-intro";
                return true;
            }
            reason = $"protected-title-phase-{phase}";
            return false;
        }

        if (overlayId is 0x01U or 0x04U or 0x05U)
        {
            reason = $"skippable-intro-overlay-0x{overlayId:X2}";
            return true;
        }

        if (overlayId is 0x02U or 0x06U or 0x0EU or 0x0FU or 0x13U or 0x14U)
        {
            uint sceneFlags = cpu.Read32(Slus01115ModuleConstants.EventScriptCtxAddr + EventSceneFlagsOffset);
            uint scriptState = cpu.Read32(Slus01115ModuleConstants.EventScriptCtxAddr + EventScriptStateOffset);
            if (sceneFlags != 0U || scriptState != 0U)
            {
                reason = "skippable-event-script";
                return true;
            }

            reason = "protected-free-roam";
            return false;
        }

        reason = $"protected-overlay-0x{overlayId:X2}";
        return false;
    }

    /// <inheritdoc />
    public bool TrySkipCutscene(IReStationCpu cpu, IReStationHost host)
    {
        ArgumentNullException.ThrowIfNull(cpu);
        ArgumentNullException.ThrowIfNull(host);

        if (!CanSkipCutscene(cpu, out string reason))
        {
            LastOutcomeReason = reason;
            return false;
        }

        uint overlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        if (overlayId == Slus01115NativeActionHook.TitleOverlayId)
        {
            ushort phase = cpu.Read16(Slus01115ModuleConstants.TitlePhaseAddr);
            if (phase < Slus01115NativeActionHook.TitlePhasePressStart)
                cpu.Write16(Slus01115ModuleConstants.TitlePhaseAddr, Slus01115NativeActionHook.TitlePhasePressStart);
            InjectStartPulse(cpu);
        }
        else if (overlayId is 0x01U or 0x04U or 0x05U)
        {
            InjectStartPulse(cpu);
        }
        else
        {
            cpu.Write32(Slus01115ModuleConstants.EventScriptCtxAddr + EventSceneFlagsOffset, 0U);
            cpu.Write32(Slus01115ModuleConstants.EventScriptCtxAddr + EventScriptStateOffset, 0U);
        }

        SkippedCount++;
        LastOutcomeReason = reason;
        return true;
    }

    private static void InjectStartPulse(IReStationCpu cpu)
    {
        if (cpu is PsxCpu psxCpu)
        {
            ushort cur = psxCpu.GetControllerButtons(0);
            psxCpu.SetControllerState(0, (ushort)(cur | PadStart), 0x80, 0x80, 0x80, 0x80);
        }
    }
}
