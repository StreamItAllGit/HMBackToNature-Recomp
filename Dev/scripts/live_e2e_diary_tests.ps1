#Requires -Version 5.1
# @module: Dev/scripts/live_e2e_diary_tests.ps1
# @purpose: Shared Timed Input Storyboard + Cross-Restart Bedside Diary Save & Reload verification helpers (Dev/docs/OPERATIONS.InputPlaybook.md).
# @depends-on: Dev/scripts/stage2_e2e_helpers.ps1, Dev/scripts/live_e2e_helpers.ps1
# @exports: Enter-FarmhouseContinueSlot, Invoke-FarmhouseDiarySaveTest, Invoke-CrossRestartDiarySaveAndReloadSuite

function Start-RestartedAutomationPlayer([string]$GameDir, [string]$PlayerDir, [string]$DataDir, [string]$LogsDir, [hashtable]$SbEnv, $StreamProc, [int]$TimeoutSeconds) {
    $port = Get-FreeLoopbackPort; $tok = [Guid]::NewGuid().ToString("N")
    $swWarm = [System.Diagnostics.Stopwatch]::StartNew()
    $ap = Start-ProcessWithEnv -FilePath (Join-Path $GameDir "MeadowValley-BackToEarth-SlateOne-04.exe") -ClearExistingEnv -EnvOverrides $SbEnv -WorkingDirectory $GameDir -ArgumentList @(
        "--wait", "--engine-dir", $PlayerDir, "--data-dir", $DataDir, "--log-dir", $LogsDir, "--enable-logs", "--show-fps", "--backend", "opengl", "--automation-port", "$port", "--automation-token", $tok
    )
    $null = Wait-AutomationHealth -Proc $ap -Port $port -Token $tok -WaitSeconds ([Math]::Max(300, $TimeoutSeconds))
    $warmWindowSec = [Math]::Round($swWarm.Elapsed.TotalSeconds, 2)
    if ($warmWindowSec -gt 5.0) { throw "Warm restart window latency ${warmWindowSec}s exceeded 5.0s responsiveness budget." }
    $playerProc = Get-ChildProcessByParentPid -ParentPid $ap.Id -NameMatch "reSlate.Player"
    $hwnd = Show-VisibleWindowOnTop -Proc $playerProc -MinWidth 800 -MinHeight 500
    $null = Attach-ExeboxAutomationWindow -Stream $StreamProc -AutomationPort $port -AutomationToken $tok -TargetPid $playerProc.Id
    $null = Wait-TreeControl -Port $port -Token $tok -ControlId "Drawer_TogglePill" -TimeoutMs 180000
    return @{ proc = $ap; port = $port; tok = $tok; hwnd = $hwnd; warmSec = $warmWindowSec }
}

function Enter-FarmhouseContinueSlot([int]$Port, [string]$Token, [int]$DiaryIndex = 0) {
    Send-DiagCommand $Port $Token "mem:watch:0x80071B00,12;mem:watch:0x8006C844,4;mem:watch:0x8005E39C,4;mem:watch:0x8006C904,4;mem:watch:0x800C4A24,4;mem:watch:0x80070CC0,4"
    $null = Wait-TelemetryCondition $Port $Token { param($t) $t.mem.ContainsKey("0x800C4A24") -and $t.hf -gt 10 } 10000
    $deadline = (Get-Date).AddSeconds(60); $onMenu = $false
    while ((Get-Date) -lt $deadline) {
        $tel = Read-DiagTelemetry $Port $Token
        if ($tel.mem["0x8005E39C"][0] -eq 0x0D -and ($tel.mem["0x800C4A24"][0] -band 0xFFFF) -eq 7) { $onMenu = $true; break }
        Send-DiagCommand $Port $Token "pad:start:hold:8"; Start-Sleep -Milliseconds 500
    }
    if (-not $onMenu) { throw "Did not reach Title Menu Select during restart." }
    Start-Sleep -Milliseconds 1200
    Send-DiagCommand $Port $Token "pad:cross:hold:12"
    $null = Wait-TelemetryCondition $Port $Token { param($t) $t.mem["0x8005E39C"][0] -eq 0x08 } 15000 100
    Start-Sleep -Milliseconds 3000
    Send-DiagCommand $Port $Token "pad:cross:hold:10"; Start-Sleep -Milliseconds 2500
    for ($s = 0; $s -lt $DiaryIndex; $s++) {
        Send-DiagCommand $Port $Token "pad:down:hold:6"; Start-Sleep -Milliseconds 350; Send-DiagCommand $Port $Token "pad:clear"; Start-Sleep -Milliseconds 150
    }
    Send-DiagCommand $Port $Token "pad:cross:hold:10"; Start-Sleep -Milliseconds 2400
    Send-DiagCommand $Port $Token "pad:cross:hold:10"
    $tLoad = Wait-TelemetryCondition $Port $Token { param($t) $t.mem["0x8005E39C"][0] -in @(2, 6, 0x0E) -and $t.mem["0x80070CC0"][0] -eq 2 } 25000 120
    Start-Sleep -Milliseconds 2800
    for ($adv = 0; $adv -lt 4; $adv++) {
        $tc = Read-DiagTelemetry $Port $Token
        if ($tc.mem["0x8005E39C"][0] -in @(2, 6, 0x0E) -and $tc.mem["0x80070CC0"][0] -eq 2 -and ($tc.mem["0x8006C904"][0] -band 0xFF) -eq 0) { break }
        Send-DiagCommand $Port $Token "pad:cross:hold:6"; Start-Sleep -Milliseconds 650
    }
    return $tLoad
}

function Step-FarmhouseAxis([int]$Port, [string]$Token, [string]$StickXY, [int]$AxisIdx, [int]$TargetVal, [bool]$GoGreater, [scriptblock]$PosGetter, [string]$DebugShotDir = "") {
    $dl = (Get-Date).AddMilliseconds(14000); $stalls = 0; $lastAxisVal = $null
    while ((Get-Date) -lt $dl) {
        $p = & $PosGetter (Read-DiagTelemetry $Port $Token)
        if (($GoGreater -and $p[$AxisIdx] -ge $TargetVal) -or ((-not $GoGreater) -and $p[$AxisIdx] -le $TargetVal)) {
            Send-DiagCommand $Port $Token "pad:clear"; Start-Sleep -Milliseconds 180
            return $p
        }
        if ($null -ne $lastAxisVal -and $p[$AxisIdx] -eq $lastAxisVal) {
            $stalls++
            if ($stalls -ge 2) {
                $nudge = if ($AxisIdx -eq 2) { "0.75,0.65:hold:5" } else { "0.75,-0.65:hold:5" }
                Send-DiagCommand $Port $Token ("pad:lstick:" + $nudge)
                Start-Sleep -Milliseconds 240; Send-DiagCommand $Port $Token "pad:clear"; Start-Sleep -Milliseconds 120
                $stalls = 0; $lastAxisVal = $null; continue
            }
        } else { $stalls = 0 }
        $lastAxisVal = $p[$AxisIdx]
        $dist = [Math]::Abs($TargetVal - $p[$AxisIdx])
        $frames = if ($dist -gt 550) { 9 } elseif ($dist -gt 220) { 6 } else { 4 }
        Send-DiagCommand $Port $Token ("pad:lstick:" + $StickXY + ":hold:" + $frames)
        Start-Sleep -Milliseconds ([int]($frames * 18 + 160))
        Send-DiagCommand $Port $Token "pad:clear"; Start-Sleep -Milliseconds 120
    }
    $pEnd = & $PosGetter (Read-DiagTelemetry $Port $Token)
    if (-not [string]::IsNullOrWhiteSpace($DebugShotDir)) {
        try { Save-VerifiedSnapshot $Port $Token (Join-Path $DebugShotDir "e2e_debug_step.png") $null } catch {}
    }
    throw "Step-FarmhouseAxis timed out moving axis[$AxisIdx] toward $TargetVal (stick=$StickXY last=($($pEnd -join ',')))"
}

function Invoke-FarmhouseDiarySaveTest([int]$Port, [string]$Token, [string]$ShotsDir, [string]$MemcardPath, $EvidenceBag, [scriptblock]$PosGetter) {
    $null = Send-ExeboxStreamEvent -StepId "TEST-G1" -Title "Walk Storyboard to Diary" -Status "running" -Message "Executing closed-loop B02..B05 storyboard to bedside nightstand"
    Start-Sleep -Milliseconds 900
    $null = Step-FarmhouseAxis $Port $Token "0.75,0.65"   0 395   $true  $PosGetter $ShotsDir
    $null = Step-FarmhouseAxis $Port $Token "-0.75,0.65"  2 -760  $false $PosGetter $ShotsDir
    $null = Step-FarmhouseAxis $Port $Token "-0.75,-0.65" 0 -580  $false $PosGetter $ShotsDir
    $null = Step-FarmhouseAxis $Port $Token "0.75,-0.65"  2 -430  $true  $PosGetter $ShotsDir
    $pNightstand = Step-FarmhouseAxis $Port $Token "-0.75,-0.65" 0 -1090 $false $PosGetter $ShotsDir
    Send-DiagCommand $Port $Token "pad:cross:hold:10"; Start-Sleep -Milliseconds 900
    $pMenu = Join-Path $ShotsDir "e2e_19_diary_menu.png"
    Save-VerifiedSnapshot $Port $Token $pMenu $EvidenceBag; $null = Assert-PngNotBlack $pMenu

    Send-ExeboxStreamEvent -StepId "TEST-G2" -Title "Save Diary 2 to Slot 1" -Status "running" -Message "Selecting Make diary entry and then sleep -> Diary 2" | Out-Null
    Send-DiagCommand $Port $Token "pad:down:hold:6"; Start-Sleep -Milliseconds 350; Send-DiagCommand $Port $Token "pad:clear"; Start-Sleep -Milliseconds 150
    Send-DiagCommand $Port $Token "pad:cross:hold:10"
    $null = Wait-TelemetryCondition $Port $Token { param($t) $t.mem["0x8005E39C"][0] -eq 0x07 } 12000 100
    Start-Sleep -Milliseconds 3600
    $pSlot = Join-Path $ShotsDir "e2e_20_memcard_slot.png"
    Save-VerifiedSnapshot $Port $Token $pSlot $EvidenceBag; $null = Assert-PngNotBlack $pSlot

    Send-DiagCommand $Port $Token "pad:cross:hold:10"; Start-Sleep -Milliseconds 2800
    $pDiaries = Join-Path $ShotsDir "e2e_21_diary_slots.png"
    Save-VerifiedSnapshot $Port $Token $pDiaries $EvidenceBag; $null = Assert-PngNotBlack $pDiaries

    Send-DiagCommand $Port $Token "pad:down:hold:6"; Start-Sleep -Milliseconds 350; Send-DiagCommand $Port $Token "pad:clear"; Start-Sleep -Milliseconds 150
    Send-DiagCommand $Port $Token "pad:cross:hold:10"; Start-Sleep -Milliseconds 900
    $pSaving = Join-Path $ShotsDir "e2e_22_saving_card.png"
    Save-VerifiedSnapshot $Port $Token $pSaving $EvidenceBag; $null = Assert-PngNotBlack $pSaving

    $tSaved = Wait-TelemetryCondition $Port $Token { param($t) $t.mem["0x8005E39C"][0] -eq 0x0F -and $t.mem["0x80070CC0"][0] -eq 2 } 15000 120
    Start-Sleep -Milliseconds 600
    $pMorning = Join-Path $ShotsDir "e2e_23_morning_saved.png"
    Save-VerifiedSnapshot $Port $Token $pMorning $EvidenceBag; $null = Assert-PngNotBlack $pMorning

    $oracleCheck = Test-ManufacturedMemcardViaOracle -MemcardDir (Split-Path -Parent $MemcardPath)
    if ([int]$oracleCheck.slot_count -lt 2) { throw "Expected >= 2 valid slots in $MemcardPath after Diary 2 save, got $($oracleCheck.slot_count)." }
    return @{
        nightstandPos = $pNightstand
        postSaveOverlay = ("0x{0:X}" -f $tSaved.mem["0x8005E39C"][0])
        oracleSlotCount = [int]$oracleCheck.slot_count
        diary2Name = [string]$oracleCheck.slots[1].slot_name
        diary2Day = [int]$oracleCheck.slots[1].calendar.day
        checksumsValid = [bool]$oracleCheck.all_checksums_valid
    }
}

function Invoke-CrossRestartDiarySaveAndReloadSuite([string]$GameDir, [string]$PlayerDir, [string]$DataDir, [string]$LogsDir, [string]$ShotsDir, [string]$MemcardPath, [hashtable]$SbEnv, $StreamProc, $EvidenceBag, [int]$TimeoutSeconds, [scriptblock]$PosGetter) {
    Write-Host "[Test G] Relaunching fresh sandbox process: verifying persisted settings & executing Bedside Diary Save (Diary 2)..."
    Send-ExeboxStreamEvent -StepId "TEST-G" -Title "Cross-Restart & Bedside Diary Save" -Status "running" -Message "Verifying quickActions persistence + saving Diary 2"
    $cfgPostRestart = Get-Content -LiteralPath (Join-Path $DataDir "config\settings.json") -Raw | ConvertFrom-Json
    $persistedMode = if ($cfgPostRestart.PSObject.Properties["controllerDpadMode"]) { [string]$cfgPostRestart.controllerDpadMode } elseif ($cfgPostRestart.PSObject.Properties["metadata"] -and $cfgPostRestart.metadata.PSObject.Properties["controllerDpadMode"]) { [string]$cfgPostRestart.metadata.controllerDpadMode } else { "" }
    if ($persistedMode -ne "quickActions") { throw "Control option controllerDpadMode failed persistence across quit: got '$persistedMode'" }

    $s2 = $null
    try {
        $s2 = Start-RestartedAutomationPlayer $GameDir $PlayerDir $DataDir $LogsDir $SbEnv $StreamProc $TimeoutSeconds
        $null = Enter-FarmhouseContinueSlot -Port $s2.port -Token $s2.tok -DiaryIndex 0
        $gSave = Invoke-FarmhouseDiarySaveTest -Port $s2.port -Token $s2.tok -ShotsDir $ShotsDir -MemcardPath $MemcardPath -EvidenceBag $EvidenceBag -PosGetter $PosGetter
        $gSave["session2WarmSec"] = $s2.warmSec
        Send-WindowClose -Hwnd $s2.hwnd
        if (-not $s2.proc.WaitForExit(15000) -or $s2.proc.ExitCode -ne 0) { throw "Live E2E Session 2 abnormal exit ($($s2.proc.ExitCode))" }
    } finally {
        $null = Detach-ExeboxAutomationWindow $StreamProc
        if ($s2 -and $s2.proc -and (-not $s2.proc.HasExited)) { $s2.proc.Kill(); $null = $s2.proc.WaitForExit(5000) }
    }

    Write-Host "[Test G Reload] Relaunching fresh sandbox process & loading newly saved Diary 2..."
    $null = Send-ExeboxStreamEvent -StepId "TEST-G-RELOAD" -Title "Cross-Restart Diary 2 Reload" -Status "running" -Message "Reloading saved Diary 2 from slot1.mcr"
    $s3 = $null
    try {
        $s3 = Start-RestartedAutomationPlayer $GameDir $PlayerDir $DataDir $LogsDir $SbEnv $StreamProc $TimeoutSeconds
        $tReload = Enter-FarmhouseContinueSlot -Port $s3.port -Token $s3.tok -DiaryIndex 1
        Start-Sleep -Milliseconds 3500
        $pReloadPng = Join-Path $ShotsDir "e2e_24_diary2_reloaded.png"
        Save-VerifiedSnapshot $s3.port $s3.tok $pReloadPng $EvidenceBag; $null = Assert-PngNotBlack $pReloadPng
        $gSave["diary2ReloadOverlay"] = ("0x{0:X}" -f $tReload.mem["0x8005E39C"][0])
        $gSave["session3WarmSec"] = $s3.warmSec
        $gSave["settingsPersistedAcrossRestart"] = $true
        Send-WindowClose -Hwnd $s3.hwnd
        if (-not $s3.proc.WaitForExit(15000) -or $s3.proc.ExitCode -ne 0) { throw "Live E2E Session 3 abnormal exit ($($s3.proc.ExitCode))" }
    } finally {
        $null = Detach-ExeboxAutomationWindow $StreamProc
        if ($s3 -and $s3.proc -and (-not $s3.proc.HasExited)) { $s3.proc.Kill(); $null = $s3.proc.WaitForExit(5000) }
    }
    return $gSave
}
