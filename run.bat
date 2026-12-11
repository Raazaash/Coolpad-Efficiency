@echo off
setlocal

rem Always operate from the folder this script lives in, regardless of where it is called from.
cd /d "%~dp0"

set "EXE=bin\Release\net10.0-windows\CoolpadEfficiency.exe"

rem Start-Process rejects an empty -ArgumentList, so the parameter is only added when present.
set "ELEVATE=Start-Process -FilePath '%~f0' -Verb RunAs"
if not "%~1"=="" set "ELEVATE=Start-Process -FilePath '%~f0' -ArgumentList '%~1' -Verb RunAs"

rem The app reads the LPC bus through a kernel driver, so it must start elevated.
net session >nul 2>&1
if errorlevel 1 (
    echo Requesting administrator rights...
    powershell -NoProfile -Command "%ELEVATE%"
    exit /b 0
)

rem "run.bat build" forces a rebuild after source changes; otherwise the existing output is reused.
if /i "%~1"=="build" if exist "%EXE%" del "%EXE%"

if not exist "%EXE%" (
    echo Building release output...
    dotnet build -c Release
    if errorlevel 1 (
        echo.
        echo Build failed. See the errors above.
        pause
        exit /b 1
    )
)

rem "run.bat acpi" checks the driverless temperature source only, without extracting any driver.
if /i "%~1"=="acpi" (
    "%EXE%" --acpi
    exit /b 0
)

rem "run.bat diag" writes an unfiltered dump of everything the library can see.
if /i "%~1"=="diag" (
    "%EXE%" --diag
    exit /b 0
)

rem Start detached so the console window does not linger behind the tray icon.
start "" "%EXE%"
exit /b 0
