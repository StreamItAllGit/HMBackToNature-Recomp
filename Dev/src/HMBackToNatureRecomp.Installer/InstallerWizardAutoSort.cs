// @module: HMBackToNatureRecomp.Installer.InstallerWizardAutoSort
// @purpose: Live Setup Wizard folder auto-sorting and two-way synchronization between primary game path and companion reEngine path.
// @depends-on: System.Windows.Forms, Foundation.Installer
// @exports: InstallerWizardAutoSort

using System.Windows.Forms;
using Foundation.Installer;

namespace HMBackToNatureRecomp.Installer;

internal static class InstallerWizardAutoSort
{
    internal static void WireHandlers(InstallerWizardForm wizard)
    {
        bool updating = false, customPrimary = false, customSecondary = false;
        string lastPrimary = InstallerPathResolver.SafeFullTrim(wizard.InstallDirTextBox.Text);
        string lastSecondary = InstallerPathResolver.SafeFullTrim(wizard.SecondaryDirTextBox.Text);

        void SyncPrimary()
        {
            if (updating || !wizard.InstallDirTextBox.Enabled) return;
            string sorted = InstallerPathResolver.NormalizeWizardGameInstallDir(wizard.InstallDirTextBox.Text);
            if (string.IsNullOrWhiteSpace(sorted)) return;
            updating = true;
            try
            {
                if (!string.Equals(wizard.InstallDirTextBox.Text.Trim(), sorted, StringComparison.Ordinal))
                {
                    wizard.InstallDirTextBox.Text = sorted;
                    wizard.InstallDirTextBox.SelectionStart = sorted.Length;
                }
                bool priChanged = !InstallerPathResolver.PathsEqual(sorted, lastPrimary);
                if (priChanged) { customPrimary = true; lastPrimary = sorted; }
                string? reRoot = InstallerPathResolver.TryExtractReEngineRootFromGameDir(sorted);
                if (priChanged && !customSecondary && !string.IsNullOrWhiteSpace(reRoot) &&
                    !InstallerPathResolver.PathsEqual(wizard.SecondaryDirTextBox.Text, reRoot))
                {
                    wizard.SecondaryDirTextBox.Text = reRoot;
                    wizard.SecondaryDirTextBox.SelectionStart = reRoot.Length;
                    lastSecondary = reRoot;
                }
            }
            finally { updating = false; }
        }

        void SyncSecondary()
        {
            if (updating || !wizard.SecondaryDirTextBox.Visible || !wizard.SecondaryDirTextBox.Enabled) return;
            string sortedRe = InstallerPathResolver.NormalizeReEngineDir(wizard.SecondaryDirTextBox.Text);
            if (string.IsNullOrWhiteSpace(sortedRe)) return;
            updating = true;
            try
            {
                if (!string.Equals(wizard.SecondaryDirTextBox.Text.Trim(), sortedRe, StringComparison.Ordinal))
                {
                    wizard.SecondaryDirTextBox.Text = sortedRe;
                    wizard.SecondaryDirTextBox.SelectionStart = sortedRe.Length;
                }
                bool secChanged = !InstallerPathResolver.PathsEqual(sortedRe, lastSecondary);
                if (secChanged) { customSecondary = true; lastSecondary = sortedRe; }
                string curPri = InstallerPathResolver.SafeFullTrim(wizard.InstallDirTextBox.Text);
                if (secChanged && (!customPrimary || string.IsNullOrWhiteSpace(curPri) || InstallerPathResolver.PathsEqual(curPri, lastPrimary)))
                {
                    string syncedGame = Path.Combine(sortedRe, "games", InstallerArgsAndContainment.ProductName);
                    if (!InstallerPathResolver.PathsEqual(curPri, syncedGame))
                    {
                        wizard.InstallDirTextBox.Text = syncedGame;
                        wizard.InstallDirTextBox.SelectionStart = syncedGame.Length;
                    }
                    lastPrimary = syncedGame;
                }
            }
            finally { updating = false; }
        }

        wizard.BrowseButton.Click += (_, _) => SyncPrimary();
        wizard.InstallDirTextBox.Leave += (_, _) => SyncPrimary();
        wizard.InstallDirTextBox.Validating += (_, _) => SyncPrimary();
        wizard.InstallDirTextBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) SyncPrimary(); };

        Button? secBrowse = EnumerateButtons(wizard).FirstOrDefault(b => b != wizard.BrowseButton &&
            (b.Text.StartsWith("Browse", StringComparison.OrdinalIgnoreCase) || b.Text.StartsWith("Change", StringComparison.OrdinalIgnoreCase)));
        if (secBrowse is not null) secBrowse.Click += (_, _) => SyncSecondary();
        wizard.SecondaryDirTextBox.Leave += (_, _) => SyncSecondary();
        wizard.SecondaryDirTextBox.Validating += (_, _) => SyncSecondary();
        wizard.SecondaryDirTextBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) SyncSecondary(); };
        wizard.PrimaryButton.MouseDown += (_, _) => { SyncSecondary(); SyncPrimary(); };
        wizard.PrimaryButton.Enter += (_, _) => { SyncSecondary(); SyncPrimary(); };
    }

    private static IEnumerable<Button> EnumerateButtons(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is Button b) yield return b;
            foreach (Button nested in EnumerateButtons(c)) yield return nested;
        }
    }
}
