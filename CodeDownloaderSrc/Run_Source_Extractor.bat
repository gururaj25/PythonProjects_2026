@echo off
setlocal
title Source Code Extractor Launcher

set "SCRIPT=%~dp0source_extractor.py"

if not exist "%SCRIPT%" (
    echo ERROR: source_extractor.py not found next to this batch file.
    echo Expected: %SCRIPT%
    echo.
    pause
    exit /b 1
)

rem Prefer windowless launchers so no console window stays open
where pyw >nul 2>&1
if %errorlevel%==0 (
    start "" pyw -3 "%SCRIPT%"
    exit /b 0
)

where pythonw >nul 2>&1
if %errorlevel%==0 (
    start "" pythonw "%SCRIPT%"
    exit /b 0
)

rem Fallbacks (console window will stay open while the app runs)
where py >nul 2>&1
if %errorlevel%==0 (
    py -3 "%SCRIPT%"
    goto :check
)

where python >nul 2>&1
if %errorlevel%==0 (
    python "%SCRIPT%"
    goto :check
)

echo ERROR: Python was not found on this PC.
echo Install Python 3 from https://www.python.org/downloads/
echo and tick "Add python.exe to PATH" during setup.
echo.
pause
exit /b 1

:check
if errorlevel 1 (
    echo.
    echo The script exited with an error.
    pause
)
endlocal
