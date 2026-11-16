// @module: HMBackToNatureRecomp.Installer.InstallerRuntimeBundleHelper
// @purpose: Extracts and executes optional bundled reEngine (v0.2.1-hf.1) and reStation (v0.2.7) GZip payloads when Full profile is selected.
// @depends-on: System.Diagnostics, System.IO.Compression, System.Reflection, Foundation.Core, Foundation.Installer, reEngine.Core.Bootstrap, reStation.Contracts
// @exports: BundleRuntimeResult, InstallerRuntimeBundleHelper

using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using Foundation.Core;
using Foundation.Installer;
using reEngine.Core.Bootstrap;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Installer;

internal sealed record BundleRuntimeResult(bool Success, string? EffectiveReEngineDir, string Message);

internal static class InstallerRuntimeBundleHelper
{
    internal const string ReEngineResourceName = "HMBackToNatureRecomp.Installer.Embedded.reEngine-Setup.gz";
    internal const string ReStationResourceName = "HMBackToNatureRecomp.Installer.Embedded.reStation-Setup.gz";

    internal static Func<string, Stream?>? ResourceStreamOpenerForTests { get; set; }
    internal static Func<string, string[], CancellationToken, Task<int>>? ExternalBootstrapRunnerForTests { get; set; }

    internal static bool HasBundledResources(Assembly? assembly = null)
    {
        Assembly asm = assembly ?? typeof(InstallerRuntimeBundleHelper).Assembly;
        return asm.GetManifestResourceInfo(ReEngineResourceName) is not null &&
               asm.GetManifestResourceInfo(ReStationResourceName) is not null;
    }

    internal static async Task<BundleRuntimeResult> EnsureBundledRuntimesIfFullAsync(
        HostCliOptions host,
        InstallerRuntimeContext ctx,
        string effectiveInstallDir,
        string selectedProfile,
        string? overrideReEngineDir,
        Action<int, string>? reportProgress,
        CancellationToken ct = default)
    {
        string normalizedProfile = InstallerLegacyMigrationHelper.NormalizeProfileId(selectedProfile);
        if (host.SkipBootstrap || !string.Equals(normalizedProfile, "full", StringComparison.OrdinalIgnoreCase))
        {
            reportProgress?.Invoke(20, "Lightweight profile: installing game module only.");
            return new BundleRuntimeResult(true, null, "Lightweight profile selected; runtime bootstrap skipped.");
        }

        string? isolatedBoundary = ctx.IsIsolatedTestProcess && !string.IsNullOrWhiteSpace(ctx.DataDirectory)
            ? InstallerArgsAndContainment.ResolveIsolatedBoundary(ctx.DataDirectory)
            : null;
        SuiteBootstrapPlan plan = InstallerBootstrapHelper.InspectSuiteForProfile(host, ctx, effectiveInstallDir, overrideReEngineDir);
        string targetReEngineDir = Path.GetFullPath(plan.TargetReEngineDir);
        if (isolatedBoundary is not null)
            targetReEngineDir = AppEnvironment.AssertPathContained(targetReEngineDir, isolatedBoundary);

        if (!plan.NeedsReEngine && !plan.NeedsReStation)
        {
            reportProgress?.Invoke(50, $"Suite already up to date (reEngine v{plan.InstalledReEngineVersion}, reStation v{plan.InstalledReStationVersion}).");
            return new BundleRuntimeResult(true, targetReEngineDir, $"Verified suite {plan.Summary}.");
        }

        string extractRoot = isolatedBoundary is not null
            ? Path.Combine(isolatedBoundary, "_hmbtn_boot_" + Guid.NewGuid().ToString("N")[..8])
            : Path.Combine(Path.GetTempPath(), "hmbtn-boot-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(extractRoot);

        try
        {
            Assembly asm = typeof(InstallerRuntimeBundleHelper).Assembly;
            if (plan.NeedsReEngine)
            {
                reportProgress?.Invoke(18, $"Installing bundled reEngine v{InstallerBootstrapHelper.BundledReEngineVersion}...");
                string reEngineExe = Path.Combine(extractRoot, "reEngine-bootstrap.exe");
                if (!await TryExtractGzipResourceAsync(asm, ReEngineResourceName, reEngineExe, ct).ConfigureAwait(false))
                    return new BundleRuntimeResult(false, targetReEngineDir,
                        "Bundled reEngine setup payload is missing from this build. Run the published Setup EXE or choose Lightweight.");

                BundleRuntimeResult reRes = await InstallBundledReEngineAsync(
                    reEngineExe, targetReEngineDir, ctx.IsIsolatedTestProcess, isolatedBoundary, ct).ConfigureAwait(false);
                if (!reRes.Success) return reRes;
                ctx.WriteLog("BOOTSTRAP", reRes.Message);
            }

            if (plan.NeedsReStation)
            {
                reportProgress?.Invoke(38, $"Installing bundled reStation v{InstallerBootstrapHelper.BundledReStationVersion}...");
                string reStationExe = Path.Combine(extractRoot, "reStation-bootstrap.exe");
                if (!await TryExtractGzipResourceAsync(asm, ReStationResourceName, reStationExe, ct).ConfigureAwait(false))
                    return new BundleRuntimeResult(false, targetReEngineDir,
                        "Bundled reStation setup payload is missing from this build. Run the published Setup EXE or choose Lightweight.");

                string targetStationDir = ReEngineBootstrapHelper.BuildEngineVersionInstallDir(
                    targetReEngineDir, ReStationEngineInfo.EngineId, ReStationEngineInfo.Version);
                if (isolatedBoundary is not null)
                    targetStationDir = AppEnvironment.AssertPathContained(targetStationDir, isolatedBoundary);

                var args = new List<string>
                {
                    "--silent", "--no-launch", "--no-shortcuts",
                    "--reengine-dir", targetReEngineDir,
                    "--install-dir", targetStationDir
                };
                if (ctx.IsIsolatedTestProcess && isolatedBoundary is not null)
                {
                    args.Add("--data-dir");
                    args.Add(isolatedBoundary);
                }

                int exitCode = await RunBootstrapExecutableAsync(reStationExe, args.ToArray(), ctx.IsIsolatedTestProcess, ct).ConfigureAwait(false);
                if (exitCode != 0)
                    return new BundleRuntimeResult(false, targetReEngineDir,
                        $"Bundled reStation v{InstallerBootstrapHelper.BundledReStationVersion} setup exited with code {exitCode}.");
                ctx.WriteLog("BOOTSTRAP", $"Installed reStation v{InstallerBootstrapHelper.BundledReStationVersion} at '{targetStationDir}'.");
            }

            reportProgress?.Invoke(55, "Bundled runtimes ready; installing Harvest Moon: Back to Nature Recompiled...");
            return new BundleRuntimeResult(true, targetReEngineDir, $"Full profile installed runtimes to '{targetReEngineDir}'.");
        }
        finally
        {
            TryDeleteDirectory(extractRoot);
        }
    }

    private static async Task<BundleRuntimeResult> InstallBundledReEngineAsync(
        string bootstrapExePath, string targetReEngineDir, bool isolatedTest, string? isolatedBoundary, CancellationToken ct)
    {
        if (ExternalBootstrapRunnerForTests is { } runner)
        {
            var args = new List<string> { "--silent", "--no-launch", "--no-shortcuts", "--install-dir", targetReEngineDir };
            if (isolatedTest && !string.IsNullOrWhiteSpace(isolatedBoundary))
            {
                args.Add("--data-dir");
                args.Add(isolatedBoundary);
            }
            int code = await runner(bootstrapExePath, args.ToArray(), ct).ConfigureAwait(false);
            return code == 0
                ? new BundleRuntimeResult(true, targetReEngineDir, $"Test runner installed reEngine at '{targetReEngineDir}'.")
                : new BundleRuntimeResult(false, targetReEngineDir, $"Bundled reEngine setup exited with code {code}.");
        }

        ReEngineBootstrapResult res = await ReEngineBootstrapHelper.EnsureReEngineInstalledAsync(
            bootstrapExePath, targetReEngineDir, !isolatedTest, isolatedTest, isolatedBoundary, ct).ConfigureAwait(false);
        return new BundleRuntimeResult(res.Success, res.ReEngineInstallDir, res.DiagnosticMessage);
    }

    private static async Task<bool> TryExtractGzipResourceAsync(Assembly asm, string resourceName, string destExePath, CancellationToken ct)
    {
        Stream? raw = ResourceStreamOpenerForTests?.Invoke(resourceName) ?? asm.GetManifestResourceStream(resourceName);
        if (raw is null) return false;
        await using (raw.ConfigureAwait(false))
        await using (var gzip = new GZipStream(raw, CompressionMode.Decompress))
        await using (var output = File.Create(destExePath))
        {
            await gzip.CopyToAsync(output, ct).ConfigureAwait(false);
            await output.FlushAsync(ct).ConfigureAwait(false);
        }
        return File.Exists(destExePath);
    }

    private static async Task<int> RunBootstrapExecutableAsync(string exePath, string[] args, bool isolatedTest, CancellationToken ct)
    {
        if (ExternalBootstrapRunnerForTests is { } runner)
            return await runner(exePath, args, ct).ConfigureAwait(false);

        var psi = new ProcessStartInfo(exePath) { UseShellExecute = false, CreateNoWindow = true };
        if (isolatedTest) psi.Environment["APP_ISOLATED_TEST"] = "1";
        foreach (string a in args) psi.ArgumentList.Add(a);
        using var guard = new JobObjectGuard();
        using Process? proc = Process.Start(psi);
        if (proc is null) return 1;
        guard.TryAttachProcess(proc);
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return proc.ExitCode;
    }

    private static void TryDeleteDirectory(string path)
    {
        if (!Directory.Exists(path)) return;
        try { Directory.Delete(path, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"[WARN] [BOOTSTRAP] Temp cleanup skipped: {ex.Message}");
        }
    }
}
