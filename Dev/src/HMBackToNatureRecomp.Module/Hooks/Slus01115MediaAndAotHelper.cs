// @module: HMBackToNatureRecomp.Module.Hooks.Slus01115MediaAndAotHelper
// @purpose: Clean-room aot-recipe.json loader, collectible-safe companion AOT module registrar, and fail-closed BYO disc/extracted media staging helper.
// @depends-on: System.Reflection, System.Runtime.Loader, System.Security.Cryptography, System.Text.Json, Foundation.Core, Foundation.Retro, reStation.Contracts, reStation.Core, HMBackToNatureRecomp.Module.Adapters, HMBackToNatureRecomp.Module.Contracts
// @exports: Slus01115MediaAndAotHelper

using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using Foundation.Core;
using Foundation.Retro;
using HMBackToNatureRecomp.Module.Adapters;
using HMBackToNatureRecomp.Module.Contracts;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Cpu;
using reStation.Core.DiscIngestion;

namespace HMBackToNatureRecomp.Module.Hooks;

/// <summary>Clean-room AOT recipe loader, collectible companion module registrar, and fail-closed BYO media helper.</summary>
public static class Slus01115MediaAndAotHelper
{
    private static readonly string[] MediaExts = [".chd", ".iso", ".cue", ".bin", ".7z", ".zip"];
    private static readonly string[] RequiredFiles = ["SLUS_011.15", "SYSTEM.CNF", "A_FILE.HDT", "A_FILE.BIN", "STR/01.XA", "STR/02.XA", "STR/03.XA", "STR/04.XA"];

    /// <summary>Loads and validates the adjacent clean-room <c>aot-recipe.json</c> into <paramref name="manifest"/>.</summary>
    public static AotRecipeSpec? TryLoadAdjacentAotRecipe(ReStationModuleManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (manifest.AotRecipeSpec is not null) { manifest.AotRecipeSpec.Validate("manifest:aotRecipeSpec"); return manifest.AotRecipeSpec; }
        string rawRel = string.IsNullOrWhiteSpace(manifest.AotRecipe) ? ReStationEngineInfo.DefaultAotRecipePath : manifest.AotRecipe.Trim();
        if (Path.IsPathRooted(rawRel)) throw new InvalidDataException($"AOT recipe path '{rawRel}' must be relative.");
        foreach (string root in EnumerateUniqueAssemblyBaseDirs())
        {
            string candidate = AppEnvironment.AssertPathContained(Path.GetFullPath(Path.Combine(root, rawRel.Replace('/', Path.DirectorySeparatorChar))), root);
            if (!File.Exists(candidate)) continue;
            AotRecipeSpec parsed = JsonSerializer.Deserialize<AotRecipeSpec>(File.ReadAllText(candidate), ReStationModuleManifest.JsonOptions)
                ?? throw new InvalidDataException($"Failed to deserialize AOT recipe '{candidate}'.");
            parsed.Validate(candidate);
            manifest.AotRecipeSpec = parsed;
            return parsed;
        }
        return null;
    }

    /// <summary>Discovers companion AOT modules in the module's <see cref="AssemblyLoadContext"/> without static pinning and registers them.</summary>
    public static int RegisterCompanionAotModules(IReStationHost host, AotRecipeSpec? recipe = null, ICollection<int>? registeredExeIdsOut = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        Assembly entryAsm = typeof(Slus01115MediaAndAotHelper).Assembly;
        Assembly? companion = FindCompanionAssembly(AssemblyLoadContext.GetLoadContext(entryAsm), entryAsm, recipe);
        if (companion is null) return 0;

        List<IRecompModule> modules = InstantiateModulesFromAssembly(companion);
        if (modules.Count == 0) return 0;

        var seen = new HashSet<(bool IsOverlay, int ExeId, uint TextStart)>();
        var ordered = modules
            .Select(WrapOverlayIfKnown)
            .Where(m => seen.Add((m is IOverlayRecompModule, m.ExeId, m.TextStart)))
            .OrderBy(m => m is IOverlayRecompModule ? 1 : 0).ThenBy(m => m.ExeId).ThenBy(m => m.TextStart).ToList();

        int overlayCount = 0;
        foreach (IRecompModule module in ordered)
        {
            if (module is IOverlayRecompModule) overlayCount++;
            registeredExeIdsOut?.Add(module.ExeId);
            host.RegisterModule(module);
        }
        (host.Cpu as PsxCpu)?.Logger?.Info("AOT", $"Registered {ordered.Count} compiled module(s) ({overlayCount} overlay(s)) from '{companion.GetName().Name}'.");
        return ordered.Count;
    }

    internal static IRecompModule WrapOverlayIfKnown(IRecompModule module)
    {
        if (module is IOverlayRecompModule ovl &&
            ovl is not TextScopedOverlayModuleAdapter &&
            Slus01115ModuleConstants.TryGetBinaryByExeId(ovl.ExeId) is { IsOverlay: true } spec)
        {
            return new TextScopedOverlayModuleAdapter(ovl, spec);
        }
        return module;
    }

    /// <summary>Stages or SHA-256-verifies BYO media into <see cref="IReStationHost.GameDataDirectory"/> from <c>disc</c> or <c>rom</c> folders.</summary>
    public static async Task<bool> EnsureBootMediaStagedAsync(IReStationHost host, ReStationModuleManifest manifest, string bootPath, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentException.ThrowIfNullOrWhiteSpace(bootPath);
        ct.ThrowIfCancellationRequested();

        string gameDataDir = Path.GetFullPath(host.GameDataDirectory);
        string? dataDir = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(gameDataDir));
        string rawBoot = Path.IsPathRooted(bootPath) ? Path.GetFullPath(bootPath) : Path.GetFullPath(Path.Combine(gameDataDir, bootPath));
        string targetBoot = AppEnvironment.AssertPathContained(rawBoot, gameDataDir);

        PsxCpu? psxCpu = host.Cpu as PsxCpu;
        if (File.Exists(targetBoot))
        {
            if (psxCpu is { Disc: null } && !string.IsNullOrEmpty(dataDir) && DiscManifest.TryLoad(dataDir) is { } existingDisc) psxCpu.AttachDisc(existingDisc);
            return true;
        }

        string effectiveDataDir = string.IsNullOrEmpty(dataDir) ? gameDataDir : dataDir;
        foreach (string dir in EnumerateCandidateMediaDirs(gameDataDir, dataDir))
        {
            ct.ThrowIfCancellationRequested();
            if (await TryIngestContainerAsync(dir, effectiveDataDir, manifest, psxCpu, targetBoot, ct).ConfigureAwait(false)) return true;
            if (await TryStageExtractedFilesAsync(dir, gameDataDir, manifest, psxCpu?.Logger, targetBoot, ct).ConfigureAwait(false)) return true;
        }
        return File.Exists(targetBoot);
    }

    private static IEnumerable<string> EnumerateUniqueAssemblyBaseDirs()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? asmDir = typeof(Slus01115MediaAndAotHelper).Assembly.Location is { Length: > 0 } loc ? Path.GetDirectoryName(loc) : null;
        if (!string.IsNullOrWhiteSpace(asmDir) && Directory.Exists(asmDir) && seen.Add(asmDir)) yield return asmDir;
        string appBase = Path.GetFullPath(AppContext.BaseDirectory);
        if (Directory.Exists(appBase) && seen.Add(appBase)) yield return appBase;
    }

    private static IEnumerable<string> EnumerateCandidateMediaDirs(string gameDataDir, string? dataDir)
    {
        var candidates = new List<string> { AppEnvironment.AssertPathContained(Path.Combine(gameDataDir, "disc"), gameDataDir) };
        if (!string.IsNullOrWhiteSpace(dataDir)) { candidates.Add(Path.Combine(dataDir, "rom")); candidates.Add(Path.Combine(dataDir, "data", "rom")); }
        foreach (string asmBase in EnumerateUniqueAssemblyBaseDirs()) candidates.Add(Path.Combine(asmBase, "data", "rom"));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string dir in candidates) { string full = Path.GetFullPath(dir); if (seen.Add(full) && Directory.Exists(full)) yield return full; }
    }

    internal static IReadOnlyList<string> BuildCompanionCandidateNames(AotRecipeSpec? recipe)
    {
        string? recipeName = string.IsNullOrWhiteSpace(recipe?.GeneratedCacheAssemblyName) ? null : Path.GetFileNameWithoutExtension(recipe.GeneratedCacheAssemblyName.Trim());
        return new[]
            {
                recipeName,
                $"{Slus01115ModuleConstants.ModuleId}.Generated",
                "hmbacktonature-recomp.Generated",
                "HMBackToNatureRecomp.Generated"
            }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static Assembly? FindCompanionAssembly(AssemblyLoadContext? alc, Assembly entryAsm, AotRecipeSpec? recipe)
    {
        if (alc is null) return null;
        IReadOnlyList<string> candidates = BuildCompanionCandidateNames(recipe);
        Assembly?[] candidateHits = new Assembly?[candidates.Count];
        Assembly? suffixHit = null;

        foreach (Assembly asm in alc.Assemblies)
        {
            string? asmName = asm.GetName().Name;
            if (string.IsNullOrWhiteSpace(asmName)) continue;
            bool matched = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidateHits[i] is null && string.Equals(asmName, candidates[i], StringComparison.OrdinalIgnoreCase))
                {
                    if (DefinesModules(asm)) candidateHits[i] = asm;
                    matched = true;
                    break;
                }
            }
            if (!matched && suffixHit is null && asmName.EndsWith(".Generated", StringComparison.OrdinalIgnoreCase) && DefinesModules(asm))
                suffixHit = asm;
        }
        for (int i = 0; i < candidateHits.Length; i++)
            if (candidateHits[i] is { } found) return found;
        if (suffixHit is not null) return suffixHit;

        foreach (string name in candidates)
        {
            try { Assembly loaded = alc.LoadFromAssemblyName(new AssemblyName(name)); if (DefinesModules(loaded)) return loaded; }
            catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or BadImageFormatException) { }
        }
        if (entryAsm.Location is { Length: > 0 } loc && Path.GetDirectoryName(loc) is { } dir)
        {
            foreach (string name in candidates)
            {
                string dll = Path.Combine(dir, $"{name}.dll");
                if (!File.Exists(dll)) continue;
                using var fs = new FileStream(dll, FileMode.Open, FileAccess.Read, FileShare.Read);
                Assembly loaded = alc.LoadFromStream(fs);
                if (DefinesModules(loaded)) return loaded;
            }
        }
        return null;
    }

    private static bool DefinesModules(Assembly asm) => GetLoadableTypes(asm).Any(IsConcreteModuleType);

    private static bool IsConcreteModuleType(Type t) => !t.IsAbstract && !t.IsInterface && typeof(IRecompModule).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) is not null;

    private static IEnumerable<Type> GetLoadableTypes(Assembly asm) { try { return asm.GetTypes(); } catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); } }

    private static List<IRecompModule> InstantiateModulesFromAssembly(Assembly asm)
    {
        IEnumerable<Type> types = GetLoadableTypes(asm);
        Type[] typeArr = types as Type[] ?? types.ToArray();
        foreach (Type t in typeArr)
        {
            MethodInfo? factory = t.GetMethod("CreateAllModules", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
            if (factory?.Invoke(null, null) is IEnumerable<IRecompModule> produced)
            {
                var fromFactory = produced.Where(m => m is not null).ToList();
                if (fromFactory.Count > 0) return fromFactory;
            }
        }
        return typeArr.Where(IsConcreteModuleType).Select(t => Activator.CreateInstance(t) as IRecompModule).Where(m => m is not null).Cast<IRecompModule>().ToList();
    }

    private static async Task<bool> TryIngestContainerAsync(string candidateDir, string dataDir, ReStationModuleManifest manifest, PsxCpu? psxCpu, string targetBoot, CancellationToken ct)
    {
        foreach (string ext in MediaExts)
        {
            foreach (string media in Directory.GetFiles(candidateDir, $"*{ext}", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                string contained = AppEnvironment.AssertPathContained(Path.GetFullPath(media), candidateDir);
                DiscIngestResult result = await DiscVerifierAndExtractor.IngestAsync(contained, dataDir, manifest, psxCpu?.Logger, AppContext.BaseDirectory, ct).ConfigureAwait(false);
                if (!result.Success || result.Manifest is null) continue;
                psxCpu?.AttachDisc(result.Manifest);
                if (File.Exists(targetBoot)) return true;
            }
        }
        return false;
    }

    private static async Task<bool> TryStageExtractedFilesAsync(string candidateDir, string gameDataDir, ReStationModuleManifest manifest, ReStationLogger? logger, string targetBoot, CancellationToken ct)
    {
        var staged = new List<(string Src, string Dst)>();
        IEnumerable<DiscChecksumEntry> entries = manifest.RequiredDiscChecksums.Count > 0
            ? manifest.RequiredDiscChecksums
            : RequiredFiles.Select(r => new DiscChecksumEntry(r, string.Empty, IsRequired: true));
        foreach (DiscChecksumEntry entry in entries)
        {
            string norm = entry.RelativePath.Replace('\\', '/').TrimStart('/');
            string? src = ResolveContainedFile(candidateDir, norm);
            if (src is null) { if (entry.IsRequired) return false; continue; }
            if (entry.ExpectedSizeBytes.HasValue && new FileInfo(src).Length != entry.ExpectedSizeBytes.Value) { logger?.Warn("DISC", $"Size mismatch for '{norm}'."); if (entry.IsRequired) return false; continue; }
            if (!string.IsNullOrWhiteSpace(entry.ExpectedSha256))
            {
                await using var stream = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read, 65_536, useAsync: true);
                string actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
                if (!string.Equals(actual, entry.ExpectedSha256.Trim(), StringComparison.OrdinalIgnoreCase)) { logger?.Warn("DISC", $"SHA-256 mismatch for '{norm}'."); if (entry.IsRequired) return false; continue; }
            }
            staged.Add((src, AppEnvironment.AssertPathContained(Path.Combine(gameDataDir, norm.Replace('/', Path.DirectorySeparatorChar)), gameDataDir)));
        }
        foreach ((string src, string dst) in staged) { Directory.CreateDirectory(Path.GetDirectoryName(dst)!); File.Copy(src, dst, overwrite: true); }
        return File.Exists(targetBoot);
    }

    private static string? ResolveContainedFile(string rootDir, string relativeUnixPath)
    {
        string direct = AppEnvironment.AssertPathContained(Path.GetFullPath(Path.Combine(rootDir, relativeUnixPath.Replace('/', Path.DirectorySeparatorChar))), rootDir);
        if (File.Exists(direct)) return direct;
        foreach (string candidate in Directory.EnumerateFiles(rootDir, "*", SearchOption.AllDirectories))
            if (string.Equals(Path.GetRelativePath(rootDir, candidate).Replace('\\', '/'), relativeUnixPath, StringComparison.OrdinalIgnoreCase))
                return AppEnvironment.AssertPathContained(Path.GetFullPath(candidate), rootDir);
        return null;
    }
}
