<#
  Builds Pairadise release artifacts into ./dist :
    Pairadise-<version>-portable-win-x64.zip   (single self-contained exe, no install, no .NET needed)
    Pairadise-<version>-setup-win-x64.exe      (Inno Setup installer; built only if ISCC.exe is found)

  Usage:  powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1
#>
param(
    [string]$Configuration = 'Release',
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

[xml]$proj = Get-Content (Join-Path $root 'Pairadise.csproj')
$version = ($proj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
Write-Host "Pairadise $version"

$dist = Join-Path $root 'dist'
$publish = Join-Path $root 'artifacts\publish'
Remove-Item $dist, $publish -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $dist, $publish | Out-Null

dotnet publish Pairadise.csproj -c $Configuration -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false `
    -o $publish
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

# --- Portable zip ---------------------------------------------------------
$stage = Join-Path $root 'artifacts\portable\Pairadise'
Remove-Item (Split-Path $stage) -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $stage | Out-Null
Copy-Item (Join-Path $publish 'Pairadise.exe') $stage
Copy-Item (Join-Path $root 'README.md') $stage -ErrorAction SilentlyContinue
$zip = Join-Path $dist "Pairadise-$version-portable-win-x64.zip"
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
Write-Host "Portable: $zip"

# --- Installer ------------------------------------------------------------
if (-not $SkipInstaller) {
    $candidates = @(@(
        (Get-Command iscc -ErrorAction SilentlyContinue).Source,
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) })

    if ($candidates) {
        & $candidates[0] "/DAppVersion=$version" "/DSourceExe=$(Join-Path $publish 'Pairadise.exe')" "/DOutDir=$dist" (Join-Path $root 'installer\Pairadise.iss')
        if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed' }
        Write-Host "Installer built in $dist"
    } else {
        Write-Warning 'Inno Setup (ISCC.exe) not found - skipped the installer. Install it with: winget install JRSoftware.InnoSetup'
    }
}

# --- Checksums ------------------------------------------------------------
$sums = Get-ChildItem $dist -File | Where-Object { $_.Name -ne 'SHA256SUMS.txt' } | ForEach-Object {
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name
}
$sums | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii

Get-ChildItem $dist | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
