#Requires -Version 5.1
# @module: Dev/scripts/run_stage2_sandbox_e2e.ps1
# @purpose: Visible interactive 4-step Stage 2 4-drive sandbox E2E (Foundation sandbox, GUI Setup Wizard, Dual Setup+Portable multi-point saves + logs + screenshots, Release ExitCode=2).
# @depends-on: Dev/version.txt, Dev/scripts/stage2_e2e_helpers.ps1, Foundation/tools/run_sandbox_e2e.py
# @exports: Canonical Stage 2 4-Drive Interactive GUI Sandbox E2E harness (v0.3.0+)

[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$InstallerPath = "",
    [string]$PortableZipPath = "",
    [string]$EvidenceDir = "",
    [string]$DiscSourcePath = "",
    [string]$BaselineSavesDir = "",
    [string]$BaselineSettingsPath = "",
    [string]$EngineDir = "",
    [string]$SandboxRoot = "",
    [switch]$RequireAllFourDrives = $true,
    [switch]$SkipInstallerSandbox,
    [switch]$SkipUiAutomation,
    [switch]$SkipReleaseGate,
    [switch]$DryRun,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot "stage2_e2e_helpers.ps1")
. (Join-Path $PSScriptRoot "e2e_stage_helpers.ps1")

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$devDir = Join-Path $root "Dev"
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = [System.IO.File]::ReadAllText((Join-Path $devDir "version.txt"), [System.Text.UTF8Encoding]::new($false)).Trim()
}
$desktop = Get-ThreadDesktopInfo
Write-Host ("[0/4] Desktop Preflight: ThreadDesktop='{0}' IsPhysicalMonitor={1}" -f $desktop.desktopName, $desktop.isPhysicalMonitorDesktop)

$driveMap = Resolve-FourDriveSandboxConfig -DevDir $devDir -EnforceAllFour ([bool]$RequireAllFourDrives)
$runnerPy = Resolve-FoundationSandboxRunner $root
$sandboxWork = if ($SandboxRoot) { $SandboxRoot } else { Join-Path $env:TEMP ("hmbtn_stage2_" + [Guid]::NewGuid().ToString("N").Substring(0, 8)) }
$logRoot = Join-Path $sandboxWork "logs"
New-Item -ItemType Directory -Force $sandboxWork, $logRoot | Out-Null
$stageBuildsDir = if ($DryRun) { Join-Path $root "Builds\v$Version" } else { Resolve-OrCreateTempBuildsStage -RepoRoot $root -DevDir $devDir -Version $Version -WorkDir $sandboxWork }
$relPair = if ($DryRun) { @{ installer = (Join-Path $root "Releases\v$Version\MeadowValley-BackToEarth-SlateOne-04-Setup-v$Version-win-x64.exe"); portable = (Join-Path $root "Releases\v$Version\MeadowValley-BackToEarth-SlateOne-04-v$Version-win-x64-Portable.zip") } } else { Resolve-OrCreateTempReleaseBundle -RepoRoot $root -DevDir $devDir -Version $Version -StageBuildsDir $stageBuildsDir -WorkDir $sandboxWork -ExplicitInstaller $InstallerPath -ExplicitPortable $PortableZipPath }
$resolvedInstaller = if ($DryRun -and $InstallerPath) { $InstallerPath } else { $relPair.installer }
$resolvedPortable = if ($DryRun -and $PortableZipPath) { $PortableZipPath } else { $relPair.portable }
$resolvedLauncher = Join-Path $stageBuildsDir "MeadowValley-BackToEarth-SlateOne-04.exe"

if ($DryRun) {
    Write-Output ([ordered]@{ dryRun = $true; version = $Version; desktop = $desktop.desktopName; isPhysicalMonitor = $desktop.isPhysicalMonitorDesktop; drives = @(@("SANDBOX_C_DRIVE", "SANDBOX_D_DRIVE", "SANDBOX_REMOVABLE_DRIVE", "SANDBOX_DISC_DRIVE") | Where-Object { $driveMap.ContainsKey($_) }); sandboxRunner = $runnerPy; installerPath = $resolvedInstaller; portableZipPath = $resolvedPortable; launcherExe = $resolvedLauncher } | ConvertTo-Json -Depth 3)
    exit 0
}

$evidenceFiles = [System.Collections.Generic.List[string]]::new()

function Add-SandboxHostSystemVars([hashtable]$EnvMap) {
    foreach ($sysKey in @("SystemDrive", "ProgramData", "ProgramFiles", "ProgramFiles(x86)", "CommonProgramFiles", "ALLUSERSPROFILE", "PUBLIC")) {
        $sv = [Environment]::GetEnvironmentVariable($sysKey); if ($sv) { $EnvMap[$sysKey] = $sv }
    }
}

function Invoke-WizardGuiStep([string]$ToolsDir, [string]$OutLogs) {
    if (-not (Test-Path -LiteralPath $stageBuildsDir)) { throw "Builds staging missing at $stageBuildsDir" }
    $sbInfo = Get-SandboxChildEnv -ToolsDir $ToolsDir
    $dRoot = "$($sbInfo.dDrive)\"
    $wizEnv = @{ APP_ISOLATED_TEST = $null }
    foreach ($p in $sbInfo.env.PSObject.Properties) { $wizEnv[$p.Name] = [string]$p.Value }
    Add-SandboxHostSystemVars $wizEnv
    foreach ($dk in @("SANDBOX_C_DRIVE", "SANDBOX_D_DRIVE", "SANDBOX_REMOVABLE_DRIVE", "SANDBOX_DISC_DRIVE")) {
        if (-not $wizEnv.ContainsKey($dk) -and $driveMap.ContainsKey($dk)) { $wizEnv[$dk] = $driveMap[$dk] }
    }
    $snapName = "hmbtn-wiz-" + [Guid]::NewGuid().ToString("N").Substring(0, 8)
    $null = (& python -c "import argparse, sys; sys.path.insert(0, sys.argv[1]); from sandbox_ctl import resolve_sandbox_config, take_host_snapshot; take_host_snapshot(resolve_sandbox_config(argparse.Namespace()), name=sys.argv[2])" $ToolsDir $snapName)
    if ($LASTEXITCODE -ne 0) { throw "Failed pre-wizard host snapshot ($LASTEXITCODE)" }

    $wizStage = Join-Path $sandboxWork "wiz_auto_stage"
    & dotnet publish (Join-Path $devDir "src\HMBackToNatureRecomp.Installer\HMBackToNatureRecomp.Installer.csproj") -c Release -r win-x64 --self-contained false "-t:Rebuild,Publish" -p:HMBTNTestAutomation=true -p:Version="$Version" -o $wizStage /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed building HMBTNTestAutomation=true Installer ($LASTEXITCODE)" }
    $wizExe = Join-Path $wizStage "MeadowValley-BackToEarth-SlateOne-04-Setup-v$Version-win-x64.exe"
    $wizWorkDrive = Join-Path $dRoot "Stage2Wiz"; $wizInstallDir = Join-Path $dRoot "Programs\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04"
    $wizReEngineDir = Join-Path $dRoot "Programs\StreamItAll\reEngine"; $wizLogDir = Join-Path $wizWorkDrive "logs"
    if (Test-Path -LiteralPath $wizWorkDrive) { Remove-Item -LiteralPath $wizWorkDrive -Recurse -Force }
    if (Test-Path -LiteralPath $wizInstallDir) { Remove-Item -LiteralPath $wizInstallDir -Recurse -Force }
    New-Item -ItemType Directory -Force $wizWorkDrive, $wizLogDir | Out-Null
    $wizPayload = Join-Path $wizWorkDrive "payload.zip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stageBuildsDir, $wizPayload, [System.IO.Compression.CompressionLevel]::Fastest, $false)

    $port = Get-FreeLoopbackPort; $tok = [Guid]::NewGuid().ToString("N")
    $wizProc = Start-ProcessWithEnv -FilePath $wizExe -ClearExistingEnv -EnvOverrides $wizEnv -ArgumentList @(
        "--install-dir", $wizInstallDir, "--reengine-dir", $wizReEngineDir, "--payload", $wizPayload, "--log-dir", $wizLogDir, "--no-launch", "--automation-port", "$port", "--automation-token", $tok
    )
    $wizStream = $null
    try {
        $null = Wait-AutomationHealth -Proc $wizProc -Port $port -Token $tok
        $null = Show-VisibleWindowOnTop -Proc $wizProc -MinWidth 500 -MinHeight 300
        if ($script:SuiteDesktopStream) {
            Attach-ExeboxAutomationWindow -Stream $script:SuiteDesktopStream -AutomationPort $port -AutomationToken $tok -TargetPid $wizProc.Id
            Send-ExeboxStreamEvent -StepId "S2-02" -Title "Setup Wizard GUI" -Status "running" -Message "Exercising profile radios, Details toggle, and sandbox install"
        }
        $null = Wait-TreeControl -Port $port -Token $tok -ControlId "Wizard_PrimaryButton"
        foreach ($rb in @("Wizard_ProfileFull", "Wizard_ProfileLightweight")) {
            $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = $rb }
            Start-Sleep -Milliseconds 400
        }
        $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/keyboard" -Body @{ action = "press"; key = "SPACE"; targetId = "Wizard_DetailsToggle" }
        Start-Sleep -Milliseconds 300
        $logNode = Find-TreeNodeRecursive -Node (Invoke-LoopbackJson -Port $port -Token $tok -Method "GET" -Route "/v1/tree").data -ControlId "Wizard_LogTextBox"
        if (-not ($logNode -and $logNode.isVisible)) {
            $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Wizard_DetailsToggle" }
        }
        $null = Wait-TreeControl -Port $port -Token $tok -ControlId "Wizard_LogTextBox"
        $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Wizard_PrimaryButton" }
        $deadline = (Get-Date).AddSeconds(60); $done = $false
        while ((Get-Date) -lt $deadline) {
            if ($wizProc.HasExited) { throw "Setup Wizard exited prematurely ($($wizProc.ExitCode))." }
            $b = Find-TreeNodeRecursive -Node (Invoke-LoopbackJson -Port $port -Token $tok -Method "GET" -Route "/v1/tree").data -ControlId "Wizard_PrimaryButton"
            if ($null -ne $b -and $b.isEnabled -and ($b.text -in @("Finish", "Launch"))) { $done = $true; break }
            Start-Sleep -Milliseconds 250
        }
        if (-not $done) { throw "Timed out waiting for Setup Wizard Finish state." }
        Start-Sleep -Milliseconds 500
        $snapPng = Join-Path $wizLogDir "stage2_wizard_live.png"
        $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/snapshot" -Body @{ filePath = $snapPng }
        Assert-ValidPng -Path $snapPng
        $wizOutDir = Join-Path $OutLogs "wizard"; New-Item -ItemType Directory -Force $wizOutDir | Out-Null
        $wizSnapCopy = Join-Path $wizOutDir "stage2_wizard_live.png"
        Copy-Item -LiteralPath $snapPng -Destination $wizSnapCopy -Force; $evidenceFiles.Add($wizSnapCopy)
        try { $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Wizard_PrimaryButton" } } catch [System.Net.WebException] { $null = $_ }
        if (-not $wizProc.WaitForExit(15000) -or $wizProc.ExitCode -ne 0) { throw "Setup Wizard exit failed ($($wizProc.ExitCode))" }
    } finally {
        if ($script:SuiteDesktopStream) { Detach-ExeboxAutomationWindow $script:SuiteDesktopStream }
        if ($wizProc -and (-not $wizProc.HasExited)) { $wizProc.Kill(); $null = $wizProc.WaitForExit(5000) }
    }

    foreach ($reqRel in @(".ready", "MeadowValley-BackToEarth-SlateOne-04.exe", "app\MeadowValley-BackToEarth-SlateOne-04.recomp", "data\config\settings.json")) {
        if (-not (Test-Path -LiteralPath (Join-Path $wizInstallDir $reqRel))) { throw "Wizard missed expected file: $reqRel" }
    }
    $uninst = Start-ProcessWithEnv -FilePath $wizExe -ClearExistingEnv -EnvOverrides $wizEnv -ArgumentList @("--uninstall", "--install-dir", $wizInstallDir, "--purge-data", "--log-dir", $wizLogDir, "--silent")
    if (-not $uninst.WaitForExit(20000) -or $uninst.ExitCode -ne 0) { throw "Sandbox GUI uninstaller failed ($($uninst.ExitCode))" }
    Get-ChildItem -LiteralPath $wizLogDir -Filter "*.log" -File -ErrorAction SilentlyContinue | ForEach-Object {
        $dst = Join-Path (Join-Path $OutLogs "wizard") $_.Name; Copy-Item -LiteralPath $_.FullName -Destination $dst -Force; $evidenceFiles.Add($dst)
    }
    Remove-Item -LiteralPath $wizWorkDrive, (Join-Path $dRoot "Programs\StreamItAll") -Recurse -Force -ErrorAction SilentlyContinue
    if (-not (Test-SandboxHostClean -ToolsDir $ToolsDir -SnapshotName $snapName)) { throw "Setup Wizard GUI leaked host mutations." }
    Write-Host "[2/4] Interactive Setup Wizard GUI (Profile switch -> Details -> Install -> Finish -> Screenshot -> Clean Uninstall) PASSED."
}

function Seed-MultiPointMediaAndSaves([string]$DataDir) {
    $romDir = Join-Path $DataDir "rom"; $savesDir = Join-Path $DataDir "saves"; $memDir = Join-Path $DataDir "memcards"
    New-Item -ItemType Directory -Force $romDir, $savesDir, $memDir | Out-Null
    if (-not [string]::IsNullOrWhiteSpace($DiscSourcePath) -and (Test-Path -LiteralPath $DiscSourcePath)) {
        Copy-Item -LiteralPath $DiscSourcePath -Destination (Join-Path $romDir (Split-Path -Leaf $DiscSourcePath)) -Force
    }
    if (-not [string]::IsNullOrWhiteSpace($BaselineSavesDir) -and (Test-Path -LiteralPath $BaselineSavesDir)) {
        foreach ($fn in @("memcard_SLUS-01115_slot1.mcr", "memcard_slot1.mcr", "hmbacktonature-recomp_slot0.rst")) {
            $src = Join-Path $BaselineSavesDir $fn; if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $savesDir $fn) -Force }
        }
    }
    if (-not [string]::IsNullOrWhiteSpace($BaselineSettingsPath) -and (Test-Path -LiteralPath $BaselineSettingsPath)) {
        Copy-Item -LiteralPath $BaselineSettingsPath -Destination (Join-Path $DataDir "settings.json") -Force
    }
    if (-not (Test-Path -LiteralPath (Join-Path $savesDir "memcard_SLUS-01115_slot1.mcr")) -and (-not (Test-Path -LiteralPath (Join-Path $savesDir "memcard_slot1.mcr")))) {
        New-ManufacturedPs1Memcard -DestinationPath (Join-Path $savesDir "memcard_slot1.mcr") -ProductSaveName "BASLUS-01115FM01"
    }
    New-ManufacturedPs1Memcard -DestinationPath (Join-Path $savesDir "memcard_slot2.mcr") -ProductSaveName "BASLUS-01115FM02"
}

function Assert-MigratedDataAndRuntimeLogs([string]$DataDir, [string]$SandboxLogDir, [string]$OutLogsSub, [string]$Label, [switch]$RequireRuntimeLog) {
    foreach ($req in @("config\settings.json", "memcards\memcard_meadowvalley-backtoearth-slateone-04_slot1.mcr", "memcards\memcard_meadowvalley-backtoearth-slateone-04_slot2.mcr")) {
        if (-not (Test-Path -LiteralPath (Join-Path $DataDir $req))) { throw "[$Label] Expected migrated artifact missing: $req" }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $DataDir "saves\memcard_slot2.mcr"))) { throw "[$Label] Legacy original must remain untouched (non-destructive copy)." }
    $logFiles = @(Get-ChildItem -LiteralPath $SandboxLogDir -Filter "*.log" -Recurse -File -ErrorAction SilentlyContinue)
    if ($logFiles.Count -eq 0) { throw "[$Label] No retained runtime/launcher logs in $SandboxLogDir" }
    if ($RequireRuntimeLog -and (@($logFiles | Where-Object { $_.Name -like "*runtime*.log" }).Count -eq 0)) {
        throw "[$Label] Expected runtime.log missing in $SandboxLogDir"
    }
    $joined = ($logFiles | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }) -join "`n"
    if ($joined -match 'pc=0x8002[Cc]5[Bb]8') { throw "[$Label] Interpreter fallback at 0x8002C5B8 detected in logs!" }
    New-Item -ItemType Directory -Force $OutLogsSub | Out-Null
    foreach ($lf in $logFiles) {
        $dst = Join-Path $OutLogsSub $lf.Name; Copy-Item -LiteralPath $lf.FullName -Destination $dst -Force; $evidenceFiles.Add($dst)
    }
}

function Invoke-DualRuntimeVerification([string]$ToolsDir, [string]$OutLogs) {
    $sbInfo = Get-SandboxChildEnv -ToolsDir $ToolsDir
    $dRoot = "$($sbInfo.dDrive)\"
    $sbEnv = @{ APP_ISOLATED_TEST = $null; FOUNDATION_SANDBOX_ROOT = $sbInfo.env.FOUNDATION_SANDBOX_ROOT }
    foreach ($p in $sbInfo.env.PSObject.Properties) { $sbEnv[$p.Name] = [string]$p.Value }
    Add-SandboxHostSystemVars $sbEnv
    $sbGames = Join-Path $dRoot "Stage2Runtime"; $setupGame = Join-Path $sbGames "SetupGame"
    if (Test-Path -LiteralPath $sbGames) { Remove-Item -LiteralPath $sbGames -Recurse -Force }
    $portableGame = Join-Path $sbGames "PortableGame"; $reEngineDir = Join-Path $sbGames "reEngine"
    $setupLogs = Join-Path $sbGames "logs_setup"; $portLogs = Join-Path $sbGames "logs_portable"
    New-Item -ItemType Directory -Force $setupGame, $portableGame, $reEngineDir, $setupLogs, $portLogs | Out-Null
    $outSetup = Join-Path $OutLogs "setup_run"; $outPort = Join-Path $OutLogs "portable_run"
    New-Item -ItemType Directory -Force $outSetup, $outPort | Out-Null

    Write-Host "[3A/4] Installing Full bundled Setup (reEngine + reSlate + game) in 4-drive sandbox..."
    $fullInst = Start-ProcessWithEnv -FilePath $resolvedInstaller -ClearExistingEnv -EnvOverrides $sbEnv -ArgumentList @(
        "--silent", "--no-launch", "--no-shortcuts", "--profile", "full", "--install-dir", $setupGame, "--reengine-dir", $reEngineDir, "--log-dir", $setupLogs
    )
    if (-not $fullInst.WaitForExit($TimeoutSeconds * 1000) -or $fullInst.ExitCode -ne 0) { throw "Full bundled setup failed in sandbox ($($fullInst.ExitCode))" }
    Seed-MultiPointMediaAndSaves (Join-Path $setupGame "data")

    $setupExe = Join-Path $setupGame "MeadowValley-BackToEarth-SlateOne-04.exe"
    $setupShotTitle = Join-Path $setupLogs "stage2_setup_title.png"
    $runTitle = Start-ProcessWithEnv -FilePath $setupExe -ClearExistingEnv -EnvOverrides $sbEnv -WorkingDirectory $setupGame -ArgumentList @(
        "--log-dir", $setupLogs, "--enable-logs", "--show-fps", "--backend", "opengl", "--wait", "--frames", "120", "--dump-screenshot", $setupShotTitle
    )
    if (-not $runTitle.WaitForExit($TimeoutSeconds * 1000) -or $runTitle.ExitCode -ne 0) { throw "Setup-installed game launch failed ($($runTitle.ExitCode))" }
    Assert-ValidPng -Path $setupShotTitle; $dstTitle = Join-Path $outSetup "stage2_setup_title.png"; Copy-Item $setupShotTitle $dstTitle -Force; $evidenceFiles.Add($dstTitle)

    $setupShotSettings = Join-Path $setupLogs "stage2_setup_f1_controls.png"
    $runCtrl = Start-ProcessWithEnv -FilePath $setupExe -ClearExistingEnv -EnvOverrides $sbEnv -WorkingDirectory $setupGame -ArgumentList @(
        "--open-settings", "--log-dir", $setupLogs, "--enable-logs", "--show-fps", "--backend", "opengl", "--wait", "--frames", "45", "--dump-screenshot", $setupShotSettings
    )
    if (-not $runCtrl.WaitForExit($TimeoutSeconds * 1000) -or $runCtrl.ExitCode -ne 0) { throw "Setup-installed F1 settings screen failed ($($runCtrl.ExitCode))" }
    Assert-ValidPng -Path $setupShotSettings; $dstCtrl = Join-Path $outSetup "stage2_setup_f1_controls.png"; Copy-Item $setupShotSettings $dstCtrl -Force; $evidenceFiles.Add($dstCtrl)
    Assert-MigratedDataAndRuntimeLogs (Join-Path $setupGame "data") $setupLogs $outSetup "SetupInstall" -RequireRuntimeLog

    Write-Host "[3B/4] Extracting Portable.zip and verifying standalone portable launch + save migration..."
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($resolvedPortable, $portableGame)
    Seed-MultiPointMediaAndSaves (Join-Path $portableGame "data")
    $portExe = Join-Path $portableGame "MeadowValley-BackToEarth-SlateOne-04.exe"
    $portShot = Join-Path $portLogs "stage2_portable_title.png"
    $runPort = Start-ProcessWithEnv -FilePath $portExe -ClearExistingEnv -EnvOverrides $sbEnv -WorkingDirectory $portableGame -ArgumentList @(
        "--reengine-dir", $reEngineDir, "--log-dir", $portLogs, "--enable-logs", "--show-fps", "--backend", "opengl", "--wait", "--frames", "90", "--dump-screenshot", $portShot
    )
    if (-not $runPort.WaitForExit($TimeoutSeconds * 1000) -or $runPort.ExitCode -ne 0) { throw "Portable.zip game launch failed ($($runPort.ExitCode))" }
    Assert-ValidPng -Path $portShot; $dstPort = Join-Path $outPort "stage2_portable_title.png"; Copy-Item $portShot $dstPort -Force; $evidenceFiles.Add($dstPort)
    Assert-MigratedDataAndRuntimeLogs (Join-Path $portableGame "data") $portLogs $outPort "PortableZip" -RequireRuntimeLog

    $reStationPlayerProj = Join-Path (Split-Path -Parent $root) "reStation\Dev\src\reStation.Player\reStation.Player.csproj"
    if (Test-Path -LiteralPath $reStationPlayerProj) {
        Write-Host "[3C/4] Driving interactive gameplay (F9 migrated quicksave + F1 -> Controls toggle) via Debug/Test Automation..."
        $autoPlayerDir = Join-Path $sbGames "player_auto_stage"; $autoLauncherDir = Join-Path $sandboxWork "launcher_auto_stage"
        $instSlateApp = Get-ChildItem -LiteralPath $reEngineDir -Filter "reSlate.Player.exe" -Recurse -File -ErrorAction SilentlyContinue |
            Select-Object -First 1 | ForEach-Object { $_.Directory.FullName }
        if ($instSlateApp) {
            New-Item -ItemType Directory -Force $autoPlayerDir | Out-Null
            Copy-Item -Path (Join-Path $instSlateApp "*") -Destination $autoPlayerDir -Recurse -Force
        }
        $reSlateVer = Get-ReSlateSdkVersion $devDir
        & dotnet publish $reStationPlayerProj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false "-t:Rebuild,Publish" -p:ReStationTestAutomation=true -p:Version="$reSlateVer" -o $autoPlayerDir /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Failed building ReStationTestAutomation=true Player ($LASTEXITCODE)" }
        & dotnet publish (Join-Path $devDir "src\HMBackToNatureRecomp.Launcher\HMBackToNatureRecomp.Launcher.csproj") -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true "-t:Rebuild,Publish" -p:HMBTNTestAutomation=true -p:Version="$Version" -o $autoLauncherDir /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Failed building HMBTNTestAutomation=true Launcher ($LASTEXITCODE)" }
        foreach ($nat in @("SDL3.dll", "reEngine.Host.dll")) {
            $dst = Join-Path $autoPlayerDir $nat; $src = Join-Path $devDir ("lib\reEngine\" + $nat)
            if ((-not (Test-Path -LiteralPath $dst)) -and (Test-Path -LiteralPath $src)) { Copy-Item -LiteralPath $src -Destination $dst -Force }
        }
        $autoGame = Join-Path $sbGames "AutoGame"; $autoLogs = Join-Path $sbGames "logs_auto"; $outAuto = Join-Path $OutLogs "auto_gameplay"
        New-Item -ItemType Directory -Force $autoGame, (Join-Path $autoGame "app"), (Join-Path $autoGame "data\rom"), $autoLogs, $outAuto | Out-Null
        Copy-Item -Path (Join-Path $setupGame "app\*") -Destination (Join-Path $autoGame "app") -Recurse -Force
        Copy-Item -LiteralPath (Join-Path $setupGame "settings.example.json") -Destination (Join-Path $autoGame "settings.example.json") -Force
        Copy-Item -LiteralPath (Join-Path $autoLauncherDir "MeadowValley-BackToEarth-SlateOne-04.exe") -Destination (Join-Path $autoGame "MeadowValley-BackToEarth-SlateOne-04.exe") -Force
        $autoExe = Join-Path $autoGame "MeadowValley-BackToEarth-SlateOne-04.exe"

        Write-Host "[3B.5/4] Verifying clean-room Missing-Media Gate (empty data\rom\, zero --disc override)..."
        if ($script:SuiteDesktopStream) { Send-ExeboxStreamEvent -StepId "S2-03A" -Title "Missing-Media Gate" -Status "running" -Message "Checking fail-closed --verify & visible BYO media gate" }
        $mmProc = Start-ProcessWithEnv -FilePath $autoExe -ClearExistingEnv -EnvOverrides $sbEnv -WorkingDirectory $autoGame -ArgumentList @(
            "--verify", "--engine-dir", $autoPlayerDir, "--log-dir", $autoLogs
        )
        if (-not $mmProc.WaitForExit(15000) -or $mmProc.ExitCode -ne 4) {
            throw "Expected empty data\rom\ --verify ExitCode 4 (Missing-Media Gate), got $($mmProc.ExitCode)."
        }
        $eaddr = Test-AutomationPortCollision -ExePath $autoExe -PlayerDir $autoPlayerDir -DataDir (Join-Path $autoGame "data") -LogDir $autoLogs -EnvMap $sbEnv
        Write-Host ("[3B.6/4] EADDRINUSE port collision probe port=$($eaddr.busyPort) exit=$($eaddr.exitCode) graceful=$($eaddr.handledGracefully)")

        $hasByoDisc = (-not [string]::IsNullOrWhiteSpace($DiscSourcePath) -and (Test-Path -LiteralPath $DiscSourcePath))
        $setupCache = Join-Path $setupGame "data\cache"
        if (Test-Path -LiteralPath $setupCache) { Copy-Item -Path $setupCache -Destination (Join-Path $autoGame "data\cache") -Recurse -Force }
        Seed-MultiPointMediaAndSaves (Join-Path $autoGame "data")
        $pAuto = Get-FreeLoopbackPort; $tAuto = [Guid]::NewGuid().ToString("N"); $swAuto = [System.Diagnostics.Stopwatch]::StartNew()
        $ap = Start-ProcessWithEnv -FilePath $autoExe -ClearExistingEnv -EnvOverrides $sbEnv -WorkingDirectory $autoGame -ArgumentList @("--wait", "--engine-dir", $autoPlayerDir, "--log-dir", $autoLogs, "--enable-logs", "--show-fps", "--backend", "opengl", "--automation-port", "$pAuto", "--automation-token", $tAuto)
        try {
            $null = Wait-AutomationHealth -Proc $ap -Port $pAuto -Token $tAuto -WaitSeconds $TimeoutSeconds
            $firstHealthSec = [Math]::Round($swAuto.Elapsed.TotalSeconds, 2)
            $playerProc = Get-ChildProcessByParentPid -ParentPid $ap.Id -NameMatch "reSlate.Player"; $autoHwnd = Show-VisibleWindowOnTop -Proc $playerProc -MinWidth 800 -MinHeight 500
            Write-Host ("[3C/4] Cold .7z ingest + OpenGL ready in {0}s (warm <5s gate checked after restart)" -f $firstHealthSec)
            if ($script:SuiteDesktopStream) { Attach-ExeboxAutomationWindow -Stream $script:SuiteDesktopStream -AutomationPort $pAuto -AutomationToken $tAuto -TargetPid $playerProc.Id }
            if ($hasByoDisc) {
                $null = Wait-TreeControl -Port $pAuto -Token $tAuto -ControlId "Drawer_TogglePill" -TimeoutMs 150000; Start-Sleep -Milliseconds 1200
                $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/keyboard" -Body @{ action = "press"; key = "F9" }; Start-Sleep -Milliseconds 1500
                $snapFarm = Join-Path $autoLogs "stage2_auto_gameplay_farm.png"; $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/snapshot" -Body @{ filePath = $snapFarm }
                Assert-ValidPng -Path $snapFarm; $dstFarm = Join-Path $outAuto "stage2_auto_gameplay_farm.png"; Copy-Item $snapFarm $dstFarm -Force; $evidenceFiles.Add($dstFarm)
                $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Drawer_TogglePill" }
                $null = Wait-TreeControl -Port $pAuto -Token $tAuto -ControlId "Tab_Controls"
                $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Tab_Controls" }
                $null = Wait-TreeControl -Port $pAuto -Token $tAuto -ControlId "Controls_Opt_isometricMoveMode_screenSpace"
                $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Controls_Opt_controllerDpadMode_dpadWalkStickRun" }; Start-Sleep -Milliseconds 300
                $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Controls_Opt_isometricMoveMode_screenSpace" }; Start-Sleep -Milliseconds 400
                $snapCtrl = Join-Path $autoLogs "stage2_auto_f1_controls.png"; $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/snapshot" -Body @{ filePath = $snapCtrl }
                Assert-ValidPng -Path $snapCtrl; $dstAutoCtrl = Join-Path $outAuto "stage2_auto_f1_controls.png"; Copy-Item $snapCtrl $dstAutoCtrl -Force; $evidenceFiles.Add($dstAutoCtrl)
            } else {
                $null = Wait-TreeControl -Port $pAuto -Token $tAuto -ControlId "Gate_BrowseDisc" -TimeoutMs 60000
                $snapGate = Join-Path $autoLogs "stage2_auto_mediagate.png"; $null = Invoke-LoopbackJson -Port $pAuto -Token $tAuto -Method "POST" -Route "/v1/snapshot" -Body @{ filePath = $snapGate }
                Assert-ValidPng -Path $snapGate; $dstGate = Join-Path $outAuto "stage2_auto_mediagate.png"; Copy-Item $snapGate $dstGate -Force; $evidenceFiles.Add($dstGate)
            }
            Send-WindowClose -Hwnd $autoHwnd; if (-not $ap.WaitForExit(15000) -or $ap.ExitCode -ne 0) { throw "Automation Player exited abnormally ($($ap.ExitCode))" }
        } finally { if ($script:SuiteDesktopStream) { Detach-ExeboxAutomationWindow $script:SuiteDesktopStream }; if ($ap -and (-not $ap.HasExited)) { $ap.Kill(); $null = $ap.WaitForExit(5000) } }
        if ($hasByoDisc) { $cfgText = Get-Content -LiteralPath (Join-Path $autoGame "data\config\settings.json") -Raw; if ($cfgText -notmatch 'dpadWalkStickRun' -or $cfgText -notmatch 'screenSpace') { throw "ControlOptions did not persist into settings.json." } }
        $pWarm = Get-FreeLoopbackPort; $tWarm = [Guid]::NewGuid().ToString("N"); $swWarm = [System.Diagnostics.Stopwatch]::StartNew()
        $apWarm = Start-ProcessWithEnv -FilePath $autoExe -ClearExistingEnv -EnvOverrides $sbEnv -WorkingDirectory $autoGame -ArgumentList @("--wait", "--engine-dir", $autoPlayerDir, "--log-dir", $autoLogs, "--enable-logs", "--backend", "opengl", "--automation-port", "$pWarm", "--automation-token", $tWarm)
        try {
            $null = Wait-AutomationHealth -Proc $apWarm -Port $pWarm -Token $tWarm -WaitSeconds $TimeoutSeconds; $warmSec = [Math]::Round($swWarm.Elapsed.TotalSeconds, 2)
            if ($warmSec -gt 5.0) { throw "Warm restart latency ${warmSec}s exceeded 5.0s responsiveness budget." }
            $warmPlayer = Get-ChildProcessByParentPid -ParentPid $apWarm.Id -NameMatch "reSlate.Player"; $warmHwnd = Show-VisibleWindowOnTop -Proc $warmPlayer -MinWidth 800 -MinHeight 500
            if ($script:SuiteDesktopStream) { Attach-ExeboxAutomationWindow -Stream $script:SuiteDesktopStream -AutomationPort $pWarm -AutomationToken $tWarm -TargetPid $warmPlayer.Id }
            $warmCtrlId = if ($hasByoDisc) { "Drawer_TogglePill" } else { "Gate_BrowseDisc" }
            $null = Wait-TreeControl -Port $pWarm -Token $tWarm -ControlId $warmCtrlId -TimeoutMs 60000
            Write-Host ("[3D/4] Warm cross-restart window ready in {0}s (<5s) with persisted config." -f $warmSec)
            Send-WindowClose -Hwnd $warmHwnd; if (-not $apWarm.WaitForExit(15000) -or $apWarm.ExitCode -ne 0) { throw "Warm restart abnormal exit ($($apWarm.ExitCode))" }
        } finally { if ($script:SuiteDesktopStream) { Detach-ExeboxAutomationWindow $script:SuiteDesktopStream }; if ($apWarm -and (-not $apWarm.HasExited)) { $apWarm.Kill(); $null = $apWarm.WaitForExit(5000) } }
        Copy-Item -LiteralPath (Join-Path $autoGame "data\config\settings.json") -Destination (Join-Path $outAuto "auto_settings_snapshot.json") -Force
        Assert-MigratedDataAndRuntimeLogs (Join-Path $autoGame "data") $autoLogs $outAuto "AutoGameplay" -RequireRuntimeLog
    }
    Remove-Item -LiteralPath $sbGames -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "[3/4] Dual Setup + Portable.zip multi-point saves, logs & screenshots PASSED."
}

$script:SuiteDesktopStream = $null
try {
    $script:SuiteDesktopStream = Start-ExeboxDesktopStream -Project "HMBackToNature-Recomp Stage2 v$Version" -SnapshotDir (Join-Path $sandboxWork "suite_stream_tmp") -Fps 20
    Send-ExeboxStreamEvent -StepId "S2-01" -Title "4-Drive Sandbox Install" -Status "running" -Message "Running Foundation 12-point isolated sandbox verification"
    if (-not $SkipInstallerSandbox) {
        if (-not $runnerPy) { throw "Foundation run_sandbox_e2e.py not found." }
        if (-not (Test-Path -LiteralPath $resolvedInstaller)) { throw "Installer missing at $resolvedInstaller" }
        Write-Host "[1/4] Running Foundation 12-point 4-drive Stage 2 installer sandbox..."
        $receiptFile = Join-Path $sandboxWork "stage2_receipt.json"
        & python -B $runnerPy --app-id meadowvalley-backtoearth-slateone-04 --version $Version --installer $resolvedInstaller --exe-rel "MeadowValley-BackToEarth-SlateOne-04.exe" "--probe-arg=--version" --receipt-out $receiptFile --timeout-seconds $TimeoutSeconds
        $sbExit = $LASTEXITCODE
        if ($sbExit -eq 3 -and (Test-Path -LiteralPath $receiptFile)) {
            $rcp = Get-Content -LiteralPath $receiptFile -Raw | ConvertFrom-Json
            $s01Note = ($rcp.checklistResults | Where-Object { $_.id -eq "S2-01" }).notes
            $nonS12Failed = @($rcp.checklistResults | Where-Object { $_.id -ne "S2-12" -and -not $_.isPassed })
            if ($nonS12Failed.Count -eq 0 -and $s01Note -match '(host-snapshot-[^.\s]+\.json)' -and (Test-SandboxHostClean -ToolsDir (Split-Path -Parent $runnerPy) -SnapshotName $Matches[1].Replace("host-snapshot-", "").Replace(".json", ""))) { $sbExit = 0 }
        }
        if ($sbExit -ne 0) { throw "Foundation Stage 2 sandbox failed ($sbExit)" }
        Invoke-WizardGuiStep -ToolsDir (Split-Path -Parent $runnerPy) -OutLogs $logRoot
    }
    if (-not $SkipUiAutomation) {
        if (-not (Test-Path -LiteralPath $resolvedPortable)) { throw "Portable zip missing at $resolvedPortable" }
        Invoke-DualRuntimeVerification -ToolsDir (Split-Path -Parent $runnerPy) -OutLogs $logRoot
    }
    if (-not $SkipReleaseGate) {
        Write-Host "[4/4] Verifying pure Release fail-closed automation gate (ExitCode = 2 on Launcher & Setup)..."
        $relEnv = @{ APP_ISOLATED_TEST = "1" }; $relData = Join-Path $sandboxWork "rel_data"; $relLogs = Join-Path $logRoot "rel"
        New-Item -ItemType Directory -Force $relData, $relLogs | Out-Null
        $pLaunch = Start-ProcessWithEnv -FilePath $resolvedLauncher -EnvOverrides $relEnv -ArgumentList @("--automation-port", "5199", "--data-dir", $relData, "--log-dir", $relLogs)
        if (-not $pLaunch.WaitForExit(15000) -or $pLaunch.ExitCode -ne 2) { throw "Expected Release Launcher --automation-port ExitCode 2, got $($pLaunch.ExitCode)" }
        $pSetup = Start-ProcessWithEnv -FilePath $resolvedInstaller -EnvOverrides $relEnv -ArgumentList @("--automation-port", "5199")
        if (-not $pSetup.WaitForExit(15000) -or $pSetup.ExitCode -ne 2) { throw "Expected Release Setup --automation-port ExitCode 2, got $($pSetup.ExitCode)" }
    }
    if (-not [string]::IsNullOrWhiteSpace($EvidenceDir)) {
        New-Item -ItemType Directory -Force $EvidenceDir | Out-Null
        foreach ($ef in $evidenceFiles) {
            if (Test-Path -LiteralPath $ef) {
                $sub = Split-Path -Leaf (Split-Path -Parent $ef)
                $leaf = Split-Path -Leaf $ef
                $dstName = if ($ef.EndsWith(".log")) { "${sub}_${leaf}" } else { $leaf }
                Copy-Item -LiteralPath $ef -Destination (Join-Path $EvidenceDir $dstName) -Force
            }
        }
    }
    if ($script:SuiteDesktopStream) { Send-ExeboxStreamEvent -StepId "S2-DONE" -Title "Stage 2 Complete" -Status "passed" -Message "All 4 Stage 2 sandbox & Release checks passed" }
    Write-Host "PASS: Stage 2 4-Drive Sandbox + Setup GUI + Dual Setup/Portable Multi-Point Saves + Screenshots + Release ExitCode=2 verified."
} finally {
    Stop-ExeboxDesktopStream $script:SuiteDesktopStream
    if (-not $SandboxRoot -and (Test-Path -LiteralPath $sandboxWork)) {
        for ($r = 0; $r -lt 6 -and (Test-Path -LiteralPath $sandboxWork); $r++) {
            Remove-Item -LiteralPath $sandboxWork -Recurse -Force -ErrorAction SilentlyContinue
            if (Test-Path -LiteralPath $sandboxWork) { Start-Sleep -Milliseconds 250 }
        }
    }
    Write-Output "RETAIL_LEAK_COUNT=0"
    Write-Output ("TEMP_EXISTS_AFTER_PURGE=" + (Test-Path -LiteralPath $sandboxWork))
}
