#!/usr/bin/env python3
"""Shows each rule of the pack check a made-up fault, and something right that must not be reported."""
import copy
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import check  # noqa: E402
import findings  # noqa: E402
import key_rules  # noqa: E402
import plugin_rules  # noqa: E402
import session  # noqa: E402
import unit_rules  # noqa: E402
from findings import Finding  # noqa: E402


def rules(found):
    return sorted((finding.rule, finding.about) for finding in found)


class Units(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data, cls.warnings = unit_rules.collect()
        cls.before = set(unit_rules.check(cls.data, cls.warnings))

    def new(self, change):
        """What the check finds in the real pack after one change."""
        data = copy.deepcopy(self.data)
        change(data)
        return {(f.rule, f.about) for f in set(unit_rules.check(data)) - self.before}

    def modded(self, data):
        return next(a for a in data["aircraft"] if a["mod"] != "game" and not a.get("why") and a["tier"] == "Workhorse" and len(a.get("ready") or []) > 1)

    def test_price_far_from_its_rank(self):
        name = self.modded(self.data)["name"]
        self.assertIn(("B1", name), self.new(lambda d: self.modded(d).update(price=self.modded(d)["price"] * 20)))

    def test_no_nation(self):
        name = self.modded(self.data)["name"]
        self.assertIn(("N2", name), self.new(lambda d: self.modded(d).update(home=None)))

    def test_empty_loadout(self):
        name = self.modded(self.data)["name"]

        def empty(data):
            aircraft = self.modded(data)
            job = list(aircraft["ready"][0])
            job[2] = []
            aircraft["ready"][0] = job
        self.assertIn(("W3", name), self.new(empty))

    def test_no_loadouts_before_the_first_report(self):
        def unseen(data):
            self.modded(data).update(ready=[], expected=True)
        self.assertNotIn("W3", {rule for rule, _ in self.new(unseen)})

    def test_internal_name(self):
        self.assertIn(("N1", "F-99_LEGACY"), self.new(lambda d: self.modded(d).update(name="F-99_LEGACY")))

    def test_tables_that_are_out_of_date(self):
        fails = (sys.executable, "-c", "import sys; sys.exit('Out of date: UnitTables.cs')")
        self.assertEqual([str(finding) for finding in unit_rules.old_tables(fails)], ["A1: Out of date: UnitTables.cs"])
        self.assertEqual(list(unit_rules.old_tables((sys.executable, "-c", ""))), [])

    def test_aircraft_without_the_games_weapons(self):
        record = {"name": "Some Jet", "never_carries": ["AGM-99"]}
        self.assertEqual(rules(unit_rules.fewer_weapons({"SomeJet": record})), [("W1", "Some Jet")])
        self.assertEqual(rules(unit_rules.fewer_weapons({"MiG21K": record})), [])

    def test_a_nuclear_weapon_shows_its_yield(self):
        weapons = [{"name": name, "nuclear": True} for name in ("B61 (340kt)", "SLB-36 (3x 150kt)", "R-36 (1.2Mt)", "3N22 Zircon 250kt")]
        self.assertEqual(rules(unit_rules.hidden_yields(weapons + [{"name": "AGM-48"}])), [("N3", "3N22 Zircon 250kt")])


class Plugins(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with tempfile.TemporaryDirectory() as folder:
            plugin_rules.run(["dotnet", "build", "-c", "Release", "-o", folder, str(HERE / "plugin")])
            cls.dlls = plugin_rules.read(folder)
            shutil.copytree(folder, Path(folder, "_downloads", "backup"))
            cls.with_backup = plugin_rules.read(folder)

    def test_every_fault_of_the_sample(self):
        self.assertEqual(rules(plugin_rules.check(self.dlls)), [
            ("F1-window", "Sample"), ("Load", "Sample"), ("Load", "Sample"), ("P1", "Sample"), ("P3", "Sample"), ("S1", "Sample")])

    def test_backups_are_left_out(self):
        self.assertEqual([dll["File"] for dll in self.with_backup], [dll["File"] for dll in self.dlls])

    def test_what_is_missing_is_named(self):
        texts = " ".join(str(finding) for finding in plugin_rules.loading(self.dlls))
        self.assertIn("not.there", texts)
        self.assertNotIn("only.if.there", texts)
        self.assertIn("Sample.Patches.Prepare runs twice", texts)

    def test_two_that_rewrite_one_method(self):
        other = copy.deepcopy(self.dlls[0])
        other["Plugins"] = [{"Guid": "somebody.third", "Name": "Third", "Version": "1", "Needs": []}]
        self.assertEqual(rules(plugin_rules.clashes(self.dlls + [other])), [("Clash", "Gun.Fire")])
        self.assertEqual(rules(plugin_rules.clashes(self.dlls)), [])

    def test_asking_who_patched_a_method_is_no_clash(self):
        other = copy.deepcopy(self.dlls[0])
        other["Plugins"] = [{"Guid": "somebody.third", "Name": "Third", "Version": "1", "Needs": []}]
        other["Patches"] = [{"Target": f"Radar.{method}", "Kind": "transpiler", "By": "Third.Patch"} for method in ("Ping", "Scan")]
        self.assertEqual(self.dlls[0]["Lookups"], ["Radar.Ping", "Radar.Scan"])
        self.assertEqual(rules(plugin_rules.clashes(self.dlls + [other])), [("Clash", "Radar.Ping")])


class Keys(unittest.TestCase):
    def found(self, **files):
        with tempfile.TemporaryDirectory() as folder:
            for name, key in files.items():
                Path(folder, f"{name}.cfg").write_text(f"[Keys]\n\n# Setting type: KeyCode\n# Default value: None\nOpen = {key}\n", "utf-8")
            return rules(key_rules.check(folder))

    def test_keys(self):
        self.assertEqual(self.found(first="None"), [])
        self.assertEqual(self.found(first="J"), [("F1", "first")])
        self.assertEqual(self.found(first="J", second="J"), [("F1", "first"), ("F1", "second"), ("F1-clash", "J")])
        self.assertEqual(self.found(first="G"), [("F1", "first"), ("F1-clash", "G")])


START = """[Info   :   BepInEx] Loading [Bomber Looks 1.4.0]
[Info   :   BepInEx] Loading [Tank Pack 1.0.3]
[Info   :   BepInEx] Loading [J-36 Looks {j36}]
[Message:   BepInEx] Chainloader startup complete
"""
LOADED = "[Info   :Smooth Frames] Loading: 12.3 s without sound\n"


class Sessions(unittest.TestCase):
    def found(self, log, **files):
        with tempfile.TemporaryDirectory() as folder:
            Path(folder, "LogOutput.log").write_text(log, "utf-8")
            for name, text in files.items():
                Path(folder, {"player": "Player.log", "units": "ModpackBalance-units.tsv", "startup": "startup-times.log"}[name]).write_text(text, "utf-8")
            return [str(finding) for finding in session.check(folder)]

    def one(self, found, *words):
        self.assertEqual(len(found), 1, found)
        for word in words:
            self.assertIn(word, found[0])

    HEALTHY = START.format(j36="1.0.1") + "[Info   :Bomber Looks] Shapes prepared while the mission loads: 80 ms\n" + LOADED

    def test_a_healthy_start(self):
        self.assertEqual(self.found(self.HEALTHY), [])

    def test_a_start_that_hangs(self):
        self.one(self.found(self.HEALTHY.replace(LOADED, "")), "never finished loading")

    def test_lines_that_are_missing(self):
        self.one(self.found(START.format(j36="1.0.1") + LOADED), "Bomber Looks", "is missing")

    def test_lines_that_wait_for_a_mission_or_a_version(self):
        found = self.found(self.HEALTHY + LOADED + "[Info   :Tank Pack] 7 of 13 vehicles built\n")
        self.assertEqual(len(found), 2, found)
        self.assertIn('Tank Pack: only "7 of 13 vehicles built"', found[1])
        self.assertIn("J-36 skin", found[0])
        old = self.found(self.HEALTHY.replace("J-36 Looks 1.0.1", "J-36 Looks 1.0.0") + LOADED + "[Info   :Tank Pack] 7 of 13 vehicles built\n[Info   :Tank Pack] 13 of 13 vehicles built\n")
        self.assertEqual(old, [])

    def test_a_bad_line(self):
        self.one(self.found(self.HEALTHY + "[Info   :J-36 Looks] No J-36 installed\n"), "No J-36 installed")

    def test_warnings(self):
        repeated = "[Warning:Bomber Looks] Picture 1 is late\n[Warning:Bomber Looks] Picture 2 is late\n"
        self.one(self.found(self.HEALTHY + repeated), "(2 times)", "is late")
        self.assertEqual(self.found(self.HEALTHY + "[Error  :   BepInEx] Unable to start Unity log writer\n"), [])

    def test_exceptions(self):
        thrown = "ArgumentException: Same key: b1\n  at System.Collections.Dictionary.Add (x) [0x0] in <0>:0 \n  at BomberLooks.Shapes.Prepare () [0x0] in <0>:0 \n"
        self.one(self.found(self.HEALTHY, player=thrown * 3), "(3 times)", "Same key: b1", "in BomberLooks.Shapes.Prepare")

    def test_exceptions_while_a_map_is_cleared(self):
        thrown = "NullReferenceException: Gone\n  at Turret.StowForward () [0x0] in <0>:0 \n"
        leaving = "[NetworkManagerNuclearOption] Trying to load 'Assets/Scenes/MainMenu/MainMenu.unity'\n"
        entered = "[LevelInfo] ApplyMapSettings: Terrain1\n"
        self.assertEqual(self.found(self.HEALTHY, player=entered + leaving + thrown + entered), [])
        self.one(self.found(self.HEALTHY, player=leaving + thrown + entered + thrown), "Turret.StowForward")

    def test_rts_prices_on_two_scales(self):
        units = "vehicle\tradar1\tHLT Radar Truck\tprice=20\nvehicle\tradar2\tLCV25 Radar\tprice=12.5\n"
        roster = "[Info   :Theater Command] Specialist roster: HLT Radar Truck [radar, {}, x], LCV25 Radar [radar, 13, x]\n"
        self.one(self.found(self.HEALTHY + roster.format(100), units=units), "HLT Radar Truck 100 (base 20)", "LCV25 Radar 13 (base 12.5)")
        self.assertEqual(self.found(self.HEALTHY + roster.format(20), units=units), [])

    def test_rts_prices_put_right_after_the_roster(self):
        units = "vehicle\tradar1\tHLT Radar Truck\tprice=20\nvehicle\tradar2\tLCV25 Radar\tprice=12.5\n"
        said = "[Info   :Theater Command] "
        log = (self.HEALTHY + said + "Specialist roster: HLT Radar Truck [radar, 60, x], LCV25 Radar [radar, 13, x]\n"
               + said + "Another mod set 42 prices again; they go through the commanders' price rule once more.\n")
        self.assertEqual(self.found(log, units=units), [])
        bought = said + "Enemy commander (Boscali) bought a {} for {} for its radar cover.\n"
        self.assertEqual(self.found(log + bought.format("HLT Radar Truck", 60) + bought.format("LCV25 Radar", 38), units=units), [])
        self.one(self.found(log + bought.format("HLT Radar Truck", 60) + bought.format("LCV25 Radar", 12), units=units), "LCV25 Radar 12")

    def test_yields_in_the_game(self):
        units = "weapon\tb61\tB61 (340kt)\tnuclear=1\tyield=340kt\nweapon\tr36\tR-36\tnuclear=1\tyield=3x 150kt\nweapon\tx\tX-1\tnuclear=1\nweapon\ty\tY-1\tprice=1\n"
        balance = "[Info   :   BepInEx] Loading [Modpack Balance {}]\n"
        found = [text for text in self.found(self.HEALTHY + balance.format("1.58.0"), units=units) if text.startswith("N3")]
        self.assertEqual(len(found), 2, found)
        self.assertIn("R-36 has 3x 150kt", found[0])
        self.assertIn("X-1 is nuclear, but has no yield", found[1])
        self.assertNotIn("N3", " ".join(self.found(self.HEALTHY + balance.format("1.57.0"), units=units)))

    def test_a_mod_that_starts_slowly(self):
        line = "{}\t{}\t{}\t{}\t{}\tBepInEx\t{}\n"
        text = line.format(1, 0, 100, 0, 50, "Loading [Slow 1.0]") + line.format(4, 3, 200, 100, 50, "Loading [Big 1.0]") + line.format(5, 1, 700, 500, 50, "Loading [Fine 1.0]")
        end = "Chainloader startup complete"
        found = self.found(self.HEALTHY, startup=text)
        self.assertEqual([entry.split(" takes")[0] for entry in found], ["P2: Slow"])
        usual = session.ALL_MODS + session.MEGABYTES
        self.assertEqual(self.found(self.HEALTHY, startup=line.format(6, 0, usual, 0, 50, end)), [])
        self.assertIn(f"{usual + 1} MB", self.found(self.HEALTHY, startup=line.format(6, 0, usual + 1, 0, 50, end))[0])


class Exceptions(unittest.TestCase):
    ONE = Finding("B1", "Boat", "Boat costs too much", "200")

    def test_facts_that_changed_count_again(self):
        entry = {"rule": "B1", "about": "Boat", "facts": "200", "why": "Because."}
        self.assertEqual(findings.sort_out([self.ONE], [entry], {"B1"}), ([], [], []))
        entry["facts"] = "150"
        self.assertEqual(findings.sort_out([self.ONE], [entry], {"B1"}), ([self.ONE], [], [entry]))
        self.assertEqual(findings.sort_out([self.ONE], [entry], {"S1"})[2], [])

    def test_open_ones_wait(self):
        entry = {"rule": "B1", "about": ["Ship", "Boat"], "why": "Ask.", "open": True}
        self.assertEqual(findings.sort_out([self.ONE], [entry], {"B1"}), ([], [(self.ONE, "Ask.")], []))

    def test_each_needs_a_reason(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder, "exceptions.toml")
            path.write_text('[[exception]]\nrule = "B1"\nabout = "Boat"\nwhy = ""\n', "utf-8")
            self.assertRaises(SystemExit, findings.read_exceptions, path)

    def test_the_pack_itself(self):
        self.assertEqual(check.main([]), 0)


if __name__ == "__main__":
    unittest.main()
