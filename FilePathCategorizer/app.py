import streamlit as st
from scanner import scan_directory
from utils import (
    browse_folder,
    load_config,
    create_output_dirs,
    generate_charts
)
import pandas as pd
import os

st.set_page_config(
    page_title="Advanced File Path Categorizer",
    layout="wide"
)

st.title("📂 Advanced File Path Categorizer")

config = load_config()

with st.sidebar:
    st.header("⚙ Settings")

    include_hidden = st.checkbox("Include Hidden Files", value=False)

    min_size = st.number_input("Minimum File Size (KB)", 0)

    max_size = st.number_input("Maximum File Size (KB)", 0)

    skip_folders = st.text_area(
        "Skip Folders (comma separated)",
        value="Windows,Program Files"
    )

folder_path = st.text_input("📁 Enter Folder Path")

if st.button("Browse Folder"):
    selected = browse_folder()
    if selected:
        folder_path = selected
        st.success(selected)

if st.button("🚀 Start Scan"):

    if not folder_path:
        st.error("Please select folder")
        st.stop()

    create_output_dirs()

    progress_bar = st.progress(0)
    status = st.empty()

    result = scan_directory(
        folder_path=folder_path,
        include_hidden=include_hidden,
        min_size=min_size,
        max_size=max_size,
        skip_folders=skip_folders.split(","),
        progress_bar=progress_bar,
        status=status,
        config=config
    )

    st.success("✅ Scan Completed")

    summary_df = pd.DataFrame(
        list(result["counts"].items()),
        columns=["Category", "Count"]
    )

    st.subheader("📊 Summary")
    st.dataframe(summary_df)

    generate_charts(summary_df)

    st.subheader("📁 Generated Files")

    for file in result["generated_files"]:
        st.write(file)

        with open(file, "rb") as f:
            st.download_button(
                label=f"Download {os.path.basename(file)}",
                data=f,
                file_name=os.path.basename(file)
            )

    st.subheader("📝 Logs")

    with open(result["log_file"], "r", encoding="utf-8") as f:
        st.text_area("Logs", f.read(), height=300)
