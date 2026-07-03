import os
import threading
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
import csv

try:
    import pandas as pd
except:
    pd = None


class FolderSizeAnalyzer:

    def __init__(self, root):
        self.root = root
        self.root.title("Folder Size Analyzer")
        self.root.geometry("1100x650")

        self.results = []

        self.create_ui()

    def create_ui(self):

        top_frame = ttk.Frame(self.root)
        top_frame.pack(fill="x", padx=10, pady=10)

        ttk.Label(top_frame, text="Folder:").grid(row=0, column=0, sticky="w")

        self.path_var = tk.StringVar()

        ttk.Entry(top_frame, textvariable=self.path_var, width=70).grid(
            row=0, column=1, padx=5
        )

        ttk.Button(top_frame, text="Browse", command=self.browse_folder).grid(
            row=0, column=2, padx=5
        )

        ttk.Label(top_frame, text="Depth Level:").grid(
            row=0, column=3, padx=5
        )

        self.depth_var = tk.IntVar(value=3)

        ttk.Spinbox(
            top_frame,
            from_=1,
            to=20,
            width=5,
            textvariable=self.depth_var
        ).grid(row=0, column=4)

        ttk.Button(
            top_frame,
            text="Scan",
            command=self.start_scan
        ).grid(row=0, column=5, padx=10)

        ttk.Button(
            top_frame,
            text="Export CSV",
            command=self.export_csv
        ).grid(row=0, column=6, padx=5)

        ttk.Button(
            top_frame,
            text="Export Excel",
            command=self.export_excel
        ).grid(row=0, column=7, padx=5)

        self.progress = ttk.Progressbar(
            self.root,
            orient="horizontal",
            mode="indeterminate"
        )
        self.progress.pack(fill="x", padx=10)

        columns = (
            "Folder Name",
            "Path",
            "Size",
            "Files",
            "Subfolders",
            "Level"
        )

        self.tree = ttk.Treeview(
            self.root,
            columns=columns,
            show="headings"
        )

        for col in columns:
            self.tree.heading(col, text=col)
            self.tree.column(col, width=150)

        self.tree.pack(fill="both", expand=True, padx=10, pady=10)

        self.status_var = tk.StringVar(value="Ready")

        ttk.Label(
            self.root,
            textvariable=self.status_var
        ).pack(anchor="w", padx=10, pady=5)

    def browse_folder(self):
        folder = filedialog.askdirectory()
        if folder:
            self.path_var.set(folder)

    def start_scan(self):

        path = self.path_var.get()

        if not os.path.exists(path):
            messagebox.showerror("Error", "Invalid folder path")
            return

        self.tree.delete(*self.tree.get_children())
        self.results.clear()

        self.progress.start()

        threading.Thread(
            target=self.scan_folder,
            args=(path, self.depth_var.get()),
            daemon=True
        ).start()

    def get_folder_size(self, folder):

        total_size = 0
        file_count = 0
        subfolder_count = 0

        try:
            for entry in os.scandir(folder):

                if entry.is_symlink():
                    continue

                if entry.is_file(follow_symlinks=False):
                    try:
                        total_size += entry.stat().st_size
                        file_count += 1
                    except:
                        pass

                elif entry.is_dir(follow_symlinks=False):
                    subfolder_count += 1

                    size, files, subs = self.get_folder_size(entry.path)

                    total_size += size
                    file_count += files
                    subfolder_count += subs

        except PermissionError:
            pass

        return total_size, file_count, subfolder_count

    def scan_folder(self, path, max_depth):

        self.status_var.set("Scanning...")

        for root_dir, dirs, files in os.walk(path):

            rel_path = os.path.relpath(root_dir, path)

            level = 0 if rel_path == "." else rel_path.count(os.sep) + 1

            if level > max_depth:
                dirs[:] = []
                continue

            size, file_count, subfolder_count = self.get_folder_size(root_dir)

            result = {
                "Folder Name": os.path.basename(root_dir),
                "Path": root_dir,
                "Size": self.format_size(size),
                "RawSize": size,
                "Files": file_count,
                "Subfolders": subfolder_count,
                "Level": level
            }

            self.results.append(result)

        self.results.sort(key=lambda x: x["RawSize"], reverse=True)

        self.root.after(0, self.update_tree)

    def update_tree(self):

        for item in self.results:

            self.tree.insert(
                "",
                "end",
                values=(
                    item["Folder Name"],
                    item["Path"],
                    item["Size"],
                    item["Files"],
                    item["Subfolders"],
                    item["Level"]
                )
            )

        self.progress.stop()

        self.status_var.set(
            f"Completed. {len(self.results)} folders scanned."
        )

    def format_size(self, size):

        for unit in ['B', 'KB', 'MB', 'GB', 'TB']:

            if size < 1024:
                return f"{size:.2f} {unit}"

            size /= 1024

        return f"{size:.2f} PB"

    def export_csv(self):

        if not self.results:
            return

        file_path = filedialog.asksaveasfilename(
            defaultextension=".csv",
            filetypes=[("CSV Files", "*.csv")]
        )

        if not file_path:
            return

        with open(file_path, "w", newline="", encoding="utf-8") as f:

            writer = csv.writer(f)

            writer.writerow([
                "Folder Name",
                "Path",
                "Size",
                "Files",
                "Subfolders",
                "Level"
            ])

            for item in self.results:
                writer.writerow([
                    item["Folder Name"],
                    item["Path"],
                    item["Size"],
                    item["Files"],
                    item["Subfolders"],
                    item["Level"]
                ])

        messagebox.showinfo("Success", "CSV Exported")

    def export_excel(self):

        if pd is None:
            messagebox.showerror(
                "Missing Dependency",
                "Install pandas and openpyxl"
            )
            return

        if not self.results:
            return

        file_path = filedialog.asksaveasfilename(
            defaultextension=".xlsx",
            filetypes=[("Excel Files", "*.xlsx")]
        )

        if not file_path:
            return

        df = pd.DataFrame(self.results)

        df.to_excel(file_path, index=False)

        messagebox.showinfo("Success", "Excel Exported")


if __name__ == "__main__":

    root = tk.Tk()

    app = FolderSizeAnalyzer(root)

    root.mainloop()
