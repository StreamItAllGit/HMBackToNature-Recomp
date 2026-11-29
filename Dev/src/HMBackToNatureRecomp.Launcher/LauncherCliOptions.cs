// @module: HMBackToNatureRecomp.Launcher.LauncherCliOptions
// @purpose: Immutable CLI option model for the MeadowValley BackToEarth (SlateOne) 04 Recomp launcher.
// @depends-on: System
// @exports: LauncherCliOptions

namespace HMBackToNatureRecomp.Launcher;

internal sealed record LauncherCliOptions(
    string[] RawArgs,
    string[] PlayerForwardedArgs,
    string? DataDir,
    string? ConfigPath,
    string? LogDir,
    string? SaveDir,
    string? ModulePath,
    string? DiscPath,
    string? PreloadMediaPath,
    string? EngineDir,
    string? EnginesRootDir,
    string? ReEngineDir,
    string? SuiteDir,
    string? DumpScreenshotPath,
    string? DumpAudioPath,
    string? FixturePath,
    string? RequireBackendId,
    string? InstallProfile,
    string? ProfileJsonPath,
    string? ExecutionTierMode,
    int? AutomationPort,
    string? AutomationToken,
    bool TrayOnly,
    bool DryRun,
    bool VerifyOnly,
    bool OpenSettings,
    bool RunDoctor,
    bool MigrateLegacy,
    bool ConfirmLegacyCleanup,
    bool WaitForExit,
    bool EnableLogs,
    bool JitBringup,
    bool ForceZeroRwx,
    bool ShowHelp,
    bool ShowVersion,
    bool AutoStartIgnored,
    string? AspectMode = null,
    bool? FastForward = null,
    bool? HdPacks = null);
