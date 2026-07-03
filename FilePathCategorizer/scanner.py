import os
import hashlib
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
from utils import (
    get_file_category,
    get_file_details,
    write_output,
    setup_logger
)

logger = setup_logger()

def calculate_hash(file_path):
    try:
        hash_md5 = hashlib.md5()

        with open(file_path, "rb") as f:
            for chunk in iter(lambda: f.read(4096), b""):
                hash_md5.update(chunk)

        return hash_md5.hexdigest()

    except:
        return None


def process_file(file_path, config):

    details = get_file_details(file_path)

    category = get_file_category(
        Path(file_path).suffix.lower(),
        config
    )

    details["hash"] = calculate_hash(file_path)

    return category, details


def scan_directory(
    folder_path,
    include_hidden,
    min_size,
    max_size,
    skip_folders,
    progress_bar,
    status,
    config
):

    all_files = []

    for root, dirs, files in os.walk(folder_path):

        dirs[:] = [
            d for d in dirs
            if d not in skip_folders
        ]

        for file in files:

            full_path = os.path.join(root, file)

            if not include_hidden:
                if file.startswith("."):
                    continue

            all_files.append(full_path)

    total_files = len(all_files)

    categorized = {}

    counts = {}

    duplicates = {}

    generated_files = []

    with ThreadPoolExecutor(max_workers=8) as executor:

        futures = []

        for file_path in all_files:
            futures.append(
                executor.submit(
                    process_file,
                    file_path,
                    config
                )
            )

        for idx, future in enumerate(futures):

            category, details = future.result()

            categorized.setdefault(category, [])
            categorized[category].append(details)

            counts[category] = counts.get(category, 0) + 1

            file_hash = details["hash"]

            if file_hash:
                duplicates.setdefault(file_hash, [])
                duplicates[file_hash].append(details["path"])

            progress = int(((idx + 1) / total_files) * 100)

            progress_bar.progress(progress)

            status.text(
                f"Processing {idx+1}/{total_files}"
            )

    for category, files in categorized.items():

        output_file = write_output(category, files)

        generated_files.append(output_file)

    duplicate_report = []

    for h, files in duplicates.items():
        if len(files) > 1:
            duplicate_report.extend(files)

    dup_file = "OUTPUT/LOGS/duplicates.txt"

    with open(dup_file, "w", encoding="utf-8") as f:
        f.write("\n".join(duplicate_report))

    generated_files.append(dup_file)

    log_file = "OUTPUT/LOGS/scan.log"

    return {
        "counts": counts,
        "generated_files": generated_files,
        "log_file": log_file
    }
