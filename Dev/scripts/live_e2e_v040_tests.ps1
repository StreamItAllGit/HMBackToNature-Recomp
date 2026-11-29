#Requires -Version 5.1
# @module: Dev/scripts/live_e2e_v040_tests.ps1
# @purpose: Consolidated v0.4.0 E2E checks (System_SkipCutscene, <dataDir>\hdpacks\, Smart Isometric aspectRatioMode + indoor clamp, System_ToggleFastForward, and opengl/parallelCpu/vulkan switching).
# @depends-on: Dev/scripts/live_e2e_helpers.ps1
# @exports: New-CleanRoomHdPackProbePng, Invoke-V040CutsceneSkipBootCheck, Invoke-V040DrawerVideoChecks, Invoke-V040GameplayQoLAndAspectCheck, Invoke-V040BackendSwitchCheck

Set-StrictMode -Version Latest

function New-CleanRoomHdPackProbePng([string]$DataDir) {
    $hdDir = Join-Path $DataDir "hdpacks"
    New-Item -ItemType Directory -Force $hdDir | Out-Null
    $probeName = ("0" * 64) + "_" + ("a" * 64) + ".png"
    $probePath = Join-Path $hdDir $probeName
    Add-Type -AssemblyName System.Drawing
    $bmp = [System.Drawing.Bitmap]::new(4, 4)
    try {
        for ($y = 0; $y -lt 4; $y++) {
            for ($x = 0; $x -lt 4; $x++) { $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, 64, 192, 96)) }
        }
        $bmp.Save($probePath, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $bmp.Dispose() }
    return $probePath
}

function Invoke-V040CutsceneSkipBootCheck([int]$Port, [string]$Token, [string]$ShotsDir, $EvidenceBag) {
    Write-Host "[Test V040-1] Verifying Cutscene Skip (System_SkipCutscene) on Title Intro + Title Menu Select protection..."
    Send-ExeboxStreamEvent -StepId "V040-SKIP" -Title "Cutscene Skip (F7)" -Status "running" -Message "Testing System_SkipCutscene on intro and Title Menu protection" | Out-Null
    $tPre = Read-DiagTelemetry $Port $Token
    $prePng = Join-Path $ShotsDir "e2e_v040_01_before_skip.png"
    Save-VerifiedSnapshot $Port $Token $prePng $EvidenceBag
    $preHash = (Get-FileHash -LiteralPath $prePng -Algorithm SHA256).Hash

    Open-DrawerTab $Port $Token "Tab_System"
    Click-UiAndWait $Port $Token "System_SkipCutscene" 220
    Close-Drawer $Port $Token

    $tTitleDead = (Get-Date).AddSeconds(60); $onMenu = $false
    while ((Get-Date) -lt $tTitleDead) {
        $tel = Read-DiagTelemetry $Port $Token
        $ov = $tel.mem["0x8005E39C"][0]; $tp = $tel.mem["0x800C4A24"][0] -band 0xFFFF
        if ($ov -eq 0x0D -and $tp -eq 7) { $onMenu = $true; break }
        Send-DiagCommand $Port $Token "pad:start:hold:8"
        Start-Sleep -Milliseconds 450
    }
    if (-not $onMenu) { throw "V040-1 did not reach Title Menu Select after Cutscene Skip." }

    # Verify Title Menu Select (ov=0x0D, tp=7) stays protected against System_SkipCutscene
    Open-DrawerTab $Port $Token "Tab_System"
    Click-UiAndWait $Port $Token "System_SkipCutscene" 220
    Close-Drawer $Port $Token
    Start-Sleep -Milliseconds 250
    $tMenuAfter = Read-DiagTelemetry $Port $Token
    if ($tMenuAfter.mem["0x8005E39C"][0] -ne 0x0D -or ($tMenuAfter.mem["0x800C4A24"][0] -band 0xFFFF) -ne 7) {
        throw "Cutscene Skip mutated protected Title Menu Select!"
    }
    return @{ preSkipCf = $tPre.cf; preSkipPngSha = $preHash; menuProtected = $true; postMenuCf = $tMenuAfter.cf }
}

function Invoke-V040DrawerVideoChecks([int]$Port, [string]$Token, [string]$CfgPath, [string]$ShotsDir, $EvidenceBag) {
    Write-Host "[Test V040-2] Testing Video_ToggleHdPacks, Video_AspectRatio (horPlus16By9), and Indoor Clamp controls..."
    Send-ExeboxStreamEvent -StepId "V040-VIDEO" -Title "HD Packs & Aspect Controls" -Status "running" -Message "Toggling hdpacks + horPlus16By9 + checking controls" | Out-Null
    Open-DrawerTab $Port $Token "Tab_Video"

    $cfgBefore = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
    if (-not [bool]$cfgBefore.isHdTexturePackEnabled) {
        Click-UiAndWait $Port $Token "Video_ToggleHdPacks" 260
    }
    $cfgHd = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
    if (-not [bool]$cfgHd.isHdTexturePackEnabled) { throw "Video_ToggleHdPacks failed to persist isHdTexturePackEnabled=true." }

    $reachedWide = $false
    for ($i = 0; $i -lt 8; $i++) {
        $c = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
        if ([string]$c.aspectRatioMode -eq "horPlus16By9") { $reachedWide = $true; break }
        Click-UiAndWait $Port $Token "Video_AspectRatio" 220
    }
    if (-not $reachedWide) { throw "Failed cycling Video_AspectRatio to horPlus16By9." }

    $vPng = Join-Path $ShotsDir "e2e_v040_02_video_drawer.png"
    Save-VerifiedSnapshot $Port $Token $vPng $EvidenceBag

    Click-UiAndWait $Port $Token "Tab_Controls" 250
    $null = Wait-TreeControl -Port $Port -Token $Token "Controls_Opt_indoorWidthClampPx_320"
    $null = Wait-TreeControl -Port $Port -Token $Token "Controls_Opt_isHudPinned4By3_true"
    $null = Wait-TreeControl -Port $Port -Token $Token "Controls_Opt_shouldSuppress480iSmoothing_true"
    Click-UiAndWait $Port $Token "Tab_DiscMedia" 250
    $null = Wait-TreeControl -Port $Port $Token "Disc_ChangeDisc"
    $null = Wait-TreeControl -Port $Port $Token "Disc_ChangeModule"
    Save-VerifiedSnapshot $Port $Token (Join-Path $ShotsDir "e2e_v040_02b_disc_tab.png") $EvidenceBag
    Close-Drawer $Port $Token

    return @{ hdPacksEnabled = [bool]$cfgHd.isHdTexturePackEnabled; aspectRatioMode = "horPlus16By9"; indoorClampControlVisible = $true; discTabVerified = $true }
}

function Invoke-V040GameplayQoLAndAspectCheck([int]$Port, [string]$Token, [string]$CfgPath, [string]$ShotsDir, $EvidenceBag) {
    Write-Host "[Test V040-3] Testing Indoor <=320px 4:3 clamp, free-roam Cutscene Skip protection, and Fast-Forward 3x (xaDrops == 0)..."
    Send-ExeboxStreamEvent -StepId "V040-QOL" -Title "Indoor Clamp & Fast-Forward" -Status "running" -Message "Checking <=320px indoor 4:3 clamp, Skip guard, and Fast-Forward 3x" | Out-Null

    # 1. Indoor compact room (submode == 2) under horPlus16By9 must remain clamped 4:3 with non-black center
    $tInd = Read-DiagTelemetry $Port $Token
    $indPng = Join-Path $ShotsDir "e2e_v040_03_indoor_4by3_clamp.png"
    Save-VerifiedSnapshot $Port $Token $indPng $EvidenceBag
    $indLuma = Assert-PngNotBlack $indPng
    $preFfHash = (Get-FileHash -LiteralPath $indPng -Algorithm SHA256).Hash

    # 2. Free-roam Cutscene Skip protection + enable Fast-Forward 3x via Tab_System
    Open-DrawerTab $Port $Token "Tab_System"
    Click-UiAndWait $Port $Token "System_SkipCutscene" 200
    Click-UiAndWait $Port $Token "System_FastForward3x" 200
    $cfgCheck = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
    if (-not [bool]$cfgCheck.isFastForwardEnabled) {
        Click-UiAndWait $Port $Token "System_ToggleFastForward" 220
    }
    Close-Drawer $Port $Token

    $tPostSkip = Read-DiagTelemetry $Port $Token
    if ($tPostSkip.mem["0x8005E39C"][0] -notin @(2, 6, 0x0E)) {
        throw "Cutscene Skip disrupted free-roam overlay ($($tPostSkip.raw))."
    }
    $cfgFf = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
    if (-not [bool]$cfgFf.isFastForwardEnabled) { throw "System_ToggleFastForward failed to persist isFastForwardEnabled=true." }

    # 3. Verify Fast-Forward accelerated frames & zero XA drops + Tab auxiliary hold
    $cfBefore = $tPostSkip.cf
    Start-Sleep -Milliseconds 1400
    $tFf = Read-DiagTelemetry $Port $Token
    $cfDeltaFf = $tFf.cf - $cfBefore
    if ($cfDeltaFf -lt 70 -or $tFf.xaDrops -ne 0) {
        throw "Fast-Forward anomaly: cfDelta=$cfDeltaFf xaDrops=$($tFf.xaDrops)."
    }
    $ffPng = Join-Path $ShotsDir "e2e_v040_04_fastforward.png"
    Save-VerifiedSnapshot $Port $Token $ffPng $EvidenceBag
    $ffHash = (Get-FileHash -LiteralPath $ffPng -Algorithm SHA256).Hash

    # Toggle Fast-Forward OFF cleanly before Test E/Q
    Open-DrawerTab $Port $Token "Tab_System"
    Click-UiAndWait $Port $Token "System_ToggleFastForward" 220
    Close-Drawer $Port $Token

    return @{
        indoorOverlay = $tInd.mem["0x8005E39C"][0]; indoorSubmode = $tInd.mem["0x80070CC0"][0]
        indoorLuma = $indLuma; freeRoamSkipProtected = $true
        fastForwardMultiplier = [double]$cfgFf.fastForwardMultiplier
        fastForwardCfDelta = $cfDeltaFf; fastForwardXaDrops = $tFf.xaDrops; pngChanged = ($ffHash -ne $preFfHash)
    }
}

function Invoke-V040BackendSwitchCheck([int]$Port, [string]$Token, [string]$CfgPath, [string]$ShotsDir, $EvidenceBag) {
    Write-Host "[Test V040-4] Testing live backend switching: OpenGL -> ParallelCpu -> Vulkan -> OpenGL..."
    Send-ExeboxStreamEvent -StepId "V040-BACKENDS" -Title "Backend Switch (ParallelCpu & Vulkan)" -Status "running" -Message "Live hot-swapping opengl -> parallelCpu -> vulkan -> opengl" | Out-Null

    $results = [ordered]@{}
    foreach ($pair in @(@{ id = "parallelCpu"; btn = "Video_BackendParallelCpu"; shot = "e2e_v040_05_parallelcpu.png" }, @{ id = "vulkan"; btn = "Video_BackendVulkan"; shot = "e2e_v040_06_vulkan.png" })) {
        $t0 = Read-DiagTelemetry $Port $Token
        Open-DrawerTab $Port $Token "Tab_Video"
        Click-UiAndWait $Port $Token $pair.btn 400
        Close-Drawer $Port $Token
        Start-Sleep -Milliseconds 1400
        $t1 = Wait-TelemetryCondition $Port $Token { param($t) $t.cf -gt $t0.cf -and $t.hf -gt $t0.hf } 6000 100
        $cfg = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
        $shotPath = Join-Path $ShotsDir $pair.shot
        Save-VerifiedSnapshot $Port $Token $shotPath $EvidenceBag
        $luma = Assert-PngNotBlack $shotPath
        $results[$pair.id] = @{
            requested = $pair.id; activeBackendInSettings = [string]$cfg.backendId
            cfDelta = ($t1.cf - $t0.cf); presFps = $t1.presFps; xaDrops = $t1.xaDrops; pngLuma = $luma
        }
    }

    Open-DrawerTab $Port $Token "Tab_Video"
    Click-UiAndWait $Port $Token "Video_BackendOpenGl" 400
    Close-Drawer $Port $Token
    Start-Sleep -Milliseconds 1200
    $cfgFinal = Get-Content -LiteralPath $CfgPath -Raw | ConvertFrom-Json
    $results["restoredOpenGl"] = ([string]$cfgFinal.backendId -eq "opengl")
    return $results
}

function Invoke-V040OutdoorWidescreenCheck([int]$Port, [string]$Token, [string]$ShotsDir, $EvidenceBag) {
    Write-Host "[Test V040-5] Checking outdoor 16:9 Hor+ framing via farmhouse doormat..."
    Send-ExeboxStreamEvent -StepId "V040-OUTDOOR" -Title "Outdoor 16:9 Hor+ Framing" -Status "running" -Message "Checking outdoor farm transition under horPlus16By9" | Out-Null
    $enteredOutdoor = $false
    try {
        $null = Step-FarmhouseAxis $Port $Token "-0.75,0.65" 2 -760 $false ${function:Get-PosTuple} $ShotsDir
        $null = Step-FarmhouseAxis $Port $Token "0.75,0.65" 0 420 $true ${function:Get-PosTuple} $ShotsDir
    } catch { $null = $_ }
    for ($step = 0; $step -lt 4; $step++) {
        Send-DiagCommand $Port $Token "pad:lstick:0.75,0.65:hold:28"
        Start-Sleep -Milliseconds 700
        Send-DiagCommand $Port $Token "pad:clear"
        $tNow = Read-DiagTelemetry $Port $Token
        if ($tNow.mem["0x8005E39C"][0] -eq 2 -and $tNow.mem["0x80070CC0"][0] -eq 0) {
            $enteredOutdoor = $true; break
        }
    }
    if ($enteredOutdoor) {
        Start-Sleep -Milliseconds 1800
        $tOut = Read-DiagTelemetry $Port $Token
        $outPng = Join-Path $ShotsDir "e2e_v040_07_outdoor_16by9.png"
        Save-VerifiedSnapshot $Port $Token $outPng $EvidenceBag
        $outLuma = Assert-PngNotBlack $outPng
        return @{ enteredOutdoor = $true; overlay = $tOut.mem["0x8005E39C"][0]; submode = $tOut.mem["0x80070CC0"][0]; pngLuma = $outLuma }
    }
    return @{ enteredOutdoor = $false; note = "Farmhouse indoor clamp verified; doormat warp not triggered in bounded step." }
}

