
import os
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
from collections import defaultdict
from pathlib import Path

THRESHOLD = 200
LOG_EXTENSIONS = {".log", ".txt"}


class LogCleanerApp:
    def __init__(self, root):
        self.root = root
        self.root.title("AI Log & Text File Cleaner")
        self.root.geometry("1100x650")

        self.file_data = []

        self.create_ui()


    def create_ui(self):
        top_frame = ttk.Frame(self.root, padding=10)
        top_frame.pack(fill="x")

        ttk.Label(
            top_frame,
            text="Select a folder to detect Log/Text files "
                 "(200+ same-type files = log group)",
            font=("Arial", 11, "bold")
        ).pack(side="left", padx=5)

        ttk.Button(
            top_frame,
            text="Browse Folder",
            command=self.scan_folder
        ).pack(side="right", padx=5)

        columns = ("select", "file", "type", "size_mb", "path")

        self.tree = ttk.Treeview(
            self.root,
            columns=columns,
            show="headings",
            height=25
        )

        self.tree.heading("select", text="Delete?")
        self.tree.heading("file", text="File Name")
        self.tree.heading("type", text="Type")
        self.tree.heading("size_mb", text="Size (MB)")
        self.tree.heading("path", text="Full Path")

        self.tree.column("select", width=70, anchor="center")
        self.tree.column("file", width=220)
        self.tree.column("type", width=80, anchor="center")
        self.tree.column("size_mb", width=100, anchor="center")
        self.tree.column("path", width=600)

        self.tree.pack(fill="both", expand=True, padx=10, pady=10)

        self.tree.bind("<Double-1>", self.toggle_selection)

        bottom_frame = ttk.Frame(self.root, padding=10)
        bottom_frame.pack(fill="x")

        ttk.Button(
            bottom_frame,
            text="Delete Selected Files",
            command=self.delete_selected
        ).pack(side="right", padx=5)

        ttk.Button(
            bottom_frame,
            text="Refresh",
            command=self.refresh_tree
        ).pack(side="right", padx=5)

        self.status_var = tk.StringVar()
        self.status_var.set("Ready")

        ttk.Label(
            bottom_frame,
            textvariable=self.status_var,
            foreground="blue"
        ).pack(side="left")


    def scan_folder(self):
        folder = filedialog.askdirectory(title="Select Folder")

        if not folder:
            return

        self.file_data.clear()

        grouped = defaultdict(list)

        for root, _, files in os.walk(folder):
            for file in files:
                ext = Path(file).suffix.lower()

                if ext in LOG_EXTENSIONS:
                    full_path = os.path.join(root, file)
                    grouped[ext].append(full_path)

        detected = []

        for ext, files in grouped.items():
            if len(files) >= THRESHOLD:
                detected.extend(files)

        self.file_data = []

        for file_path in detected:
            try:
                size_mb = round(os.path.getsize(file_path) / (1024 * 1024), 2)

                self.file_data.append({
                    "selected": False,
                    "file": os.path.basename(file_path),
                    "type": Path(file_path).suffix,
                    "size_mb": size_mb,
                    "path": file_path
                })

            except Exception:
                pass

        self.refresh_tree()

        self.status_var.set(
            f"Detected {len(self.file_data)} possible log/text files."
        )


    def refresh_tree(self):
        for item in self.tree.get_children():
            self.tree.delete(item)

        for index, item in enumerate(self.file_data):
            self.tree.insert(
                "",
                "end",
                iid=index,
                values=(
                    "YES" if item["selected"] else "NO",
                    item["file"],
                    item["type"],
                    item["size_mb"],
                    item["path"]
                )
            )


    def toggle_selection(self, event):
        item_id = self.tree.identify_row(event.y)

        if not item_id:
            return

        idx = int(item_id)

        self.file_data[idx]["selected"] = not self.file_data[idx]["selected"]

        self.refresh_tree()


    def delete_selected(self):
        selected_files = [
            item for item in self.file_data if item["selected"]
        ]

        if not selected_files:
            messagebox.showinfo(
                "No Selection",
                "Please select files to delete."
            )
            return

        confirm = messagebox.askyesno(
            "Confirm Delete",
            f"Delete {len(selected_files)} selected files?"
        )

        if not confirm:
            return

        deleted = 0

        for item in selected_files:
            try:
                os.remove(item["path"])
                deleted += 1
            except Exception as e:
                print(f"Error deleting {item['path']}: {e}")

        self.status_var.set(f"Deleted {deleted} files.")

        self.scan_current()


    def scan_current(self):
        current_paths = []

        for item in self.file_data:
            if os.path.exists(item["path"]):
                current_paths.append(item)

        self.file_data = current_paths
        self.refresh_tree()


if __name__ == "__main__":
    root = tk.Tk()
    app = LogCleanerApp(root)
    root.mainloop()
