"""
SOURCE CODE EXTRACTOR  (v2)

GUI:   python source_extractor.py
CLI:   python source_extractor.py <project_folder> <output_folder> [options]
       python source_extractor.py --help

Features
  * Preview screen: tick/untick folders before the ZIP is created
  * Progress bar + Cancel button
  * Optional .gitignore support (root and nested .gitignore files)
  * Secret scan: warn or redact passwords / keys / tokens / connection strings
  * source_extractor_settings.json: editable extension/folder lists, remembers choices
  * Optional single combined .txt file of all sources
  * _REPORT.txt inside the ZIP (skipped files with reasons, secret findings, counts)
  * "Open output folder" button, command-line mode, Build_EXE.bat for a standalone .exe
"""

import argparse
import datetime
import json
import os
import posixpath
import queue
import re
import subprocess
import sys
import threading
import zipfile
from collections import Counter, defaultdict

try:
    import tkinter as tk
    from tkinter import ttk, filedialog, messagebox, scrolledtext
except Exception:           # headless machine / CLI-only use
    tk = None


# ==========================================
# CONFIGURATION
# ==========================================

SOURCE_EXTENSIONS = {
    # Web front-end
    ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx", ".vue", ".svelte", ".coffee",
    ".html", ".htm", ".css", ".scss", ".sass", ".less", ".styl",
    # ASP.NET / Razor / .NET
    ".cshtml", ".vbhtml", ".razor", ".aspx", ".ascx", ".master", ".asax",
    ".ashx", ".asmx", ".svc", ".cs", ".vb", ".fs", ".xaml", ".resx",
    ".csproj", ".vbproj", ".fsproj", ".sln", ".props", ".targets", ".edmx",
    ".rdlc", ".nuspec",
    # Other languages
    ".py", ".java", ".kt", ".kts", ".scala", ".groovy", ".gradle",
    ".c", ".h", ".cpp", ".hpp", ".cc", ".php", ".go", ".rs", ".swift",
    ".rb", ".pl", ".lua", ".r", ".dart", ".proto", ".graphql", ".tf",
    # Data / schema / docs
    ".sql", ".json", ".xml", ".xsd", ".xsl", ".xslt", ".wsdl",
    ".yaml", ".yml", ".md", ".txt",
    # Scripts
    ".ps1", ".psm1", ".bat", ".cmd", ".sh",
}

# May contain connection strings / passwords (GUI checkbox)
CONFIG_EXTENSIONS = {".config", ".ini", ".cfg", ".toml", ".properties"}

INCLUDE_FILENAMES = {
    "dockerfile", "makefile", ".gitignore", ".gitattributes",
    ".editorconfig", ".dockerignore",
}

ALWAYS_IGNORE_FOLDERS = {
    "node_modules", ".git", ".svn", "__pycache__", ".idea", ".vscode",
    ".vs", "bin", "obj", "venv", ".venv", ".next", ".gradle",
}
BUILD_OUTPUT_FOLDERS = {"dist", "build", "target", "packages"}

# Used by the "Untick vendor-like folders" button in the preview
VENDOR_FOLDER_NAMES = {
    "external", "vendor", "vendors", "lib", "libs", "third_party",
    "thirdparty", "3rdparty", "bower_components", "plugins",
}

GENERATED_SUFFIXES = (".min.js", ".min.css", ".map", ".designer.cs", ".g.cs", ".g.i.cs")
ALWAYS_IGNORE_FILES = {"package-lock.json", "composer.lock"}

SECRET_SCAN_MAX_BYTES = 2 * 1024 * 1024
REDACT = "***REDACTED***"

APP_NAME = "Source Code Extractor"


def app_dir():
    if getattr(sys, "frozen", False):
        return os.path.dirname(sys.executable)
    return os.path.dirname(os.path.abspath(__file__))


SETTINGS_PATH = os.path.join(app_dir(), "source_extractor_settings.json")

DEFAULT_SETTINGS = {
    "_help": ("Edit the lists below, save, then restart/rescan. Extensions need a leading dot. "
              "Folder and file names are matched case-insensitively."),
    "last_source": "",
    "last_output": "",
    "options": {
        "include_generated": True,
        "include_config": True,
        "skip_build_folders": True,
        "all_text": False,
        "use_gitignore": False,
        "secrets": "redact",          # redact | warn | off
        "combined": False,
    },
    "extra_extensions": [],           # e.g. [".aspx.cs", ".tpl"]
    "extra_ignore_folders": [],       # e.g. ["Scripts/External"] is NOT supported; use plain names: ["external"]
    "extra_ignore_files": [],         # e.g. ["jquery-3.0.0.min.js"]
    "max_file_mb": 10,
}


def _norm_ext(e):
    e = str(e).strip().lower()
    if not e:
        return ""
    return e if e.startswith(".") else "." + e


def load_settings():
    cfg = json.loads(json.dumps(DEFAULT_SETTINGS))
    try:
        with open(SETTINGS_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
        for k, v in data.items():
            if k == "options" and isinstance(v, dict):
                for kk, vv in v.items():
                    if kk in cfg["options"]:
                        cfg["options"][kk] = vv
            elif k in cfg:
                cfg[k] = v
    except Exception:
        pass            # missing / corrupt file -> defaults

    cfg["extra_extensions"] = [x for x in (_norm_ext(e) for e in cfg["extra_extensions"]) if x]
    cfg["extra_ignore_folders"] = [str(x).strip().lower() for x in cfg["extra_ignore_folders"] if str(x).strip()]
    cfg["extra_ignore_files"] = [str(x).strip().lower() for x in cfg["extra_ignore_files"] if str(x).strip()]
    try:
        cfg["max_file_mb"] = float(cfg["max_file_mb"])
    except (TypeError, ValueError):
        cfg["max_file_mb"] = 10.0
    if cfg["options"].get("secrets") not in ("redact", "warn", "off"):
        cfg["options"]["secrets"] = "redact"
    return cfg


def save_settings(cfg):
    try:
        with open(SETTINGS_PATH, "w", encoding="utf-8") as f:
            json.dump(cfg, f, indent=2)
    except OSError:
        pass


# ==========================================
# HELPERS
# ==========================================

class Cancelled(Exception):
    pass


def human_size(n):
    n = float(n)
    for unit in ("B", "KB", "MB", "GB"):
        if n < 1024 or unit == "GB":
            return f"{n:.0f} {unit}" if unit == "B" else f"{n:.1f} {unit}"
        n /= 1024


def project_name_of(source):
    name = os.path.basename(os.path.normpath(source))
    if not name:        # e.g. "D:\"
        name = os.path.splitdrive(source)[0].replace(":", "") or "Project"
    return name


def same_folder(a, b):
    return (os.path.normcase(os.path.realpath(a)) ==
            os.path.normcase(os.path.realpath(b)))


def open_path(path):
    try:
        if sys.platform.startswith("win"):
            os.startfile(path)                                  # noqa
        elif sys.platform == "darwin":
            subprocess.Popen(["open", path])
        else:
            subprocess.Popen(["xdg-open", path])
    except Exception:
        pass


def is_text_file(path):
    try:
        with open(path, "rb") as f:
            chunk = f.read(8192)
    except OSError:
        return False
    if chunk.startswith((b"\xff\xfe", b"\xfe\xff")):
        return True
    return b"\0" not in chunk


def read_text(path):
    """Returns (text, encoding) - encoding can be used to write the text back."""
    with open(path, "rb") as f:
        data = f.read()
    if data.startswith(b"\xef\xbb\xbf"):
        return data[3:].decode("utf-8", "replace"), "utf-8-sig"
    if data.startswith((b"\xff\xfe", b"\xfe\xff")):
        return data.decode("utf-16", "replace"), "utf-16"
    try:
        return data.decode("utf-8"), "utf-8"
    except UnicodeDecodeError:
        return data.decode("cp1252", "replace"), "cp1252"


# ==========================================
# .gitignore SUPPORT
# ==========================================

def _glob_to_regex(pat):
    i, n, out = 0, len(pat), []
    while i < n:
        c = pat[i]
        if c == "*":
            if pat[i:i + 3] == "**/":
                out.append("(?:.*/)?")
                i += 3
            elif pat[i:i + 2] == "**":
                out.append(".*")
                i += 2
            else:
                out.append("[^/]*")
                i += 1
        elif c == "?":
            out.append("[^/]")
            i += 1
        elif c == "[":
            j = pat.find("]", i + 2)
            if j == -1:
                out.append(re.escape(c))
                i += 1
            else:
                cls = pat[i + 1:j]
                if cls.startswith("!"):
                    cls = "^" + cls[1:]
                out.append("[" + cls.replace("\\", "\\\\") + "]")
                i = j + 1
        elif c == "\\" and i + 1 < n:
            out.append(re.escape(pat[i + 1]))
            i += 2
        else:
            out.append(re.escape(c))
            i += 1
    return "".join(out)


class _RuleSet:
    def __init__(self, lines):
        self.rules = []
        for raw in lines:
            line = raw.rstrip("\r\n").rstrip()
            if not line or line.startswith("#"):
                continue
            neg = False
            if line.startswith("!"):
                neg, line = True, line[1:]
            elif line.startswith(("\\!", "\\#")):
                line = line[1:]
            dir_only = line.endswith("/")
            line = line.rstrip("/")
            if not line:
                continue
            anchored = "/" in line
            line = line.lstrip("/")
            body = _glob_to_regex(line)
            rx = ("^" + body + "$") if anchored else ("^(?:.*/)?" + body + "$")
            try:
                self.rules.append((re.compile(rx), neg, dir_only))
            except re.error:
                continue

    def match(self, rel, is_dir):
        result = None
        for rx, neg, dir_only in self.rules:
            if dir_only and not is_dir:
                continue
            if rx.match(rel):
                result = not neg
        return result


class GitIgnore:
    """Handles the .gitignore in the project root and in nested folders."""

    def __init__(self, root):
        self.root = root
        self.sets = {}

    def load_dir(self, rel_dir):
        path = os.path.join(self.root, rel_dir.replace("/", os.sep), ".gitignore")
        if os.path.isfile(path):
            try:
                with open(path, "r", encoding="utf-8", errors="replace") as f:
                    self.sets[rel_dir] = _RuleSet(f.readlines())
            except OSError:
                pass

    def is_ignored(self, rel_path, is_dir):
        dirs, acc = [""], ""
        for part in rel_path.split("/")[:-1]:
            acc = acc + "/" + part if acc else part
            dirs.append(acc)
        result = False
        for d in dirs:
            rs = self.sets.get(d)
            if not rs:
                continue
            sub = rel_path if d == "" else rel_path[len(d) + 1:]
            m = rs.match(sub, is_dir)
            if m is not None:
                result = m
        return result


# ==========================================
# SECRET DETECTION / REDACTION
# ==========================================

_KEYS = (r"(?:password|passwd|pwd|secret|client_?secret|api_?key|access_?key|"
         r"auth_?token|private_?key|account_?key|shared_?access_?key)")

RE_QUICK = re.compile(r"(?i)pass|pwd|secret|key|token|PRIVATE KEY|AKIA|xox|AIza")
RE_PRIVKEY = re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----.*?-----END [A-Z ]*PRIVATE KEY-----", re.S)
RE_TOKENS = re.compile(r"\b(?:AKIA[0-9A-Z]{16}|gh[pousr]_[A-Za-z0-9]{36,}|"
                       r"xox[baprs]-[A-Za-z0-9-]{10,}|AIza[0-9A-Za-z_\-]{35})\b")
RE_QUOTED = re.compile(
    r"""(["']?[\w.\-]*""" + _KEYS + r"""[\w.\-]*["']?\s*[:=]\s*)(["'])([^"'\r\n]{3,}?)(["'])""",
    re.I)
RE_CONN_HINT = re.compile(r"(?i)\b(?:server|data source|host|user id|uid|initial catalog|database|provider)\s*=")
RE_CONN_PWD = re.compile(r"(?i)\b((?:password|pwd)\s*=\s*)([^;\"'\r\n]+)")

_PLACEHOLDERS = {"password", "your_password", "yourpassword", "changeme", "xxxx", "****"}


def redact_text(text):
    """Returns (redacted_text, Counter of finding types). Values are never stored."""
    found = Counter()
    if not RE_QUICK.search(text):
        return text, found

    def sub_priv(_m):
        found["private key"] += 1
        return "-----REDACTED PRIVATE KEY-----"

    def sub_tok(_m):
        found["API token"] += 1
        return REDACT

    def sub_quoted(m):
        val = m.group(3)
        if (val.startswith(("@", "$", "{", "%", "<")) or "(" in val
                or val == REDACT or val.lower() in _PLACEHOLDERS):
            return m.group(0)
        found["credential in quotes"] += 1
        return m.group(1) + m.group(2) + REDACT + m.group(4)

    def sub_conn(m):
        val = m.group(2).strip()
        if val == REDACT or val.startswith(("@", "{", "%", "$")):
            return m.group(0)
        found["password in connection string"] += 1
        return m.group(1) + REDACT

    text = RE_PRIVKEY.sub(sub_priv, text)
    text = RE_TOKENS.sub(sub_tok, text)
    text = RE_QUOTED.sub(sub_quoted, text)

    if RE_CONN_HINT.search(text):
        lines = text.splitlines(keepends=True)
        for i, line in enumerate(lines):
            if RE_CONN_HINT.search(line):
                lines[i] = RE_CONN_PWD.sub(sub_conn, line)
        text = "".join(lines)
    return text, found


# ==========================================
# SCAN
# ==========================================

def scan_project(source, opts, cfg, progress=None, cancel=None):
    """Walks the project and returns the list of files that WOULD be packaged."""
    extensions = set(SOURCE_EXTENSIONS) | set(cfg["extra_extensions"])
    if opts["include_config"]:
        extensions |= CONFIG_EXTENSIONS

    ignore_folders = set(ALWAYS_IGNORE_FOLDERS) | set(cfg["extra_ignore_folders"])
    if opts["skip_build_folders"]:
        ignore_folders |= BUILD_OUTPUT_FOLDERS
    ignore_files = set(ALWAYS_IGNORE_FILES) | set(cfg["extra_ignore_files"])

    max_bytes = int(cfg["max_file_mb"] * 1024 * 1024)
    gi = GitIgnore(source) if opts["use_gitignore"] else None
    scan_secrets = opts["secrets"] != "off"

    candidates, skipped, stats = [], [], Counter()

    for root, dirs, files in os.walk(source):
        if cancel and cancel.is_set():
            raise Cancelled()

        rel_root = os.path.relpath(root, source).replace(os.sep, "/")
        rel_root = "" if rel_root == "." else rel_root
        if gi:
            gi.load_dir(rel_root)

        kept = []
        for d in dirs:
            if d.lower() in ignore_folders or d.upper().endswith("_SOURCE"):
                continue
            if gi and gi.is_ignored(posixpath.join(rel_root, d), True):
                stats["gitignored_folders"] += 1
                continue
            kept.append(d)
        dirs[:] = kept

        for name in files:
            lower = name.lower()
            ext = os.path.splitext(lower)[1]
            full = os.path.join(root, name)

            if lower in ignore_files:
                continue
            if not opts["include_generated"] and lower.endswith(GENERATED_SUFFIXES):
                continue

            wanted = ext in extensions or lower in INCLUDE_FILENAMES
            if not wanted and opts["all_text"] and ext not in (".zip", ".tmp"):
                wanted = is_text_file(full)
            if not wanted:
                continue

            rel = posixpath.join(rel_root, name)
            if gi and gi.is_ignored(rel, False):
                stats["gitignored_files"] += 1
                continue

            try:
                size = os.path.getsize(full)
            except OSError as e:
                skipped.append((rel, f"cannot read: {e}"))
                continue
            if size > max_bytes:
                skipped.append((rel, f"larger than {cfg['max_file_mb']:g} MB ({human_size(size)})"))
                continue

            cand = {"rel": rel, "full": full, "size": size,
                    "ext": ext if ext else lower, "secrets": {}}

            if scan_secrets and size <= SECRET_SCAN_MAX_BYTES:
                try:
                    text, _enc = read_text(full)
                    _t, found = redact_text(text)
                    cand["secrets"] = dict(found)
                except OSError:
                    pass

            candidates.append(cand)
            if progress and len(candidates) % 100 == 0:
                progress(len(candidates))

    return {"candidates": candidates, "skipped": skipped, "stats": stats}


# ==========================================
# BUILD OUTPUT (ZIP + optional combined text)
# ==========================================

def build_report(project_name, source, opts, cfg, added, counts, skipped, stats,
                 secrets_found, excluded_files):
    L = []
    L.append(f"{APP_NAME} - REPORT")
    L.append("=" * 70)
    L.append(f"Project        : {project_name}")
    L.append(f"Source folder  : {source}")
    L.append(f"Created        : {datetime.datetime.now():%Y-%m-%d %H:%M:%S}")
    L.append(f"Files included : {added}")
    L.append("")
    L.append("Options")
    for k, v in opts.items():
        L.append(f"  {k}: {v}")
    L.append(f"  max_file_mb: {cfg['max_file_mb']:g}")
    L.append("")
    L.append("Files by type")
    for k, v in counts.most_common():
        L.append(f"  {k}: {v}")
    L.append("")
    L.append(f"Excluded by you in the preview : {excluded_files} file(s)")
    L.append(f"Ignored via .gitignore         : {stats.get('gitignored_files', 0)} file(s), "
             f"{stats.get('gitignored_folders', 0)} folder(s)")
    L.append("")
    L.append(f"Skipped files ({len(skipped)})")
    for rel, reason in skipped:
        L.append(f"  {rel}  --  {reason}")
    if not skipped:
        L.append("  (none)")
    L.append("")
    mode = opts["secrets"]
    L.append(f"Secret scan mode: {mode}")
    if mode != "off":
        if secrets_found:
            verb = "REDACTED in the ZIP" if mode == "redact" else "NOT redacted (warn-only mode)"
            L.append(f"Possible secrets found in {len(secrets_found)} file(s) - {verb}:")
            for rel, kinds in secrets_found:
                L.append(f"  {rel}  --  " + ", ".join(f"{k} x{v}" for k, v in kinds.items()))
        else:
            L.append("No obvious secrets found.")
        L.append("(Pattern-based scan: it can miss things. Review before sharing.)")
    return "\n".join(L) + "\n"


def build_outputs(source, output, candidates, opts, cfg, skipped, stats,
                  excluded_files=0, progress=None, cancel=None):
    project_name = project_name_of(source)
    stamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    root_in_zip = project_name + "_SOURCE"

    zip_path = os.path.abspath(os.path.join(output, f"{root_in_zip}_{stamp}.zip"))
    tmp_zip = zip_path + ".tmp"
    comb_path = (os.path.abspath(os.path.join(output, f"{project_name}_COMBINED_{stamp}.txt"))
                 if opts["combined"] else None)
    tmp_comb = comb_path + ".tmp" if comb_path else None

    redact = opts["secrets"] == "redact"
    skipped = list(skipped)
    counts, secrets_found = Counter(), []
    added, total = 0, len(candidates)
    zipf = comb = None

    def cleanup():
        for p in (tmp_zip, tmp_comb):
            if p and os.path.exists(p):
                try:
                    os.remove(p)
                except OSError:
                    pass

    try:
        zipf = zipfile.ZipFile(tmp_zip, "w", zipfile.ZIP_DEFLATED, strict_timestamps=False)
        if tmp_comb:
            comb = open(tmp_comb, "w", encoding="utf-8", newline="")
            comb.write(f"PROJECT : {project_name}\nSOURCE  : {source}\n"
                       f"CREATED : {datetime.datetime.now():%Y-%m-%d %H:%M:%S}\n"
                       f"FILES   : {total}\n\nFILE LIST\n")
            for c in candidates:
                comb.write(f"  {c['rel']}\n")

        for i, c in enumerate(candidates, 1):
            if cancel and cancel.is_set():
                raise Cancelled()
            arc = root_in_zip + "/" + c["rel"]
            try:
                text = enc = None
                has_secret = bool(c["secrets"])
                if comb or (has_secret and redact):
                    text, enc = read_text(c["full"])
                    if has_secret and redact:
                        text, _ = redact_text(text)

                if has_secret:
                    secrets_found.append((c["rel"], c["secrets"]))

                if has_secret and redact:
                    zi = zipfile.ZipInfo.from_file(c["full"], arc, strict_timestamps=False)
                    zi.compress_type = zipfile.ZIP_DEFLATED
                    zipf.writestr(zi, text.encode(enc, "replace"))
                else:
                    zipf.write(c["full"], arc)

                if comb:
                    comb.write(f"\n{'=' * 80}\nFILE: {c['rel']}\n{'=' * 80}\n{text}\n")

                added += 1
                counts[c["ext"]] += 1
            except (OSError, ValueError) as e:
                skipped.append((c["rel"], str(e)))

            if progress and (i % 10 == 0 or i == total):
                progress(i, total)

        if added == 0:
            zipf.close()
            zipf = None
            cleanup()
            return {"zip_path": None, "added": 0, "skipped": skipped}

        report = build_report(project_name, source, opts, cfg, added, counts, skipped,
                              stats, secrets_found, excluded_files)
        zipf.writestr(root_in_zip + "/_REPORT.txt", report)
        zipf.close()
        zipf = None
        if comb:
            comb.close()
            comb = None

        os.replace(tmp_zip, zip_path)
        if tmp_comb:
            os.replace(tmp_comb, comb_path)

        return {"zip_path": zip_path, "combined_path": comb_path, "added": added,
                "counts": counts, "skipped": skipped, "secrets": secrets_found,
                "redacted": redact, "output": output}

    except BaseException:
        try:
            if zipf:
                zipf.close()
            if comb:
                comb.close()
        finally:
            cleanup()
        raise


# ==========================================
# COMMAND-LINE MODE
# ==========================================

def cli_main(argv):
    ap = argparse.ArgumentParser(
        prog="source_extractor.py",
        description="Package the source code of a project into a ZIP (no arguments = GUI).")
    ap.add_argument("source", help="project folder")
    ap.add_argument("output", help="output folder (must differ from the project folder)")
    ap.add_argument("--no-generated", action="store_true", help="skip *.min.js, *.designer.cs ...")
    ap.add_argument("--no-config", action="store_true", help="skip web.config, .ini ...")
    ap.add_argument("--keep-build", action="store_true", help="do NOT skip dist/build/target/packages")
    ap.add_argument("--all-text", action="store_true", help="include every other text file")
    ap.add_argument("--gitignore", action="store_true", help="respect .gitignore files")
    ap.add_argument("--secrets", choices=["redact", "warn", "off"], default=None)
    ap.add_argument("--combined", action="store_true", help="also write one combined .txt file")
    ap.add_argument("--exclude", action="append", default=[], metavar="REL_FOLDER",
                    help="folder (relative to project) to leave out; repeatable")
    a = ap.parse_args(argv)

    source, output = os.path.abspath(a.source), os.path.abspath(a.output)
    if not os.path.isdir(source):
        print(f"ERROR: project folder not found: {source}")
        return 2
    if not os.path.isdir(output):
        try:
            os.makedirs(output)
        except OSError as e:
            print(f"ERROR: cannot create output folder: {e}")
            return 2
    if same_folder(source, output):
        print("ERROR: Source and Output folders cannot be the same.")
        return 2

    cfg = load_settings()
    opts = dict(cfg["options"])
    if a.no_generated:
        opts["include_generated"] = False
    if a.no_config:
        opts["include_config"] = False
    if a.keep_build:
        opts["skip_build_folders"] = False
    if a.all_text:
        opts["all_text"] = True
    if a.gitignore:
        opts["use_gitignore"] = True
    if a.secrets:
        opts["secrets"] = a.secrets
    if a.combined:
        opts["combined"] = True

    print("Scanning...")
    scan = scan_project(source, opts, cfg, progress=lambda n: print(f"  {n} files..."))
    cands = scan["candidates"]

    excl = [e.strip().strip("/\\").replace("\\", "/").lower() for e in a.exclude if e.strip()]
    if excl:
        keep = [c for c in cands
                if not any(c["rel"].lower().startswith(e + "/") for e in excl)]
        excluded = len(cands) - len(keep)
        cands = keep
    else:
        excluded = 0

    res = build_outputs(source, output, cands, opts, cfg, scan["skipped"], scan["stats"],
                        excluded_files=excluded,
                        progress=lambda i, t: print(f"  zipping {i}/{t}") if i == t else None)
    if not res["zip_path"]:
        print("No matching source files were found.")
        return 1

    print(f"\nFiles: {res['added']}   Skipped: {len(res['skipped'])}")
    print("By type: " + ", ".join(f"{k}: {v}" for k, v in res["counts"].most_common(10)))
    if res["secrets"]:
        verb = "redacted" if res["redacted"] else "NOT redacted"
        print(f"Possible secrets in {len(res['secrets'])} file(s) ({verb}) - see _REPORT.txt")
    print(f"ZIP: {res['zip_path']}")
    if res.get("combined_path"):
        print(f"TXT: {res['combined_path']}")
    return 0


# ==========================================
# GUI
# ==========================================

class PreviewDialog:
    """Folder tree with tick boxes + live summary. Calls on_confirm(included, excluded_count)."""

    def __init__(self, parent, scan, opts, on_confirm, on_cancel):
        self.cands = scan["candidates"]
        self.scan = scan
        self.opts = opts
        self.on_confirm = on_confirm
        self.on_cancel = on_cancel

        self.by_folder = defaultdict(list)
        for c in self.cands:
            self.by_folder[posixpath.dirname(c["rel"])].append(c)

        self.folders = {""}
        for f in self.by_folder:
            p = f
            while p:
                self.folders.add(p)
                p = posixpath.dirname(p)
        self.checked = {f: True for f in self.folders}

        self.tot_files, self.tot_size = Counter(), Counter()
        for f, lst in self.by_folder.items():
            sz, p = sum(c["size"] for c in lst), f
            while True:
                self.tot_files[p] += len(lst)
                self.tot_size[p] += sz
                if not p:
                    break
                p = posixpath.dirname(p)

        top = self.top = tk.Toplevel(parent)
        top.title("Preview - choose what to include")
        top.geometry("940x600")
        top.transient(parent)
        top.protocol("WM_DELETE_WINDOW", self.cancel)

        ttk.Label(top, text="Click a folder to tick / untick it (includes its sub-folders). "
                            "Then press 'Create ZIP'.", padding=(10, 8)).pack(anchor="w")

        body = ttk.Frame(top)
        body.pack(fill="both", expand=True, padx=10)
        body.columnconfigure(0, weight=3)
        body.columnconfigure(1, weight=2)
        body.rowconfigure(0, weight=1)

        left = ttk.Frame(body)
        left.grid(row=0, column=0, sticky="nsew")
        self.tree = ttk.Treeview(left, columns=("files", "size"), selectmode="browse")
        self.tree.heading("#0", text="Folder")
        self.tree.heading("files", text="Files")
        self.tree.heading("size", text="Size")
        self.tree.column("#0", width=330)
        self.tree.column("files", width=60, anchor="e")
        self.tree.column("size", width=80, anchor="e")
        sb = ttk.Scrollbar(left, orient="vertical", command=self.tree.yview)
        self.tree.configure(yscrollcommand=sb.set)
        self.tree.pack(side="left", fill="both", expand=True)
        sb.pack(side="right", fill="y")

        self.iid_of, self.folder_of = {}, {}
        for f in sorted(self.folders, key=str.lower):
            iid = "root" if f == "" else "d:" + f
            self.iid_of[f] = iid
            self.folder_of[iid] = f
            parent_iid = "" if f == "" else self.iid_of[posixpath.dirname(f)]
            self.tree.insert(parent_iid, "end", iid=iid, text="",
                             values=(self.tot_files[f], human_size(self.tot_size[f])),
                             open=(f.count("/") < 1))
        self.refresh_labels()
        self.tree.bind("<Button-1>", self.on_click)

        right = ttk.Frame(body)
        right.grid(row=0, column=1, sticky="nsew", padx=(10, 0))
        self.summary = scrolledtext.ScrolledText(right, width=40, wrap="word", state="disabled")
        self.summary.pack(fill="both", expand=True)

        bar = ttk.Frame(top, padding=10)
        bar.pack(fill="x")
        ttk.Button(bar, text="Select all", command=lambda: self.set_all(True)).pack(side="left")
        ttk.Button(bar, text="Select none", command=lambda: self.set_all(False)).pack(side="left", padx=4)
        ttk.Button(bar, text="Untick vendor-like folders",
                   command=self.untick_vendor).pack(side="left")
        ttk.Button(bar, text="Cancel", command=self.cancel).pack(side="right")
        ttk.Button(bar, text="Create ZIP", command=self.confirm).pack(side="right", padx=6)

        self.update_summary()
        try:
            top.wait_visibility()
            top.grab_set()
        except Exception:
            pass

    # ---- tree helpers ----
    def label(self, f):
        name = "(project root)" if f == "" else posixpath.basename(f)
        return ("\u2611 " if self.checked[f] else "\u2610 ") + name

    def refresh_labels(self):
        for f, iid in self.iid_of.items():
            self.tree.item(iid, text=self.label(f))

    def descendants(self, f):
        if f == "":
            return list(self.folders)
        pre = f + "/"
        return [x for x in self.folders if x == f or x.startswith(pre)]

    def on_click(self, event):
        try:
            if self.tree.identify_region(event.x, event.y) != "tree":
                return
            if "indicator" in self.tree.identify_element(event.x, event.y):
                return
        except Exception:
            pass
        iid = self.tree.identify_row(event.y)
        if iid:
            f = self.folder_of[iid]
            new = not self.checked[f]
            for d in self.descendants(f):
                self.checked[d] = new
            self.refresh_labels()
            self.update_summary()

    def set_all(self, value):
        for f in self.folders:
            self.checked[f] = value
        self.refresh_labels()
        self.update_summary()

    def untick_vendor(self):
        for f in list(self.folders):
            if f and posixpath.basename(f).lower() in VENDOR_FOLDER_NAMES:
                for d in self.descendants(f):
                    self.checked[d] = False
        self.refresh_labels()
        self.update_summary()

    def included(self):
        return [c for c in self.cands if self.checked[posixpath.dirname(c["rel"])]]

    def update_summary(self):
        inc = self.included()
        counts = Counter(c["ext"] for c in inc)
        L = [f"Files selected: {len(inc)} of {len(self.cands)}",
             f"Total size: {human_size(sum(c['size'] for c in inc))}", "", "By type:"]
        L += [f"  {k}: {v}" for k, v in counts.most_common(14)]
        st = self.scan["stats"]
        if st.get("gitignored_files") or st.get("gitignored_folders"):
            L += ["", f".gitignore skipped {st.get('gitignored_files', 0)} file(s), "
                      f"{st.get('gitignored_folders', 0)} folder(s)"]
        if self.scan["skipped"]:
            L += ["", f"Skipped (too large / unreadable): {len(self.scan['skipped'])}"]
        mode = self.opts["secrets"]
        L.append("")
        if mode == "off":
            L.append("Secret scan: off")
        else:
            sec = [c for c in inc if c["secrets"]]
            if sec:
                what = "will be REDACTED in the ZIP" if mode == "redact" else "NOT redacted (warn only)"
                L.append(f"Possible secrets in {len(sec)} file(s) - {what}:")
                L += [f"  {c['rel']}" for c in sec[:12]]
                if len(sec) > 12:
                    L.append(f"  ... and {len(sec) - 12} more")
            else:
                L.append("No obvious secrets found in selected files.")
        self.summary.config(state="normal")
        self.summary.delete("1.0", "end")
        self.summary.insert("1.0", "\n".join(L))
        self.summary.config(state="disabled")

    def confirm(self):
        inc = self.included()
        if not inc:
            messagebox.showwarning("Nothing selected", "Tick at least one folder.", parent=self.top)
            return
        excluded = len(self.cands) - len(inc)
        self.top.destroy()
        self.on_confirm(inc, excluded)

    def cancel(self):
        self.top.destroy()
        self.on_cancel()


class ResultsDialog:
    def __init__(self, parent, res):
        top = tk.Toplevel(parent)
        top.title("Done")
        top.geometry("640x460")
        top.transient(parent)

        top_counts = ", ".join(f"{k}: {v}" for k, v in res["counts"].most_common(10))
        L = ["Source extracted successfully!", "",
             f"Files: {res['added']}", f"By type: {top_counts}", "",
             f"ZIP:\n{res['zip_path']}"]
        if res.get("combined_path"):
            L += ["", f"Combined text file:\n{res['combined_path']}"]
        if res["secrets"]:
            verb = "were REDACTED in the ZIP" if res["redacted"] else "were NOT redacted"
            L += ["", f"Possible secrets in {len(res['secrets'])} file(s) {verb}. "
                      f"Details are in _REPORT.txt inside the ZIP."]
        if res["skipped"]:
            L += ["", f"Skipped {len(res['skipped'])} file(s) (full list in _REPORT.txt), e.g.:"]
            L += [f"  {r}  ({why})" for r, why in res["skipped"][:5]]

        box = scrolledtext.ScrolledText(top, wrap="word")
        box.pack(fill="both", expand=True, padx=10, pady=10)
        box.insert("1.0", "\n".join(L))
        box.config(state="disabled")

        bar = ttk.Frame(top, padding=(10, 0, 10, 10))
        bar.pack(fill="x")
        ttk.Button(bar, text="Open output folder",
                   command=lambda: open_path(res["output"])).pack(side="left")
        ttk.Button(bar, text="Close", command=top.destroy).pack(side="right")


class App:
    IDLE = "Choose the folders, then press 'Scan & Preview'"

    def __init__(self, root):
        self.root = root
        self.cfg = load_settings()
        self.q = queue.Queue()
        self.cancel = threading.Event()
        self.scan_source = self.scan_output = None
        self.opts = dict(self.cfg["options"])

        root.title(APP_NAME)
        root.geometry("660x560")
        root.minsize(620, 540)

        frm = ttk.Frame(root, padding=14)
        frm.pack(fill="both", expand=True)
        frm.columnconfigure(1, weight=1)

        ttk.Label(frm, text="Extract Source Code Files",
                  font=("Arial", 16, "bold")).grid(row=0, column=0, columnspan=3, pady=(0, 12))

        self.v_source = tk.StringVar(value=self.cfg.get("last_source", ""))
        self.v_output = tk.StringVar(value=self.cfg.get("last_output", ""))
        for r, (text, var) in enumerate((("Project folder:", self.v_source),
                                         ("Output folder:", self.v_output)), start=1):
            ttk.Label(frm, text=text).grid(row=r, column=0, sticky="w", pady=3)
            ttk.Entry(frm, textvariable=var).grid(row=r, column=1, sticky="ew", padx=6)
            ttk.Button(frm, text="Browse...",
                       command=lambda v=var, t=text: self.browse(v, t)).grid(row=r, column=2)

        o = self.cfg["options"]
        self.v_generated = tk.BooleanVar(value=o["include_generated"])
        self.v_config = tk.BooleanVar(value=o["include_config"])
        self.v_build = tk.BooleanVar(value=o["skip_build_folders"])
        self.v_alltext = tk.BooleanVar(value=o["all_text"])
        self.v_git = tk.BooleanVar(value=o["use_gitignore"])
        self.v_combined = tk.BooleanVar(value=o["combined"])
        self.v_secrets = tk.StringVar(value=o["secrets"])

        box = ttk.LabelFrame(frm, text=" Options ", padding=10)
        box.grid(row=3, column=0, columnspan=3, sticky="ew", pady=12)
        checks = [
            (self.v_generated, "Include minified / generated files (*.min.js, *.designer.cs)"),
            (self.v_config, "Include config files (web.config, .ini ...) - may contain passwords"),
            (self.v_build, "Skip build-output folders (dist, build, target, packages)"),
            (self.v_alltext, "Include ALL other text files (detected by content)"),
            (self.v_git, "Respect .gitignore files in the project"),
            (self.v_combined, "Also create one combined .txt file of all sources"),
        ]
        for var, text in checks:
            ttk.Checkbutton(box, text=text, variable=var).pack(anchor="w")

        sec = ttk.Frame(box)
        sec.pack(anchor="w", pady=(6, 0))
        ttk.Label(sec, text="Passwords / keys / tokens:").pack(side="left")
        for text, val in (("Redact in output", "redact"), ("Warn only", "warn"), ("Off", "off")):
            ttk.Radiobutton(sec, text=text, value=val, variable=self.v_secrets).pack(side="left", padx=6)

        btns = ttk.Frame(frm)
        btns.grid(row=4, column=0, columnspan=3, pady=4)
        self.btn_scan = tk.Button(btns, text="Scan && Preview", font=("Arial", 13),
                                  bg="green", fg="white", padx=18, pady=8, command=self.on_scan)
        self.btn_scan.pack(side="left", padx=6)
        self.btn_settings = ttk.Button(btns, text="Edit settings file", command=self.edit_settings)
        self.btn_settings.pack(side="left", padx=6)

        self.pb = ttk.Progressbar(frm, mode="determinate")
        self.pb.grid(row=5, column=0, columnspan=3, sticky="ew", pady=(16, 4))
        self.status = ttk.Label(frm, text=self.IDLE, wraplength=600)
        self.status.grid(row=6, column=0, columnspan=3, sticky="w")
        self.btn_cancel = ttk.Button(frm, text="Cancel", state="disabled", command=self.on_cancel)
        self.btn_cancel.grid(row=7, column=0, columnspan=3, pady=8)

        self.poll()

    # ---------- small UI helpers ----------
    def browse(self, var, title):
        d = filedialog.askdirectory(title="Select " + title.rstrip(":"),
                                    initialdir=var.get() or None)
        if d:
            var.set(os.path.abspath(d))

    def edit_settings(self):
        if not os.path.exists(SETTINGS_PATH):
            save_settings(self.cfg)
        open_path(SETTINGS_PATH)

    def collect_opts(self):
        return {
            "include_generated": self.v_generated.get(),
            "include_config": self.v_config.get(),
            "skip_build_folders": self.v_build.get(),
            "all_text": self.v_alltext.get(),
            "use_gitignore": self.v_git.get(),
            "secrets": self.v_secrets.get(),
            "combined": self.v_combined.get(),
        }

    def set_busy(self, busy):
        self.btn_scan.config(state="disabled" if busy else "normal")
        self.btn_settings.config(state="disabled" if busy else "normal")
        self.btn_cancel.config(state="normal" if busy else "disabled")

    def set_idle(self, text=None):
        self.pb.stop()
        self.pb.config(mode="determinate", value=0)
        self.set_busy(False)
        self.status.config(text=text or self.IDLE)

    # ---------- queue plumbing ----------
    def poll(self):
        try:
            while True:
                kind, *payload = self.q.get_nowait()
                getattr(self, "ev_" + kind)(*payload)
        except queue.Empty:
            pass
        self.root.after(80, self.poll)

    def ev_status(self, text):
        self.status.config(text=text)

    def ev_progress(self, value, maximum):
        self.pb.config(mode="determinate", maximum=max(maximum, 1), value=value)
        self.status.config(text=f"Packaging... {value} / {maximum} files")

    def ev_error(self, msg):
        self.set_idle()
        messagebox.showerror("Error", f"Operation failed:\n\n{msg}")

    def ev_cancelled(self):
        self.set_idle("Cancelled.")

    # ---------- flow: scan -> preview -> build ----------
    def on_scan(self):
        source = os.path.abspath(self.v_source.get().strip()) if self.v_source.get().strip() else ""
        output = os.path.abspath(self.v_output.get().strip()) if self.v_output.get().strip() else ""
        if not source or not os.path.isdir(source):
            messagebox.showwarning("Project folder", "Please choose a valid project folder.")
            return
        if not output:
            messagebox.showwarning("Output folder", "Please choose an output folder.")
            return
        if same_folder(source, output):
            messagebox.showwarning("Invalid Folder",
                                   "Source and Output folders cannot be the same.\n\n"
                                   "Please select a different Output folder.")
            return
        if not os.path.isdir(output):
            try:
                os.makedirs(output)
            except OSError as e:
                messagebox.showerror("Output folder", f"Cannot create output folder:\n{e}")
                return

        self.opts = self.collect_opts()
        self.cfg = load_settings()          # picks up manual edits of the settings file
        self.cfg["options"] = dict(self.opts)
        self.cfg["last_source"], self.cfg["last_output"] = source, output
        save_settings(self.cfg)

        self.scan_source, self.scan_output = source, output
        self.cancel = threading.Event()
        self.set_busy(True)
        self.pb.config(mode="indeterminate")
        self.pb.start(12)
        self.status.config(text="Scanning project...")
        threading.Thread(target=self.worker_scan, args=(source, dict(self.opts)), daemon=True).start()

    def worker_scan(self, source, opts):
        try:
            res = scan_project(source, opts, self.cfg,
                               progress=lambda n: self.q.put(("status", f"Scanning... {n} files matched")),
                               cancel=self.cancel)
            self.q.put(("scan_done", res))
        except Cancelled:
            self.q.put(("cancelled",))
        except Exception as e:
            self.q.put(("error", str(e)))

    def ev_scan_done(self, scan):
        self.set_idle("Preview open - choose folders and press 'Create ZIP'")
        if not scan["candidates"]:
            self.set_idle()
            messagebox.showwarning("Nothing found", "No matching source files were found.")
            return
        self._scan = scan
        PreviewDialog(self.root, scan, self.opts, self.start_build,
                      on_cancel=lambda: self.set_idle("Cancelled."))

    def start_build(self, included, excluded_count):
        self.cancel = threading.Event()
        self.set_busy(True)
        self.pb.config(mode="determinate", maximum=max(len(included), 1), value=0)
        self.status.config(text="Packaging...")
        threading.Thread(target=self.worker_build,
                         args=(included, excluded_count), daemon=True).start()

    def worker_build(self, included, excluded_count):
        try:
            res = build_outputs(
                self.scan_source, self.scan_output, included, self.opts, self.cfg,
                self._scan["skipped"], self._scan["stats"], excluded_files=excluded_count,
                progress=lambda i, t: self.q.put(("progress", i, t)), cancel=self.cancel)
            self.q.put(("build_done", res))
        except Cancelled:
            self.q.put(("cancelled",))
        except Exception as e:
            self.q.put(("error", str(e)))

    def ev_build_done(self, res):
        self.set_idle("Done.")
        if not res.get("zip_path"):
            messagebox.showwarning("Nothing found", "No files could be packaged.")
            return
        ResultsDialog(self.root, res)

    def on_cancel(self):
        self.cancel.set()
        self.status.config(text="Cancelling...")


def main():
    if len(sys.argv) > 1:
        sys.exit(cli_main(sys.argv[1:]))
    if tk is None:
        print("tkinter is not available. Use command-line mode:\n"
              "  python source_extractor.py <project_folder> <output_folder>")
        sys.exit(1)
    root = tk.Tk()
    App(root)
    root.mainloop()


if __name__ == "__main__":
    main()
