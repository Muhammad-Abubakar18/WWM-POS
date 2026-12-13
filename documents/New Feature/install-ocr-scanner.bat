@echo off
title POS-Billing — Offline AI Bill Scanner Setup
color 0B
echo ========================================================
echo    POS-Billing: Installing Offline OCR AI Scanner
echo ========================================================
echo.

:: 1. Check Python installation
python --version >nul 2>&1
if %errorlevel% neq 0 (
    echo [ERROR] Python is not found in PATH!
    echo Please install Python 3.10+ (x64) and check "Add Python to PATH".
    pause
    exit /b 1
)

echo [1/3] Upgrading pip...
python -m pip install --upgrade pip

echo.
echo [2/3] Installing Offline OCR Engines ^& Dependencies...
python -m pip install pillow rapidocr-onnxruntime onnxruntime opencv-python-headless

echo.
echo [3/3] Validating OCR Engine...
python -c "from rapidocr_onnxruntime import RapidOCR; engine = RapidOCR(); print('[SUCCESS] RapidOCR Engine initialized cleanly offline!')"

echo.
echo ========================================================
echo   Offline AI Bill Scanner Successfully Installed!
echo ========================================================
pause
