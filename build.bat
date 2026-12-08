@echo off
setlocal EnableExtensions
cd /d "%~dp0"
title Claude Profiles - build

rem Usage:  build.bat              -> dist\ClaudeProfiles.exe        (portable, single file)
rem         build.bat installer    -> also installer-out\ClaudeProfiles-Setup.exe (needs Inno Setup 6)
rem Releases are normally built by GitHub Actions; this script is for building on your own PC.

set "MODE=%~1"

echo.
echo  ==============================================
echo    Claude Profiles - build
echo  ==============================================
echo.

if not exist "src\ClaudeLauncher\ClaudeLauncher.csproj" goto :nofiles

where dotnet >nul 2>nul
if errorlevel 1 goto :nodotnet
set SDKOK=0
for /f "tokens=1 delims=." %%a in ('dotnet --list-sdks 2^>nul') do (
  if %%a GEQ 8 set SDKOK=1
)
if "%SDKOK%"=="0" goto :nodotnet

for /f "delims=" %%v in ('dotnet --version 2^>nul') do set DOTNETVER=%%v
echo  .NET SDK found: %DOTNETVER%
echo.
echo  Building... (the first run downloads packages, this can take 1-3 minutes)
echo.

if exist dist rmdir /s /q dist
dotnet publish src\ClaudeLauncher\ClaudeLauncher.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true ^
  -o dist > build-log.txt 2>&1
set BUILDCODE=%errorlevel%
if not "%BUILDCODE%"=="0" goto :fail
if not exist "dist\ClaudeProfiles.exe" goto :fail

if /i "%MODE%"=="installer" goto :installer

echo  ==============================================
echo    DONE
echo  ==============================================
echo.
echo  The app:
echo    %~dp0dist\ClaudeProfiles.exe
echo.
echo  One file, no installation, no .NET needed on the target PC.
echo  Put it in a PERMANENT folder: the skill bridge uses the exe's path.
echo.
explorer /select,"%~dp0dist\ClaudeProfiles.exe"
pause
exit /b 0

:installer
set "ISCC="
where ISCC.exe >nul 2>nul
if not errorlevel 1 set "ISCC=ISCC.exe"
if defined ISCC goto :compile
call :findiscc
if defined ISCC goto :compile

echo.
echo  The free "Inno Setup" program is needed to create the setup file.
where winget >nul 2>nul
if errorlevel 1 goto :noinno
choice /c YN /m "Install it now with winget? (Y=Yes, N=No)"
if errorlevel 2 goto :noinno
winget install --id JRSoftware.InnoSetup -e --accept-package-agreements --accept-source-agreements
call :findiscc
if defined ISCC goto :compile
echo.
echo  Inno Setup was installed but could not be found. CLOSE this window and run the command again.
pause
exit /b 1

:compile
echo.
echo  Creating the setup file...
echo.
if exist installer-out rmdir /s /q installer-out
"%ISCC%" installer\Setup.iss > installer-log.txt 2>&1
set ISCODE=%errorlevel%
if not "%ISCODE%"=="0" goto :isfail
if not exist "installer-out\ClaudeProfiles-Setup.exe" goto :isfail

echo  ==============================================
echo    DONE
echo  ==============================================
echo.
echo  Setup file:
echo    %~dp0installer-out\ClaudeProfiles-Setup.exe
echo.
explorer /select,"%~dp0installer-out\ClaudeProfiles-Setup.exe"
pause
exit /b 0

:findiscc
set "P1=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
set "P2=%ProgramFiles%\Inno Setup 6\ISCC.exe"
set "P3=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if exist "%P1%" set "ISCC=%P1%"
if exist "%P2%" set "ISCC=%P2%"
if exist "%P3%" set "ISCC=%P3%"
exit /b 0

:nofiles
echo  ERROR: run this file from the project's main folder (the one that contains "src").
echo.
pause
exit /b 1

:nodotnet
echo  The .NET 8 SDK is not installed.
echo  (Having only the runtime is not enough, the SDK is needed to build.)
echo.
where winget >nul 2>nul
if errorlevel 1 goto :nowinget
choice /c YN /m "Install it now with winget? (Y=Yes, N=No)"
if errorlevel 2 goto :nowinget
winget install --id Microsoft.DotNet.SDK.8 -e --accept-package-agreements --accept-source-agreements
echo.
echo  Done. CLOSE this window and run the command again.
pause
exit /b 0

:nowinget
echo  Download and install the ".NET 8 SDK" (x64) from the address below, then run this file again:
echo    https://dotnet.microsoft.com/download/dotnet/8.0
echo.
pause
exit /b 1

:noinno
echo.
echo  Download and install "Inno Setup" (default options) from the address below, then run this again:
echo    https://jrsoftware.org/isdl.php
echo.
pause
exit /b 1

:fail
echo.
echo  ==============================================
echo    BUILD FAILED
echo  ==============================================
echo.
findstr /i /c:"error" /c:"SDK" /c:"not found" /c:"could not" build-log.txt
echo.
echo  Full log: %~dp0build-log.txt
echo.
pause
exit /b 1

:isfail
echo.
echo  ==============================================
echo    COULD NOT CREATE THE SETUP FILE
echo  ==============================================
echo.
findstr /i /c:"error" /c:"warning" installer-log.txt
echo.
echo  Full log: %~dp0installer-log.txt
echo.
pause
exit /b 1
