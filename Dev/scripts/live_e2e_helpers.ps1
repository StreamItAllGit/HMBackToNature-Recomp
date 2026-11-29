#Requires -Version 5.1
# @module: Dev/scripts/live_e2e_helpers.ps1
# @purpose: Manufactured 4-block PS1 diary .mcr builder/oracle validator, Diag_CommandInput/Diag_Telemetry helpers, WAV PCM validator, and snapshot helper for live gameplay E2E.
# @depends-on: Dev/scripts/stage2_e2e_helpers.ps1, Research/HarvestMoonBackToNature-PlayStation/Dev/scripts/hmbtn_save_diary.py
# @exports: New-ManufacturedDiaryMemcard, Test-ManufacturedMemcardViaOracle, Send-DiagCommand, Read-DiagTelemetry, Wait-TelemetryCondition, Assert-WavHasRealAudio, Save-VerifiedSnapshot, Click-UiAndWait, Wait-ConfigBindingValue, Assert-PngNotBlack, Invoke-QuickSaveQuickLoadCheck

Set-StrictMode -Version Latest

function Set-U16LE([byte[]]$Buf, [int]$Off, [uint16]$Val) {
    $Buf[$Off] = [byte]($Val -band 0xFF); $Buf[$Off + 1] = [byte](($Val -shr 8) -band 0xFF)
}
function Set-U32LE([byte[]]$Buf, [int]$Off, [uint32]$Val) {
    for ($i = 0; $i -lt 4; $i++) { $Buf[$Off + $i] = [byte](($Val -shr ($i * 8)) -band 0xFF) }
}
function Set-I32LE([byte[]]$Buf, [int]$Off, [int32]$Val) {
    [Array]::Copy([BitConverter]::GetBytes($Val), 0, $Buf, $Off, 4)
}
function Set-I16LE([byte[]]$Buf, [int]$Off, [int16]$Val) {
    [Array]::Copy([BitConverter]::GetBytes($Val), 0, $Buf, $Off, 2)
}
function Get-XorRange([byte[]]$Buf, [int]$Start, [int]$Count) {
    [byte]$x = 0; for ($i = 0; $i -lt $Count; $i++) { $x = [byte]($x -bxor $Buf[$Start + $i]) }; return $x
}

function New-ManufacturedDiaryMemcard([string]$DestinationPath, [int]$Year = 1, [int]$Season = 0, [int]$Day = 14, [int]$Gold = 12500) {
    New-Item -ItemType Directory -Force (Split-Path -Parent $DestinationPath) | Out-Null
    $mcr = New-Object byte[] 131072
    $mcr[0] = 0x4D; $mcr[1] = 0x43; $mcr[0x7F] = 0x0E

    $fname = [System.Text.Encoding]::ASCII.GetBytes("BASLUS-01115-FARM0")
    for ($blk = 0; $blk -lt 4; $blk++) {
        $d = ($blk + 1) * 128
        $mcr[$d] = if ($blk -eq 0) { 0x51 } elseif ($blk -lt 3) { 0x52 } else { 0x53 }
        if ($blk -eq 0) { Set-U32LE $mcr ($d + 4) ([uint32]0x8000); [Array]::Copy($fname, 0, $mcr, $d + 10, $fname.Length) }
        $nxt = if ($blk -lt 3) { [uint16]($blk + 1) } else { [uint16]0xFFFF }
        Set-U16LE $mcr ($d + 8) $nxt
        $mcr[$d + 0x7F] = Get-XorRange $mcr $d 127
    }
    for ($slot = 4; $slot -lt 15; $slot++) {
        $d = ($slot + 1) * 128; $mcr[$d] = 0xA0; Set-U16LE $mcr ($d + 8) ([uint16]0xFFFF)
        $mcr[$d + 0x7F] = Get-XorRange $mcr $d 127
    }

    $save = New-Object byte[] 32768
    $save[0] = 0x53; $save[1] = 0x43; $save[2] = 0x13; $save[3] = 0x04
    [byte[]]$sjis = @(0x82, 0x67, 0x82, 0x6C, 0x82, 0x50, 0x81, 0x40, 0x82, 0x65, 0x82, 0x81, 0x82, 0x92, 0x82, 0x8D)
    [Array]::Copy($sjis, 0, $save, 4, $sjis.Length)
    Set-U16LE $save 0x60 0x0000; Set-U16LE $save 0x62 0x3FE0; Set-U16LE $save 0x64 0x7FFF
    for ($px = 0; $px -lt 128; $px++) { $save[0x80 + $px] = 0x11; $save[0x100 + $px] = 0x22; $save[0x180 + $px] = 0x12 }

    Set-U16LE $save 0x0200 ([uint16]$Year); Set-U16LE $save 0x0202 ([uint16]$Season)
    Set-U32LE $save 0x0204 (([uint32]2 -shl 16) -bor [uint32]$Day); Set-I16LE $save 0x0208 ([int16]$Day)
    Set-I32LE $save 0x020C ([int32]$Gold); Set-U32LE $save 0x0210 3600; Set-U32LE $save 0x0214 120
    Set-U16LE $save 0x0218 0xFFFF; Set-U16LE $save 0x021A 1
    [byte[]]$fName = @(0x2B, 0x42, 0x35, 0x3F, 0x3E, 0x14)
    [Array]::Copy($fName, 0, $save, 0x022C, $fName.Length)
    Set-U32LE $save 0x0234 0x14

    $payload = New-Object byte[] (251 * 127)
    Set-I16LE $payload 0x2350 ([int16]$Year); Set-U16LE $payload 0x2352 ([uint16]$Season); Set-U16LE $payload 0x2354 ([uint16]$Day)
    Set-U16LE $payload 0x2356 2; Set-U16LE $payload 0x2358 8; Set-U16LE $payload 0x235A 0; Set-U16LE $payload 0x235C 2
    Set-U16LE $payload 0x2360 1; Set-U16LE $payload 0x2362 480; $payload[0x2364] = 0; $payload[0x2365] = 0; Set-U16LE $payload 0x2366 0
    $pl = 0x3060
    Set-I16LE $payload ($pl + 0x12) 95; Set-I16LE $payload ($pl + 0x14) 0
    Set-I16LE $payload ($pl + 0x1E) 2; Set-I16LE $payload ($pl + 0x22) 0
    Set-I32LE $payload ($pl + 0x5C) ([int32]$Gold); Set-I32LE $payload ($pl + 0x60) 42; Set-U32LE $payload ($pl + 0x6C) 0
    for ($i = 0; $i -lt 37; $i++) {
        $no = 0x1F34 + ($i * 14); if ($i -eq 0) { Set-U32LE $payload $no 0x200 }
        Set-I16LE $payload ($no + 4) ([int16][Math]::Min(255, 50 + $i * 3))
        Set-I16LE $payload ($no + 6) ([int16][Math]::Min(65535, 1000 + $i * 500)); Set-U16LE $payload ($no + 8) 1
    }

    [byte]$combined = 0
    for ($b = 0; $b -lt 251; $b++) {
        $dst = 0x0280 + ($b * 128); [Array]::Copy($payload, $b * 127, $save, $dst, 127)
        $pb = Get-XorRange $save $dst 127; $save[$dst + 127] = $pb; $combined = [byte]($combined -bxor $pb)
    }
    $save[0x0238] = $combined
    $save[0x027F] = Get-XorRange $save 0x0200 127
    [Array]::Copy($save, 0, $mcr, 8192, 32768)
    [System.IO.File]::WriteAllBytes($DestinationPath, $mcr)
}

function Test-ManufacturedMemcardViaOracle([string]$MemcardDir, [string]$OracleScriptPath = "") {
    if ([string]::IsNullOrWhiteSpace($OracleScriptPath)) {
        $ecoRoot = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)))
        $OracleScriptPath = Join-Path $ecoRoot "Research\HarvestMoonBackToNature-PlayStation\Dev\scripts\hmbtn_save_diary.py"
    }
    if (-not (Test-Path -LiteralPath $OracleScriptPath)) { throw "Oracle parser missing at $OracleScriptPath" }
    $outJson = (& python -B $OracleScriptPath --data-dir $MemcardDir 2>&1 | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "hmbtn_save_diary.py failed ($LASTEXITCODE): $outJson" }
    $parsed = $outJson | ConvertFrom-Json
    if (-not $parsed.all_checksums_valid -or [int]$parsed.slot_count -lt 1) {
        throw "Manufactured memcard oracle check failed: $outJson"
    }
    if ($parsed.output -and (Test-Path -LiteralPath $parsed.output)) {
        return (Get-Content -LiteralPath $parsed.output -Raw | ConvertFrom-Json)
    }
    return $parsed
}

function Send-DiagCommand([int]$Port, [string]$Token, [string]$Command) {
    $null = Invoke-LoopbackJson -Port $Port -Token $Token -Method "POST" -Route "/v1/keyboard" -Body @{
        action = "type"; targetId = "Diag_CommandInput"; text = $Command
    }
}

function Read-DiagTelemetry([int]$Port, [string]$Token) {
    $tree = Invoke-LoopbackJson -Port $Port -Token $Token -Method "GET" -Route "/v1/tree"
    $node = Find-TreeNodeRecursive -Node $tree.data -ControlId "Diag_Telemetry"
    $raw = if ($null -ne $node) { [string]$node.text } else { "" }
    $res = [ordered]@{ raw = $raw; presFps = 0.0; vbFps = 0.0; p99 = 0.0; cpuMs = 0.0; ovHash = [long]0; hf = [long]0; cf = [long]0; pad = 0; gp = 0; rms = 0.0; peak = 0; asmp = [long]0; lastAsm = 0; xaDrops = 0; wav = ""; mem = @{} }
    if ([string]::IsNullOrWhiteSpace($raw)) { return $res }
    foreach ($part in $raw.Split('|')) {
        $eq = $part.IndexOf('='); if ($eq -le 0) { continue }
        $k = $part.Substring(0, $eq); $v = $part.Substring($eq + 1)
        switch ($k) {
            "presFps" { $res.presFps = [double]$v }
            "vbFps"   { $res.vbFps = [double]$v }
            "p99"     { $res.p99 = [double]$v }
            "cpuMs"   { $res.cpuMs = [double]$v }
            "ovHash"  { $res.ovHash = [long]$v }
            "hf"      { $res.hf = [long]$v }
            "cf"      { $res.cf = [long]$v }
            "pad"     { $res.pad = [Convert]::ToInt32($v, 16) }
            "gp"      { $res.gp = [Convert]::ToInt32($v, 16) }
            "rms"     { $res.rms = [double]$v }
            "peak"    { $res.peak = [int]$v }
            "asmp"    { $res.asmp = [long]$v }
            "lastAsm" { $res.lastAsm = [int]$v }
            "xaDrops" { $res.xaDrops = [int]$v }
            "wav"     { $res.wav = $v }
            "mem" {
                foreach ($entry in $v.Split(',')) {
                    $segs = $entry.Split(':'); if ($segs.Length -lt 2) { continue }
                    $words = @(); for ($i = 1; $i -lt $segs.Length; $i++) { $words += [Convert]::ToUInt32($segs[$i], 16) }
                    $res.mem[$segs[0]] = $words
                }
            }
        }
    }
    return $res
}

function Wait-TelemetryCondition([int]$Port, [string]$Token, [scriptblock]$Predicate, [int]$TimeoutMs = 5000, [int]$PollMs = 55) {
    $deadline = (Get-Date).AddMilliseconds($TimeoutMs)
    $last = $null
    while ((Get-Date) -lt $deadline) {
        $last = Read-DiagTelemetry -Port $Port -Token $Token
        if (& $Predicate $last) { return $last }
        Start-Sleep -Milliseconds $PollMs
    }
    $rawStr = if ($last) { $last.raw } else { "<empty>" }
    throw "Timed out waiting for Diag_Telemetry condition after ${TimeoutMs}ms. Last: $rawStr"
}

function Assert-WavHasRealAudio([string]$WavPath, [double]$MinRms = 50.0, [int]$MinPeak = 300) {
    if (-not (Test-Path -LiteralPath $WavPath)) { throw "Captured WAV missing at $WavPath" }
    $py = @'
import json, math, struct, sys, wave
p, min_rms, min_peak = sys.argv[1], float(sys.argv[2]), int(sys.argv[3])
with wave.open(p, "rb") as w:
    ch, sw, fr, nf = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
    raw = w.readframes(nf)
samples = struct.unpack("<" + "h" * (len(raw) // 2), raw)
peak = max(abs(x) for x in samples) if samples else 0
rms = math.sqrt(sum(x * x for x in samples) / max(1, len(samples)))
ok = (ch == 2 and sw == 2 and fr == 44100 and nf >= fr * 2 and rms >= min_rms and peak >= min_peak)
print(json.dumps({"ok": ok, "channels": ch, "sampleRate": fr, "frames": nf, "durationSec": round(nf / fr, 2), "rms": round(rms, 2), "peak": peak}))
sys.exit(0 if ok else 3)
'@
    $res = ($py | & python - $WavPath $MinRms $MinPeak 2>&1 | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "WAV audio verification failed ($LASTEXITCODE): $res" }
    return ($res | ConvertFrom-Json)
}

function Save-VerifiedSnapshot([int]$Port, [string]$Token, [string]$OutPath, $EvidenceBag = $null) {
    New-Item -ItemType Directory -Force (Split-Path -Parent $OutPath) | Out-Null
    $null = Invoke-LoopbackJson -Port $Port -Token $Token -Method "POST" -Route "/v1/snapshot" -Body @{ filePath = $OutPath }
    Assert-ValidPng -Path $OutPath
    if ($null -ne $EvidenceBag) { $EvidenceBag.Add($OutPath) }
}

function Click-UiAndWait([int]$Port, [string]$Token, [string]$ControlId, [int]$SleepMs = 220) {
    $null = Wait-TreeControl -Port $Port -Token $Token -ControlId $ControlId -TimeoutMs 15000
    $null = Invoke-LoopbackJson -Port $Port -Token $Token -Method "POST" -Route "/v1/pointer" -Body @{ action = "click"; targetId = $ControlId }
    if ($SleepMs -gt 0) { Start-Sleep -Milliseconds $SleepMs }
}

function Wait-ConfigBindingValue([string]$Path, [string]$ActionName, [int]$Expected, [int]$TimeoutMs = 4000, [scriptblock]$RetryAction = $null) {
    $deadline = (Get-Date).AddMilliseconds($TimeoutMs)
    $retryAt = (Get-Date).AddMilliseconds([Math]::Floor($TimeoutMs / 2.0))
    $retried = $false
    while ((Get-Date) -lt $deadline) {
        if (Test-Path -LiteralPath $Path) {
            try {
                $obj = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
                if ([int]$obj.keyBindings.controllerBindings.$ActionName -eq $Expected) { return $true }
            } catch { $null = $_ }
        }
        if ((-not $retried) -and ($null -ne $RetryAction) -and ((Get-Date) -ge $retryAt)) {
            $retried = $true; & $RetryAction
        }
        Start-Sleep -Milliseconds 120
    }
    return $false
}

function Assert-PngNotBlack([string]$Path, [double]$MinMeanLuma = 12.0, [double]$MinNonBlackPct = 5.0) {
    Add-Type -AssemblyName System.Drawing
    $bmp = [System.Drawing.Bitmap]::new($Path)
    try {
        $sumLuma = 0.0; $nonBlack = 0; $samples = 0
        $stepX = [Math]::Max(1, [int]($bmp.Width / 32)); $stepY = [Math]::Max(1, [int]($bmp.Height / 24))
        for ($y = [int]($bmp.Height * 0.12); $y -lt [int]($bmp.Height * 0.90); $y += $stepY) {
            for ($x = [int]($bmp.Width * 0.15); $x -lt [int]($bmp.Width * 0.85); $x += $stepX) {
                $c = $bmp.GetPixel($x, $y)
                $luma = (0.299 * $c.R) + (0.587 * $c.G) + (0.114 * $c.B)
                $sumLuma += $luma; $samples++
                if ($luma -gt 8.0) { $nonBlack++ }
            }
        }
        $meanLuma = if ($samples -gt 0) { [Math]::Round($sumLuma / $samples, 2) } else { 0.0 }
        $pct = if ($samples -gt 0) { [Math]::Round((100.0 * $nonBlack) / $samples, 2) } else { 0.0 }
        if ($meanLuma -lt $MinMeanLuma -or $pct -lt $MinNonBlackPct) {
            throw "Screenshot '$Path' failed non-black check: meanLuma=$meanLuma nonBlackPct=${pct}%."
        }
        return @{ meanLuma = $meanLuma; nonBlackPct = $pct; samples = $samples }
    } finally { $bmp.Dispose() }
}

function Invoke-QuickSaveQuickLoadCheck([int]$Port, [string]$Token, [string]$ShotsDir, [string]$GameDir, $EvidenceBag, [scriptblock]$PosGetter) {
    $prePng = Join-Path $ShotsDir "e2e_16_before_quicksave.png"
    Save-VerifiedSnapshot $Port $Token $prePng $EvidenceBag
    $sPre = Assert-PngNotBlack $prePng
    $tPre = Read-DiagTelemetry $Port $Token
    $pPre = & $PosGetter $tPre

    $savesDir = Join-Path $GameDir "data\saves"
    $preF5Utc = [DateTime]::UtcNow.AddSeconds(-1)
    Send-DiagCommand $Port $Token "key:F5:hold:6"
    $dl = (Get-Date).AddMilliseconds(4000); $rst = $null; $retryAt = (Get-Date).AddMilliseconds(1600); $retried = $false
    while ((Get-Date) -lt $dl) {
        $rst = @(Get-ChildItem -LiteralPath $savesDir -Filter "*.rst*" -File -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTimeUtc -ge $preF5Utc })
        if ($rst.Count -gt 0) { break }
        if (-not $retried -and (Get-Date) -ge $retryAt) { Send-DiagCommand $Port $Token "key:F5:hold:6"; $retried = $true }
        Start-Sleep -Milliseconds 100
    }
    if ($null -eq $rst -or $rst.Count -eq 0) { throw "QuickSave (F5) produced no .rst snapshot in $savesDir." }
    Start-Sleep -Milliseconds 350

    Send-DiagCommand $Port $Token "pad:lstick:-0.95,-0.4:hold:45"; Start-Sleep -Milliseconds 950; Send-DiagCommand $Port $Token "pad:clear"
    $pMoved = & $PosGetter (Read-DiagTelemetry $Port $Token)
    if ($pMoved[0] -eq $pPre[0] -and $pMoved[2] -eq $pPre[2]) { throw "Pre-QuickLoad movement delta was 0: pre=($($pPre -join ','))" }

    Send-DiagCommand $Port $Token "key:F9:hold:6"
    Start-Sleep -Milliseconds 2600
    $afterPng = Join-Path $ShotsDir "e2e_17_after_quickload.png"
    Save-VerifiedSnapshot $Port $Token $afterPng $EvidenceBag
    $sAfter = Assert-PngNotBlack $afterPng

    $samples = @(); for ($i = 0; $i -lt 4; $i++) { $samples += (Read-DiagTelemetry $Port $Token); Start-Sleep -Milliseconds 220 }
    $maxCpu = ($samples | ForEach-Object { $_.cpuMs } | Measure-Object -Maximum).Maximum
    $minVb = ($samples | ForEach-Object { $_.vbFps } | Measure-Object -Minimum).Minimum
    $minOv = ($samples | ForEach-Object { $_.ovHash } | Measure-Object -Minimum).Minimum
    $maxOv = ($samples | ForEach-Object { $_.ovHash } | Measure-Object -Maximum).Maximum
    $ovDelta = $maxOv - $minOv
    $lastT = $samples[-1]; $pPostLoad = & $PosGetter $lastT
    if ($maxCpu -ge 20.0) { throw "Post-QuickLoad cpuMs=${maxCpu}ms exceeded 20.0ms ceiling ($($lastT.raw))." }
    if ($minVb -lt 30.0) { throw "Post-QuickLoad vbFps=${minVb} collapsed below 30.0 ($($lastT.raw))." }
    if ($ovDelta -gt 2) { throw "Post-QuickLoad ovHash thrashed by $ovDelta ($($lastT.raw))." }
    if ($lastT.xaDrops -ne 0) { throw "Post-QuickLoad xaDrops=$($lastT.xaDrops) != 0 ($($lastT.raw))." }

    Send-DiagCommand $Port $Token "pad:lstick:-0.85,-0.55:hold:35"; Start-Sleep -Milliseconds 850; Send-DiagCommand $Port $Token "pad:clear"
    $pPostMove = & $PosGetter (Read-DiagTelemetry $Port $Token)
    if ($pPostMove[0] -eq $pPostLoad[0] -and $pPostMove[2] -eq $pPostLoad[2]) { throw "Post-QuickLoad movement delta was 0." }
    $postMovePng = Join-Path $ShotsDir "e2e_18_after_quickload_move.png"
    Save-VerifiedSnapshot $Port $Token $postMovePng $EvidenceBag
    $null = Assert-PngNotBlack $postMovePng
    return @{
        preSavePos = $pPre; movedPos = $pMoved; postLoadPos = $pPostLoad; postLoadMovePos = $pPostMove
        beforePngStats = $sPre; afterLoadPngStats = $sAfter; maxCpuMs = $maxCpu; minVbFps = $minVb; ovHashDelta = $ovDelta; xaDrops = $lastT.xaDrops
    }
}
