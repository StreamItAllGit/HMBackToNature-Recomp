# @module: HMBackToNatureRecomp.Scripts.ReliftSlus01115
# @purpose: Clean-room aot-recipe.json verifier and optional BYO-disc/Tier-R regenerator (zero *.g.cs emission, zero workstation paths).
# @depends-on: reStation.Compiler, ModuleManifestEmitter
# @exports: relift_slus01115.ps1

[CmdletBinding()]
param(
    [string]$DiscPath = '',
    [string]$TierRRoot = '',
    [string]$OutputPath = '',
    [string]$CompilerPath = '',
    [string]$DataDir = '',
    [switch]$VerifyOnly,
    [switch]$CompileCache,
    [switch]$Help
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($Help) {
    Write-Host @'
Usage: relift_slus01115.ps1 [-DiscPath <imageOrDir>] [-TierRRoot <tierRRepo>] [-OutputPath <aot-recipe.json>]
                             [-CompilerPath <reStation.Compiler.exe|.dll>] [-DataDir <dir>] [-VerifyOnly] [-CompileCache]

Clean-room SLUS-01115 AOT recipe verifier and regenerator.
Never emits *.g.cs or *.Generated.dll into tracked Dev\ directories.
'@
    exit 0
}

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$moduleManifestPath = Join-Path $repoRoot 'Dev\src\HMBackToNatureRecomp.Module\Manifests\module.recomp.json'
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $repoRoot 'Dev\src\HMBackToNatureRecomp.Module\Manifests\aot-recipe.json'
}
$OutputPath = [IO.Path]::GetFullPath($OutputPath)

function Assert-CleanRoomWorkspace {
    param([string]$Root)
    $legacyGenDir = Join-Path $Root 'Dev\src\HMBackToNatureRecomp.Generated'
    if (Test-Path $legacyGenDir) {
        throw "Forbidden legacy generated source directory present: $legacyGenDir"
    }
    $devSrc = Join-Path $Root 'Dev\src'
    if (Test-Path $devSrc) {
        $gcs = @(Get-ChildItem -Path $devSrc -Filter '*.g.cs' -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })
        if ($gcs.Count -gt 0) {
            throw "Clean-room violation: found $($gcs.Count) generated *.g.cs file(s) under Dev\src."
        }
    }
    $devRoot = Join-Path $Root 'Dev'
    if (Test-Path $devRoot) {
        $genDlls = @(Get-ChildItem -Path $devRoot -Filter '*.Generated.dll' -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })
        if ($genDlls.Count -gt 0) {
            throw "Clean-room violation: found $($genDlls.Count) *.Generated.dll artifact(s) under Dev."
        }
    }
}

function Resolve-CompilerInvocation {
    param([string]$ExplicitPath, [string]$Root)
    $candidates = [System.Collections.Generic.List[string]]::new()
    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        $candidates.Add([IO.Path]::GetFullPath($ExplicitPath))
    }
    if (-not [string]::IsNullOrWhiteSpace($env:RESTATION_COMPILER)) {
        $candidates.Add([IO.Path]::GetFullPath($env:RESTATION_COMPILER))
    }
    $parentDir = Split-Path -Parent $Root
    $candidates.Add((Join-Path $parentDir 'reStation\Dev\artifacts\reStation.Compiler\reStation.Compiler.exe'))
    $candidates.Add((Join-Path $parentDir 'reStation\Dev\artifacts\reStation.Compiler\net8.0\reStation.Compiler.exe'))
    $candidates.Add((Join-Path $Root 'Dev\lib\reStation\reStation.Compiler.dll'))
    $cmd = Get-Command 'reStation.Compiler.exe' -ErrorAction SilentlyContinue
    if ($null -ne $cmd) { $candidates.Add($cmd.Source) }

    foreach ($cand in $candidates) {
        if ([string]::IsNullOrWhiteSpace($cand) -or -not (Test-Path $cand -PathType Leaf)) { continue }
        if ($cand.EndsWith('.dll', [StringComparison]::OrdinalIgnoreCase)) {
            return @{ FilePath = 'dotnet'; PrefixArgs = @($cand) }
        }
        return @{ FilePath = $cand; PrefixArgs = @() }
    }
    throw 'reStation.Compiler executable/assembly not found. Pass -CompilerPath or set $env:RESTATION_COMPILER.'
}

function Get-JsonProp {
    param($Obj, [string]$Name)
    if ($null -eq $Obj) { return $null }
    $prop = $Obj.PSObject.Properties[$Name]
    if ($null -eq $prop) { return $null }
    return $prop.Value
}

function Test-TierROracle {
    param([string]$Root)
    if ([string]::IsNullOrWhiteSpace($Root)) { return @{} }
    $fullTierR = [IO.Path]::GetFullPath($Root)
    if (-not (Test-Path $fullTierR -PathType Container)) {
        throw "Tier R research directory not found: $fullTierR"
    }
    $schemasDir = Join-Path $fullTierR 'Dev\schemas'
    $manifestFile = Join-Path $schemasDir 'research.manifest.json'
    if (-not (Test-Path $manifestFile -PathType Leaf)) {
        $manifestFile = Join-Path $fullTierR 'Dev\research.manifest.json'
    }
    if (Test-Path $manifestFile -PathType Leaf) {
        $rm = Get-Content -Path $manifestFile -Raw | ConvertFrom-Json
        $serialVal = @(Get-JsonProp $rm 'serial'; Get-JsonProp $rm 'serialNumber'; Get-JsonProp $rm 'discSerial') | Where-Object { $_ } | Select-Object -First 1
        if ($serialVal -and ($serialVal -ne 'SLUS-01115')) {
            throw "Tier R manifest serial mismatch: expected SLUS-01115, found $serialVal."
        }
    }
    $funcsJson = Join-Path $schemasDir 'functions_catalog.json'
    $info = @{}
    if (Test-Path $schemasDir -PathType Container) { $info['DecompDir'] = $schemasDir }
    if (Test-Path $funcsJson -PathType Leaf) { $info['FunctionsJson'] = $funcsJson }
    return $info
}

function Assert-ValidAotRecipe {
    param([string]$RecipePath, [string]$ModuleManifestPath)
    if (-not (Test-Path $RecipePath -PathType Leaf)) {
        throw "AOT recipe not found: $RecipePath"
    }
    $raw = Get-Content -Path $RecipePath -Raw
    $leakPattern = '(?i)([a-z]:\\(proj' + 'ects|progr' + 'ams|use' + 'rs)\\|fi' + 'le:///)'
    if ([regex]::IsMatch($raw, $leakPattern)) {
        throw "Clean-room hygiene violation: workstation path/URI leaked in $RecipePath."
    }

    $recipe = $raw | ConvertFrom-Json
    if ([int]$recipe.schemaVersion -lt 1) { throw "Invalid schemaVersion in $RecipePath" }
    if ($recipe.platformId -ne 'ps1') { throw "Unexpected platformId '$($recipe.platformId)' in $RecipePath" }
    if ($recipe.moduleId -ne 'hmbacktonature-recomp') { throw "Unexpected moduleId '$($recipe.moduleId)'" }
    if ($recipe.discSerial -ne 'SLUS-01115') { throw "Unexpected discSerial '$($recipe.discSerial)'" }
    if ($recipe.primaryBootExecutable -ne 'SLUS_011.15') { throw "Unexpected primaryBootExecutable '$($recipe.primaryBootExecutable)'" }
    if ([string]::IsNullOrWhiteSpace($recipe.generatedCacheAssemblyName)) { throw 'Missing generatedCacheAssemblyName.' }
    if ([IO.Path]::IsPathRooted($recipe.primaryBootExecutable)) { throw 'primaryBootExecutable must be relative.' }

    $validTiers = @('aotWithJitFallback', 'aotPrimary', 'aotWithThreadedIr', 'jitBringup', 'interpreterOracle')
    if ($validTiers -notcontains $recipe.executionTierMode) {
        throw "Unsupported executionTierMode '$($recipe.executionTierMode)'."
    }
    foreach ($art in @($recipe.cleanRoomArtifacts)) {
        if ([string]::IsNullOrWhiteSpace($art)) { continue }
        if ([IO.Path]::IsPathRooted($art)) { throw "cleanRoomArtifacts entry '$art' must be relative." }
        if ($art.EndsWith('.g.cs', [StringComparison]::OrdinalIgnoreCase) -or $art.EndsWith('.Generated.dll', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Clean-room recipe forbids generated source/binary '$art'."
        }
    }

    $exeCount = @($recipe.executables).Count
    $entryCount = @($recipe.entryAddresses).Count
    if ($exeCount -lt 1 -or $entryCount -lt 1) {
        throw "Recipe must list >= 1 executable ($exeCount) and >= 1 entryAddress ($entryCount)."
    }

    if (Test-Path $ModuleManifestPath -PathType Leaf) {
        $manifest = Get-Content -Path $ModuleManifestPath -Raw | ConvertFrom-Json
        $binsVal = Get-JsonProp $manifest 'binaries'
        $manifestBins = if ($null -ne $binsVal) { @($binsVal).Count } else { 0 }
        if ($manifestBins -gt 0 -and $exeCount -ne $manifestBins) {
            throw "Recipe executable count ($exeCount) does not match module.recomp.json binary count ($manifestBins)."
        }
    }
    return @{ ExeCount = $exeCount; EntryCount = $entryCount; Tier = $recipe.executionTierMode }
}

Assert-CleanRoomWorkspace -Root $repoRoot
$tierR = Test-TierROracle -Root $TierRRoot

if (-not $VerifyOnly -and -not [string]::IsNullOrWhiteSpace($DiscPath)) {
    $fullDisc = [IO.Path]::GetFullPath($DiscPath)
    if (-not (Test-Path $fullDisc)) { throw "Disc/gamedata input not found: $fullDisc" }
    $compiler = Resolve-CompilerInvocation -ExplicitPath $CompilerPath -Root $repoRoot
    $tempStage = Join-Path ([IO.Path]::GetTempPath()) ("hmbtn-relift-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $tempStage -Force | Out-Null

    try {
        $cliArgs = [System.Collections.Generic.List[string]]::new()
        foreach ($p in $compiler.PrefixArgs) { $cliArgs.Add($p) }
        if (Test-Path $fullDisc -PathType Container) { $cliArgs.Add('--gamedata-dir') } else { $cliArgs.Add('--disc') }
        $cliArgs.Add($fullDisc)
        if ($tierR.ContainsKey('DecompDir')) { $cliArgs.Add('--decomp-dir'); $cliArgs.Add($tierR['DecompDir']) }
        if ($tierR.ContainsKey('FunctionsJson')) { $cliArgs.Add('--functions-json'); $cliArgs.Add($tierR['FunctionsJson']) }
        if (Test-Path $OutputPath -PathType Leaf) { $cliArgs.Add('--aot-recipe'); $cliArgs.Add($OutputPath) }
        $cliArgs.AddRange([string[]]@(
            '--out-dir', $tempStage,
            '--module-id', 'hmbacktonature-recomp',
            '--serial', 'SLUS-01115',
            '--title', 'Harvest Moon: Back to Nature',
            '--version', '0.2.0-hf.1',
            '--execution-tier', 'aotWithJitFallback'
        ))
        if ($CompileCache -and -not [string]::IsNullOrWhiteSpace($DataDir)) {
            $cliArgs.Add('--compile-generated-dll')
            $cliArgs.Add('--data-dir')
            $cliArgs.Add([IO.Path]::GetFullPath($DataDir))
        } else {
            $cliArgs.Add('--emit-clean-room')
        }

        & $compiler.FilePath @cliArgs
        if ($LASTEXITCODE -ne 0) { throw "reStation.Compiler failed with exit code $LASTEXITCODE." }

        $emittedRecipe = Join-Path $tempStage 'aot-recipe.json'
        if (-not (Test-Path $emittedRecipe -PathType Leaf)) {
            throw "reStation.Compiler did not emit clean-room recipe '$emittedRecipe'."
        }
        $null = Assert-ValidAotRecipe -RecipePath $emittedRecipe -ModuleManifestPath $moduleManifestPath
        New-Item -ItemType Directory -Path (Split-Path -Parent $OutputPath) -Force | Out-Null
        Copy-Item -Path $emittedRecipe -Destination $OutputPath -Force
    }
    finally {
        if (Test-Path $tempStage) { Remove-Item -Path $tempStage -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

Assert-CleanRoomWorkspace -Root $repoRoot
$summary = Assert-ValidAotRecipe -RecipePath $OutputPath -ModuleManifestPath $moduleManifestPath
Write-Host "Clean-room AOT recipe OK: executables=$($summary.ExeCount) entries=$($summary.EntryCount) tier=$($summary.Tier) path=$OutputPath"
