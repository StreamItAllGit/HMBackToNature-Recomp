// @module: HMBackToNatureRecomp.Installer.InstallerWizardAutoSort
// @purpose: Live Setup Wizard folder auto-sorting and two-way synchronization between primary game path and companion reEngine path using pure Win32 WizardControl APIs.
// @depends-on: Foundation.Installer
// @exports: InstallerWizardAutoSort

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
            if (updating) return;
            string sorted = InstallerPathResolver.NormalizeWizardGameInstallDir(wizard.InstallDirTextBox.Text);
            if (string.IsNullOrWhiteSpace(sorted)) return;
            updating = true;
            try
            {
                if (!string.Equals(wizard.InstallDirTextBox.Text.Trim(), sorted, StringComparison.Ordinal))
                    wizard.InstallDirTextBox.Text = sorted;
                bool priChanged = !InstallerPathResolver.PathsEqual(sorted, lastPrimary);
                if (priChanged) { customPrimary = true; lastPrimary = sorted; }
                string? reRoot = InstallerPathResolver.TryExtractReEngineRootFromGameDir(sorted);
                if (priChanged && !customSecondary && !string.IsNullOrWhiteSpace(reRoot) &&
                    !InstallerPathResolver.PathsEqual(wizard.SecondaryDirTextBox.Text, reRoot))
                {
                    wizard.SecondaryDirTextBox.Text = reRoot;
                    lastSecondary = reRoot;
                }
            }
            finally { updating = false; }
        }

        void SyncSecondary()
        {
            if (updating || !wizard.SecondaryDirTextBox.Visible) return;
            string sortedRe = InstallerPathResolver.NormalizeReEngineDir(wizard.SecondaryDirTextBox.Text);
            if (string.IsNullOrWhiteSpace(sortedRe)) return;
            updating = true;
            try
            {
                if (!string.Equals(wizard.SecondaryDirTextBox.Text.Trim(), sortedRe, StringComparison.Ordinal))
                    wizard.SecondaryDirTextBox.Text = sortedRe;
                bool secChanged = !InstallerPathResolver.PathsEqual(sortedRe, lastSecondary);
                if (secChanged) { customSecondary = true; lastSecondary = sortedRe; }
                string curPri = InstallerPathResolver.SafeFullTrim(wizard.InstallDirTextBox.Text);
                if (secChanged && (!customPrimary || string.IsNullOrWhiteSpace(curPri) || InstallerPathResolver.PathsEqual(curPri, lastPrimary)))
                {
                    string syncedGame = Path.Combine(sortedRe, "games", InstallerArgsAndContainment.ProductName);
                    if (!InstallerPathResolver.PathsEqual(curPri, syncedGame))
                        wizard.InstallDirTextBox.Text = syncedGame;
                    lastPrimary = syncedGame;
                }
            }
            finally { updating = false; }
        }

        wizard.InstallDirTextBox.TextChanged += (_, _) =>
        {
            if (updating) return;
            string? reRoot = InstallerPathResolver.TryExtractReEngineRootFromGameDir(wizard.InstallDirTextBox.Text);
            if (!customSecondary && !string.IsNullOrWhiteSpace(reRoot) && !InstallerPathResolver.PathsEqual(wizard.SecondaryDirTextBox.Text, reRoot))
            {
                updating = true;
                try { wizard.SecondaryDirTextBox.Text = reRoot; lastSecondary = reRoot; }
                finally { updating = false; }
            }
        };

        wizard.SecondaryDirTextBox.TextChanged += (_, _) =>
        {
            if (updating) return;
            string? inferredRe = InstallerPathResolver.NormalizeReEngineDir(wizard.SecondaryDirTextBox.Text);
            if (!string.IsNullOrWhiteSpace(inferredRe) && !customPrimary)
            {
                string syncedGame = Path.Combine(inferredRe, "games", InstallerArgsAndContainment.ProductName);
                if (!InstallerPathResolver.PathsEqual(wizard.InstallDirTextBox.Text, syncedGame))
                {
                    updating = true;
                    try { wizard.InstallDirTextBox.Text = syncedGame; lastPrimary = syncedGame; }
                    finally { updating = false; }
                }
            }
        };

        wizard.BrowseButton.Click += (_, _) => SyncPrimary();
        WizardButton? secBrowse = EnumerateButtons(wizard).FirstOrDefault(b => !ReferenceEquals(b, wizard.BrowseButton) &&
            (b.Text.StartsWith("Browse", StringComparison.OrdinalIgnoreCase) || b.Text.StartsWith("Change", StringComparison.OrdinalIgnoreCase)));
        if (secBrowse is not null) secBrowse.Click += (_, _) => SyncSecondary();
        wizard.PrimaryButton.Click += (_, _) => { SyncSecondary(); SyncPrimary(); };
    }

    private static IEnumerable<WizardButton> EnumerateButtons(InstallerWizardForm root)
    {
        foreach (WizardControl c in root.Controls)
        {
            if (c is WizardButton b) yield return b;
            if (c is WizardPanel p)
                foreach (WizardControl nested in p.Controls)
                    if (nested is WizardButton nb) yield return nb;
        }
    }
}
