// @module: HMBackToNatureRecomp.Launcher.LauncherExecutionHost
// @purpose: Resolves reEngine/reStation binaries and executes reStation.Player with JobObject telemetry.
// @depends-on: Foundation.Core, Foundation.Launcher, reEngine.Core
// @exports: LauncherExecutionHost

using System.Diagnostics;
using Foundation.Core;
using Foundation.Launcher;
using reEngine.Core.Bootstrap;
using reEngine.Core.Manifests;
using reEngine.Core.Resolution;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherExecutionHost
{
    internal static Func<string, IReadOnlyList<string>, CancellationToken, int>? LaunchSeamForTests { get; set; }

    internal static async Task<int> ExecutePlayerAsync(
        LauncherCliOptions options, SandboxEnvironment sandbox, MediaResolutionResult media,
        CappedSharedLogSink sink, string baseDir, CancellationToken ct)
    {
        if (options.InstallReEngine)
        {
            await EnsureReEngineInstalledAsync(options, sandbox, baseDir, sink, ct).ConfigureAwait(false);
        }

        var playerExe = ResolvePlayerExecutable(options, sandbox, media.Manifest, baseDir);
        var playerArgs = BuildPlayerArguments(options, sandbox, media);
        sink.AppendLine($"[INFO] Module={media.Manifest.ModuleId} Engine={LauncherHelpText.ExpectedEngineId} Target={playerExe ?? "<missing>"}");

        if (LaunchSeamForTests is not null)
        {
            return NormalizeExitCode(LaunchSeamForTests(playerExe ?? "reStation.Player.exe", playerArgs, ct));
        }

        if (string.IsNullOrWhiteSpace(playerExe) || !File.Exists(playerExe))
        {
            var err = $"Missing engine runtime: {LauncherHelpText.ExpectedEngineId} >= {LauncherHelpText.MinimumEngineVersion} ({LauncherHelpText.CompatibleEngineTrack}).";
            sink.AppendLine($"[ERROR] {err}");
            Console.Error.WriteLine(err);
            return 4;
        }

        return await SpawnAndMonitorPlayerAsync(playerExe, playerArgs, sink, ct).ConfigureAwait(false);
    }

    internal static string? TryResolveTrampolineTarget(string baseDir) =>
        RootLauncherHost.ResolveTargetExecutable(baseDir, Path.Combine("app", "HMBackToNatureRecomp.exe"), Environment.ProcessPath)
            is { Length: > 0 } target && File.Exists(target) ? target : null;

    internal static int RunTrampoline(string targetExe, IReadOnlyList<string> args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(targetExe) { UseShellExecute = false };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var job = new JobObjectGuard();
        using var proc = Process.Start(psi);
        if (proc is null) return 1;
        if (job.IsSupported) job.TryAttachProcess(proc);
        using var reg = ct.Register(() => TryKillProcess(proc));
        proc.WaitForExit();
        return ct.IsCancellationRequested ? 130 : NormalizeExitCode(proc.ExitCode);
    }

    private static async Task EnsureReEngineInstalledAsync(
        LauncherCliOptions options, SandboxEnvironment sandbox, string baseDir, CappedSharedLogSink sink, CancellationToken ct)
    {
        var isTest = LauncherContainmentGuard.IsContainedMode(sandbox, options, baseDir);
        var routerDir = ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(options.ReEngineDir, sandbox.DataDirectory, isTest);
        var bundled = Directory.GetFiles(baseDir, "reEngine-Setup*.exe").FirstOrDefault();
        await ReEngineBootstrapHelper.EnsureReEngineInstalledAsync(
            bundled, routerDir, registerAssociation: !isTest, isTest, sandbox.DataDirectory, ct).ConfigureAwait(false);
        sink.AppendLine($"[INFO] reEngine router checked at {routerDir}");
    }

    private static string? ResolvePlayerExecutable(
        LauncherCliOptions options, SandboxEnvironment sandbox, RecompPackageManifest manifest, string baseDir)
    {
        if (!string.IsNullOrWhiteSpace(options.EngineDir))
        {
            return ProbeEngineDir(Path.GetFullPath(options.EngineDir));
        }

        var local = ProbeEngineDir(Path.Combine(baseDir, "engine")) ?? ProbeEngineDir(baseDir);
        if (local is not null) return local;

        var isContained = LauncherContainmentGuard.IsContainedMode(sandbox, options, baseDir);
        var enginesRoots = new List<string>();
        if (!string.IsNullOrWhiteSpace(options.EnginesRootDir)) enginesRoots.Add(Path.GetFullPath(options.EnginesRootDir));

        var sandboxRouter = ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(options.ReEngineDir, sandbox.DataDirectory, isContained);
        enginesRoots.Add(ReEngineBootstrapHelper.ResolveEnginesRootDir(sandboxRouter));
        if (!isContained)
        {
            var prodRouter = ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(options.ReEngineDir, null, false);
            enginesRoots.Add(ReEngineBootstrapHelper.ResolveEnginesRootDir(prodRouter));
        }

        var resolver = new EngineVersionResolver();
        foreach (var root in enginesRoots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            var res = resolver.ResolveForManifest(root, manifest);
            if (!res.Found || res.SelectedEngine is null) continue;
            if (File.Exists(res.SelectedEngine.ExecutablePath)) return res.SelectedEngine.ExecutablePath;
            if (ProbeEngineDir(res.SelectedEngine.EngineDirectory) is { } hit) return hit;
        }
        return null;
    }

    private static string? ProbeEngineDir(string dir) =>
        new[] { Path.Combine(dir, "reStation.Player.exe"), Path.Combine(dir, "app", "reStation.Player.exe") }
            .FirstOrDefault(File.Exists);

    private static List<string> BuildPlayerArguments(LauncherCliOptions options, SandboxEnvironment sandbox, MediaResolutionResult media)
    {
        var args = new List<string>
        {
            "--module", media.ModulePath, "--data-dir", sandbox.DataDirectory,
            "--config", sandbox.ConfigFilePath, "--log-dir", sandbox.LogDirectory
        };
        if (!string.IsNullOrWhiteSpace(media.DiscPath)) { args.Add("--disc"); args.Add(media.DiscPath); }
        if (!string.IsNullOrWhiteSpace(media.PreloadDir)) { args.Add("--preload-media"); args.Add(media.PreloadDir); }
        if (!string.IsNullOrWhiteSpace(options.InputScriptPath)) { args.Add("--input-script"); args.Add(Path.GetFullPath(options.InputScriptPath)); }
        if (options.VisibleTest || sandbox.VisibleTest) args.Add("--visible-test");
        if (options.TestMode || sandbox.TestMode) args.Add("--test-mode");
        if (options.Headless || sandbox.Headless) args.Add("--headless");
        if (options.Verify) args.Add("--verify");
        if (options.DumpUiPreview) args.Add("--dump-ui-preview");
        return args;
    }

    private static async Task<int> SpawnAndMonitorPlayerAsync(
        string playerExe, IReadOnlyList<string> playerArgs, CappedSharedLogSink sink, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(playerExe)
        {
            WorkingDirectory = Path.GetDirectoryName(playerExe) ?? Environment.CurrentDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = playerArgs.Contains("--headless", StringComparer.OrdinalIgnoreCase)
        };
        foreach (var arg in playerArgs) psi.ArgumentList.Add(arg);

        using var job = new JobObjectGuard();
        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        proc.OutputDataReceived += (_, e) => ForwardLogLine(e.Data, sink, isError: false);
        proc.ErrorDataReceived += (_, e) => ForwardLogLine(e.Data, sink, isError: true);

        if (!proc.Start()) return 1;
        if (job.IsSupported) job.TryAttachProcess(proc);
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        using var cancelReg = ct.Register(() => TryKillProcess(proc));
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return ct.IsCancellationRequested ? 130 : NormalizeExitCode(proc.ExitCode);
    }

    private static void ForwardLogLine(string? raw, CappedSharedLogSink sink, bool isError)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        var clean = ReEngineTelemetryFormatter.StripHeartbeatPrefix(raw);
        sink.AppendLine(isError ? $"[STDERR] {clean}" : clean);
        if (isError) Console.Error.WriteLine(clean); else Console.Out.WriteLine(clean);
    }

    private static void TryKillProcess(Process proc)
    {
        try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
    }

    private static int NormalizeExitCode(int code) => code is 0 or 1 or 2 or 3 or 4 or 130 ? code : 1;
}
