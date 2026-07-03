import os
import json
import logging
import pandas as pd
import streamlit as st
from tkinter import Tk, filedialog
from pathlib import Path
import matplotlib.pyplot as plt

def load_config():

    with open("config.json", "r") as f:
        return json.load(f)


def browse_folder():
    """
    Streamlit-safe folder browser alternative.
    Since tkinter causes threading issues in Streamlit,
    user can paste the folder path manually.
    """

    st.warning(
        "⚠ Folder dialog disabled for Streamlit compatibility.\n"
        "Please paste folder path manually."
    )

    return None

def create_output_dirs():

    dirs = [
        "OUTPUT/AUDIO",
        "OUTPUT/VIDEO",
        "OUTPUT/DOCUMENTS",
        "OUTPUT/IMAGES",
        "OUTPUT/CODE",
        "OUTPUT/ARCHIVES",
        "OUTPUT/OTHERS",
        "OUTPUT/LOGS"
    ]

    for d in dirs:
        os.makedirs(d, exist_ok=True)

def get_file_category(extension, config):

    for category, extensions in config.items():

        if extension in extensions:
            return category

    return "OTHERS"

def get_file_details(file_path):

    stat = os.stat(file_path)

    return {
        "path": file_path,
        "name": Path(file_path).name,
        "extension": Path(file_path).suffix,
        "size_kb": round(stat.st_size / 1024, 2),
        "created": stat.st_ctime,
        "modified": stat.st_mtime
    }

def write_output(category, files):

    output_path = f"OUTPUT/{category}/{category.lower()}_files.txt"

    with open(output_path, "w", encoding="utf-8") as f:

        for item in files:

            f.write(
                f"""
Path: {item['path']}
Name: {item['name']}
Extension: {item['extension']}
Size KB: {item['size_kb']}
Created: {item['created']}
Modified: {item['modified']}
Hash: {item['hash']}
{'-'*60}
"""
            )

    df = pd.DataFrame(files)

    excel_path = output_path.replace(".txt", ".xlsx")

    csv_path = output_path.replace(".txt", ".csv")

    json_path = output_path.replace(".txt", ".json")

    df.to_excel(excel_path, index=False)
    df.to_csv(csv_path, index=False)
    df.to_json(json_path, orient="records")

    return output_path

def setup_logger():

    logging.basicConfig(
        filename="OUTPUT/LOGS/scan.log",
        level=logging.INFO,
        format="%(asctime)s %(levelname)s %(message)s"
    )

    return logging.getLogger()

def generate_charts(df):

    fig, ax = plt.subplots()

    ax.pie(
        df["Count"],
        labels=df["Category"],
        autopct='%1.1f%%'
    )

    st.pyplot(fig)
