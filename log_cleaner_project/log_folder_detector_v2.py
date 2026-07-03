
import os
import threading
import subprocess
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
from collections import defaultdict
from pathlib import Path

THRESHOLD_COUNT = 200
SIZE_THRESHOLD_MB = 10


class FolderDetector:

    def __init__(self, root):

        self.root = root
        self.root.title("Advanced Log Folder & Large File Detector")
        self.root.geometry("1250x700")

        self.selected_folder = ""
        self.results = []

        self.create_ui()

    def create_ui(self):

        top = ttk.Frame(self.root, padding=10)
        top.pack(fill="x")

        ttk.Label(
            top,
            text="Folder:",
            font=("Arial", 10, "bold")
        ).grid(row=0, column=0, sticky="w")

        self.path_var = tk.StringVar(value="No Folder Selected")

        ttk.Entry(
            top,
            textvariable=self.path_var,
            width=110
        ).grid(row=0, column=1, padx=5)

        ttk.Button(
            top,
            text="Browse",
            command=self.select_folder
        ).grid(row=0, column=2, padx=5)

        self.scan_btn = ttk.Button(
            top,
            text="Start Scan",
            command=self.start_scan
        )

        self.scan_btn.grid(row=0, column=3, padx=5)

        progress_frame = ttk.Frame(self.root, padding=10)
        progress_frame.pack(fill="x")

        self.progress = ttk.Progressbar(
            progress_frame,
            mode="indeterminate"
        )

        self.progress.pack(fill="x")

        self.status_var = tk.StringVar(value="Ready")

        ttk.Label(
            progress_frame,
            textvariable=self.status_var,
            foreground="blue"
        ).pack(anchor="w", pady=5)

        columns = (
            "type",
            "path",
            "txt_count",
            "log_count",
            "size_mb"
        )

        self.tree = ttk.Treeview(
            self.root,
            columns=columns,
            show="headings",
            height=28
        )

        self.tree.heading("type", text="Detected Type")
        self.tree.heading("path", text="Folder/File Path")
        self.tree.heading("txt_count", text="TXT Count")
        self.tree.heading("log_count", text="LOG Count")
        self.tree.heading("size_mb", text="File Size MB")

        self.tree.column("type", width=180, anchor="center")
        self.tree.column("path", width=760)
        self.tree.column("txt_count", width=100, anchor="center")
        self.tree.column("log_count", width=100, anchor="center")
        self.tree.column("size_mb", width=100, anchor="center")

        self.tree.pack(fill="both", expand=True, padx=10, pady=10)

        self.tree.bind("<Double-1>", self.open_item)

        bottom = ttk.Frame(self.root, padding=10)
        bottom.pack(fill="x")

        ttk.Label(
            bottom,
            text="Double-click any row to open the folder or file location.",
            foreground="green"
        ).pack(anchor="w")

    def select_folder(self):

        folder = filedialog.askdirectory()

        if folder:
            self.selected_folder = folder
            self.path_var.set(folder)

    def start_scan(self):

        if not self.selected_folder:

            messagebox.showwarning(
                "Folder Required",
                "Please select a folder."
            )

            return

        self.scan_btn.config(state="disabled")

        self.progress.start(10)

        self.status_var.set("Scanning folders and large files...")

        thread = threading.Thread(target=self.scan_folders)
        thread.daemon = True
        thread.start()

    def scan_folders(self):

        folder_counts = defaultdict(
            lambda: {"txt": 0, "log": 0}
        )

        detected_results = []

        try:

            for root, dirs, files in os.walk(self.selected_folder):

                for file in files:

                    ext = Path(file).suffix.lower()

                    full_path = os.path.join(root, file)

                    if ext == ".txt":
                        folder_counts[root]["txt"] += 1

                    elif ext == ".log":
                        folder_counts[root]["log"] += 1

                    try:

                        size_mb = round(
                            os.path.getsize(full_path) / (1024 * 1024),
                            2
                        )

                        if size_mb >= SIZE_THRESHOLD_MB:

                            detected_results.append({
                                "type": "Large File",
                                "path": full_path,
                                "txt": "",
                                "log": "",
                                "size": size_mb
                            })

                    except:
                        pass

            for folder, counts in folder_counts.items():

                total = counts["txt"] + counts["log"]

                if total >= THRESHOLD_COUNT:

                    detected_results.append({
                        "type": "Large Log Folder",
                        "path": folder,
                        "txt": counts["txt"],
                        "log": counts["log"],
                        "size": ""
                    })

            self.results = detected_results

            self.root.after(0, self.scan_complete)

        except Exception as e:

            self.root.after(
                0,
                lambda: messagebox.showerror("Error", str(e))
            )

    def scan_complete(self):

        self.progress.stop()

        self.scan_btn.config(state="normal")

        self.refresh_tree()

        self.status_var.set(
            f"Scan Complete | {len(self.results)} items detected"
        )

    def refresh_tree(self):

        for item in self.tree.get_children():
            self.tree.delete(item)

        for idx, item in enumerate(self.results):

            self.tree.insert(
                "",
                "end",
                iid=idx,
                values=(
                    item["type"],
                    item["path"],
                    item["txt"],
                    item["log"],
                    item["size"]
                )
            )

    def open_item(self, event):

        selected = self.tree.selection()

        if not selected:
            return

        item = self.tree.item(selected[0])

        target_path = item["values"][1]

        try:

            if os.path.isfile(target_path):

                folder = os.path.dirname(target_path)

                if os.name == "nt":
                    os.startfile(folder)

                else:
                    subprocess.Popen(["xdg-open", folder])

            else:

                if os.name == "nt":
                    os.startfile(target_path)

                else:
                    subprocess.Popen(["xdg-open", target_path])

        except Exception as e:

            messagebox.showerror(
                "Open Error",
                str(e)
            )


if __name__ == "__main__":

    root = tk.Tk()

    app = FolderDetector(root)

    root.mainloop()
