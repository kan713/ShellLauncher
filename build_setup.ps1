<#
.SYNOPSIS
    Builds the ShellLauncher setup.exe (Inno Setup) on Windows.

.DESCRIPTION
    1. Publishes WinFormsApp1 as a self-contained win-x64 single-file exe
       (no .NET runtime needed on the target machine) into publish\win-x64.
    2. If Inno Setup (ISCC.exe) is installed, compiles
       Installer\ShellLauncher.iss into dist\ShellLauncher-Setup-<Version>.exe.
       If ISCC.exe is not found, the publish output is still produced and
       installation instructions for Inno Setup are printed.

    This script must be run on Windows. The legacy MSI installer
    (Installer\Installer.vdproj) is built separately in Visual Studio;
    see README.md.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\build_setup.ps1
    powershell -ExecutionPolicy Bypass -File .\build_setup.ps1 -Version 1.9.1
#>
[CmdletBinding()]
param(
    # Version stamped into the exe and the setup file name.
    # Keep in sync with ProductVersion in Installer\Installer.vdproj.
    [string]$Version = "2.0.0",

    [string]$Configuration = "Release",

    # Only publish; do not look for Inno Setup.
    [switch]$SkipInno
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$Root = $PSScriptRoot
if (-not $Root) { $Root = (Get-Location).Path }

$Project   = Join-Path $Root "WinFormsApp1\WinFormsApp1.csproj"
$PublishDir = Join-Path $Root "publish\win-x64"
$IssFile   = Join-Path $Root "Installer\ShellLauncher.iss"
$SettingsTemplate = Join-Path $Root "Installer\settings.json"
$DistDir   = Join-Path $Root "dist"
# The exe name must stay WinFormsApp1.exe: the app registers itself as the
# Windows shell via the hard-coded path C:\Windows\ShellLauncher\WinFormsApp1.exe.
$ExeName   = "WinFormsApp1.exe"

if (-not (Test-Path $Project)) {
    throw "Project not found: $Project (run this script from the repository root)"
}

# --- Check .NET SDK -------------------------------------------------------
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    throw "dotnet SDK not found. Install the .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0 and retry."
}
Write-Host "Using dotnet SDK $(& dotnet --version)"

# --- Publish: self-contained win-x64 single file --------------------------
# PublishTrimmed is intentionally not enabled (not supported for WinForms).
Write-Host "Publishing $ExeName ($Configuration, win-x64, self-contained, single file)..."
& dotnet publish $Project `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained true `
    --output $PublishDir `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -p:Version=$Version
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$PublishedExe = Join-Path $PublishDir $ExeName
if (-not (Test-Path $PublishedExe)) {
    throw "Published exe not found: $PublishedExe"
}

# Put the initial settings.json next to the exe so the publish folder is
# also usable as a portable copy. The Inno script installs the template
# from Installer\settings.json with onlyifdoesntexist, so an existing
# settings.json on the target machine is never overwritten.
$PublishSettings = Join-Path $PublishDir "settings.json"
if ((Test-Path $SettingsTemplate) -and -not (Test-Path $PublishSettings)) {
    Copy-Item $SettingsTemplate $PublishSettings
}

Write-Host "Publish output: $PublishDir"

if ($SkipInno) {
    Write-Host "Skipping Inno Setup (-SkipInno). setup.exe was not generated."
    return
}

# --- Find Inno Setup compiler (ISCC.exe) ----------------------------------
function Find-Iscc {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $candidates = @()
    foreach ($base in @(${env:ProgramFiles(x86)}, $env:ProgramFiles)) {
        if ($base) {
            $candidates += Join-Path $base "Inno Setup 6\ISCC.exe"
            $candidates += Join-Path $base "Inno Setup 5\ISCC.exe"
        }
    }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }
    return $null
}

$iscc = Find-Iscc
if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) was not found, so setup.exe was NOT generated."
    Write-Host ""
    Write-Host "To generate setup.exe, install Inno Setup 6 and run this script again:"
    Write-Host "  winget install JRSoftware.InnoSetup"
    Write-Host "  or download from https://jrsoftware.org/isdl.php"
    Write-Host ""
    Write-Host "Until then, the self-contained exe can be deployed as-is:"
    Write-Host "  Copy $PublishDir\* to C:\Windows\ShellLauncher\ (administrator rights required)."
    return
}

# --- Compile the installer -------------------------------------------------
Write-Host "Compiling installer with $iscc ..."
& $iscc "/DMyAppVersion=$Version" $IssFile
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE."
}

$SetupExe = Join-Path $DistDir "ShellLauncher-Setup-$Version.exe"
if (-not (Test-Path $SetupExe)) {
    throw "Installer was not generated: $SetupExe"
}

Write-Host ""
Write-Host "Done: $SetupExe"
Write-Host "Default install folder: C:\Windows\ShellLauncher (administrator rights required)"
