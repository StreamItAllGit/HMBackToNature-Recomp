// @module: HMBackToNatureRecomp.Installer.Program
// @purpose: 4-pillar Windows Setup/Upgrade/Uninstall host for Harvest Moon: Back to Nature Recompiled v0.2.0 (optional bundled reEngine v0.2.1 + reStation v0.2.5 with smart auto-default).
// @depends-on: System.Drawing, System.Reflection, System.Windows.Forms, Foundation.Core, Foundation.Installer, reEngine.Core.Bootstrap
// @exports: Program

using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Foundation.Core;
using Foundation.Installer;
using reEngine.Core.Bootstrap;

namespace HMBackToNatureRecomp.Installer;

internal static class Program
{
    private const string WindowIconResource = "HMBackToNatureRecomp.Installer.Assets.HMBackToNature-Recomp.ico";
    private const string HeaderLogoResource = "HMBackToNatureRecomp.Installer.Assets.HMBackToNature-Recomp.png";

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
        if (InstallerTrampolineHelper.TryHandleInPlaceUninstallTrampoline(descriptor, cleanArgs, typeof(Program).Assembly, out int trampolineExit))
            return trampolineExit;

        HostCliOptions host = InstallerArgsAndContainment.ExtractHostArgs(cleanArgs);
        if (!string.IsNullOrWhiteSpace(host.DumpUiPreviewPath)) return RunUiPreviewDump(descriptor, host);

        InstallerCliOptions cli;
        try { cli = InstallerEngine.ParseCliArgs(host.ForwardedArgs, descriptor); }
        catch (Exception ex) { Console.Error.WriteLine($"Setup argument error: {ex.Message}"); return 2; }

        var ctx = new InstallerSandboxContext(cli.DataDir, cli.ConfigPath, cli.LogDir, cli.TestMode, cli.DryRun, cli.Headless,
            descriptor.EnvPrefix, cli.InstallDir, cli.VisibleTest, cli.SandboxRoot);
        try { InstallerArgsAndContainment.ValidateContainmentSync(ctx, host); }
        catch (InvalidOperationException ex) { Console.Error.WriteLine(ex.Message); return 3; }

        string effectiveInstallDir = InstallerArgsAndContainment.ResolveEffectiveInstallDir(host, ctx, descriptor);
        string effectiveDataDir = InstallerArgsAndContainment.ResolveEffectiveDataDir(host, ctx, effectiveInstallDir);

        SuiteBootstrapPlan plan = InstallerBootstrapHelper.InspectSuiteForProfile(host, ctx, effectiveInstallDir);
        string selectedProfile = InstallerBootstrapHelper.ResolveEffectiveProfile(host, plan);
        ctx.WriteLog("PROFILE", $"Selected profile='{selectedProfile}' (explicit={host.HasExplicitProfile}; {plan.Summary})");

        string? secondaryDir = !string.IsNullOrWhiteSpace(host.ReEngineDir) ? Path.GetFullPath(host.ReEngineDir)
            : (!string.IsNullOrWhiteSpace(host.SuiteDir) || !ctx.TestMode ? plan.TargetReEngineDir : null);
        bool runVisibleTest = ctx.EffectiveVisibleTest && !host.Silent && !host.VerifyOnly && !host.DryRun && !host.ShowHelp && !host.ShowVersion && OperatingSystem.IsWindows();
        bool interactiveGui = !host.Silent && !host.Headless && !host.TestMode && !host.DryRun && !host.VerifyOnly
            && !host.Uninstall && !ctx.EffectiveVisibleTest && !host.ShowHelp && !host.ShowVersion
            && string.IsNullOrWhiteSpace(cli.InstallDir) && OperatingSystem.IsWindows();

        int exitCode;
        if ((runVisibleTest && !host.Uninstall) || interactiveGui)
        {
            InitializeWinForms();
            if (runVisibleTest && string.IsNullOrWhiteSpace(ctx.LogDirectory) && InstallerSandboxContext.IsSafeTestInstallDirectory(effectiveInstallDir))
                ctx.EnsureDefaultLogDirectory(effectiveInstallDir);
            using InstallerWizardForm wizard = CreateConfiguredWizard(descriptor, ctx, effectiveInstallDir, cli.PayloadPath,
                selectedProfile, secondaryDir, host.MigrateLegacy, 0, host, runVisibleTest);
            if (runVisibleTest)
            {
                wizard.FormClosing += (_, _) =>
                {
                    if (!string.IsNullOrWhiteSpace(wizard.LastVisibleTestScreenshotPath) || string.IsNullOrWhiteSpace(ctx.LogDirectory)) return;
                    string shotsDir = Path.Combine(ctx.LogDirectory, "screenshots");
                    Directory.CreateDirectory(shotsDir);
                    string targetPng = Path.Combine(shotsDir, "installer-visible-test.png");
                    using Bitmap bmp = wizard.CaptureWizardPreviewBitmap();
                    bmp.Save(targetPng, System.Drawing.Imaging.ImageFormat.Png);
                    ctx.WriteLog("INFO", $"Saved visible test installer screenshot: {targetPng}");
                };
            }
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
            string[] cliArgs = (!host.HasExplicitProfile && runInstall) ? [.. host.ForwardedArgs, "--profile", selectedProfile] : host.ForwardedArgs;
            exitCode = StandardInstallerHost.Run(descriptor, cliArgs, typeof(Program).Assembly);
            if (exitCode == 0 && runInstall && !host.VisibleTest)
            {
                InstallerBootstrapHelper.EnsureInstalledPreloadRomDir(effectiveInstallDir);
                InstallerLegacyMigrationHelper.PersistInstallProfileSettings(effectiveDataDir, effectiveInstallDir, selectedProfile, secondaryDir, host.SuiteDir, ctx);
                if (host.MigrateLegacy) InstallerLegacyMigrationHelper.TryMigrateLegacyInstall(effectiveDataDir, effectiveInstallDir, host, ctx);
            }
        }
        if (host.Uninstall && exitCode == 0) InstallerTrampolineHelper.ScheduleSelfDeleteIfInTrampolineTemp(Environment.ProcessPath);
        return exitCode;
    }

    internal static InstallerAppDescriptor CreateDescriptor() => new(
        ProductName: "HMBackToNatureRecomp", DisplayName: "Harvest Moon - Back to Nature Recompiled", Publisher: "StreamItAll",
        Version: InstallerArgsAndContainment.ProductVersion, MainExecutableRelativePath: "HMBackToNatureRecomp.exe",
        Subtitle: "Clean-Room PC Setup — Optional reEngine + reStation 0.2.x",
        EmbeddedPayloadResourceName: "HMBackToNatureRecomp.Installer.Embedded.payload.zip", BrandAccentHex: "#5CB85C",
        AllowAutoStart: false, StudioName: ReEnginePackagingConstants.StudioName, SuiteName: ReEnginePackagingConstants.SuiteName,
        UmbrellaSubpath: InstallerArgsAndContainment.UmbrellaSubpath, DefaultProfile: ReEnginePackagingConstants.DefaultInstallProfile);

    internal static InstallerThemeOptions CreateThemeOptions(
        InstallerAppDescriptor? descriptor = null, InstallerSandboxContext? ctx = null,
        string? initialSecondaryDir = null, bool allowLegacyMigration = false)
    {
        InstallerAppDescriptor desc = descriptor ?? CreateDescriptor();
        string? effectiveSec = !string.IsNullOrWhiteSpace(initialSecondaryDir) ? initialSecondaryDir
            : (ctx?.ConfigOverride?.ReEngineInstallDir ?? ctx?.ConfigOverride?.SuiteInstallDir);
        if (effectiveSec is null && ctx is null) effectiveSec = ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir();

        return new InstallerThemeOptions
        {
            AppId = "hmbacktonature-recomp", DisplayName = desc.DisplayName, Version = desc.Version,
            Subtitle = desc.EffectiveSubtitle, ExecutableFileName = desc.MainExecutableRelativePath,
            BrandAccentHex = "#5CB85C", WindowIconResource = WindowIconResource, HeaderLogoResource = HeaderLogoResource,
            DefaultInstallDir = desc.CanonicalDefaultInstallDir, AllowAutoStart = false, BootstrapSharedSuiteDaemon = false,
            StudioName = ReEnginePackagingConstants.StudioName, SuiteName = ReEnginePackagingConstants.SuiteName,
            UmbrellaSubpath = InstallerArgsAndContainment.UmbrellaSubpath, DefaultProfileId = ReEnginePackagingConstants.DefaultInstallProfile,
            AvailableProfiles = [
                new InstallerProfileOption("lightweight", InstallerProfileKind.Lightweight, "Lightweight", "Clean-room module + launcher only.", true),
                new InstallerProfileOption("full", InstallerProfileKind.Full, "Full", "Installs/upgrades bundled reEngine + reStation 0.2.x + module.", false)
            ],
            SecondaryPathPicker = string.IsNullOrWhiteSpace(effectiveSec) ? null
                : new SecondaryPathPickerOptions("--reengine-dir", "Companion reEngine Directory:", effectiveSec, null, "Path to reEngine v0.2.x root."),
            AllowLegacyMigration = allowLegacyMigration || (ctx?.ConfigOverride?.MigrateLegacy ?? false)
        };
    }

    internal static InstallerWizardForm CreateConfiguredWizard(
        InstallerAppDescriptor descriptor, InstallerSandboxContext ctx, string? initialInstallDir = null,
        string? externalPayloadPath = null, string? initialProfileId = null, string? initialSecondaryDir = null,
        bool initialMigrateLegacy = false, int showShowcaseAutoCloseMs = 0, HostCliOptions? host = null,
        bool autoRunVisibleTest = false)
    {
        InstallerThemeOptions theme = CreateThemeOptions(descriptor, ctx, initialSecondaryDir, initialMigrateLegacy);
        var sbxArgs = new List<string>();
        if (ctx.TestMode) sbxArgs.Add("--test-mode");
        if (ctx.ExplicitVisibleTest) sbxArgs.Add("--visible-test");
        if (ctx.Headless) sbxArgs.Add("--headless");
        string? sbxRoot = !string.IsNullOrWhiteSpace(ctx.SandboxRoot) ? ctx.SandboxRoot : ctx.DataDirectory;
        if (!string.IsNullOrWhiteSpace(sbxRoot)) { sbxArgs.Add("--data-dir"); sbxArgs.Add(sbxRoot); }

        var coreEngine = new InstallerEngineCore(theme, new SandboxEnvironment("hmbacktonature-recomp", sbxArgs));
        string effectiveProfile = initialProfileId ?? ctx.ConfigOverride?.InstallProfile ?? descriptor.DefaultProfile;
        bool hasPayload = new InstallerEngine(descriptor, ctx, typeof(Program).Assembly).HasPayloadSource(externalPayloadPath);
        InstallerWizardForm? wizardRef = null;
        Task<FoundationInstallResult> RunWizardInstallAsync(CancellationToken ct, Action<int, string> reportProgress)
        {
            string targetDir = string.IsNullOrWhiteSpace(wizardRef!.InstallDirTextBox.Text)
                ? coreEngine.ResolveTargetInstallDir(initialInstallDir) : Path.GetFullPath(wizardRef.InstallDirTextBox.Text.Trim());
            string chosenProfile = wizardRef.SelectedProfileId, chosenSec = wizardRef.SecondaryInstallDir;
            bool createShortcuts = wizardRef.ShortcutsCheckBox.Checked, doMigrate = wizardRef.MigrateLegacyChecked;
            HostCliOptions effectiveHost = host ?? InstallerArgsAndContainment.ExtractHostArgs([]);
            IProgress<(int Pct, string Msg)> uiStep = new Progress<(int Pct, string Msg)>(p => reportProgress(p.Pct, p.Msg));
            IProgress<string> uiMsg = new Progress<string>(msg => reportProgress(78, msg));
            return Task.Run(async () =>
            {
                BundleRuntimeResult boot = await InstallerRuntimeBundleHelper.EnsureBundledRuntimesIfFullAsync(
                    effectiveHost, ctx, targetDir, chosenProfile, chosenSec, (p, m) => uiStep.Report((p, m)), ct).ConfigureAwait(false);
                if (!boot.Success) return new FoundationInstallResult(false, targetDir, string.Empty, 0, boot.Message, false);
                uiStep.Report((60, "Installing Harvest Moon: Back to Nature Recompiled game module..."));
                InstallerOperationResult op = await new InstallerEngine(descriptor, ctx, typeof(Program).Assembly)
                    .InstallAsync(targetDir, createShortcuts, false, externalPayloadPath, ct, uiMsg).ConfigureAwait(false);
                if (!op.Success) return new FoundationInstallResult(false, op.InstallDirectory, op.PayloadSha256, op.FileCount, op.Message, false);
                string dataDir = InstallerArgsAndContainment.ResolveEffectiveDataDir(effectiveHost, ctx, op.InstallDirectory);
                InstallerBootstrapHelper.EnsureInstalledPreloadRomDir(op.InstallDirectory);
                InstallerLegacyMigrationHelper.PersistInstallProfileSettings(dataDir, op.InstallDirectory, chosenProfile, boot.EffectiveReEngineDir ?? chosenSec, effectiveHost.SuiteDir, ctx);
                if (doMigrate) InstallerLegacyMigrationHelper.TryMigrateLegacyInstall(dataDir, op.InstallDirectory, effectiveHost, ctx);
                uiStep.Report((100, op.Message));
                return new FoundationInstallResult(true, op.InstallDirectory, op.PayloadSha256, op.FileCount, op.Message, false);
            }, ct);
        }
        Func<CancellationToken, Action<int, string>, Task<FoundationInstallResult>>? customAction =
            (!autoRunVisibleTest || hasPayload) ? RunWizardInstallAsync : null;
        wizardRef = new InstallerWizardForm(coreEngine, false, initialInstallDir, customAction,
            showShowcaseAutoCloseMs, effectiveProfile, initialSecondaryDir, initialMigrateLegacy,
            theme.AllowLegacyMigration, autoRunVisibleTest);
        ApplyBrandAssets(wizardRef, typeof(Program).Assembly);
        wizardRef.LightweightProfileRadioButton.Text = "Lightweight (Module Only)";
        wizardRef.FullProfileRadioButton.Text = "Full (Bundle reEngine + reStation)";
        wizardRef.OptionsPanel.PerformLayout();
        wizardRef.FullProfileRadioButton.Left = wizardRef.LightweightProfileRadioButton.Right + 16;
        return wizardRef;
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

    private static int RunUiPreviewDump(InstallerAppDescriptor descriptor, HostCliOptions host)
    {
        string outPath = Path.GetFullPath(host.DumpUiPreviewPath!);
        string? sandboxRoot = InstallerArgsAndContainment.ReadCliValue(host.ForwardedArgs, "--sandbox-root");
        var ctx = new InstallerSandboxContext(host.DataDir, host.ConfigPath, host.LogDir, host.TestMode, true, false,
            descriptor.EnvPrefix, host.InstallDir, host.VisibleTest, sandboxRoot);
        try { InstallerArgsAndContainment.ValidateContainmentSync(ctx, host); }
        catch (InvalidOperationException ex) { Console.Error.WriteLine(ex.Message); return 3; }

        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);

        SuiteBootstrapPlan plan = InstallerBootstrapHelper.InspectSuiteForProfile(host, ctx, InstallerArgsAndContainment.ResolveEffectiveInstallDir(host, ctx, descriptor));
        string effectiveProfile = InstallerBootstrapHelper.ResolveEffectiveProfile(host, plan);
        InitializeWinForms();
        using InstallerWizardForm wizard = CreateConfiguredWizard(descriptor, ctx, host.InstallDir, null, effectiveProfile, host.ReEngineDir ?? host.SuiteDir, host.MigrateLegacy, 0, host);
        if (host.VisibleTest) { wizard.StartPosition = FormStartPosition.CenterScreen; wizard.TopMost = true; }
        else { wizard.ShowInTaskbar = false; wizard.StartPosition = FormStartPosition.Manual; wizard.Location = new Point(-32000, -32000); }
        wizard.Show();
        using Bitmap bmp = wizard.CaptureWizardPreviewBitmap();
        wizard.Close();
        bmp.Save(outPath, System.Drawing.Imaging.ImageFormat.Png);
        return 0;
    }

    private static void InitializeWinForms()
    {
        try { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); }
        catch (InvalidOperationException ex) { _ = ex; }
    }
}
