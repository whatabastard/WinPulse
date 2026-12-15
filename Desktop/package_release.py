"""Package only the distribution allowlist, excluding local session data."""
from pathlib import Path
import hashlib
import zipfile

root = Path(__file__).resolve().parent.parent
version = "7.13.1"
files = [root / name for name in (
    "WinPulse.exe", "winpulse.bat", "README.txt", "README.md", "CHANGELOG.md",
    "LICENSE", "AUDIT.py", "build_help.py", "index.html")]
extensions = {"Desktop": {".cs", ".xaml", ".manifest", ".ps1", ".py"},
              "Main": {".json", ".html", ".txt", ".ps1", ".css"},
              "lib": {".cmd", ".ps1"}, "Tests": {".py", ".md"},
              "website": {".html", ".css", ".js", ".png"}}
for folder in extensions:
    files.extend(p for p in (root / folder).rglob("*") if p.is_file()
                 and "__pycache__" not in p.parts and p.suffix in extensions[folder]
                 and not p.name.endswith(".tmp"))
for path in files:
    if not path.is_file():
        raise SystemExit("Missing release file: " + str(path))
output = root / "releases"
output.mkdir(exist_ok=True)
archive = output / ("WinPulse-" + version + "-win-x64.zip")
with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as bundle:
    for path in sorted(set(files)):
        bundle.write(path, "WinPulse-" + version + "/" + path.relative_to(root).as_posix())
with zipfile.ZipFile(archive) as bundle:
    broken = bundle.testzip()
    if broken:
        raise SystemExit("Corrupt archive entry: " + broken)
digest = hashlib.sha256(archive.read_bytes()).hexdigest()
checksum = output / (archive.name + ".sha256")
checksum.write_text(digest + "  " + archive.name + "\n", encoding="ascii")
print(str(archive))
print("SHA256 " + digest)
