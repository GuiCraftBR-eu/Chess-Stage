"""Build an unsigned Firefox package from the shared Chess Stage layout."""
from pathlib import Path
import json
import zipfile

root = Path(__file__).resolve().parent.parent
firefox = root / "firefox"
output = root / "build" / "firefox-extension"
output.mkdir(parents=True, exist_ok=True)

desktop = (root / "src" / "bootstrap.js").read_text(encoding="utf-8")
begin = "  // Chess.com's chart uses a short SVG viewBox."
end = "  function install() {"
if desktop.count(begin) != 1 or desktop.count(end) != 1:
    raise RuntimeError("Shared tablet behavior markers are missing or ambiguous")
shared = desktop[desktop.index(begin):desktop.index(end)]
template = (firefox / "content.js.in").read_text(encoding="utf-8")
marker = "__CHESS_STAGE_SHARED_CORE__"
if template.count(marker) != 1:
    raise RuntimeError("Firefox content script marker is missing or ambiguous")

files = {
    "manifest.json": (firefox / "manifest.json").read_bytes(),
    "popup.html": (firefox / "popup.html").read_bytes(),
    "popup.css": (firefox / "popup.css").read_bytes(),
    "popup.js": (firefox / "popup.js").read_bytes(),
    "icon.svg": (firefox / "icon.svg").read_bytes(),
    "firefox.css": (firefox / "firefox.css").read_bytes(),
    "tablet.css": (root / "src" / "tablet.css").read_bytes(),
    "content.js": template.replace(marker, shared).encode("utf-8"),
}
manifest = json.loads(files["manifest.json"])
assert manifest["manifest_version"] == 3
for name, data in files.items():
    (output / name).write_bytes(data)

archive_path = root / "dist" / "Chess Stage Firefox - unsigned.zip"
archive_path.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(archive_path, "w", zipfile.ZIP_DEFLATED) as archive:
    for name, data in files.items():
        archive.writestr(name, data)
with zipfile.ZipFile(archive_path) as archive:
    if archive.testzip() is not None or set(archive.namelist()) != set(files):
        raise RuntimeError("Firefox package failed its integrity check")
    for name, data in files.items():
        if archive.read(name) != data:
            raise RuntimeError("Firefox package content differs from the build: " + name)
print("Built unsigned Firefox source package:", archive_path)
