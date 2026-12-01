# @module: HMBackToNatureRecomp.Scripts.ReliftSlus01115
# @purpose: Clean-room aot-recipe.json verifier and optional BYO-disc/.decomp regenerator (zero *.g.cs emission, zero workstation paths).
# @depends-on: reSlate.Compiler, ModuleManifestEmitter
# @exports: relift_slus01115.ps1

[CmdletBinding()]
param(
    [string]$DiscPath = '',
    [string]$TierRRoot = '',
    [string]$DecompBundle = '',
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
Usage: relift_slus01115.ps1 [-DiscPath <imageOrDir>] [-DecompBundle <bundle.decomp>] [-TierRRoot <tierRRepo>]
                             [-OutputPath <aot-recipe.json>] [-CompilerPath <reSlate.Compiler.exe|.dll>]
                             [-DataDir <dir>] [-VerifyOnly] [-CompileCache]

Clean-room SLUS-01115 AOT recipe verifier and regenerator.
Extracts Dev/schemas/* from -DecompBundle into %TEMP% and passes --decomp-dir / --functions-json to reSlate.Compiler.exe.
Never emits *.g.cs or *.Generated.dll into tracked Dev\ directories.
'@
    exit 0
}

$script:ExpectedModuleId = 'meadowvalley-backtoearth-slateone-04'
$script:ExpectedCacheAssembly = 'meadowvalley-backtoearth-slateone-04.Generated.dll'
$script:ExpectedTitle = 'MeadowValley BackToEarth (SlateOne) 04'
$script:TargetVersion = '0.3.0'
$script:ResidentBootSeed = [uint32]2147665336
$script:ResidentTextStart = [uint32]2147553904
$script:ResidentTextEnd = [uint32]2147781392

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$moduleManifestPath = Join-Path $repoRoot 'Dev\src\HMBackToNatureRecomp.Module\Manifests\module.recomp.json'
if ([string]::IsNullOrWhiteSpace($OutputPath)) { $OutputPath = Join-Path $repoRoot 'Dev\src\HMBackToNatureRecomp.Module\Manifests\aot-recipe.json' }
$OutputPath = [IO.Path]::GetFullPath($OutputPath)

function Assert-CleanRoomWorkspace {
    param([string]$Root)
    $legacyGenDir = Join-Path $Root 'Dev\src\HMBackToNatureRecomp.Generated'
    if (Test-Path $legacyGenDir) { throw "Forbidden legacy generated source directory present: $legacyGenDir" }
    $devSrc = Join-Path $Root 'Dev\src'
    if (Test-Path $devSrc) {
        $gcs = @(Get-ChildItem -Path $devSrc -Filter '*.g.cs' -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })
        if ($gcs.Count -gt 0) { throw "Clean-room violation: found $($gcs.Count) generated *.g.cs file(s) under Dev\src." }
    }
    $devRoot = Join-Path $Root 'Dev'
    if (Test-Path $devRoot) {
        $genDlls = @(Get-ChildItem -Path $devRoot -Filter '*.Generated.dll' -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })
        if ($genDlls.Count -gt 0) { throw "Clean-room violation: found $($genDlls.Count) *.Generated.dll artifact(s) under Dev." }
    }
}

function Get-JsonProp {
    param($Obj, [string]$Name)
    if ($null -eq $Obj) { return $null }
    $prop = $Obj.PSObject.Properties[$Name]
    if ($null -eq $prop) { return $null }
    return $prop.Value
}

function Test-CompilerCandidateRunnable {
    param([string]$Candidate, [System.Collections.Generic.List[string]]$SkippedReasons)
    if ([string]::IsNullOrWhiteSpace($Candidate) -or -not (Test-Path $Candidate -PathType Leaf)) { return $false }
    $dir = Split-Path -Parent $Candidate
    $rcPath = [IO.Path]::ChangeExtension($Candidate, '.runtimeconfig.json')
    if (Test-Path $rcPath -PathType Leaf) {
        try {
            $rc = (Get-Content -Path $rcPath -Raw | ConvertFrom-Json).runtimeOptions
            if (($null -ne (Get-JsonProp $rc 'includedFrameworks')) -and ($null -eq (Get-JsonProp $rc 'framework')) -and -not (Test-Path (Join-Path $dir 'hostpolicy.dll') -PathType Leaf)) {
                $SkippedReasons.Add("$Candidate (runtimeconfig.json uses includedFrameworks without hostpolicy.dll)")
                return $false
            }
        } catch { $SkippedReasons.Add("$Candidate (unreadable runtimeconfig.json)"); return $false }
    }
    $isDll = $Candidate.EndsWith('.dll', [StringComparison]::OrdinalIgnoreCase)
    $filePath = if ($isDll) { 'dotnet' } else { $Candidate }
    $probeArgs = if ($isDll) { @($Candidate) } else { @() }
    try {
        $probeOut = (& $filePath @probeArgs 2>&1 | Out-String)
        if (($LASTEXITCODE -in @(0, 2)) -and ($probeOut -match 'Usage:|reSlate\.Compiler|reStation\.Compiler')) { return $true }
        $SkippedReasons.Add("$Candidate (probe exited $LASTEXITCODE)")
    } catch { $SkippedReasons.Add("$Candidate ($($_.Exception.Message))") }
    return $false
}

function Resolve-CompilerInvocation {
    param([string]$ExplicitPath, [string]$Root)
    $candidates = [System.Collections.Generic.List[string]]::new()
    foreach ($p in @($ExplicitPath, $env:RESLATE_COMPILER, $env:RESTATION_COMPILER)) {
        if (-not [string]::IsNullOrWhiteSpace($p)) { $candidates.Add([IO.Path]::GetFullPath($p)) }
    }
    $candidates.Add((Join-Path $Root 'Dev\lib\reSlate\reSlate.Compiler.exe'))
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $enginesRoot = Join-Path $env:LOCALAPPDATA 'Programs\StreamItAll\reEngine\engines\reSlate'
        $candidates.Add((Join-Path $enginesRoot 'v0.3.0\app\reSlate.Compiler.exe'))
        if (Test-Path $enginesRoot -PathType Container) {
            Get-ChildItem -Path $enginesRoot -Directory -Filter 'v0.3.*' -ErrorAction SilentlyContinue | Sort-Object Name -Descending |
                ForEach-Object { $candidates.Add((Join-Path $_.FullName 'app\reSlate.Compiler.exe')) }
        }
    }
    $parentDir = Split-Path -Parent $Root
    $grandParentDir = if ($parentDir) { Split-Path -Parent $parentDir } else { '' }
    foreach ($base in @($parentDir, $grandParentDir)) {
        if ([string]::IsNullOrWhiteSpace($base)) { continue }
        foreach ($rel in @('_SharedLibs\reSlate\v0.3.2\reSlate.Compiler.exe', '_SharedLibs\reSlate\v0.3.1\reSlate.Compiler.exe', '_SharedLibs\reSlate\v0.3.0-hf.3\reSlate.Compiler.exe', '_SharedLibs\reSlate\v0.3.0-hf.2\reSlate.Compiler.exe', '_SharedLibs\reSlate\v0.3.0\reSlate.Compiler.exe', '_SharedLibs\reSlate\Latest\reSlate.Compiler.exe',
            'reStation\Builds\v0.3.2\app\reSlate.Compiler.exe', 'reStation\Builds\v0.3.1\app\reSlate.Compiler.exe', 'reStation\Builds\v0.3.0-hf.3\app\reSlate.Compiler.exe', 'reStation\Builds\v0.3.0-hf.2\app\reSlate.Compiler.exe', 'reStation\Builds\v0.3.0\app\reSlate.Compiler.exe',
            'reStation\Dev\src\reStation.Compiler\bin\Release\net8.0\reSlate.Compiler.exe',
            'reStation\Dev\artifacts\reSlate.Compiler\reSlate.Compiler.exe', 'reStation\Dev\artifacts\reStation.Compiler\reStation.Compiler.exe')) {
            $candidates.Add((Join-Path $base $rel))
        }
    }
    foreach ($cmdName in @('reSlate.Compiler.exe', 'reStation.Compiler.exe')) {
        $cmd = Get-Command $cmdName -ErrorAction SilentlyContinue
        if ($null -ne $cmd) { $candidates.Add($cmd.Source) }
    }
    $candidates.Add((Join-Path $Root 'Dev\lib\reSlate\reSlate.Compiler.dll'))
    foreach ($base in @($parentDir, $grandParentDir)) {
        if ([string]::IsNullOrWhiteSpace($base)) { continue }
        $candidates.Add((Join-Path $base '_SharedLibs\reSlate\v0.3.0\reSlate.Compiler.dll'))
        $candidates.Add((Join-Path $base 'reStation\Dev\src\reStation.Compiler\bin\Release\net8.0\reSlate.Compiler.dll'))
    }
    $seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $skipped = [System.Collections.Generic.List[string]]::new()
    foreach ($cand in $candidates) {
        if ([string]::IsNullOrWhiteSpace($cand)) { continue }
        $full = [IO.Path]::GetFullPath($cand)
        if (-not $seen.Add($full)) { continue }
        if (Test-CompilerCandidateRunnable -Candidate $full -SkippedReasons $skipped) {
            if ($full.EndsWith('.dll', [StringComparison]::OrdinalIgnoreCase)) { return @{ FilePath = 'dotnet'; PrefixArgs = @($full) } }
            return @{ FilePath = $full; PrefixArgs = @() }
        }
    }
    $detail = if ($skipped.Count -gt 0) { " Skipped: $($skipped -join '; ')." } else { '' }
    throw "Runnable reSlate.Compiler.exe/.dll not found. Pass -CompilerPath or set `$env:RESLATE_COMPILER.$detail"
}

function Expand-DecompBundleSchemas {
    param([string]$BundlePath, [string]$SchemasDir)
    $fullBundle = [IO.Path]::GetFullPath($BundlePath)
    if (-not (Test-Path $fullBundle -PathType Leaf)) { throw "Decomp bundle not found: $fullBundle" }
    New-Item -ItemType Directory -Path $SchemasDir -Force | Out-Null
    $fullSchemasRoot = [IO.Path]::GetFullPath($SchemasDir).TrimEnd('\', '/') + '\'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $sleighId = ''
    $zip = [IO.Compression.ZipFile]::OpenRead($fullBundle)
    try {
        $modEntry = $zip.GetEntry('module.decomp.json')
        if ($null -ne $modEntry) {
            $sr = [IO.StreamReader]::new($modEntry.Open())
            try { $rm = $sr.ReadToEnd() | ConvertFrom-Json } finally { $sr.Dispose() }
            $serialVal = @(Get-JsonProp $rm 'serialNumber'; Get-JsonProp $rm 'serial'; Get-JsonProp $rm 'discSerial') | Where-Object { $_ } | Select-Object -First 1
            if ($serialVal -and ($serialVal -ne 'SLUS-01115')) { throw "Decomp bundle serial mismatch: expected SLUS-01115, found $serialVal." }
            $sleighProp = Get-JsonProp $rm 'sleighLanguageId'
            if ($sleighProp) { $sleighId = [string]$sleighProp }
        }
        foreach ($entry in $zip.Entries) {
            $norm = $entry.FullName.Replace('\', '/')
            if (-not $norm.StartsWith('Dev/schemas/', [StringComparison]::OrdinalIgnoreCase) -or $norm.EndsWith('/')) { continue }
            $dst = [IO.Path]::GetFullPath((Join-Path $SchemasDir $norm.Substring('Dev/schemas/'.Length).Replace('/', '\')))
            if (-not $dst.StartsWith($fullSchemasRoot, [StringComparison]::OrdinalIgnoreCase)) { throw "Containment violation extracting '$($entry.FullName)'." }
            New-Item -ItemType Directory -Path (Split-Path -Parent $dst) -Force | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dst, $true)
        }
    } finally { $zip.Dispose() }
    $funcsJson = Join-Path $SchemasDir 'functions_catalog.json'
    if (-not (Test-Path $funcsJson -PathType Leaf)) { throw "Decomp bundle '$fullBundle' is missing Dev/schemas/functions_catalog.json." }
    return @{ DecompDir = $SchemasDir; FunctionsJson = $funcsJson; SleighLanguageId = $sleighId }
}

function Test-TierROracle {
    param([string]$Root)
    if ([string]::IsNullOrWhiteSpace($Root)) { return @{} }
    $fullTierR = [IO.Path]::GetFullPath($Root)
    if (-not (Test-Path $fullTierR -PathType Container)) { throw "Tier R research directory not found: $fullTierR" }
    $schemasDir = Join-Path $fullTierR 'Dev\schemas'
    $manifestFile = Join-Path $schemasDir 'research.manifest.json'
    if (-not (Test-Path $manifestFile -PathType Leaf)) { $manifestFile = Join-Path $fullTierR 'Dev\research.manifest.json' }
    if (Test-Path $manifestFile -PathType Leaf) {
        $rm = Get-Content -Path $manifestFile -Raw | ConvertFrom-Json
        $serialVal = @(Get-JsonProp $rm 'serial'; Get-JsonProp $rm 'serialNumber'; Get-JsonProp $rm 'discSerial') | Where-Object { $_ } | Select-Object -First 1
        if ($serialVal -and ($serialVal -ne 'SLUS-01115')) { throw "Tier R manifest serial mismatch: expected SLUS-01115, found $serialVal." }
    }
    $funcsJson = Join-Path $schemasDir 'functions_catalog.json'
    $info = @{}
    if (Test-Path $schemasDir -PathType Container) { $info['DecompDir'] = $schemasDir }
    if (Test-Path $funcsJson -PathType Leaf) { $info['FunctionsJson'] = $funcsJson }
    return $info
}

function Parse-GuestAddress {
    param($RawVal)
    if ($null -eq $RawVal) { return $null }
    if ($RawVal -is [ValueType]) { return ([uint32]([int64]$RawVal -band 0xFFFFFFFFL) -band [uint32]0x1FFFFFFF) -bor [uint32]2147483648 }
    $s = ([string]$RawVal).Trim()
    if ([string]::IsNullOrWhiteSpace($s)) { return $null }
    $parsed = if ($s.StartsWith('0x', [StringComparison]::OrdinalIgnoreCase)) { [Convert]::ToUInt32($s.Substring(2), 16) } else { [uint32]::Parse($s) }
    return ($parsed -band [uint32]0x1FFFFFFF) -bor [uint32]2147483648
}

function Get-SchemaResidentEntries {
    param([string]$SchemasDir)
    $addrs = [System.Collections.Generic.HashSet[uint32]]::new()
    $null = $addrs.Add($script:ResidentBootSeed)
    if ([string]::IsNullOrWhiteSpace($SchemasDir) -or -not (Test-Path $SchemasDir -PathType Container)) { return $addrs }
    $addIfResident = {
        param($RawAddr)
        $u = Parse-GuestAddress $RawAddr
        if ($null -ne $u -and $u -ge $script:ResidentTextStart -and $u -lt $script:ResidentTextEnd -and (($u -band 3) -eq 0)) { $null = $addrs.Add([uint32]$u) }
    }
    $d4Dir = Join-Path $SchemasDir 'd4_rewrites'
    if (Test-Path $d4Dir -PathType Container) {
        foreach ($f in Get-ChildItem -Path $d4Dir -Filter '*.json' -File) {
            foreach ($fileObj in @(Get-JsonProp (Get-Content -Path $f.FullName -Raw | ConvertFrom-Json) 'files')) {
                if ((Get-JsonProp $fileObj 'relpath') -like 'overlays/*') { continue }
                foreach ($sym in @(Get-JsonProp $fileObj 'symbols')) { & $addIfResident (Get-JsonProp $sym 'address') }
            }
        }
    }
    $clustersPath = Join-Path $SchemasDir 'clusters.json'
    if (Test-Path $clustersPath -PathType Leaf) {
        $f2d = Get-JsonProp (Get-Content -Path $clustersPath -Raw | ConvertFrom-Json) 'function_to_domain'
        if ($null -ne $f2d) {
            foreach ($p in $f2d.PSObject.Properties) { if ($p.Name -like 'SLUS_011.15@*') { & $addIfResident ('0x' + ($p.Name -split '@')[1]) } }
        }
    }
    $fcPath = Join-Path $SchemasDir 'functions_catalog.json'
    if (Test-Path $fcPath -PathType Leaf) {
        foreach ($item in @(Get-Content -Path $fcPath -Raw | ConvertFrom-Json)) {
            if ((Get-JsonProp $item 'program') -eq 'SLUS_011.15') { & $addIfResident (Get-JsonProp $item 'address') }
        }
    }
    return $addrs
}

function Merge-AndWriteAotRecipe {
    param([string]$SourceRecipePath, [string]$DestRecipePath, [string]$SchemasDir, [string]$PreferredSleighId, [string]$LegacyCatalogPath)
    $recipe = Get-Content -Path $SourceRecipePath -Raw | ConvertFrom-Json
    $merged = [System.Collections.Generic.HashSet[uint32]]::new()
    foreach ($addr in @($recipe.entryAddresses)) { $null = $merged.Add([uint32]$addr) }
    foreach ($seed in (Get-SchemaResidentEntries -SchemasDir $SchemasDir)) { $null = $merged.Add([uint32]$seed) }
    $recipe.moduleId = $script:ExpectedModuleId
    $recipe.generatedCacheAssemblyName = $script:ExpectedCacheAssembly
    if (-not [string]::IsNullOrWhiteSpace($PreferredSleighId)) { $recipe.sleighSpecId = $PreferredSleighId }
    $recipe.entryAddresses = @($merged | Sort-Object)
    if ($null -eq (Get-JsonProp $recipe 'partitionCatalog') -and -not [string]::IsNullOrWhiteSpace($LegacyCatalogPath) -and (Test-Path $LegacyCatalogPath -PathType Leaf)) {
        $prevCat = Get-JsonProp (Get-Content -Path $LegacyCatalogPath -Raw | ConvertFrom-Json) 'partitionCatalog'
        if ($null -ne $prevCat) { $recipe | Add-Member -NotePropertyName 'partitionCatalog' -NotePropertyValue $prevCat -Force }
    }
    $parent = Split-Path -Parent $DestRecipePath
    if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
    [IO.File]::WriteAllText($DestRecipePath, (($recipe | ConvertTo-Json -Depth 10) + "`r`n"), [System.Text.UTF8Encoding]::new($false))
}

function Assert-ValidAotRecipe {
    param([string]$RecipePath, [string]$ModuleManifestPath)
    if (-not (Test-Path $RecipePath -PathType Leaf)) { throw "AOT recipe not found: $RecipePath" }
    $raw = Get-Content -Path $RecipePath -Raw
    $leakPattern = '(?i)([a-z]:\\(proj' + 'ects|progr' + 'ams|use' + 'rs)\\|fi' + 'le:///)'
    if ([regex]::IsMatch($raw, $leakPattern)) { throw "Clean-room hygiene violation: workstation path/URI leaked in $RecipePath." }

    $recipe = $raw | ConvertFrom-Json
    if ([int]$recipe.schemaVersion -lt 1) { throw "Invalid schemaVersion in $RecipePath" }
    if ($recipe.platformId -ne 'ps1') { throw "Unexpected platformId '$($recipe.platformId)' in $RecipePath" }
    if ($recipe.moduleId -ne $script:ExpectedModuleId) { throw "Unexpected moduleId '$($recipe.moduleId)'; expected '$($script:ExpectedModuleId)'." }
    if ($recipe.discSerial -ne 'SLUS-01115') { throw "Unexpected discSerial '$($recipe.discSerial)'" }
    if ($recipe.primaryBootExecutable -ne 'SLUS_011.15') { throw "Unexpected primaryBootExecutable '$($recipe.primaryBootExecutable)'" }
    if ($recipe.generatedCacheAssemblyName -ne $script:ExpectedCacheAssembly) { throw "Unexpected generatedCacheAssemblyName '$($recipe.generatedCacheAssemblyName)'." }
    if (@('psx_r3000a', 'MIPS:LE:32:R3000A_GTE') -notcontains $recipe.sleighSpecId) { throw "Unexpected sleighSpecId '$($recipe.sleighSpecId)'." }
    if ([IO.Path]::IsPathRooted($recipe.primaryBootExecutable)) { throw 'primaryBootExecutable must be relative.' }

    $validTiers = @('aotWithJitFallback', 'aotPrimary', 'aotWithThreadedIr', 'jitBringup', 'interpreterOracle', 'staticAotOnly')
    if ($validTiers -notcontains $recipe.executionTierMode) { throw "Unsupported executionTierMode '$($recipe.executionTierMode)'." }
    foreach ($art in @($recipe.cleanRoomArtifacts)) {
        if ([string]::IsNullOrWhiteSpace($art)) { continue }
        if ([IO.Path]::IsPathRooted($art)) { throw "cleanRoomArtifacts entry '$art' must be relative." }
        if ($art.EndsWith('.g.cs', [StringComparison]::OrdinalIgnoreCase) -or $art.EndsWith('.Generated.dll', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Clean-room recipe forbids generated source/binary '$art'."
        }
    }
    $exeCount = @($recipe.executables).Count
    $uniqueSet = [System.Collections.Generic.HashSet[uint32]]::new()
    $prev = [uint32]0; $isSorted = $true
    foreach ($e in @($recipe.entryAddresses)) {
        $u = [uint32]$e
        if (-not $uniqueSet.Add($u)) { throw "Duplicate entryAddress $u in $RecipePath" }
        if ($u -lt $prev) { $isSorted = $false }
        $prev = $u
    }
    if (-not $isSorted) { throw "entryAddresses in $RecipePath must be sorted ascending." }
    if ($exeCount -lt 1 -or $uniqueSet.Count -le 3811) { throw "Recipe must list >= 1 executable ($exeCount) and > 3811 unique entryAddresses ($($uniqueSet.Count))." }
    if (-not $uniqueSet.Contains($script:ResidentBootSeed)) { throw "Recipe is missing required resident boot seed 0x8002C5B8 ($($script:ResidentBootSeed))." }
    if (Test-Path $ModuleManifestPath -PathType Leaf) {
        $binsVal = Get-JsonProp (Get-Content -Path $ModuleManifestPath -Raw | ConvertFrom-Json) 'binaries'
        $manifestBins = if ($null -ne $binsVal) { @($binsVal).Count } else { 0 }
        if ($manifestBins -gt 0 -and $exeCount -ne $manifestBins) { throw "Recipe executable count ($exeCount) != module.recomp.json binary count ($manifestBins)." }
    }
    return @{ ExeCount = $exeCount; EntryCount = $uniqueSet.Count; Tier = $recipe.executionTierMode }
}

Assert-CleanRoomWorkspace -Root $repoRoot
$tempStage = Join-Path ([IO.Path]::GetTempPath()) ('hmbtn-relift-' + [guid]::NewGuid().ToString('N'))

try {
    $tierR = Test-TierROracle -Root $TierRRoot
    if (-not [string]::IsNullOrWhiteSpace($DecompBundle)) {
        $tierR = Expand-DecompBundleSchemas -BundlePath $DecompBundle -SchemasDir (Join-Path $tempStage 'decomp_schemas')
    }
    $schemasDir = if ($tierR.ContainsKey('DecompDir')) { [string]$tierR['DecompDir'] } else { '' }
    $preferredSleigh = if ($tierR.ContainsKey('SleighLanguageId') -and -not [string]::IsNullOrWhiteSpace($tierR['SleighLanguageId'])) { [string]$tierR['SleighLanguageId'] } else { '' }

    if (-not $VerifyOnly -and -not [string]::IsNullOrWhiteSpace($DiscPath)) {
        $fullDisc = [IO.Path]::GetFullPath($DiscPath)
        if (-not (Test-Path $fullDisc)) { throw "Disc/gamedata input not found: $fullDisc" }
        $compiler = Resolve-CompilerInvocation -ExplicitPath $CompilerPath -Root $repoRoot
        $compilerOut = Join-Path $tempStage 'compiler_out'
        New-Item -ItemType Directory -Path $compilerOut -Force | Out-Null

        $cliArgs = [System.Collections.Generic.List[string]]::new()
        foreach ($p in $compiler.PrefixArgs) { $cliArgs.Add($p) }
        if (Test-Path $fullDisc -PathType Container) { $cliArgs.Add('--gamedata-dir') } else { $cliArgs.Add('--disc') }
        $cliArgs.Add($fullDisc)
        if ($tierR.ContainsKey('DecompDir')) { $cliArgs.Add('--decomp-dir'); $cliArgs.Add([string]$tierR['DecompDir']) }
        if ($tierR.ContainsKey('FunctionsJson')) { $cliArgs.Add('--functions-json'); $cliArgs.Add([string]$tierR['FunctionsJson']) }
        if (Test-Path $OutputPath -PathType Leaf) {
            $seededInput = Join-Path $tempStage 'seeded-input-recipe.json'
            Merge-AndWriteAotRecipe -SourceRecipePath $OutputPath -DestRecipePath $seededInput -SchemasDir $schemasDir -PreferredSleighId $preferredSleigh -LegacyCatalogPath $OutputPath
            $cliArgs.Add('--aot-recipe'); $cliArgs.Add($seededInput)
        }
        $cliArgs.AddRange([string[]]@(
            '--out-dir', $compilerOut, '--module-id', $script:ExpectedModuleId, '--serial', 'SLUS-01115',
            '--title', $script:ExpectedTitle, '--version', $script:TargetVersion, '--execution-tier', 'aotWithJitFallback'
        ))
        if ($CompileCache -and -not [string]::IsNullOrWhiteSpace($DataDir)) {
            $cliArgs.Add('--compile-generated-dll'); $cliArgs.Add('--data-dir'); $cliArgs.Add([IO.Path]::GetFullPath($DataDir))
        } else {
            $cliArgs.Add('--emit-clean-room')
        }

        & $compiler.FilePath @cliArgs
        if ($LASTEXITCODE -ne 0) { throw "reSlate.Compiler failed with exit code $LASTEXITCODE." }
        $emittedRecipe = Join-Path $compilerOut 'aot-recipe.json'
        if (-not (Test-Path $emittedRecipe -PathType Leaf)) { throw "reSlate.Compiler did not emit clean-room recipe '$emittedRecipe'." }

        $stagedMerged = Join-Path $tempStage 'merged-aot-recipe.json'
        Merge-AndWriteAotRecipe -SourceRecipePath $emittedRecipe -DestRecipePath $stagedMerged -SchemasDir $schemasDir -PreferredSleighId $preferredSleigh -LegacyCatalogPath $OutputPath
        $null = Assert-ValidAotRecipe -RecipePath $stagedMerged -ModuleManifestPath $moduleManifestPath
        Copy-Item -Path $stagedMerged -Destination $OutputPath -Force
    }
    elseif (-not $VerifyOnly -and -not [string]::IsNullOrWhiteSpace($schemasDir) -and (Test-Path $OutputPath -PathType Leaf)) {
        $stagedMerged = Join-Path $tempStage 'merged-aot-recipe.json'
        Merge-AndWriteAotRecipe -SourceRecipePath $OutputPath -DestRecipePath $stagedMerged -SchemasDir $schemasDir -PreferredSleighId $preferredSleigh -LegacyCatalogPath $OutputPath
        $null = Assert-ValidAotRecipe -RecipePath $stagedMerged -ModuleManifestPath $moduleManifestPath
        Copy-Item -Path $stagedMerged -Destination $OutputPath -Force
    }
}
finally {
    if (Test-Path $tempStage) { Remove-Item -Path $tempStage -Recurse -Force -ErrorAction SilentlyContinue }
}

Assert-CleanRoomWorkspace -Root $repoRoot
$summary = Assert-ValidAotRecipe -RecipePath $OutputPath -ModuleManifestPath $moduleManifestPath
Write-Host "Clean-room AOT recipe OK: executables=$($summary.ExeCount) entries=$($summary.EntryCount) tier=$($summary.Tier) path=$OutputPath"
