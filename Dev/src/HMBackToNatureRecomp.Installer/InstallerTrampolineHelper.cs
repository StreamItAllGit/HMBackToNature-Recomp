// @module: HMBackToNatureRecomp.Installer.InstallerTrampolineHelper
// @purpose: Handles visible-test wizard preview capture and post-install data\rom layout setup.
// @depends-on: Foundation.Core, Foundation.Installer, System.Windows.Forms
// @exports: InstallerTrampolineHelper

using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Foundation.Core;
using Foundation.Installer;

namespace HMBackToNatureRecomp.Installer;

internal static class InstallerTrampolineHelper
{
    internal static int RunVisiblePreview(
        InstallerEngine engine,
        InstallerSandboxContext sandboxCtx,
        ParsedInstallerCli cli,
        string baseDir)
    {
        Application.EnableVisualStyles();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        var previewDir = ResolvePreviewInstallDir(engine, sandboxCtx, cli, baseDir);
        var autoCloseMs = cli.TestMode || cli.DumpUiPreview ? 900 : 2400;

        using var form = new InstallerWizardForm(
            engine,
            sandboxCtx,
            initialInstallDir: previewDir,
            externalPayloadPath: null,
            isUninstallMode: cli.Uninstall,
            initialCreateShortcuts: true,
            initialAutoStart: false,
            initialLaunchAfter: false,
            initialPurgeData: false,
            showShowcaseAutoCloseMs: autoCloseMs);

        form.StartPosition = FormStartPosition.CenterScreen;
        form.TopMost = true;

        var screenshotCaptured = false;
        System.Windows.Forms.Timer? captureTimer = null;
        form.Shown += (_, _) =>
        {
            form.CenterToScreenForPreview();
            form.TopMost = true;
            form.Activate();
            form.UpdateLayoutBounds();
            if (!(cli.TestMode || cli.DumpUiPreview || !string.IsNullOrWhiteSpace(cli.ScreenshotOut) || sandboxCtx.IsContainedMode))
                return;

            captureTimer = new System.Windows.Forms.Timer { Interval = 250 };
            captureTimer.Tick += (_, _) =>
            {
                captureTimer.Stop();
                if (!screenshotCaptured && !form.IsDisposed)
                {
                    screenshotCaptured = true;
                    form.UpdateLayoutBounds();
                    form.Refresh();
                    CaptureFormScreenshot(form, ResolveScreenshotPath(sandboxCtx, cli));
                }
                captureTimer.Dispose();
            };
            captureTimer.Start();
        };

        Application.Run(form);
        captureTimer?.Dispose();
        return form.ExitCode == 0 ? 0 : form.ExitCode;
    }

    internal static void EnsurePostInstallRomSkeleton(string? installDir, CappedSharedLogSink sink)
    {
        if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
        {
            return;
        }

        try
        {
            var romDir = Path.Combine(installDir, "data", "rom");
            Directory.CreateDirectory(romDir);
            var keepFile = Path.Combine(romDir, ".keep");
            if (!File.Exists(keepFile))
            {
                File.WriteAllText(keepFile, string.Empty);
            }
        }
        catch (Exception ex)
        {
            sink.AppendLine($"[WARN] Unable to create data\\rom\\.keep in '{installDir}': {ex.Message}");
        }
    }

    private static string ResolvePreviewInstallDir(
        InstallerEngine engine,
        InstallerSandboxContext ctx,
        ParsedInstallerCli cli,
        string baseDir)
    {
        if (!string.IsNullOrWhiteSpace(cli.InstallDir))
        {
            try
            {
                return engine.ValidateAndNormalizeInstallDirectory(cli.InstallDir);
            }
            catch (InvalidOperationException) when (cli.VisibleTest && !cli.Silent)
            {
                // Fall through to contained data\preview-install when --dir sits outside --data-dir in Sandbox preview.
            }
        }

        var previewDataDir = ctx.DataDirectory ?? Path.Combine(baseDir, "data");
        return ctx.IsContainedMode
            ? engine.ValidateAndNormalizeInstallDirectory(Path.Combine(previewDataDir, "preview-install"))
            : Path.Combine(@"D:\", "Programs", "HMBackToNatureRecomp");
    }

    private static string ResolveScreenshotPath(InstallerSandboxContext ctx, ParsedInstallerCli cli)
    {
        if (!string.IsNullOrWhiteSpace(cli.ScreenshotOut))
        {
            return Path.GetFullPath(cli.ScreenshotOut);
        }

        var logDir = ctx.LogDirectory ?? Path.Combine(AppContext.BaseDirectory, "logs");
        return Path.Combine(logDir, "screenshots", "installer-visible-test.png");
    }

    private static void CaptureFormScreenshot(Form form, string targetPath)
    {
        try
        {
            var dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            var bounds = form.Bounds;
            using var bmp = new Bitmap(Math.Max(1, bounds.Width), Math.Max(1, bounds.Height));
            try
            {
                using var g = Graphics.FromImage(bmp);
                g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            }
            catch
            {
                form.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            }
            bmp.Save(targetPath, ImageFormat.Png);
        }
        catch
        {
            // Visible-test preview capture must not abort clean preview teardown on headless sessions.
        }
    }

    private static void CenterToScreenForPreview(this Form form)
    {
        var screen = Screen.FromControl(form).WorkingArea;
        form.Location = new Point(
            screen.Left + Math.Max(0, (screen.Width - form.Width) / 2),
            screen.Top + Math.Max(0, (screen.Height - form.Height) / 2));
    }
}
