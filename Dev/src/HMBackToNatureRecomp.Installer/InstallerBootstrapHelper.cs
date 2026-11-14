// @module: HMBackToNatureRecomp.Installer.InstallerBootstrapHelper
// @purpose: Extracts and executes embedded reEngine/reStation bootstrap installers when needed.
// @depends-on: Foundation.Core, Foundation.Installer, reEngine.Core
// @exports: InstallerBootstrapHelper

using System.Diagnostics;
using Foundation.Core;
using Foundation.Installer;
using reEngine.Core.Bootstrap;
using reEngine.Core.Manifests;
using reEngine.Core.Resolution;

namespace HMBackToNatureRecomp.Installer;

internal static class InstallerBootstrapHelper
{
    internal const string ReEngineResourceName = "HMBackToNatureRecomp.Installer.Embedded.reEngine-Setup.exe";
    internal const string ReStationResourceName = "HMBackToNatureRecomp.Installer.Embedded.reStation-Setup.exe";
    internal const string MinimumEngineVersion = "0.1.5";

    internal static async Task<bool> EnsureDependenciesInstalledAsync(
        ParsedInstallerCli cli,
        InstallerSandboxContext sandboxCtx,
        CappedSharedLogSink sink,
        CancellationToken ct)
    {
        if (cli.SkipBootstrap || cli.DryRun || cli.VisibleTest || cli.Uninstall)
        {
            return true;
        }

        var isTest = cli.TestMode || sandboxCtx.IsContainedMode;
        var dataDir = sandboxCtx.DataDirectory ?? Path.Combine(AppContext.BaseDirectory, "data");
        var logDir = sandboxCtx.LogDirectory ?? Path.Combine(AppContext.BaseDirectory, "logs");
        var stagingRoot = Path.Combine(
            Path.GetTempPath(),
            "hmbtn-bootstrap-" + Guid.NewGuid().ToString("N")[..8]);

        Directory.CreateDirectory(stagingRoot);
        try
        {
            var reEngineDir = ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(
                cli.ReEngineDir, dataDir, isTest);

            var bundledReEngine = ExtractEmbeddedResource(ReEngineResourceName, Path.Combine(stagingRoot, "reEngine-Setup.exe"));
            var routerResult = await ReEngineBootstrapHelper.EnsureReEngineInstalledAsync(
                bundledReEngine,
                reEngineDir,
                registerAssociation: !isTest,
                testMode: isTest,
                sandboxDataDir: dataDir,
                ct: ct).ConfigureAwait(false);

            if (!routerResult.Success && bundledReEngine is not null)
            {
                sink.AppendLine($"[WARN] reEngine bootstrap reported: {routerResult.DiagnosticMessage}");
            }

            var effectiveReEngineDir = routerResult.Success && !string.IsNullOrWhiteSpace(routerResult.ReEngineInstallDir)
                ? routerResult.ReEngineInstallDir
                : reEngineDir;
            var enginesRoot = ReEngineBootstrapHelper.ResolveEnginesRootDir(effectiveReEngineDir);
            var targetEngineDir = ReEngineBootstrapHelper.BuildEngineVersionInstallDir(
                effectiveReEngineDir, "reStation", MinimumEngineVersion);

            if (IsEngineSatisfied(enginesRoot, targetEngineDir))
            {
                sink.AppendLine($"[INFO] reStation >= {MinimumEngineVersion} already present at {enginesRoot}");
                return true;
            }

            var bundledReStation = ExtractEmbeddedResource(ReStationResourceName, Path.Combine(stagingRoot, "reStation-Setup.exe"));
            if (bundledReStation is null)
            {
                sink.AppendLine("[INFO] No embedded reStation bootstrap in current binary; skipping engine bootstrap.");
                return true;
            }

            return await RunBootstrapExeAsync(
                bundledReStation, targetEngineDir, dataDir, logDir, isTest, sink, ct).ConfigureAwait(false);
        }
        finally
        {
            TryDeleteDirectory(stagingRoot);
        }
    }

    internal static bool HasEmbeddedResource(string resourceName) =>
        typeof(InstallerBootstrapHelper).Assembly.GetManifestResourceInfo(resourceName) is not null;

    private static string? ExtractEmbeddedResource(string resourceName, string destinationPath)
    {
        var assembly = typeof(InstallerBootstrapHelper).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        using var fs = File.Create(destinationPath);
        stream.CopyTo(fs);
        return destinationPath;
    }

    private static bool IsEngineSatisfied(string enginesRoot, string targetEngineDir)
    {
        if (File.Exists(Path.Combine(targetEngineDir, "reStation.Player.exe")) ||
            File.Exists(Path.Combine(targetEngineDir, "app", "reStation.Player.exe")))
        {
            return true;
        }

        if (!Directory.Exists(enginesRoot))
        {
            return false;
        }

        var probeManifest = new RecompPackageManifest
        {
            ModuleId = "hmbacktonature-recomp",
            Title = "Harvest Moon: Back to Nature",
            Version = "0.1.1",
            EngineId = "reStation",
            EngineVersion = MinimumEngineVersion,
            CompatibleEngineTrack = "0.1.x"
        };
        var res = new EngineVersionResolver().ResolveForManifest(enginesRoot, probeManifest);
        return res.Found && res.SelectedEngine is not null && Directory.Exists(res.SelectedEngine.EngineDirectory);
    }

    private static async Task<bool> RunBootstrapExeAsync(
        string setupExe,
        string targetDir,
        string dataDir,
        string logDir,
        bool isTest,
        CappedSharedLogSink sink,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo(setupExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("--silent");
        psi.ArgumentList.Add("--no-launch");
        psi.ArgumentList.Add("--no-shortcuts");
        psi.ArgumentList.Add("--install-dir");
        psi.ArgumentList.Add(Path.GetFullPath(targetDir));
        if (isTest)
        {
            psi.ArgumentList.Add("--test-mode");
            psi.ArgumentList.Add("--data-dir");
            psi.ArgumentList.Add(Path.GetFullPath(dataDir));
            if (IsWithinDirectory(logDir, dataDir))
            {
                psi.ArgumentList.Add("--log-dir");
                psi.ArgumentList.Add(Path.GetFullPath(logDir));
            }
        }

        using var job = new JobObjectGuard();
        using var proc = Process.Start(psi);
        if (proc is null) return false;
        if (job.IsSupported) job.TryAttachProcess(proc);

        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        sink.AppendLine($"[INFO] reStation bootstrap exited with code {proc.ExitCode}");
        return proc.ExitCode == 0;
    }

    private static bool IsWithinDirectory(string candidate, string root)
    {
        try { SandboxEnvironment.AssertPathContained(candidate, root); return true; }
        catch { return false; }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { }
    }
}
