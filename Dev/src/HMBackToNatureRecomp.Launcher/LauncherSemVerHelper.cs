// @module: HMBackToNatureRecomp.Launcher.LauncherSemVerHelper
// @purpose: Ecosystem hotfix SemVer comparison (-hf.<n> > stable) and side-by-side reSlate leaf discovery.
// @depends-on: System.Globalization, System.Text.Json, reEngine.Core.Resolution, reStation.Contracts
// @exports: LauncherSemVerHelper

using System.Globalization;
using System.Text.Json;
using reEngine.Core.Resolution;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherSemVerHelper
{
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
        return cmp != 0 ? cmp : (rankA == 2 ? hfA.CompareTo(hfB) : a.CompareTo(b));
    }

    internal static (string? ExePath, SemVer? Version) TryResolveSideBySideLeaf(
        string rootDir, string engineId, IReadOnlyList<string> tracks, string minVerStr)
    {
        if (!SemVer.TryParse(minVerStr, out SemVer minVer)) return (null, null);
        string? bestExe = null;
        SemVer? bestVer = null;
        bool bestCanonical = false;
        foreach (string track in tracks)
        {
            foreach (string id in EngineAliasCatalog.GetEquivalentIds(engineId))
            {
                string idDir = Directory.Exists(Path.Combine(rootDir, id)) ? Path.Combine(rootDir, id) : rootDir;
                if (!Directory.Exists(idDir)) continue;
                bool isCanonical = string.Equals(id, ReStationEngineInfo.EngineId, StringComparison.OrdinalIgnoreCase);
                foreach (string sub in Directory.EnumerateDirectories(idDir))
                {
                    string folder = Path.GetFileName(sub);
                    if (folder.StartsWith(".staging-", StringComparison.OrdinalIgnoreCase) || !SemVer.TryParse(folder, out SemVer v)) continue;
                    if (!EngineTrackMatcher.IsTrackCompatible(track, v) || CompareEcosystemSemVer(v, minVer) < 0 || !IsReadyEngineDir(sub, v)) continue;
                    if (!MatchesManifestVersion(sub, track, minVerStr)) continue;
                    string? exe = FindPlayerExeInLeaf(sub);
                    if (exe is null) continue;
                    int cmp = bestVer is null ? 1 : CompareEcosystemSemVer(v, bestVer.Value);
                    if (cmp > 0 || (cmp == 0 && isCanonical && !bestCanonical)) { bestVer = v; bestExe = exe; bestCanonical = isCanonical; }
                }
            }
            if (bestExe is not null) break;
        }
        return (bestExe, bestVer);
    }

    internal static string? FindPlayerExeInLeaf(string leafDir) =>
        new[]
        {
            Path.Combine(leafDir, "reSlate.Player.exe"), Path.Combine(leafDir, "app", "reSlate.Player.exe"),
            Path.Combine(leafDir, "reSlate.exe"), Path.Combine(leafDir, "app", "reSlate.exe"),
            Path.Combine(leafDir, "reStation.Player.exe"), Path.Combine(leafDir, "app", "reStation.Player.exe"),
            Path.Combine(leafDir, "reStation.exe"), Path.Combine(leafDir, "app", "reStation.exe")
        }.FirstOrDefault(File.Exists);

    internal static bool MatchesManifestVersion(string leafDir, string track, string minVerStr)
    {
        string manifestPath = Path.Combine(leafDir, "engine.manifest.json");
        if (!File.Exists(manifestPath) || !SemVer.TryParse(minVerStr, out SemVer minVer)) return true;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            return doc.RootElement.TryGetProperty("version", out JsonElement p) &&
                   SemVer.TryParse(p.GetString(), out SemVer v) &&
                   EngineTrackMatcher.IsTrackCompatible(track, v) &&
                   CompareEcosystemSemVer(v, minVer) >= 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    private static bool IsReadyEngineDir(string dir, SemVer version) =>
        File.Exists(Path.Combine(dir, ".ready")) ||
        (!Directory.EnumerateFiles(dir, "*.part", SearchOption.TopDirectoryOnly).Any() && version.CompareTo(SemVer.Track030Threshold) < 0);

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
