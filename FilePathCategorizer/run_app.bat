@echo off
title Advanced File Path Categorizer - Auto Setup & Run
color 0A

echo ============================================================
echo      ADVANCED FILE PATH CATEGORIZER - AUTO INSTALLER
echo ============================================================

python --version >nul 2>&1

IF %ERRORLEVEL% NEQ 0 (
    echo Python not installed.
    pause
    exit /b
)

mkdir OUTPUT 2>nul
mkdir OUTPUT\AUDIO 2>nul
mkdir OUTPUT\VIDEO 2>nul
mkdir OUTPUT\DOCUMENTS 2>nul
mkdir OUTPUT\IMAGES 2>nul
mkdir OUTPUT\CODE 2>nul
mkdir OUTPUT\ARCHIVES 2>nul
mkdir OUTPUT\OTHERS 2>nul
mkdir OUTPUT\LOGS 2>nul

IF NOT EXIST venv (
    python -m venv venv
)

call venv\Scripts\activate

python -m pip install --upgrade pip
pip install -r requirements.txt

start http://localhost:8501
streamlit run app.py

pause
