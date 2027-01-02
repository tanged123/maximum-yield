#!/usr/bin/env python3
"""Breaks a good record in every way that has to be noticed, and checks what the tables make of a small one."""
import contextlib
import copy
import io
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import build
import units

GOOD = {
    "name": "F-1 Example", "mod": "example", "group": "Fighters", "ai": "common", "ai_jobs": ["fighter"], "callsign": "Ember", "nation": "US",
    "tier": "Workhorse", "weapons_of": ["US", "NATO"], "loadouts": ["Air to air", "Strike: GBU-12"], "ace_tier": 1,
}


def found(record, key="Example1", mods=("example",), reported=None):
    return units.problems({"aircraft": {key: record}}, mods, {"aircraft": reported or {}})


class Records(unittest.TestCase):
    def broken(self, says, **fields):
        """One change to the good record gives exactly one problem, which names the unit."""
        problems = found({**GOOD, **fields})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Example1", problems[0])
        self.assertIn(says, problems[0])

    def test_the_packs_own_records_are_complete(self):
        records = units.load()
        self.assertEqual(list(records), ["aircraft", "ships", "vehicles"])
        self.assertGreater(min(map(len, records.values())), 50)

    def test_a_good_record_has_no_problems(self):
        self.assertEqual(found(GOOD), [])

    def test_each_needed_field_is_missed(self):
        for field in units.AIRCRAFT_NEEDS[None]:
            record = {name: value for name, value in GOOD.items() if name != field}
            self.assertEqual(found(record), [f"aircraft, Example1: {field} is missing"])

    def test_an_aircraft_that_the_ai_flies_needs_a_job(self):
        jobless = {name: value for name, value in GOOD.items() if name != "ai_jobs"}
        self.assertIn("ai_jobs is missing", found(jobless)[0])
        self.assertEqual(found({**jobless, "ai": "never"}), [])

    def test_an_aircraft_that_the_ai_flies_needs_a_callsign(self):
        nameless = {name: value for name, value in GOOD.items() if name != "callsign"}
        self.assertIn("callsign is missing", found(nameless)[0])
        self.broken("one word", callsign="Ember One")
        self.broken("one word", callsign="ember")

    def test_chaff_comes_in_pairs(self):
        self.assertEqual(found({**GOOD, "chaff": 60}), [])
        for wrong in (0, 7, True, "60"):
            self.broken("even number", chaff=wrong)

    def test_every_problem_is_listed_at_once(self):
        self.assertEqual(len(found({"name": "F-1 Example", "mod": "example"})), len(units.AIRCRAFT_NEEDS[None]) - 2)

    def test_a_hidden_variant_needs_only_name_and_mod(self):
        self.assertEqual(found({"name": "F-1 Example", "mod": "example", "kind": "hidden"}), [])

    def test_misspelt_fields_and_values(self):
        self.broken("not a field", nashion="US")
        self.broken("must be one of", nation="Atlantis")
        self.broken("must be one of", tier="Legendary")
        self.broken("must be one of", ai="sometimes")
        self.broken("must be one of", ai_jobs=["gardener"])
        self.broken("earned needs", earned=True)
        self.broken("must be one of", weapons_of=["US", "Atlantis"])
        self.broken("twice", weapons_of=["US", "US"])
        self.broken("not under \"mods\"", mod="unknown")

    def test_the_arsenal_follows_the_nation_unless_the_record_says_otherwise(self):
        self.assertEqual(units.arsenal(GOOD, {}), "Boscali")
        self.assertEqual(units.arsenal({**GOOD, "nation": "Russia"}, {}), "Primeva")
        self.assertEqual(units.arsenal({**GOOD, "arsenal": "both"}, {}), "both")
        self.assertEqual(set(units.ARSENAL_OF), units.NATIONS)
        self.broken("must be one of", arsenal="Atlantis")

    def test_the_armour_of_a_plane_has_two_numbers(self):
        self.assertIsNone(units.plane_armour("20/60"))
        for wrong in ("20", "20/60/1/1", 20):
            self.assertIn("pierce/blast", units.plane_armour(wrong))

    def test_a_radar_range_is_in_kilometres(self):
        self.assertIsNone(units.radar_range(50))
        for wrong in (50000, "50", True):
            self.assertIn("10 to 200", units.radar_range(wrong))

    def test_a_vehicle_goes_to_the_side_that_has_what_it_stands_in_for(self):
        game = {"A": {"arsenal": "Boscali"}, "B": {"arsenal": "Primeva"}, "C": {}}
        self.assertEqual(units.arsenal({"stands_in_for": ["A"]}, game), "Boscali")
        self.assertEqual(units.arsenal({"stands_in_for": ["A", "B"]}, game), "both")
        self.assertEqual(units.arsenal({"stands_in_for": ["C"]}, game), "both")
        self.assertIsNone(units.arsenal({}, game))

    def test_a_ship_needs_a_side_or_an_arsenal(self):
        def says(file, record, known=None):
            return list(units.problems_with_the_arsenal(file, record, known or {}))

        self.assertIn("arsenal is missing", says("ships", {"ai": "common"})[0])
        self.assertEqual(says("ships", {"ai": "placed"}), [])
        self.assertIn("repeats", says("ships", {"side": "Boscali", "arsenal": "Boscali"})[0])
        tank = {"mod": "game", "arsenal": "Boscali"}
        self.assertIn("counterpart", says("vehicles", tank)[0])
        other = {"T": {"mod": "game", "arsenal": "Primeva"}, "S": tank}
        self.assertEqual(says("vehicles", {**tank, "counterpart": "T"}, other), [])
        self.assertIn("other side", says("vehicles", {**tank, "counterpart": "S"}, other)[0])

    def test_a_family_has_several_versions_and_one_lead(self):
        def says(**fields):
            return list(units.problems_with_the_families({key: {"family": "AFV8", **record} for key, record in fields.items()}))

        self.assertEqual(says(A={}, B={"leads_family": True}), [])
        self.assertIn("alone", says(A={})[0])
        self.assertIn("A and B both lead", says(A={"leads_family": True}, B={"leads_family": True})[0])
        self.broken("version needs family", version="EW")
        self.broken("leads_family needs family", leads_family=True)
        self.assertTrue(any("alone in the family" in problem for problem in found({**GOOD, "family": "F-1"})))

    def test_a_family_goes_by_its_lead_then_by_the_file(self):
        self.assertEqual(units.families({"A": {"family": "X"}, "B": {}, "C": {"family": "X", "leads_family": True}, "D": {"family": "X"}}), {"X": ["C", "A", "D"]})

    def test_an_unknown_kind(self):
        problems = found({**GOOD, "kind": "zeppelin"})
        self.assertTrue(any("kind must be one of" in problem for problem in problems), problems)

    def test_texts_that_would_break_a_list(self):
        self.broken("comma", carries=["AIM-9X, AIM-120"])
        self.broken("semicolon", loadouts=["Strike; Bombing"])
        self.broken("spaces around", note=" a note")
        self.broken("must not contain", name="F-1 [Example]")

    def test_numbers(self):
        self.broken("ours", price={"ours": 10})
        self.broken("author's own", price={"ours": 10, "author": 10})
        self.broken("numbers from 0", price={"ours": -1, "author": 10})
        self.broken("earlier", price={"ours": 10, "author": 20, "earlier": 10})
        self.broken("whole ranks", rank={"ours": 8, "author": 5})

    def test_what_belongs_together(self):
        self.assertEqual(found({**{name: value for name, value in GOOD.items() if name != "ace_tier"}}),
                         ["aircraft, Example1: ace_tier is missing, which every fighter and superplane needs"])
        self.broken("must be 1, 2 or 3", ace_tier=4)
        self.broken("needs from_ships", hook_misleads=True)
        self.broken("needs takeoff_music", no_own_music=True)
        self.broken("one of the game's aircraft", takeoff_music="F-1 Example")
        self.broken("must be one of", hangars=["Garage"])
        self.broken("length in metres", span="12 m")

    def test_flags_are_left_out_when_they_do_not_apply(self):
        self.broken("leave it out", heavy=False)
        self.broken("leave it out", in_guide=True)

    def test_the_game_has_an_aircraft_without_a_record(self):
        problems = found(GOOD, reported={"Example2": "F-2 Forgotten"})
        self.assertEqual(problems, ["aircraft, Example2 (F-2 Forgotten): the game has it, but it has no record in units/aircraft.toml"])

    def test_the_game_shows_another_name(self):
        self.assertIn("the game shows it as F-1A Example", found(GOOD, reported={"Example1": "F-1A Example"})[0])

    def test_two_aircraft_with_one_name(self):
        problems = units.problems({"aircraft": {"Example1": GOOD, "Example2": copy.deepcopy(GOOD)}}, ["example"], {})
        self.assertEqual(problems, ["aircraft: Example1 and Example2 have the same name, F-1 Example"])


class ShipsAndVehicles(unittest.TestCase):
    SHIP = {"name": "Example Class Frigate", "mod": "example", "class": "Frigate", "ai": "common", "symbol": "frigate", "arsenal": "both"}

    def ship(self, **fields):
        return units.problems({"ships": {"Ship1": {**self.SHIP, **fields}}}, ["example"], {})

    def test_a_good_ship(self):
        self.assertEqual(self.ship(price={"ours": 800, "author": 1350}, armour="188/213/4/30"), [])

    def test_a_ships_mistakes(self):
        for says, fields in (("must be one of", {"class": "Dinghy"}), ("pierce/blast", {"armour": "188/213/4"}), ("not a field", {"tier": "Ace"}), ("must be one of", {"symbol": "rowing_boat"})):
            [problem] = self.ship(**fields)
            self.assertIn("ships, Ship1", problem)
            self.assertIn(says, problem)

    def test_how_the_computer_uses_ships_and_vehicles(self):
        def vehicle(**fields):
            truck = {"name": "Truck", "mod": "game", "class": "Supply", "symbol": "tank"}
            tank = {"name": "T-1", "mod": "example", "class": "Tank", "symbol": "tank", **fields}
            return units.problems({"vehicles": {"Truck1": truck, "Tank1": tank}}, ["game", "example"], {})

        self.assertEqual(vehicle(ai="never"), [])
        self.assertEqual(vehicle(ai="early", stands_in_for=["Truck1"], side="Primeva"), [])
        for says, fields in (("ai is missing", {}), ("goes with every ai", {"ai": "common"}), ("goes with every ai", {"ai": "never", "stands_in_for": ["Truck1"]}),
                             ("Truck2 is none", {"ai": "common", "stands_in_for": ["Truck2"]}), ("Tank1 is none", {"ai": "rare", "stands_in_for": ["Tank1"]}),
                             ("must be one of", {"ai": "never", "side": "Atlantis"})):
            [problem] = vehicle(**fields)
            self.assertIn("vehicles, Tank1", problem)
            self.assertIn(says, problem)
        [problem] = units.problems({"ships": {"Ship1": {**self.SHIP, "mod": "game"}}}, ["game"], {})
        self.assertIn("only for modded ones", problem)

    def test_a_unit_in_two_files(self):
        problems = units.problems({"ships": {"Unit1": self.SHIP}, "vehicles": {"Unit1": {**self.SHIP, "class": "Tank", "ai": "never"}}}, ["example"], {})
        self.assertEqual(problems, ["Unit1 is in ships and vehicles: a unit has one record"])

    def test_a_submarine_is_an_aircraft_in_the_records_and_a_ship_in_the_report(self):
        boat = {"name": "Example Submarine", "mod": "example", "kind": "submarine", "nation": "Russia", "weapons_of": ["Russia"]}
        self.assertEqual(units.problems({"aircraft": {"Boat1": boat}, "ships": {}}, ["example"], {"ships": {"Boat1": "Example Submarine"}}), [])

    def test_a_vehicle_that_the_records_miss(self):
        [problem] = units.problems({"vehicles": {}}, ["example"], {"vehicles": {"Truck1": "Truck"}})
        self.assertIn("no record in units/vehicles.toml", problem)


class Tables(unittest.TestCase):
    def test_a_record_reaches_the_plugin(self):
        code = build.modpack_balance({
            "aircraft": {"Example1": {**GOOD, "price": {"ours": 40, "author": 90.5}, "heavy": True}},
            "ships": {"Ship1": {"name": "Example Class Frigate", "rename": True, "armour": "188/213/4/30"}},
            "vehicles": {"Truck1": {"name": "Truck", "price": {"ours": 2, "author": 1}}},
        })
        for row in ('new Change("Example1", "F-1 Example", 40f, 90.5f),',
                    'new AircraftRule("Example1", "F-1 Example", Tier.Workhorse, "US, NATO"),',
                    'new ShipChange("Ship1", "Example Class Frigate", "188/213/4/30"),',
                    '["Ship1"] = "Example Class Frigate",',
                    'new Change("Truck1", "Truck", 2f, 1f),',
                    '["Example1"] = "US",',
                    '["Example1"] = "Air to air; Strike: GBU-12",'):
            self.assertIn(row, code)

    def test_families_reach_the_plugin(self):
        code = build.modpack_balance({"aircraft": {}, "ships": {}, "vehicles": {
            "A": {"name": "AFV8 EW", "family": "AFV8"}, "B": {"name": "Carrier", "family": "AFV8", "version": "APC", "leads_family": True}}})
        self.assertIn('["B"] = ("AFV8", "APC", 0),', code)
        self.assertIn('["A"] = ("AFV8", "", 1),', code)

    def test_ships_and_hooks(self):
        def plane(**fields):
            return {**GOOD, **fields}

        code = build.airfield_limits({"aircraft": {
            "Hooked": plane(from_ships=True, tail_hook=True), "Drone": plane(from_ships=True, hook_misleads=True),
            "Landlubber": plane(from_ships=False, hook_misleads=True)}})
        self.assertNotIn("Hooked", code)  # the plugin sees the hook by itself
        carrier, land = code.split("CarrierBased =")[1].split("LandBased =")
        self.assertIn('"Drone"', carrier)
        self.assertIn('"Landlubber"', land)
        code = build.airfield_limits({"aircraft": {"Tiltrotor": plane(helipad_only=True), "Jet": plane()}})
        self.assertIn('"Tiltrotor"', code.split("HelipadOnly =")[1])
        self.assertNotIn('"Jet"', code)

    def test_units_that_share_a_symbol(self):
        code = build.vanilla_markers({"vehicles": {"A": {"symbol": "tank"}, "B": {"symbol": "tank"}}, "ships": {}, "aircraft": {"P": {"map_from_model": True}, "Q": {}}})
        self.assertIn('["tank"] = "A B",', code)
        self.assertIn('"P",', code)
        self.assertNotIn('"Q"', code)

    def test_what_the_computer_uses(self):
        code = build.equalizer({
            "aircraft": {"A": {**GOOD, "ai_jobs": ["fighter", "attack helicopter"]}, "B": {"ai": "never"}, "C": {"kind": "hidden"}, "D": {"mod": "example", "kind": "weapon"}},
            "ships": {"S": {"class": "Submarine", "ai": "earned", "side": "Primeva"}},
            "vehicles": {"V": {"ai": "rare", "stands_in_for": ["MBT", "MBT1"]}, "W": {"ai": "never"}}})
        for row in ('["A"] = (AiUse.Common, AiJob.Fighter | AiJob.AttackHelo),', '["B"] = (AiUse.AceOnly, AiJob.None),', '["S"] = "Primeva",',
                    '["V"] = new[] { "MBT", "MBT1" },'):
            self.assertIn(row, code)
        self.assertNotIn('"D"', code)
        self.assertNotIn('"W"', code)

    def check(self, equalizer):
        """What `build.py --check` says with Equalizer in that folder, or None if it passes."""
        with mock.patch.object(build, "EQUALIZER", equalizer), mock.patch("sys.argv", ["build.py", "--check"]), contextlib.redirect_stdout(io.StringIO()):
            try:
                build.main()
            except SystemExit as stop:
                return str(stop)

    def test_the_check_fails_when_equalizer_is_behind_or_missing(self):
        with tempfile.TemporaryDirectory(dir=units.ROOT.parent) as folder:
            table = Path(folder) / "UnitTables.cs"
            table.write_text(build.equalizer(units.load()), encoding="utf-8", newline="\n")
            self.assertIsNone(self.check(Path(folder)))
            table.write_text("old", encoding="utf-8")
            self.assertIn(f"{Path(folder).name}/UnitTables.cs", self.check(Path(folder)))
        self.assertIn("git clone", self.check(Path(folder)))

    def test_a_hidden_variant_gets_no_rule(self):
        self.assertNotIn("AircraftRule(", code := build.modpack_balance({"aircraft": {"Example1": {"name": "F-1", "mod": "example", "kind": "hidden"}}, "ships": {}, "vehicles": {}}), code)


if __name__ == "__main__":
    unittest.main()
