// @module: HMBackToNatureRecomp.Installer.InstallerPathResolver
// @purpose: Suite-first install path resolution, umbrella deduplication, and HKCU LastInstallBaseDir repair without touching user Games folders.
// @depends-on: Foundation.Core, Foundation.Installer, reEngine.Core.Bootstrap
// @exports: ResolvedGameInstallPaths, InstallerPathResolver

using Foundation.Core;
using Foundation.Installer;
using reEngine.Core.Bootstrap;

namespace HMBackToNatureRecomp.Installer;

internal sealed record ResolvedGameInstallPaths(
    string GameInstallDir,
    string ReEngineInstallDir,
    string? DetectedMisnestedInstallDir);

internal static class InstallerPathResolver
{
    internal const string ProductUninstallSubKey = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{InstallerArgsAndContainment.ProductName}";
    internal const string ReEngineUninstallSubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\reEngine";
    internal const string ReSlateUninstallSubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\reSlate";
    internal const string ReStationUninstallSubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\reStation";
    internal const string LegacyGameUninstallSubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\HMBackToNatureRecomp";

    internal static bool IsMisnestedInstallPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string[] segs = SplitRelativeSegments(SafeFullTrim(path), out _);
        int studioHits = 0, reEngineHits = 0;
        for (int i = 0; i < segs.Length; i++)
        {
            if (EqualsIgnoreCase(segs[i], "engines")) return true;
            if (EqualsIgnoreCase(segs[i], ReEnginePackagingConstants.StudioName)) studioHits++;
            if (EqualsIgnoreCase(segs[i], ReEnginePackagingConstants.SuiteName)) reEngineHits++;
        }
        return studioHits >= 2 || reEngineHits >= 2;
    }

    internal static bool TryCollapseUmbrellaNesting(string? rawPath, out string normalizedGameDir)
    {
        normalizedGameDir = string.Empty;
        if (string.IsNullOrWhiteSpace(rawPath)) return false;
        string[] segs = SplitRelativeSegments(SafeFullTrim(rawPath), out string root);

        int engIdx = FindIndexIgnoreCase(segs, "engines");
        int studioCount = CountIgnoreCase(segs, ReEnginePackagingConstants.StudioName);
        int reCount = CountIgnoreCase(segs, ReEnginePackagingConstants.SuiteName);
        int studioIdx = FindIndexIgnoreCase(segs, ReEnginePackagingConstants.StudioName);
        int reIdx = FindIndexIgnoreCase(segs, ReEnginePackagingConstants.SuiteName);
        bool studioDirectGames = studioIdx >= 0 && studioIdx + 1 < segs.Length && EqualsIgnoreCase(segs[studioIdx + 1], "games");
        bool reDirectGame = reIdx >= 0 && reIdx + 1 == segs.Length - 1 && EqualsIgnoreCase(segs[reIdx + 1], InstallerArgsAndContainment.ProductName);

        if (engIdx < 0 && studioCount < 2 && reCount < 2 && !studioDirectGames && !reDirectGame)
            return false;

        string reRoot;
        if (engIdx >= 0)
        {
            List<string> prefix = segs.Take(engIdx).ToList();
            int firstRe = prefix.FindIndex(s => EqualsIgnoreCase(s, ReEnginePackagingConstants.SuiteName));
            int firstStudio = prefix.FindIndex(s => EqualsIgnoreCase(s, ReEnginePackagingConstants.StudioName));
            reRoot = firstRe >= 0 ? RebuildPath(root, prefix.Take(firstRe + 1))
                : firstStudio >= 0 ? Path.Combine(RebuildPath(root, prefix.Take(firstStudio + 1)), ReEnginePackagingConstants.SuiteName)
                : prefix.Count > 0 ? Path.Combine(RebuildPath(root, prefix), ReEnginePackagingConstants.SuiteName)
                : Path.Combine(root, ReEnginePackagingConstants.StudioName, ReEnginePackagingConstants.SuiteName);
        }
        else if (studioCount >= 2 || studioDirectGames)
            reRoot = Path.Combine(RebuildPath(root, segs.Take(studioIdx + 1)), ReEnginePackagingConstants.SuiteName);
        else
            reRoot = RebuildPath(root, segs.Take(reIdx + 1));

        normalizedGameDir = Path.Combine(reRoot, "games", InstallerArgsAndContainment.ProductName);
        return true;
    }

    internal static string NormalizeReEngineDir(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath)) return string.Empty;
        string[] segs = SplitRelativeSegments(SafeFullTrim(rawPath), out string root);

        int firstRe = FindIndexIgnoreCase(segs, ReEnginePackagingConstants.SuiteName);
        if (firstRe >= 0) return RebuildPath(root, segs.Take(firstRe + 1));

        int firstStudio = FindIndexIgnoreCase(segs, ReEnginePackagingConstants.StudioName);
        if (firstStudio >= 0)
            return Path.Combine(RebuildPath(root, segs.Take(firstStudio + 1)), ReEnginePackagingConstants.SuiteName);

        int cutoff = segs.Length;
        if (cutoff >= 2 && EqualsIgnoreCase(segs[^2], "games") &&
            (EqualsIgnoreCase(segs[^1], InstallerArgsAndContainment.ProductName) || EqualsIgnoreCase(segs[^1], "HMBackToNatureRecomp")))
            cutoff -= 2;
        else if (cutoff >= 1 && (EqualsIgnoreCase(segs[^1], "games") || EqualsIgnoreCase(segs[^1], "engines")))
            cutoff -= 1;
        else
        {
            int engIdx = FindIndexIgnoreCase(segs, "engines");
            if (engIdx >= 0 && engIdx + 1 < segs.Length &&
                (EqualsIgnoreCase(segs[engIdx + 1], "reSlate") || EqualsIgnoreCase(segs[engIdx + 1], "reStation") || EqualsIgnoreCase(segs[engIdx + 1], "reEngine")))
                cutoff = engIdx;
        }

        string candidate = RebuildPath(root, segs.Take(cutoff));
        if (HasDirectReEngineMarkers(candidate)) return candidate;
        string nestedStudioRe = Path.Combine(candidate, ReEnginePackagingConstants.StudioName, ReEnginePackagingConstants.SuiteName);
        return Directory.Exists(nestedStudioRe) ? nestedStudioRe : Path.Combine(candidate, ReEnginePackagingConstants.SuiteName);
    }

    internal static string? TrySanitizeLastInstallBaseDir(string? rawBaseDir)
    {
        if (string.IsNullOrWhiteSpace(rawBaseDir)) return null;
        string[] segs = SplitRelativeSegments(SafeFullTrim(rawBaseDir), out string root);
        int studioIdx = FindIndexIgnoreCase(segs, ReEnginePackagingConstants.StudioName);
        if (studioIdx >= 0) return studioIdx == 0 ? null : RebuildPath(root, segs.Take(studioIdx));

        int reIdx = FindIndexIgnoreCase(segs, ReEnginePackagingConstants.SuiteName);
        if (reIdx >= 0) return reIdx == 0 ? null : RebuildPath(root, segs.Take(reIdx));

        int end = segs.Length;
        int engIdx = FindIndexIgnoreCase(segs, "engines");
        if (engIdx >= 0) end = engIdx;
        else if (end >= 2 && EqualsIgnoreCase(segs[^2], "games") &&
                 (EqualsIgnoreCase(segs[^1], InstallerArgsAndContainment.ProductName) || EqualsIgnoreCase(segs[^1], "HMBackToNatureRecomp")))
            end -= 2;
        return end <= 0 ? null : RebuildPath(root, segs.Take(end));
    }

    internal static string? TryExtractCleanBaseDirAboveSuite(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string[] segs = SplitRelativeSegments(SafeFullTrim(path), out string root);
        int studioIdx = FindIndexIgnoreCase(segs, ReEnginePackagingConstants.StudioName);
        return studioIdx > 0 ? RebuildPath(root, segs.Take(studioIdx)) : null;
    }

    internal static string NormalizeCliInstallDir(string? rawInstallDir)
    {
        if (string.IsNullOrWhiteSpace(rawInstallDir)) return string.Empty;
        if (TryCollapseUmbrellaNesting(rawInstallDir, out string collapsed)) return collapsed;

        string norm = SafeFullTrim(rawInstallDir);
        string leaf = Path.GetFileName(norm);
        if (EqualsIgnoreCase(leaf, ReEnginePackagingConstants.StudioName))
            return Path.Combine(norm, ReEnginePackagingConstants.SuiteName, "games", InstallerArgsAndContainment.ProductName);
        if (EqualsIgnoreCase(leaf, ReEnginePackagingConstants.SuiteName))
            return Path.Combine(norm, "games", InstallerArgsAndContainment.ProductName);
        if (EqualsIgnoreCase(leaf, "games"))
            return Path.Combine(norm, InstallerArgsAndContainment.ProductName);
        return norm;
    }

    internal static string NormalizeWizardGameInstallDir(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath)) return string.Empty;
        string norm = SafeFullTrim(rawPath);
        string cliNormalized = NormalizeCliInstallDir(norm);
        if (!PathsEqual(cliNormalized, norm)) return cliNormalized;

        string leaf = Path.GetFileName(norm);
        if (EqualsIgnoreCase(leaf, InstallerArgsAndContainment.ProductName) || HasDirectGameMarkers(norm))
            return norm;

        return Path.Combine(norm, ReEnginePackagingConstants.StudioName, ReEnginePackagingConstants.SuiteName,
            "games", InstallerArgsAndContainment.ProductName);
    }

    internal static ResolvedGameInstallPaths ResolveInitialPaths(
        HostCliOptions host, InstallerRuntimeContext ctx, InstallerAppDescriptor desc, string? explicitCliInstall = null)
    {
        SandboxResolution? sandbox = !ctx.IsIsolatedTestProcess && ctx.IsSandboxActive ? ctx.Sandbox : null;
        if (ctx.IsIsolatedTestProcess)
        {
            string? rawExp = !string.IsNullOrWhiteSpace(host.InstallDir) ? host.InstallDir : explicitCliInstall;
            string isoGame = !string.IsNullOrWhiteSpace(rawExp)
                ? NormalizeCliInstallDir(rawExp)
                : (!string.IsNullOrWhiteSpace(ctx.DataDirectory) ? Path.GetFullPath(Path.Combine(ctx.DataDirectory, "installed-app")) : desc.ResolveCanonicalDefaultInstallDir(null));
            string? rawIsoRe = !string.IsNullOrWhiteSpace(host.ReEngineDir) ? host.ReEngineDir : host.SuiteDir;
            string isoRe = !string.IsNullOrWhiteSpace(rawIsoRe)
                ? NormalizeReEngineDir(rawIsoRe)
                : InstallerSuiteDiscovery.DeriveDefaultReEngineDir(isoGame, true, !string.IsNullOrWhiteSpace(ctx.DataDirectory) ? InstallerArgsAndContainment.ResolveIsolatedBoundary(ctx.DataDirectory) : null, null);
            return new ResolvedGameInstallPaths(isoGame, isoRe, null);
        }

        string? detectedMisnested = null, collapsedFromMisnested = null, validExistingGame = null;
        if (!ctx.ShouldSuppressHostMutations &&
            TryReadRegPath(ctx.Registry, ProductUninstallSubKey, "InstallLocation", sandbox) is { } regGame)
        {
            if (IsMisnestedInstallPath(regGame))
            {
                detectedMisnested = regGame;
                if (TryCollapseUmbrellaNesting(regGame, out string clean)) collapsedFromMisnested = clean;
            }
            else validExistingGame = regGame;
        }

        string? explicitGameRaw = !string.IsNullOrWhiteSpace(host.InstallDir) ? host.InstallDir : explicitCliInstall;
        string? explicitReRaw = !string.IsNullOrWhiteSpace(host.ReEngineDir) ? host.ReEngineDir : host.SuiteDir;
        string? explicitRe = !string.IsNullOrWhiteSpace(explicitReRaw) ? NormalizeReEngineDir(explicitReRaw) : null;
        string? regReEngine = !ctx.ShouldSuppressHostMutations ? TryReadRegPath(ctx.Registry, ReEngineUninstallSubKey, "InstallLocation", sandbox) : null;
        string? suiteFromEnv = ResolveValidatedEnvReEngine(sandbox);
        string? suiteFromEngine = !ctx.ShouldSuppressHostMutations ? ResolveReEngineFromSiblingKeys(ctx.Registry, sandbox) : null;
        string? sanitizedLastBase = !ctx.ShouldSuppressHostMutations ? TrySanitizeLastInstallBaseDir(TryReadRegPath(ctx.Registry, InstallerEngine.SharedStreamItAllRegistrySubKey, InstallerEngine.LastInstallBaseDirValueName, sandbox)) : null;

        string gameDir = !string.IsNullOrWhiteSpace(explicitGameRaw) ? NormalizeCliInstallDir(explicitGameRaw)
            : validExistingGame ?? collapsedFromMisnested
            ?? (explicitRe is not null ? Path.Combine(explicitRe, "games", InstallerArgsAndContainment.ProductName) : null)
            ?? ((regReEngine is not null ? NormalizeReEngineDir(regReEngine) : suiteFromEnv ?? suiteFromEngine) is { } discRe
                ? Path.Combine(discRe, "games", InstallerArgsAndContainment.ProductName) : null)
            ?? (sanitizedLastBase is not null ? Path.GetFullPath(Path.Combine(sanitizedLastBase, desc.GetEffectiveUmbrellaSubpath())) : null)
            ?? Path.GetFullPath(desc.ResolveCanonicalDefaultInstallDir(sandbox));

        string reEngineDir = explicitRe
            ?? (regReEngine is not null ? NormalizeReEngineDir(regReEngine) : null)
            ?? TryExtractReEngineRootFromGameDir(gameDir)
            ?? suiteFromEnv ?? suiteFromEngine
            ?? (sanitizedLastBase is not null ? Path.Combine(sanitizedLastBase, ReEnginePackagingConstants.StudioName, ReEnginePackagingConstants.SuiteName) : null)
            ?? InstallerSuiteDiscovery.DeriveDefaultReEngineDir(gameDir, false, null, sandbox);

        if (sandbox is { IsSandboxActive: true })
        {
            gameDir = SandboxEnvironmentSeam.AssertSandboxPathIfActive(gameDir, sandbox);
            reEngineDir = SandboxEnvironmentSeam.AssertSandboxPathIfActive(reEngineDir, sandbox);
        }
        return new ResolvedGameInstallPaths(gameDir, reEngineDir, detectedMisnested);
    }

    internal static bool TryRepairLastInstallBaseDir(
        IPlatformRegistry registry, string installDir, SandboxResolution sandbox, bool suppressHostMutations)
    {
        if (suppressHostMutations || registry is NoOpPlatformRegistry) return false;
        string? cleanBase = TryExtractCleanBaseDirAboveSuite(installDir)
            ?? TrySanitizeLastInstallBaseDir(registry.GetValue(PlatformRegistryHive.CurrentUser, InstallerEngine.SharedStreamItAllRegistrySubKey, InstallerEngine.LastInstallBaseDirValueName)?.AsString());
        if (!InstallerEngine.TryValidateLastInstallBaseDir(cleanBase, sandbox, out string validBase)) return false;
        try
        {
            registry.SetValue(PlatformRegistryHive.CurrentUser, InstallerEngine.SharedStreamItAllRegistrySubKey,
                InstallerEngine.LastInstallBaseDirValueName, validBase, PlatformRegistryValueKind.String);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    internal static string? TryExtractReEngineRootFromGameDir(string? gameDir)
    {
        if (string.IsNullOrWhiteSpace(gameDir)) return null;
        DirectoryInfo? parent = Directory.GetParent(SafeFullTrim(gameDir));
        if (parent is not null && EqualsIgnoreCase(parent.Name, "games") && parent.Parent is { } grand &&
            (EqualsIgnoreCase(grand.Name, ReEnginePackagingConstants.SuiteName) || HasDirectReEngineMarkers(grand.FullName)))
            return grand.FullName;
        return null;
    }

    internal static string SafeFullTrim(string raw)
    {
        string trimmed = raw.Trim().Trim('"');
        try
        {
            string full = Path.GetFullPath(trimmed);
            string root = Path.GetPathRoot(full) ?? string.Empty;
            return full.Length > root.Length ? Path.TrimEndingDirectorySeparator(full) : full;
        }
        catch { return Path.TrimEndingDirectorySeparator(trimmed); }
    }

    internal static bool PathsEqual(string a, string b) => EqualsIgnoreCase(SafeFullTrim(a), SafeFullTrim(b));

    private static string? ResolveReEngineFromSiblingKeys(IPlatformRegistry reg, SandboxResolution? sandbox)
    {
        foreach (string key in new[] { ReSlateUninstallSubKey, ReStationUninstallSubKey, LegacyGameUninstallSubKey })
            if (TryReadRegPath(reg, key, "InstallLocation", sandbox) is { } p) return NormalizeReEngineDir(p);
        return null;
    }

    private static string? ResolveValidatedEnvReEngine(SandboxResolution? sandbox)
    {
        string? raw = Environment.GetEnvironmentVariable("REENGINE_HOME");
        if (string.IsNullOrWhiteSpace(raw) || !Path.IsPathFullyQualified(raw.Trim())) return null;
        string norm = NormalizeReEngineDir(raw.Trim().Trim('"'));
        return sandbox is { IsSandboxActive: true } && !SandboxEnvironmentSeam.IsPathWithinSandbox(norm, sandbox) ? null : norm;
    }

    private static string? TryReadRegPath(IPlatformRegistry reg, string subKey, string valName, SandboxResolution? sandbox)
    {
        string? raw = reg.GetValue(PlatformRegistryHive.CurrentUser, subKey, valName)?.AsString();
        if (string.IsNullOrWhiteSpace(raw) || !Path.IsPathFullyQualified(raw.Trim())) return null;
        string full = SafeFullTrim(raw.Trim().Trim('"'));
        return sandbox is { IsSandboxActive: true } && !SandboxEnvironmentSeam.IsPathWithinSandbox(full, sandbox) ? null : full;
    }

    private static bool HasDirectReEngineMarkers(string dir) => Directory.Exists(dir) &&
        (File.Exists(Path.Combine(dir, "reEngine.exe")) || File.Exists(Path.Combine(dir, "app", "reEngine.exe")) ||
         File.Exists(Path.Combine(dir, "app", "reEngine-Uninstall.exe")) || Directory.Exists(Path.Combine(dir, "engines")));

    private static bool HasDirectGameMarkers(string dir) => Directory.Exists(dir) &&
        (File.Exists(Path.Combine(dir, ".ready")) || File.Exists(Path.Combine(dir, $"{InstallerArgsAndContainment.ProductName}.exe")) ||
         File.Exists(Path.Combine(dir, "app", $"{InstallerArgsAndContainment.ProductName}.recomp")));

    private static string[] SplitRelativeSegments(string fullTrimmed, out string root)
    {
        root = Path.GetPathRoot(fullTrimmed) ?? string.Empty;
        string rel = root.Length > 0 && fullTrimmed.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? fullTrimmed[root.Length..] : fullTrimmed;
        return rel.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
    }

    private static string RebuildPath(string root, IEnumerable<string> segments) => segments.Aggregate(root, Path.Combine);
    private static int FindIndexIgnoreCase(string[] arr, string val) => Array.FindIndex(arr, s => EqualsIgnoreCase(s, val));
    private static int CountIgnoreCase(string[] arr, string val) => arr.Count(s => EqualsIgnoreCase(s, val));
    private static bool EqualsIgnoreCase(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
