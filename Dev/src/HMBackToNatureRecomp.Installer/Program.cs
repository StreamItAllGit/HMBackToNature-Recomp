// @module: HMBackToNatureRecomp.Installer.Program
// @purpose: Entry point for the 4-pillar HMBackToNature-Recomp Setup executable.
// @depends-on: Foundation.Core, Foundation.Installer
// @exports: Program

using System.Reflection;
using Foundation.Core;
using Foundation.Installer;

namespace HMBackToNatureRecomp.Installer;

internal static class Program
{
    internal const string PayloadResourceName = "HMBackToNatureRecomp.Installer.Embedded.payload.zip";

    [STAThread]
    internal static int Main(string[] args) => Run(args);

    internal static InstallerAppDescriptor CreateDescriptor() => new(
        ProductName: "HMBackToNatureRecomp",
        DisplayName: "Harvest Moon - Back to Nature",
        Publisher: "Stream",
        Version: GetProductVersion(),
        MainExecutableRelativePath: "HMBackToNatureRecomp.exe",
        Subtitle: "Clean-Room Module (SLUS-01115) for reStation",
        EmbeddedPayloadResourceName: PayloadResourceName,
        BrandAccentHex: "#5CB85C",
        AllowAutoStart: false);

    internal static int Run(string[] rawArgs)
    {
        if (!InstallerArgsAndContainment.TryParseAndNormalize(rawArgs, out var cli, out var parseError))
        {
            Console.Error.WriteLine(parseError);
            return 2;
        }

        var baseDir = Path.GetFullPath(AppContext.BaseDirectory);
        if (!InstallerArgsAndContainment.TryValidateContainment(cli, baseDir, out var containmentError))
        {
            Console.Error.WriteLine(containmentError);
            return 3;
        }

        var descriptor = CreateDescriptor();
        var sandboxAncestor = InstallerArgsAndContainment.FindAncestorNamed(baseDir, "Sandbox");
        var fallbackInstall = !string.IsNullOrWhiteSpace(cli.DataDir)
            ? Path.Combine(Path.GetFullPath(cli.DataDir), "app")
            : sandboxAncestor is not null
                ? Path.Combine(sandboxAncestor, "app")
                : Path.Combine(baseDir, "sandbox-install");

        var sandboxCtx = new InstallerSandboxContext(
            cliDataDir: cli.DataDir,
            cliConfigPath: cli.ConfigPath,
            cliLogDir: cli.LogDir,
            testMode: cli.TestMode,
            dryRun: cli.DryRun,
            headless: cli.Headless,
            envPrefix: descriptor.EnvPrefix,
            fallbackTestInstallDir: fallbackInstall,
            visibleTest: cli.VisibleTest);

        if (cli.VisibleTest && !cli.Silent)
        {
            var previewEngine = new InstallerEngine(descriptor, sandboxCtx, typeof(Program).Assembly);
            return InstallerTrampolineHelper.RunVisiblePreview(previewEngine, sandboxCtx, cli, baseDir);
        }

        var hostArgs = BuildContainmentAlignedHostArgs(cli, sandboxCtx);
        if (cli.ShowHelp || cli.ShowVersion || cli.Verify || cli.DryRun || cli.Uninstall)
        {
            return StandardInstallerHost.Run(descriptor, hostArgs, typeof(Program).Assembly);
        }

        var dataDir = sandboxCtx.DataDirectory ?? Path.Combine(baseDir, "data");
        var logDir = sandboxCtx.LogDirectory ?? Path.Combine(baseDir, "logs");
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(logDir);
        var sink = new CappedSharedLogSink(Path.Combine(logDir, "installer.log"));

        try
        {
            if (!cli.SkipBootstrap)
            {
                var bootstrapOk = InstallerBootstrapHelper
                    .EnsureDependenciesInstalledAsync(cli, sandboxCtx, sink, CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
                if (!bootstrapOk)
                {
                    sink.AppendLine("[WARN] Embedded dependency bootstrap returned non-zero; continuing with setup host.");
                }
            }

            var exitCode = StandardInstallerHost.Run(descriptor, hostArgs, typeof(Program).Assembly);
            if (exitCode == 0)
            {
                var installTarget = ResolvePostInstallDirectory(descriptor, sandboxCtx, cli, fallbackInstall);
                InstallerTrampolineHelper.EnsurePostInstallRomSkeleton(installTarget, sink);
            }

            return exitCode;
        }
        catch (OperationCanceledException)
        {
            return 130;
        }
        catch (Exception ex)
        {
            sink.AppendLine($"[ERROR] Installer failed: {ex}");
            Console.Error.WriteLine($"Installer failure: {ex.Message}");
            return 1;
        }
    }

    private static string[] BuildContainmentAlignedHostArgs(ParsedInstallerCli cli, InstallerSandboxContext ctx)
    {
        if (!(cli.TestMode || cli.VisibleTest || ctx.IsContainedMode) ||
            string.IsNullOrWhiteSpace(cli.InstallDir) ||
            string.IsNullOrWhiteSpace(cli.DataDir))
        {
            return cli.NormalizedArgs;
        }

        var fullInstall = Path.GetFullPath(cli.InstallDir);
        var fullData = Path.GetFullPath(cli.DataDir);
        if (IsPathWithin(fullInstall, fullData))
        {
            return cli.NormalizedArgs;
        }

        var installSandbox = InstallerArgsAndContainment.FindAncestorNamed(fullInstall, "Sandbox");
        var dataSandbox = InstallerArgsAndContainment.FindAncestorNamed(fullData, "Sandbox");
        if (installSandbox is null ||
            !string.Equals(installSandbox, dataSandbox, StringComparison.OrdinalIgnoreCase))
        {
            return cli.NormalizedArgs;
        }

        var adjusted = new List<string>(cli.NormalizedArgs.Length + 2);
        bool hasLogDir = false;
        for (int i = 0; i < cli.NormalizedArgs.Length; i++)
        {
            var token = cli.NormalizedArgs[i];
            if (token.Equals("--data-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < cli.NormalizedArgs.Length)
            {
                adjusted.Add(token);
                adjusted.Add(installSandbox);
                i++;
                continue;
            }

            if (token.Equals("--log-dir", StringComparison.OrdinalIgnoreCase))
            {
                hasLogDir = true;
            }

            adjusted.Add(token);
        }

        if (!hasLogDir && !string.IsNullOrWhiteSpace(ctx.LogDirectory))
        {
            adjusted.Add("--log-dir");
            adjusted.Add(ctx.LogDirectory);
        }

        return adjusted.ToArray();
    }

    private static bool IsPathWithin(string candidate, string root)
    {
        try { SandboxEnvironment.AssertPathContained(candidate, root); return true; }
        catch { return false; }
    }

    private static string ResolvePostInstallDirectory(
        InstallerAppDescriptor descriptor,
        InstallerSandboxContext sandboxCtx,
        ParsedInstallerCli cli,
        string fallbackInstall)
    {
        if (!string.IsNullOrWhiteSpace(cli.InstallDir))
        {
            return Path.GetFullPath(cli.InstallDir);
        }

        if (cli.TestMode || sandboxCtx.IsContainedMode)
        {
            return fallbackInstall;
        }

        return Path.Combine(@"D:\", "Programs", descriptor.ProductName);
    }

    private static string GetProductVersion()
    {
        var assembly = typeof(Program).Assembly;
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            var plusIndex = info.IndexOf('+');
            return plusIndex > 0 ? info[..plusIndex] : info;
        }

        return assembly.GetName().Version?.ToString(3) ?? "0.1.1";
    }
}
