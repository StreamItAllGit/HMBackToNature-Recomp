// @module: HMBackToNatureRecomp.Installer.InstallerSuiteDiscovery
// @purpose: Enumerates and parses installed reEngine and reSlate (with legacy reStation fallback) versions across suite roots, .ready markers, and sandbox seams.
// @depends-on: System.Diagnostics, System.Text.Json, Foundation.Core, Foundation.Installer, reEngine.Core.Bootstrap, reEngine.Core.Manifests, reEngine.Core.Resolution, reStation.Contracts
// @exports: InstallerSuiteDiscovery

using System.Diagnostics;
using System.Text.Json;
using Foundation.Core;
using Foundation.Installer;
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

    internal static string DeriveDefaultReEngineDir(
        string installDir, bool isolatedTest, string? isolatedBoundary, SandboxResolution? sandbox = null)
    {
        if (Directory.GetParent(Path.GetFullPath(installDir)) is { } p &&
            string.Equals(p.Name, "games", StringComparison.OrdinalIgnoreCase) &&
            p.Parent is { } suite)
        {
            return Path.Combine(suite.FullName, ReEnginePackagingConstants.SuiteName);
        }
        if (isolatedTest)
            return ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(null, isolatedBoundary, isolatedTest: true);

        string canonical = ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir();
        return sandbox is { IsSandboxActive: true } ? KnownFolderPaths.MapHostPathToSandbox(canonical, sandbox) : canonical;
    }

    internal static IEnumerable<string> EnumerateReEngineCandidates(
        string installDir, bool isolatedTest, string? boundary, InstallerRuntimeContext? ctx = null)
    {
        SandboxResolution? sandbox = !isolatedTest && ctx is { IsSandboxActive: true } ? ctx.Sandbox : null;
        string? inferred = Directory.GetParent(Path.GetFullPath(installDir))?.Parent?.FullName;
        if (!string.IsNullOrWhiteSpace(inferred))
            yield return Path.Combine(inferred, ReEnginePackagingConstants.SuiteName);

        if (!isolatedTest && ctx is { ShouldSuppressHostMutations: false })
        {
            if (TryReadRegistryPath(ctx.Registry, @"Software\Microsoft\Windows\CurrentVersion\Uninstall\reEngine", "InstallLocation", sandbox) is { } regEngine)
                yield return regEngine;
            if (TryReadRegistryPath(ctx.Registry, InstallerEngine.SharedStreamItAllRegistrySubKey, InstallerEngine.LastInstallBaseDirValueName, sandbox) is { } baseDir)
            {
                string leaf = Path.GetFileName(baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                yield return string.Equals(leaf, ReEnginePackagingConstants.StudioName, StringComparison.OrdinalIgnoreCase)
                    ? Path.Combine(baseDir, ReEnginePackagingConstants.SuiteName, ReEnginePackagingConstants.DisplayName)
                    : Path.Combine(baseDir, ReEnginePackagingConstants.StudioName, ReEnginePackagingConstants.SuiteName, ReEnginePackagingConstants.DisplayName);
            }
        }

        string? envHome = Environment.GetEnvironmentVariable("REENGINE_HOME");
        if (!string.IsNullOrWhiteSpace(envHome) &&
            (!isolatedTest || IsContained(envHome, boundary)) &&
            (sandbox is null || SandboxEnvironmentSeam.IsPathWithinSandbox(envHome, sandbox)))
        {
            yield return Path.GetFullPath(envHome);
        }

        if (!isolatedTest)
        {
            string canonical = ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir();
            yield return sandbox is not null ? KnownFolderPaths.MapHostPathToSandbox(canonical, sandbox) : canonical;
        }
        else if (!string.IsNullOrWhiteSpace(boundary))
        {
            yield return ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(null, boundary, true);
        }
    }

    internal static IEnumerable<string> EnumerateEnginesRoots(
        string installDir, string targetEnginesRoot, bool isolatedTest, string? boundary, SandboxResolution? sandbox = null)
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
        if (!string.IsNullOrWhiteSpace(envHome) &&
            (!isolatedTest || IsContained(envHome, boundary)) &&
            (sandbox is null || SandboxEnvironmentSeam.IsPathWithinSandbox(envHome, sandbox)))
        {
            yield return ReEngineBootstrapHelper.ResolveEnginesRootDir(Path.GetFullPath(envHome));
        }

        if (!isolatedTest)
        {
            string defaultSuite = ReEngineBootstrapHelper.ResolveDefaultSuiteInstallDir();
            string mappedSuite = sandbox is { IsSandboxActive: true } ? KnownFolderPaths.MapHostPathToSandbox(defaultSuite, sandbox) : defaultSuite;
            yield return Path.Combine(mappedSuite, "engines");
        }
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

    internal static (string? ExePath, SemVer? Version) FindBestInstalledReSlate(IEnumerable<string> roots)
    {
        string? bestExe = null;
        SemVer? bestVer = null;
        bool bestIsCanonical = false;
        IReadOnlyList<string> engineIds = EngineAliasCatalog.GetEquivalentIds(ReStationEngineInfo.EngineId);

        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            foreach (string id in engineIds)
            {
                string idDir = Directory.Exists(Path.Combine(root, id)) ? Path.Combine(root, id) : root;
                if (!Directory.Exists(idDir)) continue;
                bool isCanonical = string.Equals(id, ReStationEngineInfo.EngineId, StringComparison.OrdinalIgnoreCase);

                foreach (string sub in Directory.EnumerateDirectories(idDir))
                {
                    string leafName = Path.GetFileName(sub);
                    if (leafName.StartsWith(".staging-", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!SemVer.TryParse(leafName, out SemVer v) && !TryReadVersionFromManifest(Path.Combine(sub, "engine.manifest.json"), out v))
                        continue;
                    if (!EngineTrackMatcher.IsTrackCompatible(InstallerBootstrapHelper.RequiredTrack, v) || !IsReadyEngineDir(sub, v))
                        continue;
                    string? exe = FindPlayerExeInLeaf(sub);
                    if (exe is null) continue;

                    int cmp = bestVer is null ? 1 : InstallerBootstrapHelper.CompareEcosystemSemVer(v, bestVer.Value);
                    if (cmp > 0 || (cmp == 0 && isCanonical && !bestIsCanonical))
                    {
                        bestVer = v;
                        bestExe = exe;
                        bestIsCanonical = isCanonical;
                    }
                }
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
            return SemVer.TryParse(InstallerBootstrapHelper.BundledReSlateVersion, out SemVer bv) ? SetOut(full, bv, out version) : full;
        if (!Directory.Exists(full)) return null;

        string? direct = FindPlayerExeInLeaf(full);
        if (direct is not null && (TryReadVersionFromManifest(Path.Combine(full, "engine.manifest.json"), out SemVer lv) ||
            TryReadVersionFromManifest(Path.Combine(Directory.GetParent(full)?.FullName ?? full, "engine.manifest.json"), out lv)))
        {
            if (!EngineTrackMatcher.IsTrackCompatible(InstallerBootstrapHelper.RequiredTrack, lv) || !IsReadyEngineDir(full, lv))
                return null;
            return SetOut(direct, lv, out version);
        }
        if (direct is not null && !HasIncompletePartFiles(full) && SemVer.TryParse(InstallerBootstrapHelper.BundledReSlateVersion, out SemVer defVer))
        {
            version = defVer;
            return direct;
        }
        (string? subExe, SemVer? subVer) = FindBestInstalledReSlate([full, Path.GetDirectoryName(full) ?? full]);
        version = subVer;
        return subExe;
    }

    internal static bool IsReadyEngineDir(string versionDir, SemVer version)
    {
        if (File.Exists(Path.Combine(versionDir, ".ready"))) return true;
        if (HasIncompletePartFiles(versionDir)) return false;
        return version.CompareTo(SemVer.Track030Threshold) < 0;
    }

    private static bool HasIncompletePartFiles(string dir) =>
        Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.part", SearchOption.TopDirectoryOnly).Any();

    private static string SetOut(string exe, SemVer v, out SemVer? outV) { outV = v; return exe; }

    private static string? FindPlayerExeInLeaf(string leafDir) =>
        new[]
        {
            Path.Combine(leafDir, "reSlate.Player.exe"), Path.Combine(leafDir, "app", "reSlate.Player.exe"),
            Path.Combine(leafDir, "reSlate.exe"), Path.Combine(leafDir, "app", "reSlate.exe"),
            Path.Combine(leafDir, "reStation.Player.exe"), Path.Combine(leafDir, "app", "reStation.Player.exe"),
            Path.Combine(leafDir, "reStation.exe"), Path.Combine(leafDir, "app", "reStation.exe")
        }.FirstOrDefault(File.Exists);

    private static string? TryReadRegistryPath(IPlatformRegistry registry, string subKey, string valueName, SandboxResolution? sandbox)
    {
        string? raw = registry.GetValue(PlatformRegistryHive.CurrentUser, subKey, valueName)?.AsString();
        if (string.IsNullOrWhiteSpace(raw) || !Path.IsPathFullyQualified(raw.Trim())) return null;
        string full = Path.GetFullPath(raw.Trim().Trim('"'));
        return sandbox is { IsSandboxActive: true } && !SandboxEnvironmentSeam.IsPathWithinSandbox(full, sandbox) ? null : full;
    }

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
