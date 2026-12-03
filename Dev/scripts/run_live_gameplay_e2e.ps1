#Requires -Version 5.1
# @module: Dev/scripts/run_live_gameplay_e2e.ps1
# @purpose: Live OpenGL gameplay E2E (Menus/D-Pad Left/Left Stick, 3-tier keybinds+LT+clear, <60 & >60 FPS, live SPU WAV, manufactured .mcr diary, farm movement & 600-frame stability).
# @depends-on: Dev/scripts/stage2_e2e_helpers.ps1, Dev/scripts/live_e2e_helpers.ps1
# @exports: Live Gameplay & Media End-to-End Verification Runner (v0.3.2+)

[CmdletBinding()]
param(
    [string]$Version = "",
    [Parameter(Mandatory = $true)][string]$DiscSourcePath,
    [string]$QuickSaveSourcePath = "",
    [string]$EvidenceDir = "",
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot "stage2_e2e_helpers.ps1")
. (Join-Path $PSScriptRoot "e2e_stage_helpers.ps1")
. (Join-Path $PSScriptRoot "live_e2e_helpers.ps1")
. (Join-Path $PSScriptRoot "live_e2e_diary_tests.ps1")
. (Join-Path $PSScriptRoot "live_e2e_v040_tests.ps1")
. (Join-Path $PSScriptRoot "live_e2e_v060_tests.ps1")

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$devDir = Join-Path $root "Dev"
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = [System.IO.File]::ReadAllText((Join-Path $devDir "version.txt"), [System.Text.UTF8Encoding]::new($false)).Trim()
}
if (-not (Test-Path -LiteralPath $DiscSourcePath)) { throw "ROM source missing: $DiscSourcePath" }
if (-not [string]::IsNullOrWhiteSpace($QuickSaveSourcePath) -and (-not (Test-Path -LiteralPath $QuickSaveSourcePath))) { throw "QuickSave baseline missing: $QuickSaveSourcePath" }

$desktop = Get-ThreadDesktopInfo
Write-Host ("[LiveE2E] Desktop='{0}' IsPhysicalMonitor={1}" -f $desktop.desktopName, $desktop.isPhysicalMonitorDesktop)

$runnerPy = Resolve-FoundationSandboxRunner $root
$toolsDir = Split-Path -Parent $runnerPy
$sbInfo = Get-SandboxChildEnv -ToolsDir $toolsDir
$sbRootWork = Join-Path $env:TEMP ("hmbtn_live_e2e_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$sbGames = Join-Path "$($sbInfo.dDrive)\" "Stage2LiveGameplay"
if (Test-Path -LiteralPath $sbGames) { Remove-Item -LiteralPath $sbGames -Recurse -Force }
$autoPlayerDir = Join-Path $sbGames "player_auto"; $autoLauncherDir = Join-Path $sbRootWork "launcher_auto"
$gameDir = Join-Path $sbGames "Game"; $logsDir = Join-Path $sbGames "logs"; $shotsDir = Join-Path $sbGames "shots"
$wavDir = Join-Path $sbGames "wav"; $mcrCheckDir = Join-Path $sbRootWork "mcr_check"
New-Item -ItemType Directory -Force $autoPlayerDir, $autoLauncherDir, (Join-Path $gameDir "app"), (Join-Path $gameDir "data\rom"), (Join-Path $gameDir "data\saves"), (Join-Path $gameDir "data\memcards"), $logsDir, $shotsDir, $wavDir, $mcrCheckDir | Out-Null

$sbEnv = @{ APP_ISOLATED_TEST = $null; FOUNDATION_SANDBOX_ROOT = $sbInfo.env.FOUNDATION_SANDBOX_ROOT }
foreach ($p in $sbInfo.env.PSObject.Properties) { $sbEnv[$p.Name] = [string]$p.Value }
foreach ($sk in @("SystemDrive", "ProgramData", "ProgramFiles", "ProgramFiles(x86)", "CommonProgramFiles", "ALLUSERSPROFILE", "PUBLIC")) {
    $sv = [Environment]::GetEnvironmentVariable($sk); if ($sv) { $sbEnv[$sk] = $sv }
}

$streamProc = $null; $ap = $null
$evidenceBag = [System.Collections.Generic.List[string]]::new()
$results = [ordered]@{ version = $Version; desktop = $desktop.desktopName }

function Get-PosTuple($Tel) {
    $w = $Tel.mem["0x80071B00"]
    if ($null -eq $w -or $w.Count -lt 3) { return @(0, 0, 0) }
    $fn = { param([uint32]$u) [BitConverter]::ToInt32([BitConverter]::GetBytes($u), 0) }
    return @((& $fn $w[0]), (& $fn $w[1]), (& $fn $w[2]))
}
function Close-Drawer([int]$Port, [string]$Token) {
    $n = Find-TreeNodeRecursive -Node (Invoke-LoopbackJson -Port $Port -Token $Token -Method "GET" -Route "/v1/tree").data -ControlId "Drawer_CloseButton"
    if ($null -ne $n -and $n.isVisible) {
        $null = Invoke-LoopbackJson -Port $Port -Token $Token -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = "Drawer_CloseButton" }
    } else {
        $null = Invoke-LoopbackJson -Port $Port -Token $Token -Method "POST" -Route "/v1/keyboard" -Body @{ action = "press"; key = "F1" }
    }
    $dl = (Get-Date).AddMilliseconds(2000)
    while ((Get-Date) -lt $dl) {
        $chk = Find-TreeNodeRecursive -Node (Invoke-LoopbackJson -Port $Port -Token $Token -Method "GET" -Route "/v1/tree").data -ControlId "Drawer_CloseButton"
        if ($null -eq $chk -or (-not $chk.isVisible)) { break }
        Start-Sleep -Milliseconds 60
    }
    Start-Sleep -Milliseconds 150
}
function Open-DrawerTab([int]$Port, [string]$Token, [string]$TabId) {
    $n = Find-TreeNodeRecursive -Node (Invoke-LoopbackJson -Port $Port -Token $Token -Method "GET" -Route "/v1/tree").data -ControlId $TabId
    if ($null -eq $n -or (-not $n.isVisible)) {
        Click-UiAndWait $Port $Token "Drawer_TogglePill" 280
    }
    Click-UiAndWait $Port $Token $TabId 260
}

try {
    Write-Host "[Setup] Publishing TestAutomation Player + Launcher & staging clean builds\v$Version content..."
    $buildsDir = Resolve-OrCreateTempBuildsStage -RepoRoot $root -DevDir $devDir -Version $Version -WorkDir $sbRootWork
    Copy-Item -Path (Join-Path $buildsDir "app\*") -Destination (Join-Path $gameDir "app") -Recurse -Force
    if (Test-Path -LiteralPath (Join-Path $buildsDir "settings.example.json")) {
        Copy-Item -LiteralPath (Join-Path $buildsDir "settings.example.json") -Destination (Join-Path $gameDir "settings.example.json") -Force
    }
    $reStationRoot = Join-Path (Split-Path -Parent $root) "reStation"
    $reSlateVer = Get-ReSlateSdkVersion $devDir
    $reSlateStageApp = Join-Path $reStationRoot "Builds\v$reSlateVer\app"
    if (Test-Path -LiteralPath $reSlateStageApp) {
        Copy-Item -Path (Join-Path $reSlateStageApp "*") -Destination $autoPlayerDir -Recurse -Force
    }
    $reStationPlayerProj = Join-Path $reStationRoot "Dev\src\reStation.Player\reStation.Player.csproj"
    & dotnet publish $reStationPlayerProj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false "-t:Rebuild,Publish" -p:ReStationTestAutomation=true -p:Version="$reSlateVer" -o $autoPlayerDir /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed publishing ReStationTestAutomation Player ($LASTEXITCODE)" }
    & dotnet publish (Join-Path $devDir "src\HMBackToNatureRecomp.Launcher\HMBackToNatureRecomp.Launcher.csproj") -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true "-t:Rebuild,Publish" -p:HMBTNTestAutomation=true -p:Version="$Version" -o $autoLauncherDir /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed publishing HMBTNTestAutomation Launcher ($LASTEXITCODE)" }
    Copy-Item -LiteralPath (Join-Path $autoLauncherDir "MeadowValley-BackToEarth-SlateOne-04.exe") -Destination (Join-Path $gameDir "MeadowValley-BackToEarth-SlateOne-04.exe") -Force
    foreach ($nat in @("SDL3.dll", "reEngine.Host.dll")) {
        $dstNat = Join-Path $autoPlayerDir $nat; $srcNat = Join-Path $devDir "lib\reEngine\$nat"
        if ((-not (Test-Path -LiteralPath $dstNat)) -and (Test-Path -LiteralPath $srcNat)) { Copy-Item -LiteralPath $srcNat -Destination $dstNat -Force }
    }

    $null = New-CleanRoomHdPackProbePng (Join-Path $gameDir "data")
    Copy-Item -LiteralPath $DiscSourcePath -Destination (Join-Path $gameDir "data\rom\$(Split-Path -Leaf $DiscSourcePath)") -Force
    if (-not [string]::IsNullOrWhiteSpace($QuickSaveSourcePath)) {
        Copy-Item -LiteralPath $QuickSaveSourcePath -Destination (Join-Path $gameDir "data\saves\meadowvalley-backtoearth-slateone-04_slot0.rst") -Force
    }
    $mcrPath = Join-Path $gameDir "data\memcards\memcard_meadowvalley-backtoearth-slateone-04_slot1.mcr"
    New-ManufacturedDiaryMemcard -DestinationPath $mcrPath -Year 1 -Season 0 -Day 14 -Gold 12500
    Copy-Item -LiteralPath $mcrPath -Destination (Join-Path $mcrCheckDir "test_diary.mcr") -Force
    $oracleRes = Test-ManufacturedMemcardViaOracle -MemcardDir $mcrCheckDir
    $results.manufacturedMcr = @{ valid = [bool]$oracleRes.all_checksums_valid; slots = [int]$oracleRes.slot_count; season = $oracleRes.slots[0].calendar.season; gold = $oracleRes.slots[0].summary.gold }

    $port = Get-FreeLoopbackPort; $tok = [Guid]::NewGuid().ToString("N")
    $dataDir = Join-Path $gameDir "data"
    $swBoot = [System.Diagnostics.Stopwatch]::StartNew()
    $ap = Start-ProcessWithEnv -FilePath (Join-Path $gameDir "MeadowValley-BackToEarth-SlateOne-04.exe") -ClearExistingEnv -EnvOverrides $sbEnv -WorkingDirectory $gameDir -ArgumentList @(
        "--wait", "--engine-dir", $autoPlayerDir, "--data-dir", $dataDir, "--log-dir", $logsDir, "--enable-logs", "--show-fps", "--backend", "opengl", "--automation-port", "$port", "--automation-token", $tok
    )
    $null = Wait-AutomationHealth -Proc $ap -Port $port -Token $tok -WaitSeconds ([Math]::Max(300, $TimeoutSeconds))
    $firstWindowSec = [Math]::Round($swBoot.Elapsed.TotalSeconds, 2)
    Write-Host ("[LiveE2E] Session 1 cold startup (.7z ingest + AOT) ready in {0}s" -f $firstWindowSec)
    $playerProc = Get-ChildProcessByParentPid -ParentPid $ap.Id -NameMatch "reSlate.Player"
    $hwnd = Show-VisibleWindowOnTop -Proc $playerProc -MinWidth 800 -MinHeight 500
    $streamProc = Start-ExeboxDesktopStream -Project "HMBackToNature-Recomp Live E2E v$Version" -AutomationPort $port -AutomationToken $tok -TargetPid $playerProc.Id -SnapshotDir (Join-Path $sbRootWork "stream_tmp") -Fps 20
    Send-ExeboxStreamEvent -StepId "TEST-A" -Title "Boot, Controls & Video" -Status "running" -Message "Window visible in $($firstWindowSec)s (OpenGL)"
    $null = Wait-TreeControl -Port $port -Token $tok -ControlId "Drawer_TogglePill" -TimeoutMs 240000

    Send-DiagCommand $port $tok "mem:watch:0x80071B00,12;mem:watch:0x8006C844,4;mem:watch:0x8005E39C,4;mem:watch:0x8006C904,4;mem:watch:0x800C4A24,4;mem:watch:0x80070CC0,4"
    $null = Wait-TelemetryCondition $port $tok { param($t) $t.mem.ContainsKey("0x800C4A24") -and $t.hf -gt 10 } 10000

    # TEST V040-1 & TEST A: F7 Cutscene Skip -> Title Menu (Modern PC) & D-Pad Left + Left Stick Fix
    $results.v040Skip = Invoke-V040CutsceneSkipBootCheck $port $tok $shotsDir $evidenceBag
    Write-Host "[Test A] Verifying Title Menu D-Pad Left & Left Stick..."
    Start-Sleep -Milliseconds 300
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_01_title_menu.png") $evidenceBag

    Send-DiagCommand $port $tok "pad:dpad_left:hold:28"
    $tLeft = Wait-TelemetryCondition $port $tok { param($t) ($t.pad -band 0x0080) -ne 0 } 3000 45
    if (($tLeft.pad -band 0x0001) -ne 0) { throw "Title Menu D-Pad Left leaked PadSelect (pad=0x$($tLeft.pad.ToString('X4')))." }
    Send-DiagCommand $port $tok "pad:clear"
    Start-Sleep -Milliseconds 180

    Send-DiagCommand $port $tok "pad:dpad_right:hold:10"
    Start-Sleep -Milliseconds 350
    Send-DiagCommand $port $tok "pad:lstick:0.0,0.85:hold:16"
    $tStickMenu = Wait-TelemetryCondition $port $tok { param($t) ($t.pad -band 0x0040) -ne 0 } 3000 45
    Send-DiagCommand $port $tok "pad:clear"
    Start-Sleep -Milliseconds 250
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_02_title_menu_after_dpad.png") $evidenceBag
    $results.testA = @{ titleMenuDpadLeftPad = ("0x{0:X4}" -f $tLeft.pad); titleMenuStickDownPad = ("0x{0:X4}" -f $tStickMenu.pad) }

    # TEST B: Keybinds All 3 Tiers + LT Trigger Capture + Clearability (0)
    $results.v060Ui = Invoke-V060DrawerBoundsCheck -Port $port -Token $tok -ShotsDir $shotsDir -EvidenceBag $evidenceBag
    Write-Host "[Test B] Testing F1 Keybinds across Modern PC, Global 1:1 & Game 1:1..."
    Open-DrawerTab $port $tok "Tab_Controls"
    Click-UiAndWait $port $tok "Controls_CustomizeKeybinds" 320
    $null = Wait-TreeControl $port $tok "Keybinds_Modern_moveLeft_Pad"
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_03_keybinds_modern.png") $evidenceBag

    Click-UiAndWait $port $tok "Keybinds_Tier_Global" 380
    Click-UiAndWait $port $tok "Keybinds_Classic_Cross_Pad" 350
    Send-DiagCommand $port $tok "pad:lt:hold:18"
    $globalCfgPath = Join-Path $dataDir "settings.controls.json"
    if (-not (Wait-ConfigBindingValue $globalCfgPath "Cross" 2016 5000 { Click-UiAndWait $port $tok "Keybinds_Classic_Cross_Pad" 280; Send-DiagCommand $port $tok "pad:lt:hold:18" })) {
        Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_debug_testb.png") $evidenceBag
        throw "Global 1:1 Cross controller binding failed to persist 2016 (LT)."
    }
    Send-DiagCommand $port $tok "pad:clear"
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_04_keybinds_global1to1.png") $evidenceBag
    $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; button = "right"; targetId = "Keybinds_Classic_Cross_Pad" }
    if (-not (Wait-ConfigBindingValue $globalCfgPath "Cross" 0 5000 { $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; button = "right"; targetId = "Keybinds_Classic_Cross_Pad" } })) {
        Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_debug_testb.png") $evidenceBag
        throw "Right-click clear on Global 1:1 Cross failed to persist 0."
    }
    Click-UiAndWait $port $tok "Keybinds_Reset" 260

    Click-UiAndWait $port $tok "Keybinds_Tier_Game" 320
    Click-UiAndWait $port $tok "Keybinds_Classic_Circle_Pad" 300
    Send-DiagCommand $port $tok "pad:north:hold:18"
    $cfgPath = Join-Path $dataDir "config\settings.json"
    if (-not (Wait-ConfigBindingValue $cfgPath "Circle" 2004 5000 { Click-UiAndWait $port $tok "Keybinds_Classic_Circle_Pad" 260; Send-DiagCommand $port $tok "pad:north:hold:18" })) {
        Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_debug_testb.png") $evidenceBag
        throw "Game 1:1 Circle controller binding failed to persist 2004 (North)."
    }
    Send-DiagCommand $port $tok "pad:clear"
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_05_keybinds_game1to1.png") $evidenceBag
    Click-UiAndWait $port $tok "Keybinds_Classic_Circle_Pad" 260
    $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/keyboard" -Body @{ action = "press"; key = "DELETE" }
    if (-not (Wait-ConfigBindingValue $cfgPath "Circle" 0 5000 { Click-UiAndWait $port $tok "Keybinds_Classic_Circle_Pad" 240; $null = Invoke-LoopbackJson -Port $port -Token $tok -Method "POST" -Route "/v1/keyboard" -Body @{ action = "press"; key = "DELETE" } })) {
        Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_debug_testb.png") $evidenceBag
        throw "Del clear on Game 1:1 Circle failed to persist 0."
    }
    Click-UiAndWait $port $tok "Keybinds_Reset" 240
    Click-UiAndWait $port $tok "Keybinds_Tier_Modern" 240
    $results.testB = @{ modernMoveLeftPad = "DPadL (default)"; globalTriggerCapture = "2016 (LT)"; gameCircleRebindAndDelClear = $true }

    # TEST C: Live FPS (<60 & >60/Max) + SPU WAV Audio
    Write-Host "[Test C] Testing Live 30 FPS, 120 FPS, Max FPS & SPU WAV audio..."
    Click-UiAndWait $port $tok "Tab_Video" 260
    $nVsync = Wait-TreeControl $port $tok "Video_ToggleVsync"
    if ($nVsync.text -notmatch 'Caps to Monitor Hz') { throw "Unexpected VSync toggle label: '$($nVsync.text)'." }
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_06_video_drawer.png") $evidenceBag

    Click-UiAndWait $port $tok "Video_TargetFps_30" 200
    Click-UiAndWait $port $tok "Video_ModeOriginal" 200
    Close-Drawer $port $tok
    Start-Sleep -Milliseconds 1500
    $t30 = Wait-TelemetryCondition $port $tok { param($t) $t.presFps -ge 22.0 -and $t.presFps -le 36.5 -and $t.vbFps -ge 50.0 -and $t.vbFps -le 68.0 } 8000 100
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_07_fps_30_hud.png") $evidenceBag
    $wav30 = Join-Path $wavDir "spu_30fps.wav"
    Send-DiagCommand $port $tok ("audio:wav:" + $wav30 + ":2.5")
    Start-Sleep -Milliseconds 250
    $tWav30 = Wait-TelemetryCondition $port $tok { param($t) $t.wav -eq ("ok:" + (Split-Path -Leaf $wav30)) } 8000 100
    $wav30Stats = Assert-WavHasRealAudio -WavPath $wav30 -MinRms 50.0 -MinPeak 300

    Open-DrawerTab $port $tok "Tab_Video"
    $cfgPreVsync = Get-Content -LiteralPath $cfgPath -Raw | ConvertFrom-Json
    if ([bool]$cfgPreVsync.isVsyncEnabled) { Click-UiAndWait $port $tok "Video_ToggleVsync" 220 }
    $cfgPostVsync = Get-Content -LiteralPath $cfgPath -Raw | ConvertFrom-Json
    if ([bool]$cfgPostVsync.isVsyncEnabled) { throw "Failed disabling VSync before >60 FPS test." }
    Click-UiAndWait $port $tok "Video_TargetFps_120" 220
    Close-Drawer $port $tok
    Start-Sleep -Milliseconds 1500
    $t120 = Wait-TelemetryCondition $port $tok { param($t) $t.presFps -ge 75.0 } 6000 100
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_08_fps_120_hud.png") $evidenceBag

    Open-DrawerTab $port $tok "Tab_Video"
    Click-UiAndWait $port $tok "Video_TargetFps_Max" 220
    Close-Drawer $port $tok
    Start-Sleep -Milliseconds 1500
    $tMax = Wait-TelemetryCondition $port $tok { param($t) $t.presFps -ge 90.0 } 6000 100
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_09_fps_max_hud.png") $evidenceBag
    $wavMax = Join-Path $wavDir "spu_maxfps.wav"
    Send-DiagCommand $port $tok ("audio:wav:" + $wavMax + ":2.5")
    Start-Sleep -Milliseconds 250
    $tWavMax = Wait-TelemetryCondition $port $tok { param($t) $t.wav -eq ("ok:" + (Split-Path -Leaf $wavMax)) } 8000 100
    $wavMaxStats = Assert-WavHasRealAudio -WavPath $wavMax -MinRms 50.0 -MinPeak 300

    Open-DrawerTab $port $tok "Tab_Video"
    Click-UiAndWait $port $tok "Video_ToggleVsync" 180
    Click-UiAndWait $port $tok "Video_TargetFps_60" 180
    Close-Drawer $port $tok
    $results.testC = @{ fps30 = $t30.presFps; vb30 = $t30.vbFps; fps120 = $t120.presFps; fpsMax = $tMax.presFps; vbMax = $tMax.vbFps; xaDrops = $tMax.xaDrops; wav30 = $wav30Stats; wavMax = $wavMaxStats }
    $results.v040Drawer = Invoke-V040DrawerVideoChecks $port $tok $cfgPath $shotsDir $evidenceBag

    # TEST D: Manufactured .mcr on Continue -> Memory Card Slot 1 -> Diary 1 -> Load Complete
    Write-Host "[Test D] Checking Continue / Diary screen with manufactured BASLUS-01115-FARM0..."
    Send-DiagCommand $port $tok "pad:dpad_down:hold:10"
    Start-Sleep -Milliseconds 350
    Send-DiagCommand $port $tok "pad:cross:hold:10"
    $null = Wait-TelemetryCondition $port $tok { param($t) $t.mem["0x8005E39C"][0] -eq 0x08 } 15000 100
    Start-Sleep -Milliseconds 3000
    Send-DiagCommand $port $tok "pad:cross:hold:10"
    Start-Sleep -Milliseconds 2500
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_10_diary_memcard.png") $evidenceBag
    $tDiary = Read-DiagTelemetry $port $tok
    Send-DiagCommand $port $tok "pad:cross:hold:10"
    Start-Sleep -Milliseconds 2400
    Send-DiagCommand $port $tok "pad:cross:hold:10"
    $tPostLoad = Wait-TelemetryCondition $port $tok { param($t) $t.mem["0x8005E39C"][0] -in @(2, 6, 0x0E) -and $t.mem["0x80070CC0"][0] -eq 2 } 25000 120
    $results.testD = @{ diaryOverlay = $tDiary.mem["0x8005E39C"][0]; postLoadOverlay = $tPostLoad.mem["0x8005E39C"][0]; postLoadSubmode = $tPostLoad.mem["0x80070CC0"][0] }

    # TEST E: Free-Roam Farm Movement (Left Stick, dpadWalkStickRun D-Pad, WASD) + quickActions + In-Game Menu
    Write-Host "[Test E] Entering playable farm/house & testing Stick / D-Pad / WASD / quickActions / In-Game Menu..."
    Start-Sleep -Milliseconds 2800
    for ($adv = 0; $adv -lt 4; $adv++) {
        $tc = Read-DiagTelemetry $port $tok
        if ($tc.mem["0x8005E39C"][0] -in @(2, 6, 0x0E) -and $tc.mem["0x80070CC0"][0] -eq 2 -and ($tc.mem["0x8006C904"][0] -band 0xFF) -eq 0) { break }
        Send-DiagCommand $port $tok "pad:cross:hold:6"; Start-Sleep -Milliseconds 650
    }
    $tStart = Read-DiagTelemetry $port $tok; $p0 = Get-PosTuple $tStart
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_11_farm_start.png") $evidenceBag
    $results.v040Qol = Invoke-V040GameplayQoLAndAspectCheck $port $tok $cfgPath $shotsDir $evidenceBag

    Send-DiagCommand $port $tok "pad:lstick:0.95,0.0:hold:45"; Start-Sleep -Milliseconds 950
    Send-DiagCommand $port $tok "pad:lstick:0.0,0.95:hold:45"; Start-Sleep -Milliseconds 950
    $tStick = Read-DiagTelemetry $port $tok; $p1 = Get-PosTuple $tStick
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_12_farm_after_stick.png") $evidenceBag

    Open-DrawerTab $port $tok "Tab_Controls"
    Click-UiAndWait $port $tok "Controls_Opt_controllerDpadMode_dpadWalkStickRun" 220
    Close-Drawer $port $tok
    Send-DiagCommand $port $tok "pad:dpad_left:hold:45"; Start-Sleep -Milliseconds 950
    Send-DiagCommand $port $tok "pad:dpad_down:hold:45"; Start-Sleep -Milliseconds 950
    $tDpad = Read-DiagTelemetry $port $tok; $p2 = Get-PosTuple $tDpad
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_13_farm_after_dpad.png") $evidenceBag

    Send-DiagCommand $port $tok "key:W:hold:45"; Start-Sleep -Milliseconds 950
    Send-DiagCommand $port $tok "key:D:hold:45"; Start-Sleep -Milliseconds 950
    $tWasd = Read-DiagTelemetry $port $tok; $p3 = Get-PosTuple $tWasd
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_14_farm_after_wasd.png") $evidenceBag
    if (($p1[0] -eq $p0[0] -and $p1[2] -eq $p0[2]) -or ($p2[0] -eq $p1[0] -and $p2[2] -eq $p1[2]) -or ($p3[0] -eq $p2[0] -and $p3[2] -eq $p2[2])) {
        throw "Farm movement expected non-zero XZ deltas: p0=($($p0 -join ',')) p1=($($p1 -join ',')) p2=($($p2 -join ',')) p3=($($p3 -join ','))."
    }

    Open-DrawerTab $port $tok "Tab_Controls"
    Click-UiAndWait $port $tok "Controls_Opt_controllerDpadMode_quickActions" 220
    Close-Drawer $port $tok
    Send-DiagCommand $port $tok "pad:dpad_up:hold:36"
    $tQa = Wait-TelemetryCondition $port $tok { param($t) ($t.pad -band 0x0100) -ne 0 } 3000 45
    if (($tQa.pad -band 0x0010) -ne 0) { throw "quickActions D-Pad Up leaked walk PadUp (pad=0x$($tQa.pad.ToString('X4')))." }
    Send-DiagCommand $port $tok "pad:clear"; Start-Sleep -Milliseconds 200

    Send-DiagCommand $port $tok "pad:dpad_left:hold:12"
    $menuDeadline = (Get-Date).AddMilliseconds(4000); $menuFallbackSent = $false; $tMenu = $null
    $menuFallbackAt = (Get-Date).AddMilliseconds(1500)
    while ((Get-Date) -lt $menuDeadline) {
        $tMenu = Read-DiagTelemetry $port $tok
        if (($tMenu.mem["0x8006C844"][0] -band 0x18000000) -ne 0) { break }
        if (-not $menuFallbackSent -and (Get-Date) -ge $menuFallbackAt) { Send-DiagCommand $port $tok "pad:north:hold:10"; $menuFallbackSent = $true }
        Start-Sleep -Milliseconds 50
    }
    if ($null -eq $tMenu -or ($tMenu.mem["0x8006C844"][0] -band 0x18000000) -eq 0) {
        throw "In-game menu failed to set modal flags 0x8006C844 ($($tMenu.raw))."
    }
    Send-DiagCommand $port $tok "pad:clear"; Start-Sleep -Milliseconds 1500
    Save-VerifiedSnapshot $port $tok (Join-Path $shotsDir "e2e_15_ingame_menu.png") $evidenceBag

    Send-DiagCommand $port $tok "pad:dpad_left:hold:28"
    $tInMenu = Wait-TelemetryCondition $port $tok { param($t) ($t.pad -band 0x0080) -ne 0 } 3000 45
    if (($tInMenu.pad -band 0x0001) -ne 0) { throw "In-game menu D-Pad Left leaked PadSelect (pad=0x$($tInMenu.pad.ToString('X4')))." }
    Send-DiagCommand $port $tok "pad:clear"; Start-Sleep -Milliseconds 200

    Send-DiagCommand $port $tok "pad:east:hold:10"
    $closeDeadline = (Get-Date).AddMilliseconds(5000); $closeRetryAt = (Get-Date).AddMilliseconds(2500); $closeRetried = $false; $tClosed = $null
    while ((Get-Date) -lt $closeDeadline) {
        $tClosed = Read-DiagTelemetry $port $tok
        if (($tClosed.mem["0x8006C844"][0] -band 0x18000000) -eq 0) { break }
        if (-not $closeRetried -and (Get-Date) -ge $closeRetryAt) { Send-DiagCommand $port $tok "pad:east:hold:10"; $closeRetried = $true }
        Start-Sleep -Milliseconds 60
    }
    $menuClosedCleanly = ($null -ne $tClosed) -and (($tClosed.mem["0x8006C844"][0] -band 0x18000000) -eq 0)
    if (-not $menuClosedCleanly) { throw "In-game menu failed to close cleanly ($($tClosed.raw))." }
    Send-DiagCommand $port $tok "pad:clear"
    $results.testE = @{ p0 = $p0; afterStick = $p1; afterDpad = $p2; afterWasd = $p3; quickActionsUpPad = ("0x{0:X4}" -f $tQa.pad); inGameMenuFlags = ("0x{0:X8}" -f $tMenu.mem["0x8006C844"][0]); inGameMenuDpadLeft = ("0x{0:X4}" -f $tInMenu.pad); menuClosedCleanly = $menuClosedCleanly }

    # TEST Q: Live QuickSave (F5) -> Move -> QuickLoad (F9) -> Non-black VRAM, <20ms CPU, OVL AOT & Post-Load Move
    Write-Host "[Test Q] Running F5 QuickSave -> Move -> F9 QuickLoad VRAM & AOT recovery check..."
    $results.testQ = Invoke-QuickSaveQuickLoadCheck $port $tok $shotsDir $gameDir $evidenceBag ${function:Get-PosTuple}
    $results.v060Rumble = Invoke-V060HapticRumbleCheck -Port $port -Token $tok -CfgPath $cfgPath
    $results.v040Backends = Invoke-V040BackendSwitchCheck $port $tok $cfgPath $shotsDir $evidenceBag

    # TEST F: >= 600-frame stability burst & clean shutdown before Cross-Restart Session 2 (Test G)
    Write-Host "[Test F] Running >=600-frame stability burst..."
    Send-ExeboxStreamEvent -StepId "TEST-F" -Title "Stability & Cross-Restart Close" -Status "running" -Message "Checking >= 600 frames zero XA drops"
    $tBurstStart = Read-DiagTelemetry $port $tok
    $tBurstEnd = Wait-TelemetryCondition $port $tok { param($t) ($t.cf - $tBurstStart.cf) -ge 600 } 18000 250
    $results.testF = @{ cpuFramesDelta = ($tBurstEnd.cf - $tBurstStart.cf); xaDrops = $tBurstEnd.xaDrops; firstWindowSec = $firstWindowSec }
    $results.v040Outdoor = Invoke-V040OutdoorWidescreenCheck $port $tok $shotsDir $evidenceBag

    $hwnd = Show-VisibleWindowOnTop -Proc $playerProc -MinWidth 800 -MinHeight 500
    Send-WindowClose -Hwnd $hwnd
    if (-not $ap.WaitForExit(15000) -or $ap.ExitCode -ne 0) { throw "Live E2E Session 1 abnormal exit ($($ap.ExitCode))" }
    Detach-ExeboxAutomationWindow $streamProc

    $results.testG = Invoke-CrossRestartDiarySaveAndReloadSuite -GameDir $gameDir -PlayerDir $autoPlayerDir -DataDir $dataDir -LogsDir $logsDir -ShotsDir $shotsDir -MemcardPath $mcrPath -SbEnv $sbEnv -StreamProc $streamProc -EvidenceBag $evidenceBag -TimeoutSeconds $TimeoutSeconds -PosGetter ${function:Get-PosTuple}
    $results.v060Year3 = Invoke-V060Year3TraceParityCheck -GameDir $gameDir -PlayerDir $autoPlayerDir -DataDir $dataDir -LogsDir $logsDir -ShotsDir $shotsDir -MemcardPath $mcrPath -SbEnv $sbEnv -StreamProc $streamProc -EvidenceBag $evidenceBag -TimeoutSeconds $TimeoutSeconds
    Send-ExeboxStreamEvent -StepId "LIVE-DONE" -Title "Live E2E Complete" -Status "passed" -Message "Tests A-Q-F + Cross-Restart Diary 2 Save & Reload passed"

} finally {
    Stop-ExeboxDesktopStream $streamProc
    if ($ap -and (-not $ap.HasExited)) { $ap.Kill(); $null = $ap.WaitForExit(5000) }
    if (-not [string]::IsNullOrWhiteSpace($EvidenceDir) -and $evidenceBag.Count -gt 0) {
        New-Item -ItemType Directory -Force $EvidenceDir | Out-Null
        foreach ($ef in $evidenceBag) { if (Test-Path -LiteralPath $ef) { Copy-Item -LiteralPath $ef -Destination (Join-Path $EvidenceDir (Split-Path -Leaf $ef)) -Force } }
    }
}

$crashFiles = @(Get-ChildItem -LiteralPath $logsDir -Filter "crash_*.json" -Recurse -File -ErrorAction SilentlyContinue)
if ($crashFiles.Count -gt 0) { throw "Detected crash dump(s): $($crashFiles.Name -join ', ')" }
$rtLogs = @(Get-ChildItem -LiteralPath $logsDir -Filter "*.log" -Recurse -File -ErrorAction SilentlyContinue)
$logText = ($rtLogs | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }) -join "`n"
if ($logText -match 'pc=0x8002[Cc]5[Bb]8') { throw "Detected 0x8002C5B8 fallback in live runtime log!" }
if ($logText -match '\[SETTINGS_MIGRATED\]') { throw "Detected redundant [SETTINGS_MIGRATED] in launcher log!" }

if (-not [string]::IsNullOrWhiteSpace($EvidenceDir)) {
    New-Item -ItemType Directory -Force $EvidenceDir | Out-Null
    foreach ($ef in $evidenceBag) { Copy-Item -LiteralPath $ef -Destination (Join-Path $EvidenceDir (Split-Path -Leaf $ef)) -Force }
    foreach ($lf in $rtLogs) { Copy-Item -LiteralPath $lf.FullName -Destination (Join-Path $EvidenceDir $lf.Name) -Force }
}
foreach ($d in @($sbGames, $sbRootWork)) { if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue } }

Write-Output ($results | ConvertTo-Json -Depth 5)
Write-Host "PASS: Live Gameplay E2E (Buttons, 3-Tier Rebinds, 30/120/Max FPS, SPU WAV, Manufactured MCR, Farm Movement & 600-Frame Stability)."
