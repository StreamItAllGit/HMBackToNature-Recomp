// @module: HMBackToNatureRecomp.Launcher.Program
// @purpose: Entry point for HMBackToNatureRecomp launcher with embedded assembly resolution and exit contract.
// @depends-on: Foundation.Core, Foundation.Launcher, reEngine.Core
// @exports: Program

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Foundation.Core;

namespace HMBackToNatureRecomp.Launcher;

internal static class Program
{
    private static readonly object ResolverLock = new();
    private static bool _resolverRegistered;

    internal static string? BaseDirectoryOverrideForTests { get; set; }

    [STAThread]
    internal static int Main(string[] args)
    {
        EnsureEmbeddedAssemblyResolver();
        return Run(args, CancellationToken.None);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static int Run(string[] args, CancellationToken externalCt = default)
    {
        EnsureEmbeddedAssemblyResolver();
        if (!LauncherCliParser.TryParse(args, out var options, out var parseError))
        {
            Console.Error.WriteLine(parseError);
            return 2;
        }

        if (options.ShowHelp)
        {
            LauncherHelpText.PrintHelp();
            return 0;
        }

        if (options.ShowVersion)
        {
            LauncherHelpText.PrintVersion();
            return 0;
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        ConsoleCancelEventHandler? cancelHandler = (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };
        Console.CancelKeyPress += cancelHandler;

        try
        {
            return ExecuteCoreAsync(args, options, cts.Token).GetAwaiter().GetResult();
        }
        catch (SandboxContainmentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 3;
        }
        catch (OperationCanceledException)
        {
            return 130;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Unhandled launcher failure: {ex.Message}");
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<int> ExecuteCoreAsync(string[] rawArgs, LauncherCliOptions options, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var baseDir = Path.GetFullPath(BaseDirectoryOverrideForTests ?? AppContext.BaseDirectory);

        if (LauncherExecutionHost.LaunchSeamForTests is null && BaseDirectoryOverrideForTests is null)
        {
            var trampolineTarget = LauncherExecutionHost.TryResolveTrampolineTarget(baseDir);
            if (!string.IsNullOrWhiteSpace(trampolineTarget))
            {
                return LauncherExecutionHost.RunTrampoline(trampolineTarget, rawArgs, ct);
            }
        }

        var sandbox = new SandboxEnvironment(
            LauncherHelpText.AppId,
            rawArgs,
            baseDir,
            defaultConfigFileName: "settings.json");

        LauncherContainmentGuard.EnforceSandboxContainment(sandbox, options, baseDir);

        Directory.CreateDirectory(sandbox.DataDirectory);
        Directory.CreateDirectory(sandbox.LogDirectory);

        var recentLogs = new List<string>(32);
        CrashBundleService.RegisterGlobalHandlers(
            sandbox.LogDirectory,
            LauncherHelpText.AppId,
            LauncherHelpText.GetProductVersion(),
            () => recentLogs);

        var sink = new CappedSharedLogSink(Path.Combine(sandbox.LogDirectory, "launcher.log"));
        void Log(string line)
        {
            sink.AppendLine(line);
            lock (recentLogs)
            {
                if (recentLogs.Count >= 32) recentLogs.RemoveAt(0);
                recentLogs.Add(line);
            }
        }

        LauncherMediaResolver.EnsureDataRomSkeleton(sandbox.DataDirectory, Log);
        LauncherContainmentGuard.TryInvokeMergedMigrators(sandbox.DataDirectory, sandbox.ConfigFilePath, Log);

        if (!LauncherMediaResolver.TryResolveModuleAndMedia(options, sandbox, baseDir, out var media, out var missingError) ||
            media is null)
        {
            Log($"[ERROR] {missingError}");
            Console.Error.WriteLine(missingError);
            return 4;
        }

        try
        {
            return await LauncherExecutionHost.ExecutePlayerAsync(options, sandbox, media, sink, baseDir, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return 130;
        }
        catch (Exception ex) when (ex is not SandboxContainmentException)
        {
            Log($"[FATAL] {ex}");
            CrashBundleService.TryWriteCrashBundle(
                sandbox.LogDirectory,
                LauncherHelpText.AppId,
                LauncherHelpText.GetProductVersion(),
                ex,
                recentLogs);
            throw;
        }
    }

    private static void EnsureEmbeddedAssemblyResolver()
    {
        if (_resolverRegistered) return;
        lock (ResolverLock)
        {
            if (_resolverRegistered) return;
            AssemblyLoadContext.Default.Resolving += ResolveEmbeddedAssembly;
            _resolverRegistered = true;
        }
    }

    private static Assembly? ResolveEmbeddedAssembly(AssemblyLoadContext context, AssemblyName assemblyName)
    {
        var simpleName = assemblyName.Name;
        if (string.IsNullOrWhiteSpace(simpleName)) return null;

        var resourceName = $"{simpleName}.dll";
        using var stream = typeof(Program).Assembly.GetManifestResourceStream(resourceName);
        if (stream is not null)
        {
            return context.LoadFromStream(stream);
        }

        var localDll = Path.Combine(AppContext.BaseDirectory, resourceName);
        return File.Exists(localDll) ? context.LoadFromAssemblyPath(localDll) : null;
    }
}
