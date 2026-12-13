@echo off
setlocal enabledelayedexpansion
title POS-Billing — Client Release Publisher (.exe)
color 0B

echo ========================================================
echo    POS-Billing — Client Release Packaging
echo ========================================================
echo.
echo This generates a standalone distribution for clients without requiring .NET runtime.
echo.

set "OUTPUT_DIR=%~dp0ClientRelease"

if exist "%OUTPUT_DIR%" (
    echo [1/3] Cleaning previous ClientRelease directory...
    rmdir /s /q "%OUTPUT_DIR%"
)

echo [2/3] Publishing Standalone Windows x64 Executable...
dotnet publish "%~dp0src\POSBilling.Desktop\POSBilling.Desktop.csproj" ^
    -c Release ^
    -r win-x64 ^
    --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:EnableCompressionInSingleFile=true ^
    -p:DebugType=none ^
    -p:DebugSymbols=false ^
    -o "%OUTPUT_DIR%"

if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [ERROR] Dotnet publish failed with error code %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)

echo.
echo [3/3] Packaging Supplementary Assets & Documentation...
mkdir "%OUTPUT_DIR%\logo" 2>nul
mkdir "%OUTPUT_DIR%\Documentation" 2>nul
mkdir "%OUTPUT_DIR%\Credentials" 2>nul
mkdir "%OUTPUT_DIR%\Support" 2>nul

if exist "%~dp0assets\logo\ZS-logo.ico" copy /Y "%~dp0assets\logo\ZS-logo.ico" "%OUTPUT_DIR%\logo\ZS-logo.ico" >nul
if exist "%~dp0assets\logo\ZS-logo.png" copy /Y "%~dp0assets\logo\ZS-logo.png" "%OUTPUT_DIR%\logo\ZS-logo.png" >nul
if exist "%~dp0install-ocr-scanner.bat" copy /Y "%~dp0install-ocr-scanner.bat" "%OUTPUT_DIR%\install-ocr-scanner.bat" >nul
if exist "%~dp0Installer\Documentation\*" copy /Y "%~dp0Installer\Documentation\*" "%OUTPUT_DIR%\Documentation\" >nul
if exist "%~dp0Installer\Credentials\*" copy /Y "%~dp0Installer\Credentials\*" "%OUTPUT_DIR%\Credentials\" >nul
if exist "%~dp0Installer\Support\*" copy /Y "%~dp0Installer\Support\*" "%OUTPUT_DIR%\Support\" >nul

echo.
echo ========================================================
echo    SUCCESS! Client Release Package Ready:
echo    Location: %OUTPUT_DIR%
echo    Executable: %OUTPUT_DIR%\POSBilling.Desktop.exe
echo ========================================================
echo.
pause
