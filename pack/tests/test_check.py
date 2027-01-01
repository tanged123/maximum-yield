#!/usr/bin/env python3
"""Tests check.py's rule that test switches are off in the pack."""
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import check


class Switches(unittest.TestCase):
    def check(self, text):
        with tempfile.TemporaryDirectory() as folder:
            check.ROOT = Path(folder)
            if text is not None:
                config = check.ROOT / "overlay/BepInEx/config"
                config.mkdir(parents=True)
                (config / "tanged123.liverypack.cfg").write_text(text, "utf-8")
            return check.check_switches()

    def test_off_or_absent(self):
        self.assertEqual(self.check(None), [])
        self.assertEqual(self.check("[Test]\n# Check every livery = true\nCheck every livery = false\n"), [])

    def test_on(self):
        self.assertEqual(self.check("[Test]\nCheck every livery = true\n"), ["tanged123.liverypack.cfg: Check every livery must be false"])


if __name__ == "__main__":
    unittest.main()
