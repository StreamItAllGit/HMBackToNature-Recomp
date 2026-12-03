// @module: HMBackToNatureRecomp.Tests.ArchitectureAndHygieneTests
// @purpose: Verifies Dev Bible line-count budgets, zero-PII/prohibited-term hygiene, manifest invariants, and zero retail leaks.
// @depends-on: Xunit, System.Text.Json, HMBackToNatureRecomp.Module
// @exports: ArchitectureAndHygieneTests

using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class ArchitectureAndHygieneTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public void RepositoryTree_HasNoFilesExceedingDevBibleLineCaps()
    {
        string devDir = Path.Combine(RepoRoot, "Dev");
        var violations = new List<string>();

        foreach (string file in Directory.EnumerateFiles(devDir, "*.*", SearchOption.AllDirectories))
        {
            if (IsIgnoredBuildOrVendorPath(file))
                continue;

            string ext = Path.GetExtension(file);
            if (!ext.Equals(".cs", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".ps1", StringComparison.OrdinalIgnoreCase))
                continue;

            int lineCount = File.ReadLines(file).Count();
            string rel = Path.GetRelativePath(RepoRoot, file).Replace('\\', '/');
            int cap = rel switch
            {
                "Dev/src/HMBackToNatureRecomp.Launcher/Program.cs" => 220,
                _ when rel.StartsWith("Dev/src/HMBackToNatureRecomp.Launcher/", StringComparison.OrdinalIgnoreCase) => 180,
                "Dev/scripts/sanitize_release_docs.ps1" => 200,
                _ => 400
            };

            if (lineCount > cap)
                violations.Add($"{rel}: {lineCount} lines > {cap}");
        }

        Assert.True(violations.Count == 0, "Line-cap violations:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void RepositoryTree_ContainsZeroPiiOrProhibitedReferences()
    {
        string cUsersWin = "C:" + "\\Users\\";
        string cUsersUnix = "C:" + "/Users/";
        string handleToken = "ja" + "nov";
        string hostToken = "LAN" + "COOL2";
        string tailnetToken = "tail" + "88edc4";
        string dProjectsWin = "D:" + "\\Projects";
        string dProjectsUnix = "D:" + "/Projects";
        string dProgramsWin = "D:" + "\\Programs";
        string dProgramsUnix = "D:" + "/Programs";
        string fileUriToken = "file:" + "///";
        string uuidPattern = @"\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b";
        string bannedTerm1 = "rchee" + "vos";
        string bannedTerm2 = "coals" + "lav";
        string bannedTerm3 = "Re" + "Farmed";
        string bannedTerm4 = "hmbtn" + "-decomp";
        string combined = string.Join('|', new[]
        {
            Regex.Escape(cUsersWin), Regex.Escape(cUsersUnix), Regex.Escape(handleToken),
            Regex.Escape(hostToken), Regex.Escape(tailnetToken),
            Regex.Escape(dProjectsWin), Regex.Escape(dProjectsUnix),
            Regex.Escape(dProgramsWin), Regex.Escape(dProgramsUnix),
            Regex.Escape(fileUriToken), uuidPattern,
            bannedTerm1, bannedTerm2, bannedTerm3, bannedTerm4
        });
        var forbiddenRegex = new Regex(combined, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        var hits = new List<string>();
        foreach (string rootSub in new[] { Path.Combine(RepoRoot, "Dev"), RepoRoot })
        {
            SearchOption opt = ReferenceEquals(rootSub, RepoRoot) ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories;
            foreach (string file in Directory.EnumerateFiles(rootSub, "*.*", opt))
            {
                if (IsIgnoredBuildOrVendorPath(file) || IsGitignoredLocalDocsPath(file))
                    continue;

                string ext = Path.GetExtension(file);
                if (ext is not (".cs" or ".csproj" or ".slnx" or ".props" or ".ps1" or ".json" or ".md" or ".state" or ".code-workspace"))
                    continue;

                string text = File.ReadAllText(file);
                Match m = forbiddenRegex.Match(text);
                if (m.Success)
                    hits.Add($"{Path.GetRelativePath(RepoRoot, file)}: matched disallowed token");
            }
        }

        Assert.True(hits.Count == 0, "PII/Prohibited reference hits:\n" + string.Join('\n', hits));
    }

    [Fact]
    public void RepositoryTree_TracksZeroRetailExecutablesOrDiscImages()
    {
        string[] retailNames = ["SLUS_011.15", "A_FILE.HDT", "A_FILE.DAT", "A_FILE.BIN"];
        var found = new List<string>();

        foreach (string file in Directory.EnumerateFiles(RepoRoot, "*.*", SearchOption.AllDirectories))
        {
            if (IsIgnoredBuildOrVendorPath(file))
                continue;

            string rel = Path.GetRelativePath(RepoRoot, file).Replace('\\', '/');
            if (rel.StartsWith("Builds/", StringComparison.OrdinalIgnoreCase) ||
                rel.StartsWith("Installers/", StringComparison.OrdinalIgnoreCase) ||
                rel.StartsWith("Releases/", StringComparison.OrdinalIgnoreCase) ||
                rel.StartsWith("Archive/", StringComparison.OrdinalIgnoreCase))
                continue;

            string fileName = Path.GetFileName(file);
            if (retailNames.Any(r => fileName.Equals(r, StringComparison.OrdinalIgnoreCase)) ||
                Path.GetExtension(file) is ".bin" or ".cue" or ".iso" or ".chd")
            {
                found.Add(rel);
            }
        }

        Assert.True(found.Count == 0, "Retail assets must never exist under Dev or Root:\n" + string.Join('\n', found));
    }

    [Fact]
    public void RepositoryRoot_FollowsTierA4FolderAndCleanSrcSurface()
    {
        Assert.False(Directory.Exists(Path.Combine(RepoRoot, "Sandbox")), "Legacy Sandbox directory must be absent.");
        Assert.False(Directory.Exists(Path.Combine(RepoRoot, "Installers")), "Legacy root Installers directory must be absent.");
        string[] allowedDirs = ["Archive", "Builds", "Dev", "Releases"];
        var unexpectedDirs = Directory.EnumerateDirectories(RepoRoot)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrWhiteSpace(name) && !name.StartsWith('.') && !allowedDirs.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToList();
        Assert.Empty(unexpectedDirs);

        string[] retiredTokens = ["InstallerSandboxContext", "--test-mode", "--visible-test", "--headless", "--sandbox-root", "--input-script"];
        var retiredSandboxRegex = new Regex(@"(?i)\bSandboxEnvironment\b", RegexOptions.CultureInvariant);
        var tokenHits = new List<string>();
        foreach (string file in Directory.EnumerateFiles(Path.Combine(RepoRoot, "Dev", "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsIgnoredBuildOrVendorPath(file)) continue;
            string text = File.ReadAllText(file);
            if (retiredSandboxRegex.IsMatch(text))
                tokenHits.Add($"{Path.GetRelativePath(RepoRoot, file)}: SandboxEnvironment");
            foreach (string tok in retiredTokens)
                if (text.Contains(tok, StringComparison.OrdinalIgnoreCase))
                    tokenHits.Add($"{Path.GetRelativePath(RepoRoot, file)}: {tok}");
        }
        Assert.Empty(tokenHits);
    }

    [Fact]
    public void Manifests_BindToReSlateV030AndAreByteIdentical()
    {
        string[] manifestPaths =
        [
            Path.Combine(RepoRoot, "Dev", "module.recomp.json"),
            Path.Combine(RepoRoot, "Dev", "src", "HMBackToNatureRecomp.Module", "Manifests", "module.recomp.json")
        ];
        Assert.True(File.Exists(manifestPaths[0]) && File.Exists(manifestPaths[1]), "Missing module.recomp.json.");
        Assert.True(File.ReadAllBytes(manifestPaths[0]).SequenceEqual(File.ReadAllBytes(manifestPaths[1])), "Dev\\module.recomp.json and Manifests\\module.recomp.json must be byte-identical.");

        foreach (string path in manifestPaths)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = doc.RootElement;
            Assert.Equal("meadowvalley-backtoearth-slateone-04", root.GetProperty("moduleId").GetString());
            Assert.Equal("0.6.0-alpha.1", root.GetProperty("version").GetString());
            Assert.Equal("reSlate", root.GetProperty("engineId").GetString());
            Assert.Equal("0.4.0", root.GetProperty("engineVersion").GetString());
            Assert.Equal("0.4.x", root.GetProperty("compatibleEngineTrack").GetString());
            Assert.Equal("MeadowValley-BackToEarth-SlateOne-04.recomp.dll", root.GetProperty("entryAssembly").GetString());
            Assert.Equal("data/rom", root.GetProperty("preloadRomDir").GetString());
            Assert.Equal("aotWithJitFallback", root.GetProperty("executionTierMode").GetString());
            Assert.Equal("aot-recipe.json", root.GetProperty("aotRecipe").GetString());

            var checksums = root.GetProperty("requiredDiscChecksums").EnumerateArray().ToList();
            var sysCnf = checksums.Single(x => x.GetProperty("relativePath").GetString() == "SYSTEM.CNF");
            Assert.Equal("a35823aeec31790d68e384429a5582300c73ec2ee822e7cf64cb29ec1c799ef2", sysCnf.GetProperty("expectedSha256").GetString());
            Assert.True(sysCnf.GetProperty("isRequired").GetBoolean());
            Assert.False(checksums.Single(x => x.GetProperty("relativePath").GetString() == "license_data.dat").GetProperty("isRequired").GetBoolean());
        }

        string appManifestPath = Path.Combine(RepoRoot, "Dev", "app.manifest.json");
        Assert.True(File.Exists(appManifestPath), $"Missing manifest: {appManifestPath}");
        using JsonDocument appDoc = JsonDocument.Parse(File.ReadAllText(appManifestPath));
        JsonElement appRoot = appDoc.RootElement;
        Assert.Equal("meadowvalley-backtoearth-slateone-04", appRoot.GetProperty("appId").GetString());
        Assert.Equal("0.6.0-alpha.1", appRoot.GetProperty("version").GetString());
        Assert.Equal("0.6.0", appRoot.GetProperty("activeMilestone").GetString());
        Assert.Equal("0.6.0", appRoot.GetProperty("sdkVersion").GetString());
        Assert.Equal("reSlate", appRoot.GetProperty("engineId").GetString());
        Assert.Equal("0.4.0", appRoot.GetProperty("engineVersion").GetString());
        Assert.Equal("0.4.x", appRoot.GetProperty("compatibleEngineTrack").GetString());
        Assert.Equal("0.7.0", appRoot.GetProperty("reEngineVersion").GetString());
        Assert.Equal("data/rom", appRoot.GetProperty("preloadRomDir").GetString());

        string decompManifestPath = Path.Combine(RepoRoot, "Dev", "decomp.manifest.json");
        Assert.True(File.Exists(decompManifestPath), $"Missing manifest: {decompManifestPath}");
        using JsonDocument decompDoc = JsonDocument.Parse(File.ReadAllText(decompManifestPath));
        JsonElement decompRoot = decompDoc.RootElement;
        Assert.Equal("meadowvalley-backtoearth-slateone-04", decompRoot.GetProperty("appId").GetString());
        Assert.Equal("0.6.0-alpha.1", decompRoot.GetProperty("version").GetString());
        Assert.Equal("R5", decompRoot.GetProperty("goalRecompTier").GetString());
        Assert.Equal("D4a", decompRoot.GetProperty("d4ParityTier").GetString());
        Assert.Equal(52, decompRoot.GetProperty("metrics").GetProperty("readableFiles").GetInt32());

        using JsonDocument sdkDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "Dev", "lib", "sdk-manifest.json")));
        JsonElement sdks = sdkDoc.RootElement.GetProperty("sdks");
        Assert.Equal("0.6.0-alpha.1", sdkDoc.RootElement.GetProperty("targetVersion").GetString());
        Assert.Equal("0.6.0", sdks.GetProperty("Foundation").GetProperty("version").GetString());
        Assert.Equal("0.7.0", sdks.GetProperty("reEngine").GetProperty("version").GetString());
        Assert.Equal("0.4.0", sdks.GetProperty("reSlate").GetProperty("version").GetString());
    }

    [Fact]
    public void Gitignore_ProtectsBootstrapCompilersAndPreloadMedia()
    {
        string gitignore = File.ReadAllText(Path.Combine(RepoRoot, ".gitignore"));
        Assert.Contains("**/data/rom/", gitignore, StringComparison.Ordinal);
        Assert.Contains("Dev/logs/*", gitignore, StringComparison.Ordinal);
        Assert.Contains("!Dev/logs/.gitkeep", gitignore, StringComparison.Ordinal);
        Assert.Contains("*.g.cs", gitignore, StringComparison.Ordinal);
        Assert.Contains("*Generated.dll", gitignore, StringComparison.Ordinal);
        Assert.Contains("Dev/assets/bootstrap/*.exe", gitignore, StringComparison.Ordinal);
        Assert.Contains("Dev/lib/reSlate/reSlate.Compiler.exe", gitignore, StringComparison.Ordinal);
        Assert.Contains("Dev/lib/reSlate/reSlate.Player.exe", gitignore, StringComparison.Ordinal);
    }

    internal static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Dev", "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "Dev")))
                return dir.FullName;
        }

        throw new DirectoryNotFoundException("Unable to locate HMBackToNature-Recomp repository root.");
    }

    private static bool IsGitignoredLocalDocsPath(string fullPath)
    {
        string norm = fullPath.Replace('/', '\\');
        return norm.Contains(@"\Dev\docs\plans\", StringComparison.OrdinalIgnoreCase) ||
               norm.Contains(@"\Dev\docs\reports\", StringComparison.OrdinalIgnoreCase) ||
               norm.Contains(@"\Dev\docs\tests\", StringComparison.OrdinalIgnoreCase) ||
               norm.Contains(@"\Dev\docs\archive\", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsIgnoredBuildOrVendorPath(string fullPath)
    {
        string norm = fullPath.Replace('/', '\\');
        return norm.Contains(@"\.git\", StringComparison.OrdinalIgnoreCase) ||
               norm.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase) ||
               norm.Contains(@"\obj\", StringComparison.OrdinalIgnoreCase) ||
               norm.Contains(@"\Dev\lib\", StringComparison.OrdinalIgnoreCase) ||
               norm.Contains(@"\Dev\assets\", StringComparison.OrdinalIgnoreCase);
    }
}
