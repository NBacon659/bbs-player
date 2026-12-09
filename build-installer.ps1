# Publishes BBS Player and builds the installer.
# Run from the PyCharm terminal:   .\build-installer.ps1
# Requires Inno Setup 6:           winget install JRSoftware.InnoSetup

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$publishDir = Join-Path $PSScriptRoot 'publish'
if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }

Write-Host 'Running unit tests...'
dotnet test tests\BbsPlayer.Core.Tests\BbsPlayer.Core.Tests.csproj --nologo
if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed; not building the installer.' }

Write-Host 'Publishing BBS Player (Release, win-x64, self-contained)...'
dotnet publish src\BbsPlayer\BbsPlayer.csproj -c Release -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

if (-not (Test-Path (Join-Path $publishDir 'BbsPlayer.exe'))) { throw 'Publish finished but BbsPlayer.exe is missing.' }
if (-not (Test-Path (Join-Path $publishDir 'libvlc\win-x64\libvlc.dll'))) { throw 'Publish finished but the LibVLC engine is missing.' }

$candidates = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
)
$iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 was not found. Install it with: winget install JRSoftware.InnoSetup' }

Write-Host 'Building installer...'
& $iscc (Join-Path $PSScriptRoot 'installer\BbsPlayer.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed.' }

Write-Host ''
Write-Host 'Done. Installer is in installer\output'
