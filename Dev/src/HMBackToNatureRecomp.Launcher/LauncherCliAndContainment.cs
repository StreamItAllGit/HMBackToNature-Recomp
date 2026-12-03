// @module: HMBackToNatureRecomp.Launcher.LauncherCliAndContainment
// @purpose: Fail-closed launcher CLI parser, execution-tier/backend/aspect/QoL normalization, and Stage 1/Stage 2 sandbox containment checks.
// @depends-on: System.Globalization, reStation.Contracts
// @exports: LauncherCliAndContainment

using System.Globalization;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Launcher;

internal static partial class LauncherCliAndContainment
{
    internal const string AppId = "meadowvalley-backtoearth-slateone-04";
    internal const string ProductVersion = "0.6.0-alpha.1";
    internal const bool AllowAutoStart = false;
    internal const string UmbrellaSubpath = @"StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04";

    internal static LauncherCliOptions ParseArgs(IReadOnlyList<string> rawArgs)
    {
        ArgumentNullException.ThrowIfNull(rawArgs);
        List<string> args = ExpandEqualsTokens(rawArgs);
        string? dataDir = null, configPath = null, logDir = null, saveDir = null, modulePath = null, discPath = null;
        string? preloadMedia = null, engineDir = null, enginesRootDir = null, reEngineDir = null, suiteDir = null;
        string? dumpPath = null, dumpAudio = null, fixture = null, reqBackend = null, installProfile = null, profileJson = null, tierMode = null, autoToken = null, aspectMode = null;
        string? pad1Type = null, pad2Type = null, overscan = null, audioDriver = null, promoteProfile = null;
        int? autoPort = null;
        double? cddaVolume = null;
        bool? fastForward = null, hdPacks = null, rumble = null, fullscreen = null;
        bool trayOnly = false, dryRun = false, verify = false, openSettings = false, doctor = false, requirePureStatic = false;
        bool migrate = false, confirmCleanup = false, wait = false, logs = false, jitBringup = false, zeroRwx = false, help = false, version = false, autoStartIgnored = false;
        var forwarded = new List<string>(args.Count);

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i].Trim();
            switch (arg.ToLowerInvariant())
            {
                case "--help": case "-h": case "/?": help = true; break;
                case "--version": case "-v": version = true; break;
                case "--autostart": autoStartIgnored = true; break;
                case "--engine-dir": engineDir = RequirePath(args, ref i, arg); break;
                case "--engines-root": enginesRootDir = RequirePath(args, ref i, arg); break;
                case "--reengine-dir": reEngineDir = RequirePath(args, ref i, arg); break;
                case "--suite-dir": suiteDir = RequirePath(args, ref i, arg); break;
                case "--install-reengine": break;
                case "--migrate-legacy": migrate = true; break;
                case "--confirm-legacy-cleanup": confirmCleanup = true; break;
                case "--execution-tier":
                    string rawTier = RequireValue(args, ref i, arg);
                    if (!ReStationExecutionTierModes.TryNormalize(rawTier, out string normTier)) throw new ArgumentException($"Unsupported --execution-tier '{rawTier}'.");
                    tierMode = normTier; forwarded.Add(arg); forwarded.Add(normTier);
                    if (string.Equals(normTier, ReStationExecutionTierModes.JitBringup, StringComparison.OrdinalIgnoreCase)) jitBringup = true;
                    break;
                case "--profile":
                    string profVal = RequireValue(args, ref i, arg);
                    if (profVal.Equals("lightweight", StringComparison.OrdinalIgnoreCase) || profVal.Equals("full", StringComparison.OrdinalIgnoreCase)) installProfile = profVal.ToLowerInvariant();
                    else { ValidatePathValue(profVal, arg); profileJson = profVal; forwarded.Add("--profile"); forwarded.Add(profVal); }
                    break;
                case "--data-dir": dataDir = RequirePath(args, ref i, arg); break;
                case "--config": configPath = RequirePath(args, ref i, arg); break;
                case "--log-dir": logDir = RequirePath(args, ref i, arg); break;
                case "--save-dir": saveDir = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--fixture": fixture = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--port": forwarded.Add(arg); forwarded.Add(ValidateIntRange(RequireValue(args, ref i, arg), arg, 1, 65535)); break;
                case "--automation-port":
                    string portStr = ValidateIntRange(RequireValue(args, ref i, arg), arg, 0, 65535);
                    autoPort = int.Parse(portStr, CultureInfo.InvariantCulture);
#if DEBUG || HMBTN_TEST_AUTOMATION
                    forwarded.Add(arg); forwarded.Add(portStr);
#endif
                    break;
                case "--automation-token":
                    autoToken = RequireValue(args, ref i, arg);
#if DEBUG || HMBTN_TEST_AUTOMATION
                    forwarded.Add(arg); forwarded.Add(autoToken);
#endif
                    break;
                case "--module": modulePath = RequirePath(args, ref i, arg); break;
                case "--disc": case "--open": discPath = AddPathFlag(forwarded, args, ref i, "--disc"); break;
                case "--preload-media": preloadMedia = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--dump-screenshot": dumpPath = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--dump-audio": dumpAudio = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--backend":
                    string b = RequireValue(args, ref i, arg); forwarded.Add(arg);
                    forwarded.Add(b.Equals("gl", StringComparison.OrdinalIgnoreCase) ? "opengl" : ValidateEnum(b, arg, "opengl", "vulkan", "parallelCpu", "software"));
                    break;
                case "--require-backend":
                    reqBackend = NormalizeRequireBackend(RequireValue(args, ref i, arg)); forwarded.Add(arg); forwarded.Add(reqBackend);
                    break;
                case "--aspect-mode":
                    aspectMode = NormalizeAspectMode(RequireValue(args, ref i, arg)); forwarded.Add(arg); forwarded.Add(aspectMode);
                    break;
                case "--fast-forward": fastForward = ForwardOptionalBool(forwarded, args, ref i, arg); break;
                case "--hd-packs": hdPacks = ForwardOptionalBool(forwarded, args, ref i, arg); break;
                case "--scale": forwarded.Add(arg); forwarded.Add(ValidateEnum(RequireValue(args, ref i, arg), arg, "1", "2", "4", "8")); break;
                case "--fps-mode": forwarded.Add(arg); forwarded.Add(ValidateEnum(RequireValue(args, ref i, arg), arg, "original", "enhanced", "lockedCap", "unlocked")); break;
                case "--target-fps": forwarded.Add(arg); forwarded.Add(ValidateTargetFps(RequireValue(args, ref i, arg))); break;
                case "--frames": forwarded.Add(arg); forwarded.Add(ValidateIntRange(RequireValue(args, ref i, arg), arg, 1, int.MaxValue)); break;
                case "--vsync":
                    forwarded.Add(arg);
                    if (i + 1 < args.Count && args[i + 1].Trim().ToLowerInvariant() is "on" or "off" or "true" or "false" or "0" or "1") forwarded.Add(args[++i].Trim());
                    break;
                case "--no-vsync": case "--show-fps": forwarded.Add(arg); break;
                case "--tray-only": trayOnly = true; forwarded.Add(arg); break;
                case "--dry-run": dryRun = true; forwarded.Add(arg); break;
                case "--open-settings": openSettings = true; forwarded.Add(arg); break;
                case "--doctor": doctor = true; forwarded.Add(arg); break;
                case "--verify": verify = true; forwarded.Add(arg); break;
                case "--enable-logs": logs = true; forwarded.Add(arg); break;
                case "--jit-bringup": jitBringup = true; forwarded.Add(arg); break;
                case "--force-zero-rwx": zeroRwx = true; forwarded.Add(arg); break;
                case "--wait": wait = true; forwarded.Add(arg); break;
                case "--rumble": rumble = ForwardOptionalBool(forwarded, args, ref i, arg); break;
                case "--no-rumble": rumble = false; forwarded.Add(arg); break;
                case "--cdda-volume": cddaVolume = double.Parse(ValidateFloatRange(RequireValue(args, ref i, arg), arg, 0.0, 1.0), CultureInfo.InvariantCulture); forwarded.Add(arg); forwarded.Add(cddaVolume.Value.ToString("0.###", CultureInfo.InvariantCulture)); break;
                case "--pad1-type": pad1Type = ForwardAllowed(forwarded, args, ref i, arg, "none", "digital", "analogDualStick"); break;
                case "--pad2-type": pad2Type = ForwardAllowed(forwarded, args, ref i, arg, "none", "digital", "analogDualStick"); break;
                case "--fullscreen": fullscreen = true; forwarded.Add(arg); break;
                case "--window": fullscreen = false; forwarded.Add(arg); break;
                case "--overscan": overscan = RequireValue(args, ref i, arg); forwarded.Add(arg); forwarded.Add(overscan); break;
                case "--audio-driver": audioDriver = ForwardAllowed(forwarded, args, ref i, arg, "auto", "sdl3", "null"); break;
                case "--promote-profile":
                    promoteProfile = RequirePath(args, ref i, arg);
                    forwarded.Add("--profile");
                    forwarded.Add(promoteProfile);
                    break;
                case "--require-pure-static": requirePureStatic = true; break;
                default: throw new ArgumentException($"Unknown option '{arg}'. Pass --help for usage.");
            }
        }

        if (requirePureStatic)
        {
            if (jitBringup || (tierMode is not null && !string.Equals(tierMode, ReStationExecutionTierModes.StaticAotOnly, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("--require-pure-static conflicts with non-static execution tier or --jit-bringup.");
            if (tierMode is null)
            {
                tierMode = ReStationExecutionTierModes.StaticAotOnly;
                forwarded.Add("--execution-tier");
                forwarded.Add(tierMode);
            }
        }
        if (jitBringup && !forwarded.Contains("--jit-bringup", StringComparer.OrdinalIgnoreCase)) forwarded.Add("--jit-bringup");
        return new LauncherCliOptions(
            rawArgs.ToArray(), forwarded.ToArray(), dataDir, configPath, logDir, saveDir, modulePath, discPath,
            preloadMedia, engineDir, enginesRootDir, reEngineDir, suiteDir, dumpPath, dumpAudio, fixture, reqBackend,
            installProfile, profileJson, tierMode, autoPort, autoToken, trayOnly, dryRun, verify, openSettings,
            doctor, migrate, confirmCleanup, wait, logs, jitBringup, zeroRwx, help, version, autoStartIgnored,
            aspectMode, fastForward, hdPacks, rumble, cddaVolume, pad1Type, pad2Type, fullscreen, overscan, audioDriver, promoteProfile, requirePureStatic);
    }
}
