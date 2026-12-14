@echo off
setlocal
title Build SourceExtractor.exe
cd /d "%~dp0"

if not exist "source_extractor.py" (
    echo ERROR: source_extractor.py not found next to this batch file.
    pause
    exit /b 1
)

set "PY="
where py >nul 2>&1 && set "PY=py -3"
if not defined PY (
    where python >nul 2>&1 && set "PY=python"
)
if not defined PY (
    echo ERROR: Python was not found. Install Python 3 from https://www.python.org/downloads/
    pause
    exit /b 1
)

echo Installing / updating PyInstaller...
%PY% -m pip install --upgrade pyinstaller
if errorlevel 1 (
    echo ERROR: could not install PyInstaller.
    pause
    exit /b 1
)

echo.
echo Building SourceExtractor.exe ...
%PY% -m PyInstaller --noconfirm --clean --onefile --windowed --name SourceExtractor source_extractor.py
if errorlevel 1 (
    echo ERROR: build failed.
    pause
    exit /b 1
)

echo.
echo ==================================================
echo  Done:  %~dp0dist\SourceExtractor.exe
echo  The settings file (source_extractor_settings.json)
echo  will be created next to the .exe on first use.
echo ==================================================
pause
endlocal
