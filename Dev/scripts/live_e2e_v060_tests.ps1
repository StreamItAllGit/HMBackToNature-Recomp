#Requires -Version 5.1
# @module: Dev/scripts/live_e2e_v060_tests.ps1
# @purpose: v0.6.0-alpha.1 live E2E probes (720p Tab_Controls/Tab_DiscMedia bounds, haptic rumble zero-RAM check, and Year-3 diary trace parity).
# @depends-on: Dev/scripts/live_e2e_helpers.ps1, Dev/scripts/live_e2e_diary_tests.ps1
# @exports: Invoke-V060DrawerBoundsCheck, Invoke-V060HapticRumbleCheck, Invoke-V060Year3TraceParityCheck

Set-StrictMode -Version Latest

function Invoke-V060DrawerBoundsCheck {
    param(
        [int]$Port,
        [string]$Token,
        [string]$ShotsDir,
        $EvidenceBag
    )

    Write-Host "[Test V060-1] Verifying 720p Tab_Controls (Controls_CustomizeKeybinds visible) & Tab_DiscMedia..."
    Send-ExeboxStreamEvent -StepId "V060-UI" -Title "720p Controls & Disc Tabs" -Status "running" -Message "Checking 720p Tab_Controls overflow and Tab_DiscMedia label" | Out-Null

    Open-DrawerTab $Port $Token "Tab_Controls"
    $btn = Wait-TreeControl -Port $Port -Token $Token "Controls_CustomizeKeybinds" -TimeoutMs 15000
    $ctrlShot = Join-Path $ShotsDir "e2e_v060_01_tab_controls_720p.png"
    Save-VerifiedSnapshot $Port $Token $ctrlShot $EvidenceBag

    $within720p = $true
    $btnBottom = $null
    if ($btn.PSObject.Properties["bounds"] -and $null -ne $btn.bounds) {
        $b = $btn.bounds
        $btnBottom = [double]$b.y + [double]$b.height
        if ($btnBottom -gt 720.0) {
            $within720p = $false
        }
    }
    elseif ($btn.PSObject.Properties["y"] -and $btn.PSObject.Properties["height"]) {
        $btnBottom = [double]$btn.y + [double]$btn.height
        if ($btnBottom -gt 720.0) {
            $within720p = $false
        }
    }
    if (-not $within720p) {
        throw "Tab_Controls Controls_CustomizeKeybinds overflowed 720p bottom edge: bottom=$btnBottom"
    }

    Click-UiAndWait $Port $Token "Tab_DiscMedia" 260
    $null = Wait-TreeControl -Port $Port -Token $Token "Disc_ChangeModule"
    $discShot = Join-Path $ShotsDir "e2e_v060_02_tab_disc_720p.png"
    Save-VerifiedSnapshot $Port $Token $discShot $EvidenceBag
    Close-Drawer $Port $Token

    return @{
        controlsCustomizeKeybindsVisible = [bool]$btn.isVisible
        controlsButtonBottom = $btnBottom
        within720p = $within720p
        discTabCaptured = $true
    }
}

function Invoke-V060HapticRumbleCheck {
    param(
        [int]$Port,
        [string]$Token,
        [string]$CfgPath
    )

    Write-Host "[Test V060-2] Verifying haptic rumble configuration & live farmhouse controller pulse stability..."
    Send-ExeboxStreamEvent -StepId "V060-RUMBLE" -Title "Haptic Rumble & Zero-RAM" -Status "running" -Message "Checking isRumbleEnabled & live tool/interact pulses" | Out-Null

    $rumbleEnabled = $true
    if (Test-Path -LiteralPath $CfgPath) {
        $cfg = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
        if ($cfg.PSObject.Properties["isRumbleEnabled"]) {
            $rumbleEnabled = [bool]$cfg.isRumbleEnabled
        }
    }

    $tBefore = Read-DiagTelemetry $Port $Token
    Send-DiagCommand $Port $Token "pad:square:hold:12"
    Start-Sleep -Milliseconds 350
    Send-DiagCommand $Port $Token "pad:clear"
    Start-Sleep -Milliseconds 150
    Send-DiagCommand $Port $Token "pad:cross:hold:10"
    Start-Sleep -Milliseconds 350
    Send-DiagCommand $Port $Token "pad:clear"

    $tAfter = Wait-TelemetryCondition $Port $Token { param($t) $t.cf -gt $tBefore.cf } 5000 80
    if ($tAfter.xaDrops -ne 0) {
        throw "Haptic rumble live probe experienced xaDrops=$($tAfter.xaDrops)."
    }

    return @{
        isRumbleEnabled = $rumbleEnabled
        cpuFramesDelta = ($tAfter.cf - $tBefore.cf)
        xaDrops = $tAfter.xaDrops
    }
}

function Invoke-V060Year3TraceParityCheck {
    param(
        [string]$GameDir,
        [string]$PlayerDir,
        [string]$DataDir,
        [string]$LogsDir,
        [string]$ShotsDir,
        [string]$MemcardPath,
        [hashtable]$SbEnv,
        $StreamProc,
        $EvidenceBag,
        [int]$TimeoutSeconds
    )

    Write-Host "[Test V060-3] Booting Year-3 forged diary (.mcr) for live trace parity verification..."
    Send-ExeboxStreamEvent -StepId "V060-Y3" -Title "Year-3 Trace Parity" -Status "running" -Message "Loading Year 3 Spring Day 1 diary save" | Out-Null

    New-ManufacturedDiaryMemcard -DestinationPath $MemcardPath -Year 3 -Season 0 -Day 1 -Gold 50000
    $oracleRes = Test-ManufacturedMemcardViaOracle -MemcardDir (Split-Path -Parent $MemcardPath)

    $s4 = $null
    try {
        $s4 = Start-RestartedAutomationPlayer $GameDir $PlayerDir $DataDir $LogsDir $SbEnv $StreamProc $TimeoutSeconds
        $tLoad = Enter-FarmhouseContinueSlot -Port $s4.port -Token $s4.tok -DiaryIndex 0
        Start-Sleep -Milliseconds 2200
        $tNow = Read-DiagTelemetry $s4.port $s4.tok
        $y3Png = Join-Path $ShotsDir "e2e_v060_03_year3_eval.png"
        Save-VerifiedSnapshot $s4.port $s4.tok $y3Png $EvidenceBag
        $luma = Assert-PngNotBlack $y3Png

        Send-WindowClose -Hwnd $s4.hwnd
        if (-not $s4.proc.WaitForExit(15000) -or $s4.proc.ExitCode -ne 0) {
            throw "Live E2E Year-3 session abnormal exit ($($s4.proc.ExitCode))"
        }

        return @{
            oracleValid = [bool]$oracleRes.all_checksums_valid
            year3Overlay = ("0x{0:X2}" -f $tNow.mem["0x8005E39C"][0])
            year3Submode = $tNow.mem["0x80070CC0"][0]
            year3Flags0 = ("0x{0:X8}" -f $tNow.mem["0x8006C844"][0])
            warmSec = $s4.warmSec
            pngLuma = $luma
            loadOverlay = ("0x{0:X2}" -f $tLoad.mem["0x8005E39C"][0])
        }
    }
    finally {
        $null = Detach-ExeboxAutomationWindow $StreamProc
        if ($s4 -and $s4.proc -and (-not $s4.proc.HasExited)) {
            $s4.proc.Kill()
            $null = $s4.proc.WaitForExit(5000)
        }
    }
}
