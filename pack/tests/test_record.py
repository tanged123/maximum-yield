#!/usr/bin/env python3
"""Record made-up mod files in a made-up pack."""
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

TOOLS = Path(__file__).resolve().parent.parent


class RecordTest(unittest.TestCase):
    def setUp(self):
        self.work = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.work)
        self.repo, self.new = self.work / "repo", self.work / "new"
        self.repo.mkdir()
        self.pack = {
            "name": "Test", "version": "1.0.0", "repo": "nobody/none", "release": "files", "game": {},
            "public": {"repo": "nobody/open", "release": "plugins", "commit": "0" * 40},
            "components": [
                {"id": "big", "paths": ["BepInEx/plugins/Big/"]},
                {"id": "big-extra", "paths": ["BepInEx/plugins/Big/Extra/"]},
                {"id": "ours", "public": True, "paths": ["BepInEx/plugins/Ours/"]},
            ],
            "overlay": {"paths": ["BepInEx/config/*.cfg"]}, "ignore": {"logs": ["*.log"]}, "scan": [],
        }
        self.write_pack()
        (self.repo / "manifest.json").write_text('{"components": {}}')
        self.put("plugins/Big/Big.dll", b"one")
        self.put("plugins/Big/Sound.wav", b"sound")
        self.put("plugins/Big/Extra/Extra.dll", b"extra")
        self.put("plugins/Ours/Ours.dll", b"ours")
        self.put("plugins/Ours/Ours.txt", b"text")
        self.record()
        shutil.rmtree(self.new)

    def write_pack(self):
        (self.repo / "pack.json").write_text(json.dumps(self.pack))

    def put(self, path, content):
        target = self.new / "BepInEx" / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(content)

    def run_record(self, *args):
        command = [sys.executable, str(TOOLS / "record.py"), *args]
        return subprocess.run(command, cwd=self.repo, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)

    def record(self, *args):
        result = self.run_record("--from", str(self.new), *args)
        self.assertEqual(result.returncode, 0, result.stdout)

    def refuse(self, reason):
        result = self.run_record("--from", str(self.new))
        self.assertNotEqual(result.returncode, 0)
        self.assertIn(reason, result.stdout)

    def manifest(self):
        return json.loads((self.repo / "manifest.json").read_text())

    def listed(self, component_id):
        lines = (self.repo / "lists" / f"{component_id}.sha256").read_text().splitlines()
        return {line[66:].split("/", 2)[2]: line[:64] for line in lines}

    def test_first_record(self):
        self.assertEqual(set(self.listed("big")), {"Big/Big.dll", "Big/Sound.wav"})
        self.assertEqual(set(self.listed("big-extra")), {"Big/Extra/Extra.dll"})
        self.assertEqual({i: c.get("public") for i, c in self.manifest()["components"].items()},
                         {"big": None, "big-extra": None, "ours": True})

    def test_changed_file_joins_the_old_ones(self):
        before = self.listed("big")
        self.put("plugins/Big/Big.dll", b"two")
        self.record()
        after = self.listed("big")
        self.assertEqual(before["Big/Sound.wav"], after["Big/Sound.wav"])
        self.assertNotEqual(before["Big/Big.dll"], after["Big/Big.dll"])

    def test_replace_drops_files(self):
        self.put("plugins/Big/Big.dll", b"two")
        self.record("--replace", "big")
        self.assertEqual(set(self.listed("big")), {"Big/Big.dll"})

    def test_our_plugin_is_zipped(self):
        [path] = (self.repo / "dist/plugins").iterdir()
        self.assertEqual(path.name, self.manifest()["components"]["ours"]["archive"])
        with zipfile.ZipFile(path) as archive:
            self.assertEqual({name: archive.read(name) for name in archive.namelist()},
                             {"BepInEx/plugins/Ours/Ours.dll": b"ours", "BepInEx/plugins/Ours/Ours.txt": b"text"})

    def test_our_plugin_must_be_whole(self):
        self.put("plugins/Ours/Ours.dll", b"new")
        self.refuse("Missing: BepInEx/plugins/Ours/Ours.txt")

    def test_removed_mod(self):
        del self.pack["components"][1]
        self.write_pack()
        self.assertEqual(self.run_record().returncode, 0)
        self.assertFalse((self.repo / "lists" / "big-extra.sha256").exists())

    def test_new_version_without_files(self):
        self.pack["version"] = "1.1.0"
        self.write_pack()
        before = self.manifest()["components"]
        self.assertEqual(self.run_record().returncode, 0)
        self.assertEqual((self.manifest()["version"], self.manifest()["components"]), ("1.1.0", before))

    def test_settings(self):
        self.put("config/big.cfg", b"Volume = 1")
        self.put("big.log", b"noise")
        self.record()
        self.assertEqual((self.repo / "overlay/BepInEx/config/big.cfg").read_bytes(), b"Volume = 1")
        self.put("config/big.cfg", b"password = hunter2")
        self.refuse("looks private")

    def test_unknown_file_is_refused(self):
        self.put("plugins/Other.dll", b"other")
        self.refuse("belongs to no mod")


if __name__ == "__main__":
    unittest.main()
