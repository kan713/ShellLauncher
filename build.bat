@echo off
rem ShellLauncher build script (no Visual Studio required)
rem Requires: .NET 8 SDK. Optional: Inno Setup 6 for setup.exe.
setlocal
cd /d %~dp0

where dotnet >nul 2>nul
if errorlevel 1 (
  echo [ERROR] dotnet SDK not found. Install .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
  pause
  exit /b 1
)

echo Publishing WinFormsApp1 (win-x64, self-contained, single file)...
dotnet publish WinFormsApp1\WinFormsApp1.csproj -c Release -r win-x64 --self-contained true -o publish\win-x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false
if errorlevel 1 (
  echo [ERROR] dotnet publish failed.
  pause
  exit /b 1
)

if not exist publish\win-x64\settings.json copy Installer\settings.json publish\win-x64\settings.json >nul
echo Publish output: publish\win-x64\WinFormsApp1.exe

set "ISCC="
where ISCC.exe >nul 2>nul && set "ISCC=ISCC.exe"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"

if defined ISCC (
  echo Building setup.exe with Inno Setup...
  "%ISCC%" Installer\ShellLauncher.iss
  if errorlevel 1 (
    echo [ERROR] Inno Setup failed.
    pause
    exit /b 1
  )
  echo Setup: dist\ShellLauncher-Setup-1.9.0.exe
) else (
  echo Inno Setup not found. Skipping setup.exe.
  echo Install: winget install JRSoftware.InnoSetup
)

echo Done.
pause
endlocal
