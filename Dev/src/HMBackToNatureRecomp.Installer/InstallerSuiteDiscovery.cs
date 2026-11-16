// @module: HMBackToNatureRecomp.Installer.InstallerSuiteDiscovery
// @purpose: Enumerates and parses installed reEngine and reStation versions across suite roots and --engine-dir paths.
// @depends-on: System.Diagnostics, System.Text.Json, Foundation.Core, reEngine.Core.Bootstrap, reEngine.Core.Manifests, reStation.Contracts
// @exports: InstallerSuiteDiscovery

using System.Diagnostics;
using System.Text.Json;
using Foundation.Core;
using reEngine.Core.Bootstrap;
using reEngine.Core.Manifests;
using reEngine.Core.Resolution;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Installer;

internal static class InstallerSuiteDiscovery
{
    internal static string? ResolveExplicitReEngineTarget(HostCliOptions host, string? overrideDir)
    {
        if (!string.IsNullOrWhiteSpace(overrideDir)) return Path.GetFullPath(overrideDir);
        if (!string.IsNullOrWhiteSpace(host.ReEngineDir)) return Path.GetFullPath(host.ReEngineDir);
        if (!string.IsNullOrWhiteSpace(host.SuiteDir))
            return Path.Combine(Path.GetFullPath(host.SuiteDir), ReEnginePackagingConstants.SuiteName);
        return null;
    }

    internal static string DeriveDefaultReEngineDir(string installDir, bool isolatedTest, string? isolatedBoundary)
    {
        if (Directory.GetParent(Path.GetFullPath(installDir)) is { } p &&
            string.Equals(p.Name, "games", StringComparison.OrdinalIgnoreCase) &&
            p.Parent is { } suite)
        {
            return Path.Combine(suite.FullName, ReEnginePackagingConstants.SuiteName);
        }
        return ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(null, isolatedBoundary, isolatedTest);
    }

    internal static IEnumerable<string> EnumerateReEngineCandidates(string installDir, bool isolatedTest, string? boundary)
    {
        string? inferred = Directory.GetParent(Path.GetFullPath(installDir))?.Parent?.FullName;
        if (!string.IsNullOrWhiteSpace(inferred))
            yield return Path.Combine(inferred, ReEnginePackagingConstants.SuiteName);
        string? envHome = Environment.GetEnvironmentVariable("REENGINE_HOME");
        if (!string.IsNullOrWhiteSpace(envHome) && (!isolatedTest || IsContained(envHome, boundary)))
            yield return Path.GetFullPath(envHome);
        if (!isolatedTest)
            yield return ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir();
        else if (!string.IsNullOrWhiteSpace(boundary))
            yield return ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(null, boundary, true);
    }

    internal static IEnumerable<string> EnumerateEnginesRoots(string installDir, string targetEnginesRoot, bool isolatedTest, string? boundary)
    {
        yield return targetEnginesRoot;
        string? inferred = Directory.GetParent(Path.GetFullPath(installDir))?.Parent?.FullName;
        if (!string.IsNullOrWhiteSpace(inferred))
        {
            yield return Path.Combine(inferred, "engines");
            yield return Path.Combine(inferred, ReEnginePackagingConstants.SuiteName, "engines");
        }
        yield return Path.Combine(Path.GetFullPath(installDir), "engines");
        string? envHome = Environment.GetEnvironmentVariable("REENGINE_HOME");
        if (!string.IsNullOrWhiteSpace(envHome) && (!isolatedTest || IsContained(envHome, boundary)))
            yield return ReEngineBootstrapHelper.ResolveEnginesRootDir(Path.GetFullPath(envHome));
        if (!isolatedTest) yield return Path.Combine(ReEngineBootstrapHelper.ResolveDefaultSuiteInstallDir(), "engines");
    }

    internal static bool TryReadInstalledReEngineVersion(string dir, out SemVer version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return false;
        string? exe = new[] { Path.Combine(dir, "reEngine.exe"), Path.Combine(dir, "app", "reEngine.exe") }.FirstOrDefault(File.Exists);
        if (exe is null) return false;
        foreach (string txt in new[] { Path.Combine(dir, "app", "version.txt"), Path.Combine(dir, "version.txt") })
            if (File.Exists(txt) && SemVer.TryParse(File.ReadAllText(txt).Trim(), out version)) return true;
        foreach (string mf in new[] { Path.Combine(dir, "app", "install-manifest.json"), Path.Combine(dir, "install-manifest.json"), Path.Combine(dir, ".install_manifest.json") })
            if (TryReadVersionFromManifest(mf, out version)) return true;
        FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exe);
        return SemVer.TryParse(fvi.ProductVersion ?? fvi.FileVersion, out version);
    }

    internal static (string? ExePath, SemVer? Version) FindBestInstalledReStation(IEnumerable<string> roots)
    {
        string? bestExe = null;
        SemVer? bestVer = null;
        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            string idDir = Directory.Exists(Path.Combine(root, ReStationEngineInfo.EngineId))
                ? Path.Combine(root, ReStationEngineInfo.EngineId) : root;
            if (!Directory.Exists(idDir)) continue;
            foreach (string sub in Directory.EnumerateDirectories(idDir))
            {
                if (!SemVer.TryParse(Path.GetFileName(sub), out SemVer v) &&
                    !TryReadVersionFromManifest(Path.Combine(sub, "engine.manifest.json"), out v))
                    continue;
                if (!EngineTrackMatcher.IsTrackCompatible(InstallerBootstrapHelper.RequiredTrack, v)) continue;
                string? exe = FindPlayerExeInLeaf(sub);
                if (exe is null) continue;
                if (bestVer is null || InstallerBootstrapHelper.CompareEcosystemSemVer(v, bestVer.Value) > 0)
                { bestVer = v; bestExe = exe; }
            }
        }
        return (bestExe, bestVer);
    }

    internal static string? TryResolveDirectEngineDir(string? engineDir, out SemVer? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(engineDir)) return null;
        string full = Path.GetFullPath(engineDir);
        if (File.Exists(full) && full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return SemVer.TryParse(InstallerBootstrapHelper.BundledReStationVersion, out SemVer bv) ? SetOut(full, bv, out version) : full;
        if (!Directory.Exists(full)) return null;
        string? direct = FindPlayerExeInLeaf(full);
        if (direct is not null && (TryReadVersionFromManifest(Path.Combine(full, "engine.manifest.json"), out SemVer lv) ||
            TryReadVersionFromManifest(Path.Combine(Directory.GetParent(full)?.FullName ?? full, "engine.manifest.json"), out lv)))
            return EngineTrackMatcher.IsTrackCompatible(InstallerBootstrapHelper.RequiredTrack, lv) ? SetOut(direct, lv, out version) : null;
        if (direct is not null && SemVer.TryParse(InstallerBootstrapHelper.BundledReStationVersion, out SemVer defVer))
        { version = defVer; return direct; }
        (string? subExe, SemVer? subVer) = FindBestInstalledReStation([full, Path.GetDirectoryName(full) ?? full]);
        version = subVer;
        return subExe;
    }

    private static string SetOut(string exe, SemVer v, out SemVer? outV) { outV = v; return exe; }

    private static string? FindPlayerExeInLeaf(string leafDir) =>
        new[] { Path.Combine(leafDir, "reStation.Player.exe"), Path.Combine(leafDir, "app", "reStation.Player.exe"), Path.Combine(leafDir, "reStation.exe"), Path.Combine(leafDir, "app", "reStation.exe") }.FirstOrDefault(File.Exists);

    private static bool TryReadVersionFromManifest(string path, out SemVer version)
    {
        version = default;
        if (!File.Exists(path)) return false;
        try { using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path)); return doc.RootElement.TryGetProperty("version", out JsonElement p) && SemVer.TryParse(p.GetString(), out version); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    private static bool IsContained(string path, string? boundary)
    {
        if (string.IsNullOrWhiteSpace(boundary)) return false;
        try { _ = AppEnvironment.AssertPathContained(Path.GetFullPath(path), boundary); return true; }
        catch (InvalidOperationException) { return false; }
    }
}
