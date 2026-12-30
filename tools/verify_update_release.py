"""Verify exact release assets before uploading/publishing; no network required."""
import hashlib
import json
import re
import sys
import zipfile
from pathlib import Path

PRODUCT = "ChineseAiAtcPro"
REPOSITORY = "lzsg158/Chinese-AI-ATC-Pro"
REQUIRED = {
    "ChineseAiAtc.Host.exe", "ChineseAiAtc.Host.dll",
    "ChineseAiAtc.Host.runtimeconfig.json", "ChineseAiAtc.Host.deps.json",
    "bridge/ChineseAiAtcBridge.exe", "data/airport-catalog.json",
    "data/msfs-airport-mapping.json", "data/real-atc-airspace.json",
    "data/frequency-plan.json",
}
FORBIDDEN = {"simconnect.dll", "simconnect_internal.dll", "simconnect.msi"}

def require(valid, message):
    if not valid:
        raise ValueError(message)

def verify(directory, version, commit):
    require(re.fullmatch(r"0\.1\.[1-9][0-9]*", version) and int(version.split(".")[-1]) <= 65534,
            "Invalid release version")
    require(re.fullmatch(r"[0-9a-f]{40}", commit), "Expected exact source commit")
    directory = Path(directory)
    name = f"{PRODUCT}-{version}-win-x64.zip"
    package = directory / name
    feed = json.loads((directory / "update-feed.json").read_text(encoding="utf-8-sig"))
    require(feed.get("schemaVersion") == 1 and feed.get("productId") == PRODUCT
            and feed.get("version") == version, "Feed product/version mismatch")
    require(feed.get("url") == f"https://github.com/{REPOSITORY}/releases/download/v{version}/{name}",
            "Feed package URL mismatch")
    with package.open("rb") as stream:
        require(hashlib.file_digest(stream, "sha256").hexdigest() == feed.get("sha256"),
                "Feed ZIP digest mismatch")
    with zipfile.ZipFile(package) as archive:
        entries = [entry for entry in archive.infolist() if not entry.is_dir()]
        names = [entry.filename for entry in entries]
        require(len({name.casefold() for name in names}) == len(names), "Duplicate archive path")
        require(all("\\" not in name and ":" not in name and
                    all(part not in ("", ".", "..") for part in name.split("/"))
                    and name.split("/")[-1].lower() not in FORBIDDEN for name in names),
                "Unsafe or forbidden archive file")
        manifest = json.loads(archive.read("package-manifest.json").decode("utf-8-sig"))
        require(manifest.get("schemaVersion") == 1 and
                manifest.get("packageId") == "chinese-ai-atc-pro-unified-host-bridge" and
                manifest.get("target") == "win-x64" and manifest.get("version") == version and
                manifest.get("commitSha") == commit and manifest.get("liveSimulatorValidation") == "not-run",
                "Package identity or source commit mismatch")
        files = {entry["relativePath"]: entry for entry in manifest["files"]}
        require(len(files) == len(manifest["files"]) and
                set(files) == set(names) - {"package-manifest.json"} and REQUIRED <= set(files),
                "Manifest file set or required files mismatch")
        for name, row in files.items():
            info = archive.getinfo(name)
            require(info.file_size == row["bytes"] and (name not in REQUIRED or info.file_size > 0),
                    f"Invalid package file size: {name}")
            with archive.open(info) as stream:
                require(hashlib.file_digest(stream, "sha256").hexdigest() == row["sha256"],
                        f"Invalid package file SHA-256: {name}")
    return package, directory / "update-feed.json"

if __name__ == "__main__":
    verify(*sys.argv[1:])
    print("UPDATE_RELEASE_VERIFIED")
