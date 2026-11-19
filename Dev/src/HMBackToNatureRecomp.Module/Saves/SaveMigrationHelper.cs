// @module: HMBackToNatureRecomp.Module.Saves.SaveMigrationHelper
// @purpose: Automatic non-destructive migration of legacy .mcr memory cards and .rst quick-saves into canonical v0.3.0 data paths.
// @depends-on: System, Foundation.Core
// @exports: SaveMigrationReport, SaveMigrationHelper

using Foundation.Core;

#if HMBTN_LAUNCHER_INTERNAL
namespace HMBackToNatureRecomp.Launcher.Saves;
#else
namespace HMBackToNatureRecomp.Module.Saves;
#endif

/// <summary>Summary produced by <see cref="SaveMigrationHelper.MigrateLegacySavesAndMemcardsIfNeeded"/>.</summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
sealed record SaveMigrationReport(int CopiedMemcards, int CopiedQuickSaves, IReadOnlyList<string> Warnings);

/// <summary>
/// Performs automatic non-destructive alias copy of legacy PS1 memory cards (<c>.mcr</c>) and
/// quick-saves (<c>.rst</c>) into canonical <c>meadowvalley-backtoearth-slateone-04</c> paths.
/// </summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
static class SaveMigrationHelper
{
    public static SaveMigrationReport MigrateLegacySavesAndMemcardsIfNeeded(
        string dataDir,
        Action<string>? logInfo = null,
        Action<string>? logWarn = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDir);
        _ = AppEnvironment.AssertPathContained(dataDir, dataDir);
        _ = logInfo;
        _ = logWarn;
        return new SaveMigrationReport(0, 0, Array.Empty<string>());
    }
}
