
import os
import threading
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
from pathlib import Path
from collections import defaultdict

THRESHOLD = 200
VALID_EXTENSIONS = {".log", ".txt"}

class LogCleanerApp:

    def __init__(self, root):
        self.root = root
        self.root.title("Advanced Log & Text File Cleaner")
        self.root.geometry("1250x750")

        self.folder_path = ""
        self.file_data = []

        self.create_ui()

    def create_ui(self):

        top_frame = ttk.Frame(self.root, padding=10)
        top_frame.pack(fill="x")

        ttk.Label(top_frame, text="Selected Folder:", font=("Arial", 10, "bold")).grid(row=0, column=0, sticky="w")

        self.path_var = tk.StringVar(value="No folder selected")

        self.path_entry = ttk.Entry(top_frame, textvariable=self.path_var, width=120)
        self.path_entry.grid(row=0, column=1, padx=5)

        ttk.Button(top_frame, text="Browse", command=self.select_folder).grid(row=0, column=2, padx=5)

        self.start_button = ttk.Button(top_frame, text="Start Scan", command=self.start_scan)
        self.start_button.grid(row=0, column=3, padx=5)

        self.select_all_var = tk.BooleanVar()

        ttk.Checkbutton(top_frame, text="Select All", variable=self.select_all_var, command=self.select_all).grid(row=0, column=4, padx=10)

        progress_frame = ttk.Frame(self.root, padding=10)
        progress_frame.pack(fill="x")

        self.progress = ttk.Progressbar(progress_frame, orient="horizontal", mode="indeterminate")
        self.progress.pack(fill="x")

        self.status_var = tk.StringVar(value="Ready")

        ttk.Label(progress_frame, textvariable=self.status_var, foreground="blue").pack(anchor="w", pady=5)

        columns = ("select", "file", "type", "size", "path")

        self.tree = ttk.Treeview(self.root, columns=columns, show="headings", height=25)

        self.tree.heading("select", text="Selected")
        self.tree.heading("file", text="File Name")
        self.tree.heading("type", text="Type")
        self.tree.heading("size", text="Size (MB)")
        self.tree.heading("path", text="Full Path")

        self.tree.column("select", width=80, anchor="center")
        self.tree.column("file", width=250)
        self.tree.column("type", width=80, anchor="center")
        self.tree.column("size", width=100, anchor="center")
        self.tree.column("path", width=700)

        self.tree.pack(fill="both", expand=True, padx=10, pady=10)

        self.tree.bind("<Double-1>", self.toggle_selection)

        bottom_frame = ttk.Frame(self.root, padding=10)
        bottom_frame.pack(fill="x")

        ttk.Button(bottom_frame, text="Delete Selected Files", command=self.delete_selected).pack(side="right", padx=5)

        ttk.Button(bottom_frame, text="Refresh View", command=self.refresh_tree).pack(side="right", padx=5)

    def select_folder(self):
        folder = filedialog.askdirectory()

        if folder:
            self.folder_path = folder
            self.path_var.set(folder)

    def start_scan(self):

        if not self.folder_path:
            messagebox.showwarning("Folder Required", "Please select a folder first.")
            return

        self.start_button.config(state="disabled")

        self.progress.start(10)
        self.status_var.set("Scanning files...")

        scan_thread = threading.Thread(target=self.scan_folder)
        scan_thread.daemon = True
        scan_thread.start()

    def scan_folder(self):

        grouped = defaultdict(list)

        try:

            for root, dirs, files in os.walk(self.folder_path):

                for file in files:

                    ext = Path(file).suffix.lower()

                    if ext in VALID_EXTENSIONS:

                        full_path = os.path.join(root, file)
                        grouped[ext].append(full_path)

            detected = []

            for ext, files in grouped.items():

                if len(files) >= THRESHOLD:
                    detected.extend(files)

            self.file_data.clear()

            for path in detected:

                try:
                    size_mb = round(os.path.getsize(path) / (1024 * 1024), 2)

                    self.file_data.append({
                        "selected": False,
                        "file": os.path.basename(path),
                        "type": Path(path).suffix,
                        "size": size_mb,
                        "path": path
                    })

                except:
                    pass

            self.root.after(0, self.scan_complete)

        except Exception as e:
            self.root.after(0, lambda: messagebox.showerror("Error", str(e)))

    def scan_complete(self):

        self.progress.stop()
        self.start_button.config(state="normal")

        self.refresh_tree()

        self.status_var.set(f"Scan Complete | {len(self.file_data)} files detected")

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
                    item["size"],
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

    def select_all(self):

        value = self.select_all_var.get()

        for item in self.file_data:
            item["selected"] = value

        self.refresh_tree()

    def delete_selected(self):

        selected = [x for x in self.file_data if x["selected"]]

        if not selected:
            messagebox.showinfo("No Selection", "Please select files first.")
            return

        confirm = messagebox.askyesno("Confirm Delete", f"Delete {len(selected)} selected files?")

        if not confirm:
            return

        deleted = 0

        for item in selected:

            try:
                os.remove(item["path"])
                deleted += 1

            except Exception as e:
                print(e)

        self.file_data = [x for x in self.file_data if not x["selected"]]

        self.refresh_tree()

        self.status_var.set(f"{deleted} files deleted successfully.")

if __name__ == "__main__":

    root = tk.Tk()

    app = LogCleanerApp(root)

    root.mainloop()
