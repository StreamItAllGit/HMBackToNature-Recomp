// @module: HMBackToNatureRecomp.Installer.Program
// @purpose: 4-pillar Windows Setup/Upgrade/Uninstall host loading declarative installer.manifest.json, optional bundled reEngine v0.3.0 + reSlate v0.3.0-hf.2, .ready markers, and Debug-only automation hook.
// @depends-on: System.Drawing, System.Reflection, System.Text, System.Text.Json, System.Windows.Forms, Foundation.Core, Foundation.Installer, reEngine.Core.Bootstrap
// @exports: Program

using System.Drawing;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using Foundation.Core;
using Foundation.Installer;
using reEngine.Core.Bootstrap;

namespace HMBackToNatureRecomp.Installer;

internal static class Program
{
    private const string WindowIconResource = "HMBackToNatureRecomp.Installer.Assets.HMBackToNature-Recomp.ico";
    private const string HeaderLogoResource = "HMBackToNatureRecomp.Installer.Assets.HMBackToNature-Recomp.png";
    private const string PayloadResourceName = "HMBackToNatureRecomp.Installer.Embedded.payload.zip";

    [STAThread]
    private static int Main(string[] args) => Run(args);

    internal static int Run(string[] args)
    {
        args ??= Array.Empty<string>();
        string[] strippedArgs = InstallerTrampolineHelper.StripTrampolineArgs(args, out int? waitPid);
        InstallerTrampolineHelper.WaitForParentExit(waitPid);

        InstallerAppDescriptor descriptor = CreateDescriptor();
        string[] cleanArgs = InstallerTrampolineHelper.SanitizeArgs(strippedArgs);
        if (InstallerArgsAndContainment.HasUnknownOrMalformedFlags(cleanArgs))
        {
            Console.Error.WriteLine("Setup argument error: unrecognized or malformed flag.");
            return 2;
        }

        HostCliOptions host;
        try { host = InstallerArgsAndContainment.ExtractHostArgs(cleanArgs); }
        catch (ArgumentException ex) { Console.Error.WriteLine($"Setup argument error: {ex.Message}"); return 2; }

#if !DEBUG && !HMBTN_TEST_AUTOMATION
        if (host.AutomationPort.HasValue || !string.IsNullOrWhiteSpace(host.AutomationToken))
        {
            Console.Error.WriteLine("Automation loopback (--automation-port/--automation-token) is disabled in Release installer builds (ExitCode=2).");
            return 2;
        }
#endif

        InstallerCliOptions cli;
        try { cli = InstallerEngine.ParseCliArgs(host.ForwardedArgs, descriptor); }
        catch (Exception ex) { Console.Error.WriteLine($"Setup argument error: {ex.Message}"); return 2; }

        InstallerRuntimeContext ctx;
        try
        {
            ctx = new InstallerRuntimeContext(cli.DataDir, cli.ConfigPath, cli.LogDir, cli.DryRun, descriptor.EnvPrefix);
            InstallerArgsAndContainment.ValidateContainmentSync(ctx, host);
        }
        catch (Exception ex) when (ex is InvalidOperationException || SandboxEnvironmentSeam.IsContainmentViolation(ex))
        {
            Console.Error.WriteLine(ex.Message);
            return SandboxEnvironmentSeam.ContainmentExitCode;
        }

        ResolvedGameInstallPaths initialPaths = InstallerPathResolver.ResolveInitialPaths(host, ctx, descriptor, cli.InstallDir);
        string effectiveInstallDir = initialPaths.GameInstallDir;
        string effectiveDataDir = InstallerArgsAndContainment.ResolveEffectiveDataDir(host, ctx, effectiveInstallDir);

        SuiteBootstrapPlan plan = InstallerBootstrapHelper.InspectSuiteForProfile(host, ctx, effectiveInstallDir);
        string selectedProfile = InstallerBootstrapHelper.ResolveEffectiveProfile(host, plan);
        ctx.WriteLog("PROFILE", $"Selected profile='{selectedProfile}' (explicit={host.HasExplicitProfile}; {plan.Summary})");

        string? secondaryDir = !string.IsNullOrWhiteSpace(host.ReEngineDir) ? InstallerPathResolver.NormalizeReEngineDir(host.ReEngineDir)
            : (!string.IsNullOrWhiteSpace(host.SuiteDir) || !ctx.IsIsolatedTestProcess ? plan.TargetReEngineDir : initialPaths.ReEngineInstallDir);
        bool forceAutomatedWizard =
#if DEBUG || HMBTN_TEST_AUTOMATION
            host.AutomationPort.HasValue;
#else
            false;
#endif
        bool interactiveGui = !host.Silent && (!ctx.IsIsolatedTestProcess || forceAutomatedWizard) && !host.DryRun && !host.VerifyOnly
            && !host.Uninstall && !host.ShowHelp && !host.ShowVersion
            && (string.IsNullOrWhiteSpace(cli.InstallDir) || forceAutomatedWizard) && OperatingSystem.IsWindows();

        int exitCode;
        if (interactiveGui)
        {
            InitializeWinForms();
            using InstallerWizardForm wizard = CreateConfiguredWizard(descriptor, ctx, effectiveInstallDir, cli.PayloadPath,
                selectedProfile, secondaryDir, host.MigrateLegacy, host, initialPaths.DetectedMisnestedInstallDir);
#if DEBUG || HMBTN_TEST_AUTOMATION
            using InstallerAutomationHook? automationHook = host.AutomationPort is { } autoPort
                ? InstallerAutomationHook.Attach(wizard, autoPort, host.AutomationToken, ctx)
                : null;
#endif
            Application.Run(wizard);
            exitCode = wizard.ExitCode;
        }
        else
        {
            bool runInstall = !host.Uninstall && !host.VerifyOnly && !host.DryRun && !host.ShowHelp && !host.ShowVersion;
            if (runInstall)
            {
                BundleRuntimeResult boot = InstallerRuntimeBundleHelper.EnsureBundledRuntimesIfFullAsync(
                    host, ctx, effectiveInstallDir, selectedProfile, secondaryDir, null, CancellationToken.None).GetAwaiter().GetResult();
                if (!boot.Success) { ctx.WriteLog("ERROR", boot.Message); Console.Error.WriteLine(boot.Message); return 1; }
                if (boot.EffectiveReEngineDir is not null) secondaryDir = boot.EffectiveReEngineDir;
            }
            string? preUninstallRoot = host.Uninstall && !host.ShowVersion && !host.ShowHelp && !host.VerifyOnly && !host.DryRun
                ? (string.IsNullOrWhiteSpace(cli.InstallDir)
                    ? (InstallerTrampolineHelper.ResolveInstalledRootFromProcess(Environment.ProcessPath) is { } procRoot &&
                       File.Exists(Path.Combine(procRoot, "app", InstallerEngine.InstallManifestFileName))
                        ? procRoot
                        : effectiveInstallDir)
                    : effectiveInstallDir)
                : null;
            string[] cliArgs = InstallerArgsAndContainment.BuildEffectiveCliArgs(host, effectiveInstallDir, secondaryDir, selectedProfile, runInstall);
            exitCode = StandardInstallerHost.Run(descriptor, cliArgs, typeof(Program).Assembly);
            if (exitCode == 0 && preUninstallRoot is not null)
            {
                RemoveReadyMarkerIfPresent(preUninstallRoot);
            }
            else if (exitCode == 0 && runInstall)
            {
                SandboxResolution sb = ctx.IsSandboxActive ? ctx.Sandbox : SandboxResolution.Inactive;
                InstallerPathResolver.TryRepairLastInstallBaseDir(ctx.Registry, effectiveInstallDir, sb, ctx.ShouldSuppressHostMutations);
                InstallerLegacyMigrationHelper.TryHealMisnestedInstall(effectiveDataDir, effectiveInstallDir, initialPaths.DetectedMisnestedInstallDir, host, ctx);
                InstallerBootstrapHelper.EnsureInstalledPreloadRomDir(effectiveInstallDir);
                if (host.MigrateLegacy) InstallerLegacyMigrationHelper.TryMigrateLegacyInstall(effectiveDataDir, effectiveInstallDir, host, ctx);
                InstallerLegacyMigrationHelper.PersistInstallProfileSettings(effectiveDataDir, effectiveInstallDir, selectedProfile, secondaryDir, host.SuiteDir, ctx);
                WriteReadyMarker(effectiveInstallDir, descriptor);
            }
        }
        if (host.Uninstall && exitCode == 0) InstallerTrampolineHelper.ScheduleSelfDeleteIfInTrampolineTemp(Environment.ProcessPath);
        return exitCode;
    }

    internal static InstallerMarkupManifest? LoadManifest() =>
        InstallerManifestStore.TryLoadFromDirectoryOrAssembly(AppContext.BaseDirectory, typeof(Program).Assembly);

    internal static InstallerAppDescriptor CreateDescriptor()
    {
        var baseDescriptor = new InstallerAppDescriptor(
            ProductName: InstallerArgsAndContainment.ProductName,
            DisplayName: InstallerArgsAndContainment.DisplayName,
            Publisher: ReEnginePackagingConstants.StudioName,
            Version: InstallerArgsAndContainment.ProductVersion,
            MainExecutableRelativePath: $"{InstallerArgsAndContainment.ProductName}.exe",
            Subtitle: "Clean-Room PS1 Recomp Module — Optional reEngine + reSlate v0.3.0-hf.2",
            EmbeddedPayloadResourceName: PayloadResourceName,
            BrandAccentHex: "#5CB85C",
            AllowAutoStart: false,
            StudioName: ReEnginePackagingConstants.StudioName,
            SuiteName: ReEnginePackagingConstants.SuiteName,
            UmbrellaSubpath: InstallerArgsAndContainment.UmbrellaSubpath,
            DefaultProfile: ReEnginePackagingConstants.DefaultInstallProfile,
            AllowLegacyMigration: true);

        InstallerMarkupManifest? manifest = LoadManifest();
        return manifest is not null
            ? InstallerManifestStore.ApplyToDescriptor(baseDescriptor, manifest) with
              {
                  AllowAutoStart = false,
                  EmbeddedPayloadResourceName = PayloadResourceName
              }
            : baseDescriptor;
    }

    internal static InstallerThemeOptions CreateThemeOptions(
        InstallerAppDescriptor? descriptor = null, InstallerRuntimeContext? ctx = null,
        string? initialSecondaryDir = null, bool allowLegacyMigration = false)
    {
        InstallerAppDescriptor desc = descriptor ?? CreateDescriptor();
        SandboxResolution? sandbox = ctx is { IsSandboxActive: true } ? ctx.Sandbox : null;
        string defaultInstallDir = desc.ResolveCanonicalDefaultInstallDir(sandbox);
        string? effectiveSec = !string.IsNullOrWhiteSpace(initialSecondaryDir) ? initialSecondaryDir
            : (ctx?.ConfigOverride?.ReEngineInstallDir ?? ctx?.ConfigOverride?.SuiteInstallDir);
        if (effectiveSec is null)
        {
            if (ctx is { IsIsolatedTestProcess: true })
                effectiveSec = !string.IsNullOrWhiteSpace(ctx.DataDirectory)
                    ? ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(null, ctx.DataDirectory, isolatedTest: true)
                    : null;
            else
            {
                string canonicalRe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) is { Length: > 0 } lad
                    ? lad : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local"),
                    "Programs", ReEnginePackagingConstants.StudioName, ReEnginePackagingConstants.SuiteName);
                effectiveSec = sandbox is not null ? KnownFolderPaths.MapHostPathToSandbox(canonicalRe, sandbox) : canonicalRe;
            }
        }

        IReadOnlyList<InstallerProfileOption> profiles =
        [
            new("lightweight", InstallerProfileKind.Lightweight, "Lightweight", "Clean-room module + launcher only.", true),
            new("full", InstallerProfileKind.Full, "Full", "Installs/upgrades bundled reEngine + reSlate v0.3.0-hf.2 + module.", false)
        ];
        SecondaryPathPickerOptions? picker = string.IsNullOrWhiteSpace(effectiveSec)
            ? null
            : new SecondaryPathPickerOptions("--reengine-dir", "Companion reEngine Directory:", effectiveSec, "%LOCALAPPDATA%\\Programs\\StreamItAll\\reEngine", "Path to reEngine v0.3.0 root.");

        InstallerMarkupManifest? manifest = LoadManifest();
        if (manifest is not null)
        {
            InstallerThemeOptions loaded = InstallerManifestStore.ToThemeOptions(manifest, defaultInstallDir);
            if (loaded.SecondaryPathPicker is { } rawPicker && picker is not null)
                picker = rawPicker with { DefaultPath = picker.DefaultPath };

            return loaded with
            {
                AllowAutoStart = false,
                BootstrapSharedSuiteDaemon = false,
                WindowIconResource = WindowIconResource,
                HeaderLogoResource = HeaderLogoResource,
                ExecutableFileName = desc.MainExecutableRelativePath,
                AvailableProfiles = profiles,
                SecondaryPathPicker = picker,
                AllowLegacyMigration = allowLegacyMigration || (manifest.AllowLegacyMigration ?? false) || (ctx?.ConfigOverride?.MigrateLegacy ?? false)
            };
        }

        return new InstallerThemeOptions
        {
            AppId = InstallerArgsAndContainment.AppId, DisplayName = desc.DisplayName, Version = desc.Version,
            Subtitle = desc.EffectiveSubtitle, ExecutableFileName = desc.MainExecutableRelativePath,
            BrandAccentHex = desc.BrandAccentHex ?? "#5CB85C", WindowIconResource = WindowIconResource, HeaderLogoResource = HeaderLogoResource,
            DefaultInstallDir = defaultInstallDir, AllowAutoStart = false, BootstrapSharedSuiteDaemon = false,
            StudioName = ReEnginePackagingConstants.StudioName, SuiteName = ReEnginePackagingConstants.SuiteName,
            UmbrellaSubpath = InstallerArgsAndContainment.UmbrellaSubpath, DefaultProfileId = ReEnginePackagingConstants.DefaultInstallProfile,
            AvailableProfiles = profiles, SecondaryPathPicker = picker,
            AllowLegacyMigration = allowLegacyMigration || (ctx?.ConfigOverride?.MigrateLegacy ?? false)
        };
    }

    internal static InstallerWizardForm CreateConfiguredWizard(
        InstallerAppDescriptor descriptor, InstallerRuntimeContext ctx, string? initialInstallDir = null,
        string? externalPayloadPath = null, string? initialProfileId = null, string? initialSecondaryDir = null,
        bool initialMigrateLegacy = false, HostCliOptions? host = null, string? detectedMisnestedDir = null)
    {
        InstallerThemeOptions theme = CreateThemeOptions(descriptor, ctx, initialSecondaryDir, initialMigrateLegacy);
        var envArgs = new List<string>();
        if (ctx.DryRun) envArgs.Add("--dry-run");
        if (!string.IsNullOrWhiteSpace(ctx.DataDirectory)) { envArgs.Add("--data-dir"); envArgs.Add(ctx.DataDirectory); }
        if (!string.IsNullOrWhiteSpace(ctx.ConfigFilePath)) { envArgs.Add("--config"); envArgs.Add(ctx.ConfigFilePath); }

        var appEnv = new AppEnvironment(InstallerArgsAndContainment.AppId, envArgs, null, null, ctx.IsSandboxActive ? ctx.Sandbox : null);
        var coreEngine = new InstallerEngineCore(theme, appEnv, ctx.Registry);
        string effectiveProfile = initialProfileId ?? ctx.ConfigOverride?.InstallProfile ?? descriptor.DefaultProfile;
        bool hasPayload = new InstallerEngine(descriptor, ctx, typeof(Program).Assembly).HasPayloadSource(externalPayloadPath);
        InstallerWizardForm? wizardRef = null;
        Task<FoundationInstallResult> RunWizardInstallAsync(CancellationToken ct, Action<int, string> reportProgress)
        {
            string targetDir = string.IsNullOrWhiteSpace(wizardRef!.InstallDirTextBox.Text)
                ? coreEngine.ResolveTargetInstallDir(initialInstallDir) : InstallerPathResolver.NormalizeWizardGameInstallDir(wizardRef.InstallDirTextBox.Text);
            string chosenProfile = wizardRef.SelectedProfileId;
            string? chosenSec = string.IsNullOrWhiteSpace(wizardRef.SecondaryInstallDir) ? null : InstallerPathResolver.NormalizeReEngineDir(wizardRef.SecondaryInstallDir);
            bool createShortcuts = wizardRef.ShortcutsCheckBox.Checked, doMigrate = wizardRef.MigrateLegacyChecked;
            HostCliOptions effectiveHost = host ?? InstallerArgsAndContainment.ExtractHostArgs([]);
            IProgress<(int Pct, string Msg)> uiStep = new Progress<(int Pct, string Msg)>(p => reportProgress(p.Pct, p.Msg));
            IProgress<string> uiMsg = new Progress<string>(msg => reportProgress(78, msg));
            return Task.Run(async () =>
            {
                BundleRuntimeResult boot = await InstallerRuntimeBundleHelper.EnsureBundledRuntimesIfFullAsync(
                    effectiveHost, ctx, targetDir, chosenProfile, chosenSec, (p, m) => uiStep.Report((p, m)), ct).ConfigureAwait(false);
                if (!boot.Success) return new FoundationInstallResult(false, targetDir, string.Empty, 0, boot.Message, false);
                uiStep.Report((60, $"Installing {InstallerArgsAndContainment.DisplayName} game module..."));
                InstallerOperationResult op = await new InstallerEngine(descriptor, ctx, typeof(Program).Assembly)
                    .InstallAsync(new InstallerInstallOptions(
                        ExplicitInstallDir: targetDir,
                        CreateShortcuts: createShortcuts,
                        RegisterAutoStart: false,
                        ExternalPayloadPath: externalPayloadPath,
                        InstallProfile: chosenProfile,
                        SecondaryInstallDir: boot.EffectiveReEngineDir ?? chosenSec,
                        SecondaryFlagName: "--reengine-dir",
                        MigrateLegacy: doMigrate), ct, uiMsg).ConfigureAwait(false);
                if (!op.Success) return new FoundationInstallResult(false, op.InstallDirectory, op.PayloadSha256, op.FileCount, op.Message, false);
                string dataDir = InstallerArgsAndContainment.ResolveEffectiveDataDir(effectiveHost, ctx, op.InstallDirectory);
                SandboxResolution sb = ctx.IsSandboxActive ? ctx.Sandbox : SandboxResolution.Inactive;
                InstallerPathResolver.TryRepairLastInstallBaseDir(ctx.Registry, op.InstallDirectory, sb, ctx.ShouldSuppressHostMutations);
                InstallerLegacyMigrationHelper.TryHealMisnestedInstall(dataDir, op.InstallDirectory, detectedMisnestedDir, effectiveHost, ctx);
                InstallerBootstrapHelper.EnsureInstalledPreloadRomDir(op.InstallDirectory);
                if (doMigrate) InstallerLegacyMigrationHelper.TryMigrateLegacyInstall(dataDir, op.InstallDirectory, effectiveHost, ctx);
                InstallerLegacyMigrationHelper.PersistInstallProfileSettings(dataDir, op.InstallDirectory, chosenProfile, boot.EffectiveReEngineDir ?? chosenSec, effectiveHost.SuiteDir, ctx);
                WriteReadyMarker(op.InstallDirectory, descriptor);
                uiStep.Report((100, op.Message));
                return new FoundationInstallResult(true, op.InstallDirectory, op.PayloadSha256, op.FileCount, op.Message, false);
            }, ct);
        }
        Func<CancellationToken, Action<int, string>, Task<FoundationInstallResult>>? customAction =
            hasPayload || !ctx.IsIsolatedTestProcess ? RunWizardInstallAsync : null;
        wizardRef = new InstallerWizardForm(coreEngine, false, initialInstallDir, customAction,
            effectiveProfile, initialSecondaryDir, initialMigrateLegacy, theme.AllowLegacyMigration, typeof(Program).Assembly);
        InstallerWizardAutoSort.WireHandlers(wizardRef);
        ApplyBrandAssets(wizardRef, typeof(Program).Assembly);
        wizardRef.LightweightProfileRadioButton.Text = "Lightweight (Module Only)";
        wizardRef.FullProfileRadioButton.Text = "Full (Bundle reEngine + reSlate)";
        wizardRef.OptionsPanel.PerformLayout();
        wizardRef.FullProfileRadioButton.Left = wizardRef.LightweightProfileRadioButton.Right + 16;
        return wizardRef;
    }

    internal static void WriteReadyMarker(string installDir, InstallerAppDescriptor? descriptor = null)
    {
        if (string.IsNullOrWhiteSpace(installDir)) return;
        string fullInstall = Path.GetFullPath(installDir);
        Directory.CreateDirectory(fullInstall);
        string readyPath = Path.Combine(fullInstall, ".ready");
        string tmpPath = readyPath + ".tmp";
        string payload = JsonSerializer.Serialize(new
        {
            appId = InstallerArgsAndContainment.AppId,
            productName = descriptor?.ProductName ?? InstallerArgsAndContainment.ProductName,
            version = descriptor?.Version ?? InstallerArgsAndContainment.ProductVersion,
            completedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture)
        }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(tmpPath, payload + Environment.NewLine, new UTF8Encoding(false));
        File.Move(tmpPath, readyPath, overwrite: true);
    }

    internal static void RemoveReadyMarkerIfPresent(string installDir)
    {
        if (string.IsNullOrWhiteSpace(installDir)) return;
        string fullInstall = Path.GetFullPath(installDir);
        string readyPath = Path.Combine(fullInstall, ".ready");
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (File.Exists(readyPath)) File.Delete(readyPath);
                if (Directory.Exists(fullInstall) && !Directory.EnumerateFileSystemEntries(fullInstall).Any())
                    Directory.Delete(fullInstall, recursive: false);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { if (attempt < 4) Thread.Sleep(100); }
        }
    }

    private static void ApplyBrandAssets(InstallerWizardForm wizard, Assembly assembly)
    {
        try
        {
            using Stream? iconStream = assembly.GetManifestResourceStream(WindowIconResource);
            if (iconStream is not null) wizard.Icon = new Icon(iconStream);
            using Stream? logoStream = assembly.GetManifestResourceStream(HeaderLogoResource);
            if (logoStream is not null && wizard.HeaderPanel.Controls.OfType<PictureBox>().FirstOrDefault() is { } pic) { pic.Image = Image.FromStream(logoStream); pic.Visible = true; }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidOperationException) { Console.Error.WriteLine($"[WARN] [INSTALLER] Brand asset skipped: {ex.Message}"); }

        Label? titleLbl = null;
        foreach (Label lbl in wizard.HeaderPanel.Controls.OfType<Label>())
        {
            if (ReferenceEquals(lbl, wizard.ModeBadgeLabel)) continue;
            if (lbl.Left < 68) lbl.Left = 68;
            if (lbl.Top < 30 && titleLbl is null) titleLbl = lbl;
        }
        if (titleLbl is null) return;

        titleLbl.Font = new Font("Segoe UI Semibold", 10.0f, FontStyle.Bold);
        titleLbl.AutoSize = false;
        titleLbl.AutoEllipsis = true;
        titleLbl.TextAlign = ContentAlignment.MiddleLeft;
        void ClampHeaderTitle()
        {
            int badgeLeft = wizard.ModeBadgeLabel.Left > 0 ? wizard.ModeBadgeLabel.Left : Math.Max(300, wizard.HeaderPanel.ClientSize.Width - 150);
            int maxWidth = Math.Max(160, badgeLeft - titleLbl.Left - 12);
            titleLbl.Bounds = new Rectangle(titleLbl.Left, 14, maxWidth, 24);
        }
        wizard.UpdateLayoutBounds();
        ClampHeaderTitle();
        wizard.HeaderPanel.Resize += (_, _) => ClampHeaderTitle();
        wizard.ModeBadgeLabel.LocationChanged += (_, _) => ClampHeaderTitle();
        wizard.Shown += (_, _) => ClampHeaderTitle();
    }

    private static void InitializeWinForms()
    {
        try { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); }
        catch (InvalidOperationException ex) { _ = ex; }
    }
}
