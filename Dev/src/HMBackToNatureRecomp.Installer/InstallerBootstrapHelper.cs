// @module: HMBackToNatureRecomp.Installer.InstallerBootstrapHelper
// @purpose: Suite version inspection, smart profile auto-default (Full when missing/older, Lightweight when up-to-date), and preload directory creation.
// @depends-on: System.Globalization, Foundation.Core, Foundation.Installer, reEngine.Core.Bootstrap, reEngine.Core.Manifests, reStation.Contracts
// @exports: PrerequisiteCheckResult, SuiteBootstrapPlan, InstallerBootstrapHelper

using System.Globalization;
using Foundation.Core;
using Foundation.Installer;
using reEngine.Core.Bootstrap;
using reEngine.Core.Manifests;
using reEngine.Core.Resolution;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Installer;

internal sealed record PrerequisiteCheckResult(bool IsReady, string? ReEngineDir, string? EngineExePath, string? EngineVersion, string Message);

internal sealed record SuiteBootstrapPlan(
    string? InstalledReEngineVersion, string? InstalledReStationVersion, string TargetReEngineDir,
    string TargetEnginesRoot, string? ResolvedEngineExePath, bool NeedsReEngine, bool NeedsReStation,
    bool HasExplicitInvalidEngineDir, string Summary);

internal static class InstallerBootstrapHelper
{
    internal const string RequiredTrack = ReStationEngineInfo.CompatibleEngineTrack;
    internal const string BundledReEngineVersion = ReEnginePackagingConstants.Version;
    internal const string BundledReStationVersion = ReStationEngineInfo.Version;

    internal static int CompareEcosystemSemVer(SemVer a, SemVer b)
    {
        int cmp = a.Major.CompareTo(b.Major);
        if (cmp != 0) return cmp;
        cmp = a.Minor.CompareTo(b.Minor);
        if (cmp != 0) return cmp;
        cmp = a.Patch.CompareTo(b.Patch);
        if (cmp != 0) return cmp;

        int rankA = GetSuffixRank(a.Prerelease, out int hfA);
        int rankB = GetSuffixRank(b.Prerelease, out int hfB);
        cmp = rankA.CompareTo(rankB);
        if (cmp != 0) return cmp;
        return rankA == 2 ? hfA.CompareTo(hfB) : a.CompareTo(b);
    }

    internal static SuiteBootstrapPlan InspectSuiteForProfile(
        HostCliOptions host, InstallerRuntimeContext ctx, string effectiveInstallDir, string? overrideReEngineDir = null)
    {
        string? isolatedBoundary = ctx.IsIsolatedTestProcess && !string.IsNullOrWhiteSpace(ctx.DataDirectory)
            ? InstallerArgsAndContainment.ResolveIsolatedBoundary(ctx.DataDirectory)
            : null;
        string? explicitReTarget = InstallerSuiteDiscovery.ResolveExplicitReEngineTarget(host, overrideReEngineDir);
        string? foundReDir = null;
        SemVer? foundReVer = null;

        IEnumerable<string> reCandidates = explicitReTarget is not null
            ? [explicitReTarget]
            : InstallerSuiteDiscovery.EnumerateReEngineCandidates(effectiveInstallDir, ctx.IsIsolatedTestProcess, isolatedBoundary);
        foreach (string candidate in reCandidates)
        {
            if (InstallerSuiteDiscovery.TryReadInstalledReEngineVersion(candidate, out SemVer ver))
            {
                foundReDir = Path.GetFullPath(candidate);
                foundReVer = ver;
                break;
            }
        }

        string targetReEngineDir = explicitReTarget ?? foundReDir ??
            InstallerSuiteDiscovery.DeriveDefaultReEngineDir(effectiveInstallDir, ctx.IsIsolatedTestProcess, isolatedBoundary);
        string targetEnginesRoot = ReEngineBootstrapHelper.ResolveEnginesRootDir(targetReEngineDir);

        string? explicitEngine = InstallerSuiteDiscovery.TryResolveDirectEngineDir(host.EngineDir, out SemVer? explicitVer);
        bool explicitInvalid = !string.IsNullOrWhiteSpace(host.EngineDir) && explicitEngine is null;
        string? resolvedExe = explicitEngine;
        SemVer? foundStationVer = explicitVer;

        if (resolvedExe is null && !explicitInvalid)
        {
            IEnumerable<string> roots = explicitReTarget is not null
                ? [targetEnginesRoot]
                : InstallerSuiteDiscovery.EnumerateEnginesRoots(effectiveInstallDir, targetEnginesRoot, ctx.IsIsolatedTestProcess, isolatedBoundary);
            (resolvedExe, foundStationVer) = InstallerSuiteDiscovery.FindBestInstalledReStation(roots);
        }

        SemVer.TryParse(BundledReEngineVersion, out SemVer targetReVer);
        SemVer.TryParse(BundledReStationVersion, out SemVer targetStationVer);
        bool needsRe = foundReVer is null || CompareEcosystemSemVer(foundReVer.Value, targetReVer) < 0;
        bool needsStation = foundStationVer is null || CompareEcosystemSemVer(foundStationVer.Value, targetStationVer) < 0;

        string summary = $"reEngine={(foundReVer?.ToString() ?? "missing")} (bundled {BundledReEngineVersion}), " +
                         $"reStation={(foundStationVer?.ToString() ?? "missing")} (bundled {BundledReStationVersion})";
        return new SuiteBootstrapPlan(
            foundReVer?.ToString(), foundStationVer?.ToString(), targetReEngineDir, targetEnginesRoot,
            resolvedExe, needsRe, needsStation, explicitInvalid, summary);
    }

    internal static string ResolveEffectiveProfile(HostCliOptions host, SuiteBootstrapPlan plan) =>
        host.HasExplicitProfile
            ? InstallerLegacyMigrationHelper.NormalizeProfileId(host.ProfileId)
            : host.SkipBootstrap ? "lightweight"
            : (plan.NeedsReEngine || plan.NeedsReStation ? "full" : "lightweight");

    internal static PrerequisiteCheckResult CheckOfflinePrerequisites(HostCliOptions host, InstallerRuntimeContext ctx, string effectiveInstallDir)
    {
        SuiteBootstrapPlan plan = InspectSuiteForProfile(host, ctx, effectiveInstallDir);
        if (plan.HasExplicitInvalidEngineDir)
            return new PrerequisiteCheckResult(false, null, null, null,
                $"--engine-dir '{host.EngineDir}' does not contain a valid reStation ({RequiredTrack} >= {BundledReStationVersion}) executable.");
        if (plan.NeedsReEngine && plan.NeedsReStation)
            return new PrerequisiteCheckResult(false, null, null, null, $"Neither reEngine (>= {BundledReEngineVersion}) nor reStation (>= {BundledReStationVersion}) was found; Full mode bundles both.");
        if (plan.NeedsReEngine)
            return new PrerequisiteCheckResult(false, null, plan.ResolvedEngineExePath, plan.InstalledReStationVersion,
                $"reEngine (>= {BundledReEngineVersion}) needs install/upgrade; Full mode bundles v{BundledReEngineVersion}.");
        if (plan.NeedsReStation)
            return new PrerequisiteCheckResult(false, plan.TargetReEngineDir, null, plan.InstalledReStationVersion,
                $"reStation (>= {BundledReStationVersion}) needs install/upgrade; Full mode bundles v{BundledReStationVersion}.");
        return new PrerequisiteCheckResult(true, plan.TargetReEngineDir, plan.ResolvedEngineExePath, plan.InstalledReStationVersion, $"Suite ready: {plan.Summary}");
    }

    internal static void EnsureInstalledPreloadRomDir(string installDir)
    {
        if (string.IsNullOrWhiteSpace(installDir)) return;
        string romDir = Path.Combine(Path.GetFullPath(installDir), "data", "rom");
        Directory.CreateDirectory(romDir);
        string keepPath = Path.Combine(romDir, ".keep");
        if (!File.Exists(keepPath)) File.WriteAllText(keepPath, "# Place legally dumped SLUS-01115 disc image here.\n");
    }

    private static int GetSuffixRank(string? pre, out int hfNumber)
    {
        hfNumber = 0;
        if (string.IsNullOrWhiteSpace(pre)) return 1;
        if (pre.StartsWith("hf.", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(pre[3..], NumberStyles.None, CultureInfo.InvariantCulture, out hfNumber))
            return 2;
        return 0;
    }
}
