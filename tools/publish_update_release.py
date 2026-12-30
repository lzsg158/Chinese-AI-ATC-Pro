"""Publish matching assets as an immutable, versioned GitHub release.

Runs only in the CI release job after both acceptance jobs succeeded.
An outdated run must never replace a newer release.
"""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
from verify_update_release import REPOSITORY, verify, require

def gh(*args):
    return subprocess.check_output(["gh", *args], text=True).strip()

def main(directory, version, commit):
    require(os.environ.get("GITHUB_REPOSITORY") == REPOSITORY, "Unexpected repository")
    require(os.environ.get("GITHUB_REF") == "refs/heads/main", "Not main")
    package, feed = verify(directory, version, commit)
    tag = f"v{version}"
    api = f"repos/{REPOSITORY}"
    releases = [r for page in json.loads(gh("api", "--paginate", "--slurp", f"{api}/releases?per_page=100")) for r in page]
    existing = next((r for r in releases if r["tag_name"] == tag), None)
    for release in releases:
        if release["draft"] or release["prerelease"]:
            continue
        try:
            published_version = tuple(map(int, release["tag_name"].removeprefix("v").split(".")))
        except ValueError:
            continue
        if published_version > tuple(map(int, version.split("."))):
            print("Newer release already exists; skip old build.")
            return
    if gh("api", f"{api}/git/ref/heads/main", "--jq", ".object.sha") != commit:
        print("Main advanced; skip old build.")
        return
    if existing is None:
        gh("release", "create", tag, str(package), str(feed), "--repo", REPOSITORY,
           "--target", commit, "--draft", "--title", f"Chinese AI ATC Pro {version}",
           "--notes", f"Acceptance CI passed. Source: {commit}. Live MSFS validation not-run.")
    # Read back actual release asset bytes, including on a retry. Never overwrite
    # an existing release/version if its source or content differs.
    releases = [r for page in json.loads(gh("api", "--paginate", "--slurp", f"{api}/releases?per_page=100")) for r in page]
    release = next(r for r in releases if r["tag_name"] == tag)
    require(release["target_commitish"] == commit, "Release source commit differs")
    require({a["name"] for a in release["assets"]} == {package.name, feed.name},
            "Release is missing assets or contains unexpected assets")
    with tempfile.TemporaryDirectory() as tmp:
        for asset in release["assets"]:
            with (Path(tmp) / asset["name"]).open("wb") as output:
                subprocess.run(["gh", "api", "-H", "Accept: application/octet-stream",
                                f"{api}/releases/assets/{asset['id']}"], stdout=output, check=True)
        verify(tmp, version, commit)
        if release["draft"]:
            for local in (package, feed):
                with local.open("rb") as a, (Path(tmp) / local.name).open("rb") as b:
                    require(hashlib.file_digest(a, "sha256").digest() == hashlib.file_digest(b, "sha256").digest(),
                            "Uploaded draft asset differs; refusing to publish")
    if not release["draft"]:
        print("Verified release already published.")
        return
    if gh("api", f"{api}/git/ref/heads/main", "--jq", ".object.sha") != commit:
        print("Main advanced during upload; leaving draft unpublished.")
        return
    gh("release", "edit", tag, "--repo", REPOSITORY, "--draft=false", "--latest")
    latest = json.loads(gh("api", f"{api}/releases/latest"))
    require(latest["tag_name"] == tag, "Published release is not latest")
    print(f"ONLINE_UPDATE_PUBLISHED={tag}")

if __name__ == "__main__":
    main(*sys.argv[1:])
