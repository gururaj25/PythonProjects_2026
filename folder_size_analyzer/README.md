# Folder Size Analyzer

## Features
- Select folder path
- Scan folder sizes up to selected depth
- Export CSV and Excel
- Threaded UI
- Sort by folder size

## Run

pip install -r requirements.txt
python folder_size_analyzer.py

## Build EXE

pip install pyinstaller

pyinstaller --onefile --windowed folder_size_analyzer.py
