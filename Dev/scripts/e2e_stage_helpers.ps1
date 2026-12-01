#Requires -Version 5.1
# @module: Dev/scripts/e2e_stage_helpers.ps1
# @purpose: Pre-package temp-only staging helpers (Module + slim Launcher + .recomp + Portable.zip + Release Setup) so Stage 2 E2E never pollutes Builds\ or Releases\.
# @depends-on: Dev/scripts/package_helpers.ps1, Dev/lib/reSlate/sdk-manifest.json
# @exports: Get-ReSlateSdkVersion, Resolve-OrCreateTempBuildsStage, Resolve-OrCreateTempReleaseBundle, Test-AutomationPortCollision

Set-StrictMode -Version Latest

function Get-ReSlateSdkVersion([string]$DevDir) {
    $sdkPath = Join-Path $DevDir "lib\reSlate\sdk-manifest.json"
    if (Test-Path -LiteralPath $sdkPath) {
        $sdk = Get-Content -LiteralPath $sdkPath -Raw | ConvertFrom-Json
        if ($sdk.PSObject.Properties["sdkVersion"] -and -not [string]::IsNullOrWhiteSpace([string]$sdk.sdkVersion)) {
            return ([string]$sdk.sdkVersion).Trim()
        }
    }
    return "0.4.0"
}

function Resolve-OrCreateTempBuildsStage([string]$RepoRoot, [string]$DevDir, [string]$Version, [string]$WorkDir) {
    $existing = Join-Path $RepoRoot "Builds\v$Version"
    $existingExe = Join-Path $existing "MeadowValley-BackToEarth-SlateOne-04.exe"
    if (Test-Path -LiteralPath $existingExe) { return $existing }

    Write-Host "[TempStage] Builds\v$Version absent (pre-package); staging clean-room Module + slim Launcher in %TEMP%..."
    $stageDir = Join-Path $WorkDir "builds_stage"
    $stageApp = Join-Path $stageDir "app"
    $recompStage = Join-Path $WorkDir "recomp_stage"
    $launcherOut = Join-Path $WorkDir "launcher_stage"
    New-Item -ItemType Directory -Force $stageApp, $recompStage, $launcherOut | Out-Null

    $modProj = Join-Path $DevDir "src\HMBackToNatureRecomp.Module\HMBackToNatureRecomp.Module.csproj"
    $launcherProj = Join-Path $DevDir "src\HMBackToNatureRecomp.Launcher\HMBackToNatureRecomp.Launcher.csproj"
    & dotnet build $modProj -c Release /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Pre-E2E Module build failed ($LASTEXITCODE)" }

    $detProps = @("-p:DebugType=none", "-p:DebugSymbols=false", "-p:Deterministic=true", "-p:ContinuousIntegrationBuild=true", "-p:PathMap=$RepoRoot=.")
    & dotnet publish $launcherProj -c Release -r win-x64 -p:SelfContained=false -p:Version="$Version" -p:PublishSingleFile=true @detProps -o $launcherOut /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Pre-E2E Launcher publish failed ($LASTEXITCODE)" }

    $modOut = Join-Path $DevDir "src\HMBackToNatureRecomp.Module\bin\Release\net8.0"
    Copy-Item -LiteralPath (Join-Path $modOut "MeadowValley-BackToEarth-SlateOne-04.recomp.dll") -Destination $recompStage -Force
    Copy-Item -LiteralPath (Join-Path $modOut "MeadowValley-BackToEarth-SlateOne-04.recomp.deps.json") -Destination $recompStage -Force
    Copy-Item -LiteralPath (Join-Path $DevDir "src\HMBackToNatureRecomp.Module\Manifests\module.recomp.json") -Destination (Join-Path $recompStage "module.recomp.json") -Force
    Copy-Item -LiteralPath (Join-Path $DevDir "src\HMBackToNatureRecomp.Module\Manifests\aot-recipe.json") -Destination (Join-Path $recompStage "aot-recipe.json") -Force

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($recompStage, (Join-Path $stageApp "MeadowValley-BackToEarth-SlateOne-04.recomp"), [System.IO.Compression.CompressionLevel]::Optimal, $false)
    Copy-Item -LiteralPath (Join-Path $launcherOut "MeadowValley-BackToEarth-SlateOne-04.exe") -Destination (Join-Path $stageDir "MeadowValley-BackToEarth-SlateOne-04.exe") -Force
    Copy-Item -LiteralPath (Join-Path $DevDir "settings.example.json") -Destination (Join-Path $stageDir "settings.example.json") -Force
    Copy-Item -LiteralPath (Join-Path $RepoRoot "LICENSE") -Destination (Join-Path $stageApp "LICENSE") -Force
    return $stageDir
}

function Resolve-OrCreateTempReleaseBundle([string]$RepoRoot, [string]$DevDir, [string]$Version, [string]$StageBuildsDir, [string]$WorkDir, [string]$ExplicitInstaller, [string]$ExplicitPortable) {
    $defInst = if ($ExplicitInstaller) { $ExplicitInstaller } else { Join-Path $RepoRoot "Releases\v$Version\MeadowValley-BackToEarth-SlateOne-04-Setup-v$Version-win-x64.exe" }
    $defPort = if ($ExplicitPortable) { $ExplicitPortable } else { Join-Path $RepoRoot "Releases\v$Version\MeadowValley-BackToEarth-SlateOne-04-v$Version-win-x64-Portable.zip" }
    if ((Test-Path -LiteralPath $defInst) -and (Test-Path -LiteralPath $defPort)) {
        return @{ installer = $defInst; portable = $defPort }
    }

    Write-Host "[TempStage] Releases\v$Version absent (pre-package); staging temp Portable.zip + Setup EXE in %TEMP%..."
    $relStage = Join-Path $WorkDir "rel_stage"
    $instOut = Join-Path $relStage "inst_out"
    New-Item -ItemType Directory -Force $relStage, $instOut | Out-Null
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem

    $tempPortable = Join-Path $relStage "MeadowValley-BackToEarth-SlateOne-04-v$Version-win-x64-Portable.zip"
    [System.IO.Compression.ZipFile]::CreateFromDirectory($StageBuildsDir, $tempPortable, [System.IO.Compression.CompressionLevel]::Fastest, $false)

    $projectsRoot = Split-Path -Parent (Split-Path -Parent $RepoRoot)
    $sharedRoot = Join-Path $projectsRoot "_SharedLibs"
    if (-not (Test-Path -LiteralPath $sharedRoot)) { $sharedRoot = Join-Path ([string][char]'D' + ':\') (Join-Path 'Projects' '_SharedLibs') }
    $reEngineSetup = Join-Path $sharedRoot "reEngine\v0.7.0\reEngine-Setup-v0.7.0-win-x64.exe"
    $reSlateVer = Get-ReSlateSdkVersion $DevDir
    $reSlateSetup = Join-Path $sharedRoot "reSlate\v$reSlateVer\reSlate-Setup-v$reSlateVer-win-x64.exe"
    if (-not (Test-Path -LiteralPath $reEngineSetup) -or -not (Test-Path -LiteralPath $reSlateSetup)) {
        throw "SharedLibs bootstrapper(s) missing: '$reEngineSetup' / '$reSlateSetup'"
    }

    $payloadZip = Join-Path $relStage "payload.zip"
    [System.IO.Compression.ZipFile]::CreateFromDirectory($StageBuildsDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Fastest, $false)
    $reEngGz = Join-Path $relStage "reEngine-Setup.gz"; $reSltGz = Join-Path $relStage "reSlate-Setup.gz"
    foreach ($pair in @(@{ Src = $reEngineSetup; Dst = $reEngGz }, @{ Src = $reSlateSetup; Dst = $reSltGz })) {
        $fsIn = [System.IO.File]::OpenRead($pair.Src)
        try {
            $fsOut = [System.IO.File]::Create($pair.Dst)
            try { $gz = [System.IO.Compression.GZipStream]::new($fsOut, [System.IO.Compression.CompressionLevel]::Fastest); try { $fsIn.CopyTo($gz) } finally { $gz.Dispose() } } finally { $fsOut.Dispose() }
        } finally { $fsIn.Dispose() }
    }

    $instProj = Join-Path $DevDir "src\HMBackToNatureRecomp.Installer\HMBackToNatureRecomp.Installer.csproj"
    & dotnet publish $instProj -c Release -r win-x64 -p:SelfContained=true -p:Version="$Version" -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        -p:InstallerPayloadZip="$payloadZip" -p:ReEngineBootstrapGz="$reEngGz" -p:ReSlateBootstrapGz="$reSltGz" `
        -o $instOut /warnaserror --disable-build-servers -p:UseSharedCompilation=false | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Pre-E2E Setup publish failed ($LASTEXITCODE)" }
    $builtExe = Get-ChildItem -LiteralPath $instOut -Filter "*.exe" -File | Select-Object -First 1
    if (-not $builtExe) { throw "Pre-E2E Setup EXE missing in $instOut" }
    return @{ installer = $builtExe.FullName; portable = $tempPortable }
}

function Test-AutomationPortCollision([string]$ExePath, [string]$PlayerDir, [string]$DataDir, [string]$LogDir, [hashtable]$EnvMap) {
    $busy = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
    $busy.Start()
    $busyPort = ([System.Net.IPEndPoint]$busy.LocalEndpoint).Port
    try {
        $p = Start-ProcessWithEnv -FilePath $ExePath -ClearExistingEnv -EnvOverrides $EnvMap -ArgumentList @(
            "--verify", "--engine-dir", $PlayerDir, "--data-dir", $DataDir, "--log-dir", $LogDir, "--automation-port", "$busyPort"
        )
        $exited = $p.WaitForExit(15000)
        if (-not $exited) { $p.Kill(); throw "EADDRINUSE probe hung on port $busyPort." }
        return @{ busyPort = $busyPort; exitCode = $p.ExitCode; handledGracefully = $true }
    } finally {
        $busy.Stop()
    }
}
