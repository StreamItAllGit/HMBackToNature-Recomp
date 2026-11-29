// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115CadenceHelper
// @purpose: Extracted VSync stride, overlay/interlace/Fast-Forward/host sub-tick eligibility, and target-FPS sub-frame calculation helpers for Slus01115SubTickHook.
// @depends-on: HMBackToNatureRecomp.Module.Contracts, HMBackToNatureRecomp.Module.Overlays, HMBackToNatureRecomp.Module.Video, reStation.Contracts
// @exports: Slus01115CadenceHelper

using HMBackToNatureRecomp.Module.Contracts;
using HMBackToNatureRecomp.Module.Overlays;
using HMBackToNatureRecomp.Module.Video;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Module.Hooks;

internal static class Slus01115CadenceHelper
{
    internal static bool EvaluateEligibility(
        IReStationCpu cpu,
        IReStationHostEx? host,
        IsometricVramGuard vramGuard,
        DualSlotOverlayTracker? overlayTracker,
        int maxSubFramesPerTick,
        out byte observedStride,
        out string disableReason,
        out int subFrames)
    {
        subFrames = 1;
        observedStride = ReadVSyncStride(cpu);

        if (!IsHostEligible(host, out disableReason))
            return false;

        vramGuard.UpdateFromCpu(cpu);
        if (vramGuard.ViewportPolicy.ShouldSuppress480iSmoothing && vramGuard.Is480i)
        {
            disableReason = "480i-interlace";
            return false;
        }

        if (IsNonGameplayOrTransition(cpu, overlayTracker, out disableReason))
            return false;

        double nativeFps = 60.0 / Math.Clamp((int)observedStride, 1, 6);
        int cap = Math.Max(1, maxSubFramesPerTick);
        int requested = host!.TargetFps <= 0
            ? cap
            : (int)Math.Round(host.TargetFps / nativeFps, MidpointRounding.AwayFromZero);

        subFrames = Math.Clamp(requested, 1, cap);
        if (subFrames <= 1)
        {
            disableReason = "native-rate";
            return false;
        }

        disableReason = string.Empty;
        return true;
    }

    internal static byte ReadVSyncStride(IReStationCpu cpu)
    {
        uint gp = cpu.R[28];
        if (gp >= 0x8000_0000U && gp < 0x8020_0000U)
            return cpu.Read8(gp);
        return cpu.Read8(Slus01115ModuleConstants.VSyncStrideAddr);
    }

    internal static bool IsHostEligible(IReStationHostEx? host, out string reason)
    {
        reason = host is null ? "no-host"
            : host.IsFastForwardEnabled ? "fast-forward"
            : !host.IsEnhancedFrameRateEnabled ? "enhanced-fps-disabled"
            : host.HasPendingCapture ? "capture-pending"
            : string.Empty;
        return reason.Length == 0;
    }

    internal static bool IsNonGameplayOrTransition(IReStationCpu cpu, DualSlotOverlayTracker? overlayTracker, out string reason)
    {
        if (cpu.Read32(Slus01115SubTickHook.FadeStateAddr) != 0U)
        {
            reason = "fade-transition";
            return true;
        }

        uint ramOverlayId = cpu.Read32(Slus01115ModuleConstants.ActiveOverlayIdAddr);
        if (ramOverlayId is not (0U or 0x02U or 0x06U or 0x0EU or 0x0FU or 0x13U or 0x14U))
        {
            reason = $"non-gameplay-overlay-0x{ramOverlayId:X2}";
            return true;
        }

        if (cpu.Read32(Slus01115ModuleConstants.SubmodeStateAddr) == 1U)
        {
            reason = "area-loading";
            return true;
        }

        if (overlayTracker?.ActiveSlotASpec is { OverlayId: not 0x06 } slotA)
        {
            reason = $"non-gameplay-overlay-0x{slotA.OverlayId:X2}";
            return true;
        }

        if (cpu.Read8(Slus01115ModuleConstants.DialogueActiveAddr) != 0 ||
            (cpu.Read32(Slus01115ModuleConstants.CoreEngineFlags0Addr) & Slus01115ModuleConstants.CoreEngineUiModalMask) != 0U ||
            cpu.Read16(Slus01115ModuleConstants.Part11MapUiModalAddr) != 0 ||
            cpu.Read32(Slus01115ModuleConstants.Part11UiMenuModeAddr) != 0U ||
            cpu.Read32(Slus01115ModuleConstants.Part11UiStateAddr) != 0U)
        {
            reason = "modal-or-dialogue";
            return true;
        }

        reason = string.Empty;
        return false;
    }
}
