@echo off
echo ========================================
echo   POS-Billing - Build and Run
echo ========================================
echo.

echo [1/2] Building solution...
dotnet build POS-Billing.sln --configuration Debug
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo BUILD FAILED! Fix errors above and try again.
    pause
    exit /b 1
)

echo.
echo [2/2] Launching POS-Billing...
start "" "src\POSBilling.Desktop\bin\Debug\net8.0-windows\POSBilling.Desktop.exe"

echo.
echo POS-Billing launched successfully!
