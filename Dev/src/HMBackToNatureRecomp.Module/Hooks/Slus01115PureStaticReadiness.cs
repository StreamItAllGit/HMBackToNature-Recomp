// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115PureStaticReadiness
// @purpose: Evaluates SLUS-01115 pure-static readiness (14/14 resident + overlay coverage and zero JIT/IR/interpreter fallback dispatch).
// @depends-on: System, System.Collections.Generic, HMBackToNatureRecomp.Module.Contracts, reStation.Contracts, reStation.Core.Cpu
// @exports: Slus01115PureStaticReport, Slus01115PureStaticReadiness

using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;
using reStation.Core.Cpu;

namespace HMBackToNatureRecomp.Module.Hooks;

/// <summary>Snapshot of SLUS-01115 pure-static execution readiness across resident and dual-slot overlays.</summary>
public sealed record Slus01115PureStaticReport(
    bool IsPureStaticReady,
    string ExecutionTierMode,
    int RegisteredBinaryCount,
    int ExpectedBinaryCount,
    long CompiledDispatchCount,
    long JitDispatchCount,
    long ThreadedIrDispatchCount,
    long InterpreterFallbackCount,
    IReadOnlyList<int> MissingBinaryExeIds,
    string Summary);

/// <summary>Evaluates <see cref="PsxCpu.EvaluatePureStaticReadiness"/> combined with SLUS-01115 14-binary coverage.</summary>
public static class Slus01115PureStaticReadiness
{
    private static readonly int[] s_expectedExeIds = BuildExpectedExeIds();

    private static int[] BuildExpectedExeIds()
    {
        var specs = Slus01115ModuleConstants.Binaries;
        int[] ids = new int[specs.Count];
        for (int i = 0; i < ids.Length; i++)
            ids[i] = specs[i].ExeId;
        return ids;
    }

    /// <summary>Evaluates whether all SLUS-01115 binaries run strictly under pure-static AOT with zero fallbacks.</summary>
    public static Slus01115PureStaticReport Evaluate(
        IReStationCpu? cpu,
        IReadOnlySet<int> registeredExeIds,
        bool requireAllBinaries = true)
    {
        ArgumentNullException.ThrowIfNull(registeredExeIds);

        int[] expectedIds = s_expectedExeIds;
        int expected = expectedIds.Length;
        List<int>? missing = null;
        for (int i = 0; i < expected; i++)
        {
            int exeId = expectedIds[i];
            if (!registeredExeIds.Contains(exeId))
                (missing ??= new List<int>()).Add(exeId);
        }

        int missingCount = missing?.Count ?? 0;
        IReadOnlyList<int> missingReadOnly = (IReadOnlyList<int>?)missing ?? Array.Empty<int>();
        int registeredPresent = expected - missingCount;
        if (cpu is not PsxCpu psxCpu)
        {
            return new Slus01115PureStaticReport(
                false, "unavailable", registeredPresent, expected, 0L, 0L, 0L, 0L, missingReadOnly,
                $"notPureStatic (cpu=unavailable, bins={registeredPresent}/{expected})");
        }

        PureStaticReadinessReport cpuReport = psxCpu.EvaluatePureStaticReadiness();
        bool binsSatisfied = !requireAllBinaries || missingCount == 0;
        bool isReady = cpuReport.IsPureStaticReady && binsSatisfied;

        string summary = isReady
            ? $"pureStaticReady (tier={cpuReport.ExecutionTierMode}, bins={registeredPresent}/{expected}, compiled={cpuReport.CompiledDispatchCount}, jit=0, ir=0, interp=0)"
            : $"notPureStatic (tier={cpuReport.ExecutionTierMode}, bins={registeredPresent}/{expected}, jit={cpuReport.JitDispatchCount}, ir={cpuReport.ThreadedIrDispatchCount}, interp={cpuReport.InterpreterFallbackCount}, missing={missingCount})";

        return new Slus01115PureStaticReport(
            isReady,
            cpuReport.ExecutionTierMode,
            registeredPresent,
            expected,
            cpuReport.CompiledDispatchCount,
            cpuReport.JitDispatchCount,
            cpuReport.ThreadedIrDispatchCount,
            cpuReport.InterpreterFallbackCount,
            missingReadOnly,
            summary);
    }
}
