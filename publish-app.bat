@echo off
setlocal enabledelayedexpansion
title POS-Billing — Standalone Release Publisher (.exe)
color 0B

echo ========================================================
echo    POS-Billing — Publish Standalone Release (.exe)
echo ========================================================
echo.

set "OUTPUT_DIR=%~dp0publish"

if exist "%OUTPUT_DIR%" (
    echo [1/3] Cleaning previous publish directory...
    rmdir /s /q "%OUTPUT_DIR%"
)

echo [2/3] Publishing Self-Contained Standalone Executable for Windows x64...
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
echo [3/3] Bundling Supplementary Assets, Database, and Scripts...
mkdir "%OUTPUT_DIR%\logo" 2>nul
if exist "%~dp0assets\logo\WWM-logo.ico" copy /Y "%~dp0assets\logo\WWM-logo.ico" "%OUTPUT_DIR%\logo\WWM-logo.ico" >nul
if exist "%~dp0assets\logo\WWM-logo.png" copy /Y "%~dp0assets\logo\WWM-logo.png" "%OUTPUT_DIR%\logo\WWM-logo.png" >nul
if exist "%~dp0assets\logo\WWM-logo-bgR.png" copy /Y "%~dp0assets\logo\WWM-logo-bgR.png" "%OUTPUT_DIR%\logo\WWM-logo-bgR.png" >nul
if exist "%~dp0database\POSBilling.db" (
    mkdir "%OUTPUT_DIR%\database" 2>nul
    copy /Y "%~dp0database\POSBilling.db" "%OUTPUT_DIR%\database\POSBilling.db" >nul
)
if exist "%~dp0install-ocr-scanner.bat" copy /Y "%~dp0install-ocr-scanner.bat" "%OUTPUT_DIR%\install-ocr-scanner.bat" >nul

echo.
echo ========================================================
echo    SUCCESS! Standalone Executable Ready:
echo    %OUTPUT_DIR%\POSBilling.Desktop.exe
echo ========================================================
echo.
echo You can run POSBilling.Desktop.exe directly without installing .NET!
echo.
