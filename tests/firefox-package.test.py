from pathlib import Path
import json
import zipfile

root = Path(__file__).resolve().parent.parent
archive = root / "dist" / "Chess Stage Firefox - unsigned.zip"
with zipfile.ZipFile(archive) as package:
    assert package.testzip() is None
    names = set(package.namelist())
    manifest = json.loads(package.read("manifest.json"))
    assert manifest["manifest_version"] == 3
    assert manifest["browser_specific_settings"]["gecko"]["data_collection_permissions"]["required"] == ["none"]
    assert manifest["permissions"] == ["storage"]
    assert manifest["content_scripts"][0]["matches"] == ["https://*.chess.com/events*"]
    for section in manifest["content_scripts"]:
        assert set(section["css"] + section["js"]).issubset(names)
    assert manifest["action"]["default_popup"] in names
    content = package.read("content.js").decode("utf-8")
    assert "__CHESS_STAGE_SHARED_CORE__" not in content
    assert "chrome.webview" not in content
    assert "CLOCK_RECOVERY_MAX_ATTEMPTS" in content
    assert "browser.storage.onChanged" in content
    assert "scheduleMoveVisibility" in content
    assert set(names) == {"manifest.json", "popup.html", "popup.css", "popup.js", "icon.svg", "firefox.css", "tablet.css", "content.js"}
print("PASS Firefox package integrity, permissions, resources, and shared behavior")
