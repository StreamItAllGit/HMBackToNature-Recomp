#Requires -Version 5.1
# @module: Dev/scripts/stage2_e2e_helpers.ps1
# @purpose: Shared Desktop preflight, Win32 visible-window, loopback automation, PNG/log checks, PS1 .mcr generator, and 4-drive sandbox helpers for run_stage2_sandbox_e2e.ps1.
# @depends-on: System.Drawing, System.Net.Sockets, Foundation/Dev/tools/sandbox_ctl.py
# @exports: Get-ThreadDesktopInfo, Win32VisibleWindow, Show-VisibleWindowOnTop, Send-WindowClose, Get-FreeLoopbackPort, Invoke-LoopbackJson, Wait-AutomationHealth, Wait-TreeControl, Find-TreeNodeRecursive, Quote-WindowsArg, Start-ProcessWithEnv, Resolve-FourDriveSandboxConfig, Resolve-FoundationSandboxRunner, Get-SandboxChildEnv, Test-SandboxHostClean, Assert-ValidPng, New-ManufacturedPs1Memcard

Set-StrictMode -Version Latest

if (-not ("Win32VisibleWindow" -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class Win32VisibleWindow
{
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern IntPtr GetThreadDesktop(uint dwThreadId);
    [DllImport("user32.dll")] public static extern IntPtr GetProcessWindowStation();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetUserObjectInformationW(IntPtr hObj, int nIndex, StringBuilder pvInfo, uint nLength, out uint lpnLengthNeeded);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    public static string ReadDesktopName()
    {
        var sbWinsta = new StringBuilder(256);
        var sbDesk = new StringBuilder(256);
        uint needed;
        string ws = GetUserObjectInformationW(GetProcessWindowStation(), 2, sbWinsta, 512, out needed) ? sbWinsta.ToString() : "UnknownWinSta";
        string dk = GetUserObjectInformationW(GetThreadDesktop(GetCurrentThreadId()), 2, sbDesk, 512, out needed) ? sbDesk.ToString() : "UnknownDesktop";
        return ws + "\\" + dk;
    }

    public static IntPtr FindVisibleTopLevelWindow(int pid, int minWidth, int minHeight)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            uint ownerPid;
            GetWindowThreadProcessId(hWnd, out ownerPid);
            if (ownerPid != (uint)pid || !IsWindowVisible(hWnd)) return true;
            RECT r;
            if (!GetWindowRect(hWnd, out r)) return true;
            if (r.Left <= -10000 || r.Top <= -10000) return true;
            if ((r.Right - r.Left) < minWidth || (r.Bottom - r.Top) < minHeight) return true;
            found = hWnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }
}
"@
}

Add-Type -AssemblyName System.Drawing

function Get-ThreadDesktopInfo {
    $name = [Win32VisibleWindow]::ReadDesktopName()
    $isPhysical = ($name -match '\\Default$')
    return [ordered]@{ desktopName = $name; isPhysicalMonitorDesktop = $isPhysical }
}

function Show-VisibleWindowOnTop([System.Diagnostics.Process]$Proc, [int]$MinWidth = 500, [int]$MinHeight = 300, [int]$WaitSeconds = 20) {
    $hwnd = [IntPtr]::Zero
    for ($i = 0; $i -lt ([Math]::Max(1, $WaitSeconds * 10)); $i++) {
        if ($Proc.HasExited) { throw "Process ($($Proc.Id)) exited ($($Proc.ExitCode)) before visible >= ${MinWidth}x${MinHeight} window appeared." }
        $hwnd = [Win32VisibleWindow]::FindVisibleTopLevelWindow($Proc.Id, $MinWidth, $MinHeight)
        if ($hwnd -ne [IntPtr]::Zero) { break }
        Start-Sleep -Milliseconds 100
    }
    if ($hwnd -eq [IntPtr]::Zero) { throw "No visible on-screen window (>= ${MinWidth}x${MinHeight}) appeared for PID $($Proc.Id) within ${WaitSeconds}s." }
    [void][Win32VisibleWindow]::ShowWindow($hwnd, 9)
    [void][Win32VisibleWindow]::SetWindowPos($hwnd, [IntPtr](-1), 0, 0, 0, 0, 0x0043)
    [void][Win32VisibleWindow]::SetForegroundWindow($hwnd)
    return $hwnd
}

function Send-WindowClose([IntPtr]$Hwnd) {
    if ($Hwnd -ne [IntPtr]::Zero) { [void][Win32VisibleWindow]::PostMessage($Hwnd, [uint32]0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }
}

function Get-ChildProcessByParentPid([int]$ParentPid, [string]$NameMatch = "reSlate", [int]$WaitSeconds = 20) {
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    while ((Get-Date) -lt $deadline) {
        $rows = @(Get-CimInstance Win32_Process -Filter "ParentProcessId = $ParentPid" -ErrorAction SilentlyContinue)
        foreach ($r in $rows) {
            if ([string]::IsNullOrWhiteSpace($NameMatch) -or ($r.Name -match [regex]::Escape($NameMatch))) {
                try { return [System.Diagnostics.Process]::GetProcessById([int]$r.ProcessId) } catch { }
            }
        }
        Start-Sleep -Milliseconds 150
    }
    throw "Child process matching '$NameMatch' of PID $ParentPid did not appear within ${WaitSeconds}s."
}

function Get-FreeLoopbackPort {
    $l = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
    $l.Start(); $port = ([System.Net.IPEndPoint]$l.LocalEndpoint).Port; $l.Stop(); return $port
}

function Invoke-LoopbackJson([int]$Port, [string]$Token, [string]$Method, [string]$Route, $Body = $null) {
    $headers = @{ Authorization = "Bearer $Token" }; $uri = "http://127.0.0.1:$Port$Route"
    if ($null -eq $Body) { return Invoke-RestMethod -Uri $uri -Method $Method -Headers $headers -TimeoutSec 10 }
    return Invoke-RestMethod -Uri $uri -Method $Method -Headers $headers -ContentType "application/json" -Body ($Body | ConvertTo-Json -Compress) -TimeoutSec 10
}

function Wait-AutomationHealth([System.Diagnostics.Process]$Proc, [int]$Port, [string]$Token, [int]$WaitSeconds = 30) {
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($Proc.HasExited) { throw "Automation process exited ($($Proc.ExitCode)) before health passed on port $Port." }
        try { $h = Invoke-LoopbackJson -Port $Port -Token $Token -Method "GET" -Route "/v1/health"; if ($h.isPassed) { return $h } } catch { $null = $_ }
        Start-Sleep -Milliseconds 150
    }
    throw "Automation loopback failed to become healthy on 127.0.0.1:$Port within ${WaitSeconds}s."
}

function Find-TreeNodeRecursive($Node, [string]$ControlId) {
    if ($null -eq $Node) { return $null }
    if ($Node.id -eq $ControlId) { return $Node }
    if ($null -ne $Node.children) {
        foreach ($child in $Node.children) { $hit = Find-TreeNodeRecursive -Node $child -ControlId $ControlId; if ($null -ne $hit) { return $hit } }
    }
    return $null
}

function Wait-TreeControl([int]$Port, [string]$Token, [string]$ControlId, [int]$TimeoutMs = 20000) {
    $deadline = (Get-Date).AddMilliseconds($TimeoutMs)
    while ((Get-Date) -lt $deadline) {
        $tree = Invoke-LoopbackJson -Port $Port -Token $Token -Method "GET" -Route "/v1/tree"
        $hit = Find-TreeNodeRecursive -Node $tree.data -ControlId $ControlId
        if ($null -ne $hit -and $hit.isVisible) { return $hit }
        Start-Sleep -Milliseconds 100
    }
    throw "Control '$ControlId' did not become visible in /v1/tree within ${TimeoutMs}ms."
}

function Quote-WindowsArg([string]$Arg) {
    if ($null -eq $Arg -or $Arg.Length -eq 0) { return '""' }
    if ($Arg -notmatch '[\s"]') { return $Arg }
    return '"' + (($Arg -replace '(\\*)"', '$1$1\"') -replace '(\\+)$', '$1$1') + '"'
}

function Start-ProcessWithEnv([string]$FilePath, [string[]]$ArgumentList = @(), [hashtable]$EnvOverrides = @{}, [string]$WorkingDirectory = "", [switch]$ClearExistingEnv) {
    $psi = [System.Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = $FilePath
    $psi.Arguments = (($ArgumentList | ForEach-Object { Quote-WindowsArg $_ }) -join " ")
    if (-not [string]::IsNullOrWhiteSpace($WorkingDirectory)) { $psi.WorkingDirectory = $WorkingDirectory }
    $psi.UseShellExecute = $false; $psi.CreateNoWindow = $false
    if ($ClearExistingEnv) { $psi.EnvironmentVariables.Clear() }
    foreach ($kv in $EnvOverrides.GetEnumerator()) {
        if ($null -eq $kv.Value) { if ($psi.EnvironmentVariables.ContainsKey($kv.Key)) { $psi.EnvironmentVariables.Remove($kv.Key) } }
        else { $psi.EnvironmentVariables[$kv.Key] = [string]$kv.Value }
    }
    return [System.Diagnostics.Process]::Start($psi)
}

function Read-EnvKeyMap([string]$FilePath) {
    $map = @{}
    if (-not (Test-Path -LiteralPath $FilePath)) { return $map }
    foreach ($raw in [System.IO.File]::ReadAllLines($FilePath)) {
        $line = $raw.Trim(); if ($line.Length -eq 0 -or $line.StartsWith("#") -or (-not $line.Contains("="))) { continue }
        if ($line.StartsWith("export ")) { $line = $line.Substring(7).TrimStart() }
        $idx = $line.IndexOf("="); $k = $line.Substring(0, $idx).Trim(); $v = $line.Substring($idx + 1).Trim().Trim('"', "'")
        if ($k.Length -gt 0 -and $v.Length -gt 0) { $map[$k] = $v }
    }
    return $map
}

function Resolve-FourDriveSandboxConfig([string]$DevDir, [bool]$EnforceAllFour) {
    $merged = Read-EnvKeyMap (Join-Path $env:USERPROFILE ".gemini\.secrets\.env")
    foreach ($kv in (Read-EnvKeyMap (Join-Path $DevDir ".env")).GetEnumerator()) { $merged[$kv.Key] = $kv.Value }
    $roles = @("SANDBOX_C_DRIVE", "SANDBOX_D_DRIVE", "SANDBOX_REMOVABLE_DRIVE", "SANDBOX_DISC_DRIVE")
    foreach ($role in $roles) { $p = [Environment]::GetEnvironmentVariable($role); if (-not [string]::IsNullOrWhiteSpace($p)) { $merged[$role] = $p.Trim() } }
    $missing = @($roles | Where-Object { -not $merged.ContainsKey($_) -or [string]::IsNullOrWhiteSpace($merged[$_]) })
    if ($EnforceAllFour -and $missing.Count -gt 0) { throw "Stage 2 4-Drive Sandbox missing: $($missing -join ', ')." }
    return $merged
}

function Resolve-FoundationSandboxRunner([string]$RepoRoot) {
    $cands = @(
        $env:FOUNDATION_SANDBOX_RUNNER,
        (Join-Path $RepoRoot "Dev\lib\Foundation\tools\run_sandbox_e2e.py"),
        (Join-Path (Split-Path -Parent $RepoRoot) "Foundation\Dev\tools\run_sandbox_e2e.py")
    )
    return ($cands | Where-Object { -not [string]::IsNullOrWhiteSpace($_) -and (Test-Path -LiteralPath $_) } | Select-Object -First 1)
}

function Get-SandboxChildEnv([string]$ToolsDir) {
    $pyCode = @'
import argparse, json, sys
sys.path.insert(0, sys.argv[1])
from sandbox_ctl import resolve_sandbox_config, init_sandbox
from run_sandbox_e2e import build_sandbox_child_env
cfg = resolve_sandbox_config(argparse.Namespace())
init_sandbox(cfg, skip_subst=False)
print(json.dumps({"dDrive": cfg["drives"]["SANDBOX_D_DRIVE"], "cDrive": cfg["drives"]["SANDBOX_C_DRIVE"], "env": build_sandbox_child_env(cfg)}))
'@
    $raw = ($pyCode | & python - $ToolsDir)
    if ($LASTEXITCODE -ne 0) { throw "Failed initializing 4-drive sandbox env ($LASTEXITCODE)" }
    return ($raw | ConvertFrom-Json)
}

function Test-SandboxHostClean([string]$ToolsDir, [string]$SnapshotName) {
    $diffJson = (& python -c "import argparse, json, sys; sys.path.insert(0, sys.argv[1]); from sandbox_ctl import resolve_sandbox_config, diff_host_snapshots; print(json.dumps(diff_host_snapshots(resolve_sandbox_config(argparse.Namespace()), name=sys.argv[2])))" $ToolsDir $SnapshotName)
    if ($LASTEXITCODE -ne 0) { return $false }
    $diff = $diffJson | ConvertFrom-Json
    $regCount = @($diff.addedRegistryEntries).Count + @($diff.removedRegistryEntries).Count + @($diff.modifiedRegistryEntries).Count
    $realFiles = @((@($diff.addedFiles) + @($diff.removedFiles) + @($diff.modifiedFiles)) | Where-Object { $_ -and $_ -notmatch '^[CD]:\\Programs\\\.tmp\.driveupload(?:\\|$)' })
    return ($regCount -eq 0 -and $realFiles.Count -eq 0)
}

function Assert-ValidPng([string]$Path, [int]$MinBytes = 4096) {
    if (-not (Test-Path -LiteralPath $Path)) { throw "Expected PNG screenshot missing at $Path" }
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt $MinBytes -or $bytes[0] -ne 0x89 -or $bytes[1] -ne 0x50 -or $bytes[2] -ne 0x4E -or $bytes[3] -ne 0x47) {
        throw "Invalid PNG file at $Path ($($bytes.Length) bytes)"
    }
    $bmp = [System.Drawing.Bitmap]::new($Path)
    try {
        if ($bmp.Width -lt 400 -or $bmp.Height -lt 300) { throw "PNG dimensions too small ($($bmp.Width)x$($bmp.Height)) at $Path" }
        $colors = [System.Collections.Generic.HashSet[int]]::new(); $nonBlack = 0
        for ($gy = 0; $gy -lt 16; $gy++) {
            $py = [int](($gy + 0.5) * $bmp.Height / 16.0)
            for ($gx = 0; $gx -lt 16; $gx++) {
                $px = [int](($gx + 0.5) * $bmp.Width / 16.0)
                $c = $bmp.GetPixel($px, $py); [void]$colors.Add($c.ToArgb())
                if ($c.R -gt 8 -or $c.G -gt 8 -or $c.B -gt 8) { $nonBlack++ }
            }
        }
        if ($colors.Count -lt 3 -or $nonBlack -lt 4) {
            throw "PNG '$Path' appears blank/uniform (distinctColors=$($colors.Count), nonBlackSamples=$nonBlack)."
        }
    } finally { $bmp.Dispose() }
}

$script:SpawnDockHelpers = @(
    (Join-Path (Split-Path -Parent $PSScriptRoot) "lib\Foundation\tools\SpawnDockSandboxHelpers.ps1"),
    (Join-Path (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))) "Foundation\Dev\tools\SpawnDockSandboxHelpers.ps1"),
    "D:\Projects\Personal\Foundation\Dev\tools\SpawnDockSandboxHelpers.ps1"
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if ($script:SpawnDockHelpers) {
    . $script:SpawnDockHelpers
}

function Start-SpawnDockSandboxedProcess {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$ArgumentList = @(),
        [hashtable]$EnvOverrides = @{},
        [string]$WorkingDirectory = "",
        [string]$Label = "Stage2-App"
    )
    if ([string]::IsNullOrWhiteSpace($WorkingDirectory)) { $WorkingDirectory = Split-Path -Parent $FilePath }
    $conn = if (Get-Command Get-SpawnDockConnection -ErrorAction SilentlyContinue) { Get-SpawnDockConnection } else { $null }
    if ($null -ne $conn) {
        $sdEnv = @{}
        foreach ($kv in $EnvOverrides.GetEnumerator()) {
            if ($null -ne $kv.Value) { $sdEnv[[string]$kv.Key] = [string]$kv.Value }
            else { $sdEnv[[string]$kv.Key] = "" }
        }
        $body = @{
            target = $FilePath; args = $ArgumentList; cwd = $WorkingDirectory; label = $Label; windowMode = "nofocus"; env = $sdEnv
        } | ConvertTo-Json -Depth 4
        $res = Invoke-RestMethod -Method Post -Uri "http://127.0.0.1:$($conn.Port)/api/spawn" `
            -Headers @{ Authorization = "Bearer $($conn.Token)" } -ContentType "application/json; charset=utf-8" -Body $body -TimeoutSec 10
        $handle = @{ Mode = "spawndock"; Port = $conn.Port; Token = $conn.Token; SpawnId = [string]$res.process.spawnId; Pid = [int]$res.process.pid }
        $procObj = $null
        try { $procObj = [System.Diagnostics.Process]::GetProcessById([int]$res.process.pid) } catch {}
        return @{ Handle = $handle; Process = $procObj }
    }
    $proc = Start-ProcessWithEnv -FilePath $FilePath -ArgumentList $ArgumentList -EnvOverrides $EnvOverrides -WorkingDirectory $WorkingDirectory -ClearExistingEnv
    return @{ Handle = @{ Mode = "process_visible"; Process = $proc; Pid = $proc.Id }; Process = $proc }
}

function Wait-SpawnDockSandboxedExit {
    param([hashtable]$Handle, [System.Diagnostics.Process]$Proc, [int]$TimeoutMs = 15000)
    if ($Handle -and $Handle.Mode -eq "spawndock" -and $Handle.SpawnId) {
        $sec = [Math]::Max(1, [int][Math]::Ceiling($TimeoutMs / 1000.0))
        $res = Invoke-RestMethod -Method Get -Uri "http://127.0.0.1:$($Handle.Port)/api/wait?id=$([uri]::EscapeDataString($Handle.SpawnId))&timeout=$sec" `
            -Headers @{ Authorization = "Bearer $($Handle.Token)" } -TimeoutSec ($sec + 5)
        if (-not $res.finished) { return @{ Exited = $false; ExitCode = -1 } }
        return @{ Exited = $true; ExitCode = [int]$res.exitCode }
    }
    if ($null -eq $Proc) { return @{ Exited = $true; ExitCode = 0 } }
    if (-not $Proc.WaitForExit($TimeoutMs)) { return @{ Exited = $false; ExitCode = -1 } }
    return @{ Exited = $true; ExitCode = [int]$Proc.ExitCode }
}

function New-ManufacturedPs1Memcard([string]$DestinationPath, [string]$ProductSaveName = "BASLUS-01115FM00") {
    New-Item -ItemType Directory -Force (Split-Path -Parent $DestinationPath) | Out-Null
    $buf = New-Object byte[] 131072
    $buf[0] = 0x4D; $buf[1] = 0x43; $buf[0x7F] = 0x0E
    $dirOff = 128
    $buf[$dirOff] = 0x51; $buf[$dirOff + 5] = 0x20; $buf[$dirOff + 8] = 0xFF; $buf[$dirOff + 9] = 0xFF
    $nameBytes = [System.Text.Encoding]::ASCII.GetBytes($ProductSaveName)
    $copyLen = [Math]::Min(20, $nameBytes.Length)
    [Array]::Copy($nameBytes, 0, $buf, $dirOff + 10, $copyLen)
    $xor = 0; for ($i = 0; $i -lt 127; $i++) { $xor = $xor -bxor $buf[$dirOff + $i] }; $buf[$dirOff + 127] = [byte]$xor
    for ($slot = 2; $slot -le 15; $slot++) {
        $off = $slot * 128; $buf[$off] = 0xA0; $buf[$off + 8] = 0xFF; $buf[$off + 9] = 0xFF
        $x = 0; for ($i = 0; $i -lt 127; $i++) { $x = $x -bxor $buf[$off + $i] }; $buf[$off + 127] = [byte]$x
    }
    $blkOff = 8192; $buf[$blkOff] = 0x53; $buf[$blkOff + 1] = 0x43; $buf[$blkOff + 2] = 0x11; $buf[$blkOff + 3] = 0x01
    [System.IO.File]::WriteAllBytes($DestinationPath, $buf)
}
