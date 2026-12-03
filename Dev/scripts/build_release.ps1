#Requires -Version 5.1
# @module: Dev/scripts/build_release.ps1
# @purpose: Single-pass Release build, Purity Gates, Signed Setup EXE, 7-file NTFS-hardlinked Releases + Portable.zip, and Source Archive (v0.3.0+).
# @depends-on: Dev/version.txt, Dev/scripts/sanitize_release_docs.ps1, Dev/scripts/package_helpers.ps1, dotnet, 7z.exe, SharedLibs, audit_installer.ps1
# @exports: Canonical clean-room v0.3.0 release packager

[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$SharedLibsRoot = "",
    [string]$CertThumbprint = "",
    [string]$AuditScriptPath = "",
    [switch]$SkipInstallerAudit,
    [switch]$SkipSourceArchive,
    [switch]$AllowUnsignedFallback,
    [switch]$EmitStandalonePortable
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$devDir = Split-Path -Parent $scriptDir
$root = Split-Path -Parent $devDir
. (Join-Path $scriptDir "sanitize_release_docs.ps1")
. (Join-Path $scriptDir "package_helpers.ps1")
. (Join-Path $scriptDir "standalone_package_helpers.ps1")

if ([string]::IsNullOrWhiteSpace($Version)) {
    $versionFile = Join-Path $devDir "version.txt"
    if (-not (Test-Path -LiteralPath $versionFile)) { throw "Missing Dev\version.txt." }
    $Version = (Read-Utf8Text $versionFile).Trim()
}
$Version = $Version.Trim()
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Invalid SemVer version: '$Version'" }

Write-Host "[1/6] Running pre-package clean-room & Standard 32 SLOC gates (v$Version)..."
Remove-DesktopJunk $root
foreach ($forbiddenDir in @((Join-Path $devDir "src\HMBackToNatureRecomp.Generated"), (Join-Path $devDir "assets\bootstrap"), (Join-Path $root "Installers"))) {
    if (Test-Path -LiteralPath $forbiddenDir) {
        if ($forbiddenDir -eq (Join-Path $root "Installers")) { Remove-Item -LiteralPath $forbiddenDir -Recurse -Force }
        else { throw "Pre-package clean-room failure: '$forbiddenDir' must not exist." }
    }
}
Assert-CodeOnlySlocGate -DevDir $devDir -MaxCodeSloc 400
Assert-CleanRoomTree (Join-Path $devDir "src") "Dev\src" -SkipBuildOutputs
Assert-CleanRoomTree (Join-Path $devDir "assets") "Dev\assets"
Assert-CleanRoomTree (Join-Path $devDir "lib") "Dev\lib"

$settingsExample = Join-Path $devDir "settings.example.json"
$manifestRoot = Join-Path $devDir "module.recomp.json"
$manifestSrc = Join-Path $devDir "src\HMBackToNatureRecomp.Module\Manifests\module.recomp.json"
$recipeSrc = Join-Path $devDir "src\HMBackToNatureRecomp.Module\Manifests\aot-recipe.json"
$rootLicense = Join-Path $root "LICENSE"
foreach ($req in @($settingsExample, $manifestRoot, $manifestSrc, $recipeSrc, $rootLicense)) {
    if (-not (Test-Path -LiteralPath $req)) { throw "Required file missing: $req" }
}
if ((Get-FileHash $manifestRoot -Algorithm SHA256).Hash -ne (Get-FileHash $manifestSrc -Algorithm SHA256).Hash) {
    throw "Dev\module.recomp.json and Manifests\module.recomp.json must be byte-identical."
}
$piiRegex = '(?i)[CD]:[\\/](?:Projects|Users|Programs)|file:' + '///|\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b'
foreach ($txtFile in @($settingsExample, $manifestSrc, $recipeSrc)) {
    if ((Read-Utf8Text $txtFile) -match $piiRegex) { throw "PII/Host path found in $txtFile" }
}

$sevenZip = Resolve-7z -DevDir $devDir
$cert = Resolve-CodeSigningCertificate -ExplicitThumbprint $CertThumbprint

Write-Host "[2/6] Building clean-room Module and slim Launcher..."
$modProj = Join-Path $devDir "src\HMBackToNatureRecomp.Module\HMBackToNatureRecomp.Module.csproj"
$launcherProj = Join-Path $devDir "src\HMBackToNatureRecomp.Launcher\HMBackToNatureRecomp.Launcher.csproj"
$instProj = Join-Path $devDir "src\HMBackToNatureRecomp.Installer\HMBackToNatureRecomp.Installer.csproj"
$deterministicProps = @("-p:DebugType=none", "-p:DebugSymbols=false", "-p:Deterministic=true", "-p:ContinuousIntegrationBuild=true", "-p:PathMap=$root=.")

& dotnet build $modProj -c Release /warnaserror --disable-build-servers -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) { throw "Module build failed ($LASTEXITCODE)" }

$workTemp = Join-Path $env:TEMP ("hmbtn_pkg_" + $Version)
if (Test-Path -LiteralPath $workTemp) { Remove-Item -LiteralPath $workTemp -Recurse -Force }
$launcherOut = Join-Path $workTemp "launcher_out"
& dotnet publish $launcherProj -c Release -r win-x64 -p:SelfContained=false `
    -p:Version="$Version" -p:PublishSingleFile=true @deterministicProps -o $launcherOut /warnaserror
if ($LASTEXITCODE -ne 0) { throw "Launcher publish failed ($LASTEXITCODE)" }

$launcherName = "MeadowValley-BackToEarth-SlateOne-04.exe"
$launcherExe = Join-Path $launcherOut $launcherName
if (-not (Test-Path -LiteralPath $launcherExe)) { throw "Published launcher missing: $launcherExe" }
if ((Get-Item -LiteralPath $launcherExe).Length -gt 2097152) {
    throw "Launcher slim EXE budget exceeded (> 2 MB): $((Get-Item -LiteralPath $launcherExe).Length) bytes"
}

Write-Host "[3/6] Staging Builds\v$Version\ (strict zero AGENTS.md) and verifying purity..."
$buildsRoot = Join-Path $root "Builds"
$stageDir = Join-Path $buildsRoot "v$Version"
if (Test-Path -LiteralPath $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
$stageApp = Join-Path $stageDir "app"
New-Item -ItemType Directory -Force -Path $stageApp | Out-Null

$recompStage = Join-Path $workTemp "recomp_stage"
New-Item -ItemType Directory -Force -Path $recompStage | Out-Null
$modOut = Join-Path $devDir "src\HMBackToNatureRecomp.Module\bin\Release\net8.0"
$modDll = Join-Path $modOut "MeadowValley-BackToEarth-SlateOne-04.recomp.dll"
Copy-Item -LiteralPath $modDll -Destination $recompStage -Force
Copy-Item -LiteralPath (Join-Path $modOut "MeadowValley-BackToEarth-SlateOne-04.recomp.deps.json") -Destination $recompStage -Force
Copy-Item -LiteralPath $manifestSrc -Destination (Join-Path $recompStage "module.recomp.json") -Force
Copy-Item -LiteralPath $recipeSrc -Destination (Join-Path $recompStage "aot-recipe.json") -Force
$manifestDir = Split-Path -Parent $manifestSrc
foreach ($extraManifest in @("manual.cleanroom.json", "assets.catalog.json", "hd_recipe.json")) {
    $extraPath = Join-Path $manifestDir $extraManifest
    if (-not (Test-Path -LiteralPath $extraPath)) {
        throw "Required clean-room manifest missing: $extraPath"
    }
    Copy-Item -LiteralPath $extraPath -Destination (Join-Path $recompStage $extraManifest) -Force
}

$recompPath = Join-Path $stageApp "MeadowValley-BackToEarth-SlateOne-04.recomp"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($recompStage, $recompPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Assert-CleanRoomRecompArchive $recompPath

$stagedLauncher = Join-Path $stageDir $launcherName
Copy-Item -LiteralPath $launcherExe -Destination $stagedLauncher -Force
Copy-Item -LiteralPath $settingsExample -Destination (Join-Path $stageDir "settings.example.json") -Force
$stagedLicense = Join-Path $stageApp "LICENSE"
try { New-Item -ItemType HardLink -Path $stagedLicense -Target $rootLicense | Out-Null } catch { Copy-Item -LiteralPath $rootLicense -Destination $stagedLicense -Force }

Get-ChildItem -LiteralPath $stageDir -Recurse -File | Where-Object { $_.Extension -in @(".pdb", ".xml") } | Remove-Item -Force
Assert-CleanRoomTree $stageDir "Builds\v$Version"
Assert-NoStagedDebugArtifacts $stageDir "Builds\v$Version"
Invoke-AuthenticodeSign -Certificate $cert -PathToSign $stagedLauncher -AllowFallback:$AllowUnsignedFallback

$launcherDeps = @(
    (Join-Path $launcherOut "MeadowValley-BackToEarth-SlateOne-04.deps.json"),
    (Join-Path $devDir "src\HMBackToNatureRecomp.Launcher\bin\Release\net8.0-windows\win-x64\MeadowValley-BackToEarth-SlateOne-04.deps.json"),
    (Join-Path $devDir "src\HMBackToNatureRecomp.Launcher\bin\Release\net8.0-windows\MeadowValley-BackToEarth-SlateOne-04.deps.json")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
Assert-BinaryPurity -LauncherExe $stagedLauncher -ModuleDll $modDll -LauncherDeps ([string]$launcherDeps)

$verOut = (& $stagedLauncher --version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or ($verOut -notmatch [regex]::Escape($Version))) { throw "Launcher --version check failed ($LASTEXITCODE): '$verOut'" }
$helpOut = (& $stagedLauncher --help | Out-String)
if ($LASTEXITCODE -ne 0) { throw "Launcher --help failed ($LASTEXITCODE)." }
foreach ($reqFlag in @("--execution-tier", "--require-backend", "--save-dir", "--fixture", "--doctor", "--dump-audio")) {
    if ($helpOut -notmatch [regex]::Escape($reqFlag)) { throw "Launcher --help missing '$reqFlag'." }
}
if ($helpOut -match "--dump-ui-preview") { throw "Retired --dump-ui-preview still appears in --help output." }

Prune-VersionDirectories -ParentDir $buildsRoot -KeepVersionName "v$Version" -PruneLegacyV011

Write-Host "[4/6] Publishing single-EXE Setup (bundling reEngine v0.7.0 + reSlate v0.4.0)..."
$projectsRoot = Resolve-EcosystemRoot $root
$sharedRoot = if ([string]::IsNullOrWhiteSpace($SharedLibsRoot)) { Join-Path $projectsRoot "_SharedLibs" } else { $SharedLibsRoot }
$reEngineSetup = Join-Path $sharedRoot "reEngine\v0.7.0\reEngine-Setup-v0.7.0-win-x64.exe"
$reSlateSetup = Join-Path $sharedRoot "reSlate\v0.4.0\reSlate-Setup-v0.4.0-win-x64.exe"
if (-not (Test-Path -LiteralPath $reEngineSetup)) { throw "Missing upstream reEngine installer: $reEngineSetup" }
if (-not (Test-Path -LiteralPath $reSlateSetup)) { throw "Missing upstream reSlate installer: $reSlateSetup" }

Add-Type -AssemblyName System.IO.Compression
foreach ($pair in @(@{ Src = $reEngineSetup; Dst = (Join-Path $workTemp "reEngine-Setup.gz") }, @{ Src = $reSlateSetup; Dst = (Join-Path $workTemp "reSlate-Setup.gz") })) {
    $fsIn = [System.IO.File]::OpenRead($pair.Src)
    try {
        $fsOut = [System.IO.File]::Create($pair.Dst)
        try { $gz = [System.IO.Compression.GZipStream]::new($fsOut, [System.IO.Compression.CompressionLevel]::Optimal); try { $fsIn.CopyTo($gz) } finally { $gz.Dispose() } }
        finally { $fsOut.Dispose() }
    } finally { $fsIn.Dispose() }
}
$reEngineGz = Join-Path $workTemp "reEngine-Setup.gz"
$reSlateGz = Join-Path $workTemp "reSlate-Setup.gz"
$payloadZip = Join-Path $workTemp "payload.zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$instOut = Join-Path $workTemp "installer_out"
& dotnet publish $instProj -c Release -r win-x64 -p:SelfContained=true `
    -p:Version="$Version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true @deterministicProps `
    -p:InstallerPayloadZip="$payloadZip" -p:ReEngineBootstrapGz="$reEngineGz" -p:ReSlateBootstrapGz="$reSlateGz" `
    -o $instOut /warnaserror
if ($LASTEXITCODE -ne 0) { throw "Installer publish failed ($LASTEXITCODE)" }

$builtInstaller = Get-ChildItem -LiteralPath $instOut -Filter "*.exe" -File | Select-Object -First 1
if (-not $builtInstaller) { throw "Installer EXE not found under $instOut" }

Write-Host "[5/6] Assembling 7-file NTFS-hardlinked Releases\v$Version, Portable.zip & auditing..."
$releasesDir = Join-Path $root "Releases"
$docMap = Build-EndUserDocMap -RootDir $root -DevDir $devDir -Version $Version
$relBundle = Publish-ReleaseBundle -RootDir $root -DevDir $devDir -ReleasesDir $releasesDir -Version $Version `
    -BuiltInstallerPath $builtInstaller.FullName -StageDir $stageDir -WorkTemp $workTemp `
    -DocMap $docMap -SevenZipExe $sevenZip -Cert $cert -AllowUnsignedFallback:$AllowUnsignedFallback

if ($EmitStandalonePortable) {
    $standaloneOut = Join-Path $workTemp "standalone_out"
    $standaloneZip = New-RecompStandalonePortableZip -DevDir $devDir -StageDir $stageDir -OutDir $standaloneOut -Version $Version -DocMap $docMap -WorkTemp $workTemp
    Write-Host ("Verified Standalone-Portable bundle: {0}" -f $standaloneZip)
}

Assert-InstallerPurity -InstallerExe $relBundle.InstallerPath

if (-not $SkipInstallerAudit) {
    $resolvedAudit = if (-not [string]::IsNullOrWhiteSpace($AuditScriptPath)) { $AuditScriptPath } else { Join-Path $env:USERPROFILE ".gemini\config\skills\dev\scripts\audit_installer.ps1" }
    if (-not (Test-Path -LiteralPath $resolvedAudit)) { throw "audit_installer.ps1 not found at $resolvedAudit" }
    & powershell -NoProfile -ExecutionPolicy Bypass -File $resolvedAudit -InstallerPath $relBundle.RelVerDir -StagingDir $stageDir -ExpectedVersion $Version
    if ($LASTEXITCODE -ne 0) { throw "audit_installer.ps1 failed ($LASTEXITCODE)" }
}

Write-Host "[6/6] Running post-package clean-room & source archive gates..."
Assert-CleanRoomTree $relBundle.RelVerDir "Releases\v$Version" -AllowSetupInstaller
Assert-NoStagedDebugArtifacts $relBundle.RelVerDir "Releases\v$Version"
Assert-CleanRoomRecompArchive $recompPath
$instBytes = (Get-Item -LiteralPath $relBundle.InstallerPath).Length
if ($instBytes -le 83886080 -or $instBytes -ge 367001600) {
    throw "Post-package gate failure: bundled installer size $instBytes bytes outside expected 80..350 MB band."
}

if (-not $SkipSourceArchive) {
    $archiveDir = Join-Path $root "Archive"
    New-Item -ItemType Directory -Force -Path $archiveDir | Out-Null
    $srcArchive = Join-Path $archiveDir "MeadowValley-BackToEarth-SlateOne-04-Recomp-v$Version-src.7z"
    if (Test-Path -LiteralPath $srcArchive) { Remove-Item -LiteralPath $srcArchive -Force }
    Push-Location $root
    try {
        Invoke-SevenZip $sevenZip @("a", "-t7z", "-mx=9", "-mmt=on", "-xr!bin", "-xr!obj", "-xr!logs", "-xr!Dev\data", "-xr!data",
            "-xr!.vs", "-xr!*.user", "-xr!*.Generated.dll", "-xr!*.g.cs", "-xr!desktop.ini", "-xr!Thumbs.db", "-xr!ehthumbs.db", "-xr!.DS_Store", "-xr!._*",
            $srcArchive, "Dev", ".github", "README.md", "CHANGELOG.md", "LICENSE", "active.state")
    } finally { Pop-Location }
}

Remove-Item -LiteralPath $workTemp -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Release packaging v$Version succeeded cleanly (7-file hardlinked Releases\ + Portable.zip)."
