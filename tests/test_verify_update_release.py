import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from verify_update_release import PRODUCT, REPOSITORY, REQUIRED, verify

class ReleaseTests(unittest.TestCase):
    version = "0.1.157"
    commit = "a" * 40

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.package = self.root / f"{PRODUCT}-{self.version}-win-x64.zip"
        self.feed = self.root / "update-feed.json"
        self.addCleanup(self.temp.cleanup)

    def write_package(self, *, manifest_version=None, manifest_commit=None,
                      extra=None, corrupt_record=False):
        files = {name: name.encode() for name in REQUIRED}
        if extra:
            files.update(extra)
        manifest = dict(schemaVersion=1, packageId="chinese-ai-atc-pro-unified-host-bridge",
                        liveSimulatorValidation="not-run", target="win-x64",
                        version=manifest_version or self.version,
                        commitSha=manifest_commit or self.commit,
                        files=[dict(relativePath=name, bytes=len(data),
                                    sha256=hashlib.sha256(data).hexdigest())
                               for name, data in files.items()])
        if corrupt_record:
            manifest["files"][0]["sha256"] = "0" * 64
        with zipfile.ZipFile(self.package, "w") as archive:
            for name, data in files.items():
                archive.writestr(name, data)
            archive.writestr("package-manifest.json", json.dumps(manifest))
        self.feed.write_text(json.dumps(dict(schemaVersion=1, productId=PRODUCT,
            version=self.version, sha256=hashlib.sha256(self.package.read_bytes()).hexdigest(),
            url=f"https://github.com/{REPOSITORY}/releases/download/v{self.version}/{self.package.name}")))

    def test_matching_assets(self):
        self.write_package()
        self.assertEqual(verify(self.root, self.version, self.commit), (self.package, self.feed))

    def test_wrong_commit(self):
        self.write_package(manifest_commit="b" * 40)
        with self.assertRaises(ValueError):
            verify(self.root, self.version, self.commit)

    def test_wrong_version(self):
        self.write_package(manifest_version="0.1.156")
        with self.assertRaises(ValueError):
            verify(self.root, self.version, self.commit)

    def test_modified_zip(self):
        self.write_package()
        with self.package.open("ab") as out:
            out.write(b"changed")
        with self.assertRaises(ValueError):
            verify(self.root, self.version, self.commit)

    def test_bad_manifest_hash(self):
        self.write_package(corrupt_record=True)
        with self.assertRaises(ValueError):
            verify(self.root, self.version, self.commit)

    def test_unsafe_or_forbidden(self):
        for name in ("../evil.dll", "bridge/SimConnect.dll", "Data/../outside.txt"):
            with self.subTest(name=name):
                self.write_package(extra={name: b"bad"})
                with self.assertRaises(ValueError):
                    verify(self.root, self.version, self.commit)

if __name__ == "__main__":
    unittest.main()
