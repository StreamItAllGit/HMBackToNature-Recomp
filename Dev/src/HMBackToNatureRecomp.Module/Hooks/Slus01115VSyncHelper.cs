// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115VSyncHelper
// @purpose: Clean-room PsyQ VSync(2) wait loop interception (0x80032CFC vs 0x800575D4) advancing genuine VBlank interrupts for authentic 30 Hz cadence.
// @depends-on: reStation.Contracts
// @exports: Slus01115VSyncHelper

using reStation.Contracts;

namespace HMBackToNatureRecomp.Module.Hooks;

internal static class Slus01115VSyncHelper
{
    internal const uint VSyncWaitPc = 0x80032CFCU;
    internal const uint VSyncCounterAddr = 0x800575D4U;
    internal const int MaxVBlanksPerWait = 16;

    internal static bool TryInterceptVSyncWait(IReStationCpuEx cpuEx)
    {
        int targetVBlank = unchecked((int)cpuEx.R[4]);
        int current = unchecked((int)cpuEx.Read32(VSyncCounterAddr));
        if (current >= targetVBlank)
            return true;

        for (int i = 0; i < MaxVBlanksPerWait && current < targetVBlank; i++)
        {
            if (!cpuEx.TryAdvanceToNextVBlank())
                return cpuEx.ShouldUnwind || cpuEx.ExitRequested;

            int next = unchecked((int)cpuEx.Read32(VSyncCounterAddr));
            if (next == current)
                return cpuEx.ShouldUnwind || cpuEx.ExitRequested;

            current = next;
        }
        return true;
    }
}
