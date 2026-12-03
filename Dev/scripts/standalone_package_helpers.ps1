#Requires -Version 5.1
# @module: Dev/scripts/standalone_package_helpers.ps1
# @purpose: Builds RecompStandalone10 self-contained *-Standalone-Portable.zip bundling minimal reSlate runtime alongside launcher + .recomp.
# @depends-on: Dev/scripts/package_helpers.ps1, Dev/lib/reSlate/, Dev/lib/reEngine/
# @exports: New-RecompStandalonePortableZip

Set-StrictMode -Version Latest

function New-RecompStandalonePortableZip {
    param(
        [Parameter(Mandatory = $true)][string]$DevDir,
        [Parameter(Mandatory = $true)][string]$StageDir,
        [Parameter(Mandatory = $true)][string]$OutDir,
        [Parameter(Mandatory = $true)][string]$Version,
        [Parameter(Mandatory = $true)]$DocMap,
        [Parameter(Mandatory = $true)][string]$WorkTemp
    )

    $reSlateLib = Join-Path $DevDir "lib\reSlate"
    $reEngineLib = Join-Path $DevDir "lib\reEngine"
    if (-not (Test-Path -LiteralPath $reSlateLib)) {
        throw "Missing Dev\lib\reSlate runtime directory for Standalone-Portable packaging."
    }

    $standaloneZipName = "MeadowValley-BackToEarth-SlateOne-04-v$Version-win-x64-Standalone-Portable.zip"
    $standaloneZipPath = Join-Path $OutDir $standaloneZipName
    $standaloneStage = Join-Path $WorkTemp "standalone_portable_stage"
    if (Test-Path -LiteralPath $standaloneStage) {
        Remove-Item -LiteralPath $standaloneStage -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $standaloneStage | Out-Null

    Copy-Item -Path (Join-Path $StageDir "*") -Destination $standaloneStage -Recurse -Force
    $engineOutDir = Join-Path $standaloneStage "engine\reSlate"
    New-Item -ItemType Directory -Force -Path $engineOutDir | Out-Null

    $runtimeSkipPatterns = @("*.xml", "*.pdb", "reSlate.Decomp.*")
    Get-ChildItem -LiteralPath $reSlateLib -File | ForEach-Object {
        $name = $_.Name
        $shouldSkip = $false
        foreach ($pat in $runtimeSkipPatterns) {
            if ($name -ilike $pat) {
                $shouldSkip = $true
                break
            }
        }
        if (-not $shouldSkip) {
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $engineOutDir $name) -Force
        }
    }

    foreach ($extraDll in @("SDL3.dll", "reEngine.Core.dll", "reEngine.Host.dll")) {
        $dst = Join-Path $engineOutDir $extraDll
        $src = Join-Path $reEngineLib $extraDll
        if ((-not (Test-Path -LiteralPath $dst)) -and (Test-Path -LiteralPath $src)) {
            Copy-Item -LiteralPath $src -Destination $dst -Force
        }
    }

    foreach ($kv in $DocMap.GetEnumerator()) {
        Write-Utf8Text (Join-Path $standaloneStage $kv.Key) $kv.Value
    }

    $forbiddenHits = @(Get-ChildItem -Path $standaloneStage -Recurse -File | Where-Object {
        ($_.Name -ilike "*-Setup-*.exe") -or
        ($_.Name -ieq "AGENTS.md") -or
        ($_.Extension -in @(".pdb", ".xml")) -or
        ($_.Name -ilike "*.Generated.dll") -or
        ($_.Name -ilike "*.g.cs")
    })
    if ($forbiddenHits.Count -gt 0) {
        throw "Standalone-Portable staging violation: $($forbiddenHits.FullName -join ', ')"
    }

    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
    if (Test-Path -LiteralPath $standaloneZipPath) {
        Remove-Item -LiteralPath $standaloneZipPath -Force
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $standaloneStage,
        $standaloneZipPath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false)

    return $standaloneZipPath
}
