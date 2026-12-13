@echo off
setlocal enabledelayedexpansion
title POS-Billing — Build Windows Installer Setup (.exe)
color 0A

echo ========================================================
echo    Building POS-Billing Windows Installer (.exe Setup)
echo ========================================================
echo.

REM 1. Publish Release Standalone Binaries
call "%~dp0publish-app.bat"
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [ERROR] Publish step failed. Aborting installer creation.
    pause
    exit /b %ERRORLEVEL%
)

echo.
echo ========================================================
echo    Compiling Setup Installer with Inno Setup...
echo ========================================================

set "ISCC_EXE="

for /f "delims=" %%I in ('where iscc.exe 2^>nul') do (
    if exist "%%I" set "ISCC_EXE=%%I"
)

if not defined ISCC_EXE (
    if exist "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" (
        set "ISCC_EXE=C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
    )
)
if not defined ISCC_EXE (
    if exist "C:\Program Files\Inno Setup 6\ISCC.exe" (
        set "ISCC_EXE=C:\Program Files\Inno Setup 6\ISCC.exe"
    )
)
if not defined ISCC_EXE (
    if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" (
        set "ISCC_EXE=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
    )
)

if not defined ISCC_EXE (
    echo [ERROR] Inno Setup compiler ISCC.exe was not found on your system.
    echo Please install Inno Setup 6 from: https://jrsoftware.org/isdl.php
    pause
    exit /b 1
)

if not exist "%~dp0Installer-Output" mkdir "%~dp0Installer-Output" 2>nul

echo Found Inno Setup compiler: "!ISCC_EXE!"
echo Compiling Inno Setup script: "%~dp0Installer\POSBilling-Setup.iss"...
echo.

"!ISCC_EXE!" "%~dp0Installer\POSBilling-Setup.iss"

if %ERRORLEVEL% EQU 0 (
    echo.
    echo ========================================================
    echo    SUCCESS! INSTALLER GENERATED SUCCESSFULLY!
    echo    Location: %~dp0Installer-Output\HS-Fitness-Sports-Setup.exe
    echo ========================================================
    echo.
) else (
    echo.
    echo [ERROR] Inno Setup compilation failed with code %ERRORLEVEL%.
    echo Please check the output log above for details.
    echo.
)

pause
