// @module: HMBackToNatureRecomp.Installer.InstallerTrampolineHelper
// @purpose: Manages synchronous uninstall containment checks and %TEMP%\hmbtn-uninst-<guid> self-delete trampoline lifecycle.
// @depends-on: System, System.Diagnostics, System.IO, System.Linq, System.Reflection, Foundation.Installer
// @exports: InstallerTrampolineHelper

using System.Diagnostics;
using System.Reflection;
using Foundation.Installer;

namespace HMBackToNatureRecomp.Installer;

internal static class InstallerTrampolineHelper
{
    internal const string TrampolineDirPrefix = "hmbtn-uninst-";

    private static readonly string[] SkipTrampolineFlags =
    [
        "--help", "-h", "/?", "help", "--version", "-v", "--verify", "--dry-run", "--visible-test"
    ];

    private static readonly char[] ForbiddenShellChars = ['"', '&', '|', '<', '>', '^', '\r', '\n'];

    internal static string[] StripTrampolineArgs(string[]? args, out int? waitPid) =>
        InstallerArgsAndContainment.StripTrampolineArgs(args, out waitPid);

    internal static string[] SanitizeArgs(string[]? args) =>
        InstallerArgsAndContainment.SanitizeArgs(args);

    internal static string ValidateContainmentSync(
        InstallerAppDescriptor descriptor, IReadOnlyList<string> cleanArgs, Assembly payloadAssembly, string? inferredInstallDir = null) =>
        InstallerArgsAndContainment.ValidateContainmentSync(descriptor, cleanArgs, payloadAssembly, inferredInstallDir);

    internal static bool IsRunningInsideTrampolineTemp(string? processPath)
    {
        if (string.IsNullOrWhiteSpace(processPath)) return false;
        string? dir = Path.GetDirectoryName(Path.GetFullPath(processPath));
        string tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(dir)) return false;
        return dir.StartsWith(tempRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
               Path.GetFileName(dir).StartsWith(TrampolineDirPrefix, StringComparison.OrdinalIgnoreCase);
    }

    internal static string? ResolveInstalledRootFromProcess(string? processPath)
    {
        if (string.IsNullOrWhiteSpace(processPath)) return null;
        string? exeDir = Path.GetDirectoryName(Path.GetFullPath(processPath));
        if (string.IsNullOrWhiteSpace(exeDir)) return null;
        return string.Equals(Path.GetFileName(exeDir), "app", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(exeDir)
            : exeDir;
    }

    internal static bool TryHandleInPlaceUninstallTrampoline(
        InstallerAppDescriptor descriptor, string[] cleanArgs, Assembly payloadAssembly, out int syncResultCode)
    {
        syncResultCode = 0;
        string? processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath) ||
            !string.Equals(Path.GetFileName(processPath), descriptor.UninstallerExeName, StringComparison.OrdinalIgnoreCase) ||
            IsRunningInsideTrampolineTemp(processPath) ||
            cleanArgs.Any(a => SkipTrampolineFlags.Contains(a.Trim(), StringComparer.OrdinalIgnoreCase)) ||
            InstallerArgsAndContainment.HasUnknownOrMalformedFlags(cleanArgs))
        {
            return false;
        }

        string? inferredInstall = ResolveInstalledRootFromProcess(processPath);
        string resolvedTarget;
        try
        {
            resolvedTarget = ValidateContainmentSync(descriptor, cleanArgs, payloadAssembly, inferredInstall);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"Setup argument error: {ex.Message}");
            syncResultCode = 2;
            return true;
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            syncResultCode = 3;
            return true;
        }

        string tempDir = Path.Combine(Path.GetTempPath(), $"{TrampolineDirPrefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string tempExe = Path.Combine(tempDir, descriptor.UninstallerExeName);
        File.Copy(processPath!, tempExe, overwrite: true);
        CopySidecarRuntimeFiles(Path.GetDirectoryName(processPath)!, tempDir);

        var psi = new ProcessStartInfo
        {
            FileName = tempExe,
            WorkingDirectory = tempDir,
            UseShellExecute = false,
            CreateNoWindow = InstallerArgsAndContainment.HasCliFlag(cleanArgs, "--silent") ||
                             InstallerArgsAndContainment.HasCliFlag(cleanArgs, "--quiet") ||
                             InstallerArgsAndContainment.HasCliFlag(cleanArgs, "--headless")
        };
        psi.ArgumentList.Add("--trampoline-wait-pid");
        psi.ArgumentList.Add(Environment.ProcessId.ToString());
        if (!InstallerArgsAndContainment.HasCliFlag(cleanArgs, "--uninstall")) psi.ArgumentList.Add("--uninstall");
        foreach (string arg in cleanArgs) psi.ArgumentList.Add(arg);
        if (InstallerArgsAndContainment.ReadCliValue(cleanArgs, "--install-dir") is null &&
            InstallerArgsAndContainment.ReadCliValue(cleanArgs, "--target-dir") is null && cleanArgs.Length > 0)
        {
            psi.ArgumentList.Add("--install-dir");
            psi.ArgumentList.Add(resolvedTarget);
        }

        _ = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch uninstaller trampoline process.");
        syncResultCode = 0;
        return true;
    }

    internal static void WaitForParentExit(int? waitPid)
    {
        if (waitPid is null or <= 0) return;
        try { using var parent = Process.GetProcessById(waitPid.Value); _ = parent.WaitForExit(15000); }
        catch (ArgumentException ex) { Trace.WriteLine($"[INFO] [UNINSTALL] Parent PID {waitPid} already exited: {ex.Message}"); }
        catch (InvalidOperationException ex) { Trace.WriteLine($"[WARN] [UNINSTALL] Parent PID {waitPid} wait skipped: {ex.Message}"); }
    }

    internal static ProcessStartInfo? BuildSelfDeleteStartInfo(string? processPath = null)
    {
        string? exe = processPath ?? Environment.ProcessPath;
        if (!IsRunningInsideTrampolineTemp(exe)) return null;
        string tempDir = Path.GetDirectoryName(Path.GetFullPath(exe!))!;
        if (tempDir.IndexOfAny(ForbiddenShellChars) >= 0)
            throw new InvalidOperationException($"Unsafe characters in trampoline temp path '{tempDir}'.");

        string cmd = $"for /L %i in (1,1,20) do (rmdir /s /q \"{tempDir}\" >nul 2>&1 & if not exist \"{tempDir}\" (exit 0) else (ping -n 2 127.0.0.1 >nul))";
        return new ProcessStartInfo("cmd.exe")
        {
            Arguments = $"/s /c \"{cmd}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath()
        };
    }

    internal static void ScheduleSelfDeleteIfInTrampolineTemp(string? processPath = null)
    {
        if (BuildSelfDeleteStartInfo(processPath) is { } psi) _ = Process.Start(psi);
    }

    private static void CopySidecarRuntimeFiles(string srcDir, string dstDir)
    {
        foreach (string file in Directory.EnumerateFiles(srcDir))
        {
            string ext = Path.GetExtension(file);
            if (ext.Equals(".dll", StringComparison.OrdinalIgnoreCase) || ext.Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(file, Path.Combine(dstDir, Path.GetFileName(file)), overwrite: true);
            }
        }
    }
}
