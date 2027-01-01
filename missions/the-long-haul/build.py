#!/usr/bin/env python3
"""Writes the "Modpack The Long Haul" mission, a scenario for the Theater Command mod.

Usage: python missions/the-long-haul/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import rts
from parts import BOSCALI, INVERNO, PRIMEVA, override, vec
from rts import DEPOT

OUT = Path(__file__).parent / "Modpack The Long Haul"

HOME, ENEMY_HOME, TOWN = "Airbase7", "Airbase4", "Airport1"  # Badlands, Kuria, Pathara

RULES = rts.rules(HOME, ENEMY_HOME)
# Millions for each side, beside two Gas Export Terminals that pay 25 a minute each. A research lab costs 600.
# A first guess, until a long match on an ordinary map has been measured.
FUNDS = 650

# ---------------------------------------------------------------- the clock, in minutes

RAID_SETS_OFF, RAID_CALL = 2, 14  # it needs about 24 minutes to Badlands
AT_THE_LATEST = 40  # the convoy leaves then, whatever is on the road
AMBUSH_SETS_OFF, AMBUSH_CALL = 18, 28  # after the convoy left. It reaches Pathara about when the convoy does, after 45.
LIMIT = 75  # after the convoy left. Then Pathara gives up.
CALLS = [30, 15, 5, 1]  # minutes left when the radio says so

# ---------------------------------------------------------------- what stands there from the start

# Key, (x, height, z), heading
BASES = {
    BOSCALI: [(DEPOT, (15554, 849.1, -16155), 0), ("Emplacement1_23mm", (15074, 851.2, -15655), 60),
              ("Emplacement1_MANPADS", (15394, 847.7, -15855), 90)],
    PRIMEVA: [(DEPOT, (65363.8, 544.6, -22568.4), 0), ("Emplacement1_23mm", (65807, 543.3, -22557), 220),
              ("Emplacement1_MANPADS", (66167, 544.3, -22777), 180)],
}
# The income buildings. (x, height of the ground, z)
TERMINALS = {BOSCALI: [(15674, 849.1, -16215), (15494, 849.1, -16235)],
             PRIMEVA: [(65927, 543.1, -22517), (65987, 543.9, -22617)]}
GUARD = ["MBT", "MBT", "AFV8_IFV", "AFV8_IFV", "AFV8_APC", "AFV8_SAM"]
GUARD_PLACES = [((x, ground, z), 120) for x, ground, z in (
    (15334, 849.1, -15595), (15322, 849.1, -15595), (15174, 851.3, -15715), (15162, 851.3, -15715),
    (15074, 848.8, -15435), (15062, 848.8, -15435))]

# ---------------------------------------------------------------- the convoy

# On the road from Badlands to Pathara, 32 km before the town, the first vehicle first: (x, height of the road, z), heading.
CONVOY_ROAD = [
    ((26804.1, 666.2, -39782.5), 137), ((26786.9, 668.6, -39764.6), 133), ((26767.3, 670.8, -39749.2), 133),
    ((26746.3, 672.8, -39735.8), 124), ((26724.7, 674.6, -39723.4), 122), ((26704.1, 676.2, -39709.4), 122),
    ((26684.1, 677.8, -39694.5), 127), ((26665.0, 679.5, -39678.5), 127), ((26648.7, 681.2, -39659.8), 138),
    ((26633.9, 682.9, -39639.7), 138), ((26620.0, 684.7, -39619.1), 147), ((26607.5, 686.4, -39597.5), 147),
    ((26595.0, 688.1, -39575.9), 147)]
# Nobody can order vehicles named "Convoy ": they are the mission's. "Column " and "Site " are left alone by the commanders.
TRUCKS = ["HLT-M", "HLT-L"] * 5
ESCORT = ["AFV8_IFV", "AFV8_SAM", "AFV8_IFV"]  # the first drives ahead, the others behind
LOST = 0.7  # of the trucks. Then there is nothing left to bring.
# Only the trucks can take Pathara: it is as good as impossible for everybody else.
TOWN_DEFENCE, TRUCK_STRENGTH = 1e6, 1e5

# ---------------------------------------------------------------- what is in its way

BLOCKS = {
    "Site Pass": [
        ((33776.6, 663.2, -42217.3), 267), ((33806.6, 663.0, -42217.8), 267), ((33836.6, 662.9, -42218.2), 267),
        ((33866.4, 662.6, -42220.8), 275), ((33895.9, 662.2, -42226.2), 275), ((33925.4, 661.8, -42231.5), 275)],
    "Site Bridge": [
        ((40009.3, 607.6, -48986.4), 272), ((40039.3, 607.9, -48987.2), 272), ((40069.3, 608.1, -48988.1), 272),
        ((40099.3, 608.4, -48988.9), 272), ((40129.3, 608.7, -48989.8), 272), ((40159.3, 608.9, -48990.6), 272)],
}
BLOCK = ["MBT1", "Linebreaker_IFV", "MBT1", "SPAAG1", "Linebreaker_IFV", "Linebreaker_SAM"]
RAID_ROAD = [
    ((26381.9, 466.0, -16390.4), 49), ((26364.1, 468.0, -16403.1), 49), ((26347.3, 469.7, -16417.2), 51),
    ((26331.4, 471.3, -16432.3), 51), ((26315.9, 472.8, -16447.8), 39), ((26305.9, 474.3, -16467.3), 39),
    ((26300.6, 475.8, -16487.9), 14), ((26300.8, 477.5, -16509.9), 14), ((26310.3, 479.5, -16529.6), 346),
    ((26321.2, 481.6, -16548.5), 328)]
AMBUSH_ROAD = [
    ((56579.3, 655.2, -44545.1), 177), ((56576.6, 655.1, -44523.3), 171), ((56572.6, 654.9, -44501.6), 171),
    ((56568.6, 654.8, -44480.0), 171), ((56564.1, 654.7, -44458.5), 169), ((56559.3, 654.6, -44437.0), 169),
    ((56555.6, 654.5, -44415.3), 170), ((56552.7, 654.5, -44393.5), 170), ((56549.9, 654.5, -44371.7), 173),
    ((56547.8, 654.5, -44349.8), 173), ((56545.8, 654.5, -44327.9), 173), ((56544.8, 654.5, -44305.9), 176)]
RAID = ["MBT1"] * 3 + ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Truck2-M"]
AMBUSH = ["MBT1"] * 5 + ["Linebreaker_IFV"] * 4 + ["SPAAG1", "Linebreaker_SAM", "Truck2-M"]

DESCRIPTION = """A scenario for Theater Command: open the command view and lead the whole army.

Pathara has food for a few more days. Ten trucks with everything the town needs wait on the mountain road, thirty-two \
kilometres away, and Primeva has blocked that road twice.

You hold Badlands, Primeva holds Kuria. Clear both roadblocks and the convoy moves out. After forty minutes it leaves anyway, \
whatever is still on the road. From then on you can't give it orders: go ahead of it, watch the side roads, and keep the sky \
clear.

You win when the trucks reach Pathara. Only they can open the town for us. You lose if seven of the ten trucks are lost, if \
Badlands falls, or if the convoy takes longer than seventy-five minutes. Taking Kuria ends the war at once.

One player or co-op. You can fly yourself whenever you like."""


def build():
    story = rts.Scenario()
    story.bases(BASES)
    story.terminals(TERMINALS)
    story.guards("Home guard", BOSCALI, GUARD, GUARD_PLACES)
    trucks = story.guards("Convoy", BOSCALI, TRUCKS, CONVOY_ROAD[1:11])
    story.guards("Convoy escort", BOSCALI, ESCORT, [CONVOY_ROAD[0], *CONVOY_ROAD[11:]])
    for item in story.vehicles:
        if item["UniqueName"].startswith("Convoy "):  # they set off when the objective named here starts
            item["waypoints"] = [{"position": vec(*INVERNO[TOWN][0]), "objective": "Convoy on the road"}]
        if item["UniqueName"] in trucks:
            item["CaptureStrength"] = override(TRUCK_STRENGTH)
    blocks = [story.guards(name, PRIMEVA, BLOCK, road) for name, road in BLOCKS.items()]
    raid = story.column("Column Raid", PRIMEVA, RAID, RAID_ROAD, INVERNO[HOME][0])
    ambush = story.column("Column Ambush", PRIMEVA, AMBUSH, AMBUSH_ROAD, INVERNO[TOWN][0])

    story.begin(["Begin"])
    story.wait("Rain", 60 * 35, ["Rain comes"])
    story.weather("Rain comes", 6, weather=0.7)
    briefs = story.brief(
        (6, "Command: ten trucks for Pathara are waiting on the road. Two roadblocks are in their way. Clear them."),
        (45, "Command: you have forty minutes to clear the road. Then the convoy leaves anyway."))

    # Part 1: open the road.
    raids = story.attack("Raid", raid, RAID_SETS_OFF, RAID_CALL,
                         "Command: a column from Kuria is on the road to Badlands, about ten minutes out.",
                         "Command: the column from Kuria is finished. Badlands is safe for now.")
    for name, units, title, text in (
            ("Pass", blocks[0], "CLEAR THE ROADBLOCK AT THE PASS", "Command: the pass is clear."),
            ("Bridge", blocks[1], "CLEAR THE SECOND ROADBLOCK", "Command: the second roadblock is gone.")):
        story.kill(name, title, units, [f"Say {name}"])
        story.say(f"Say {name}", text)
    story.after("Road open", ["Pass", "Bridge"], ["Say open", "Drop the wait", "Go"])
    story.say("Say open", "Command: the road is open. Convoy, move out!")
    story.stop("Drop the wait", "At the latest")
    story.wait("At the latest", 60 * AT_THE_LATEST, ["Say late", "Drop the road", "Go"])
    story.say("Say late", "Command: we can't wait any longer. Convoy, move out. The road isn't clear, so go ahead of them!")
    story.stop("Drop the road", "Road open")

    # Part 2: the convoy. It is started once only, whichever way came first.
    story.start("Go", "Move out")
    story.wait("Move out", 8, ["Open Pathara", "Roll"])
    story.open_base("Open Pathara", TOWN, TOWN_DEFENCE)
    ambushes = story.attack("Ambush", ambush, AMBUSH_SETS_OFF, AMBUSH_CALL,
                            "Command: tanks from Kuria are driving for Pathara. They want to be there before the convoy!",
                            "Command: the ambush is broken. The road to Pathara is clear.")
    story.start("Roll", "Convoy on the road", "Pathara", "Halfway", *ambushes, "Too late", f"Within {LIMIT}")
    # It is there for the trucks only. Nobody plays on their side, so it never completes.
    story.reach("Convoy on the road", "", INVERNO[TOWN][0], 1, [], hidden=True)
    story.objectives[-1]["Faction"] = PRIMEVA
    story.wait("Halfway", 60 * 22, ["Say halfway"])
    story.say("Say halfway", "Command: the convoy should be about halfway now. Keep the road ahead of it clear.")
    story.lose("Some trucks lost", "", trucks, 0.3, ["Say some lost"])
    story.objectives[-1]["Hidden"] = True
    story.say("Say some lost", "Command: three trucks are gone. We need at least four of them in Pathara.")

    # The ends.
    clocks = ["Too late", *story.clock("Bring the convoy to Pathara within {}", LIMIT, CALLS,
                                       "Command: {} until Pathara gives up.")]
    story.wait("Too late", 60 * LIMIT, ["End hope", "Say too late", "Primeva wins"], side=PRIMEVA)
    story.say("Say too late", "Command: Pathara has surrendered. The convoy is turning around.")
    story.take("Pathara", TOWN, ["End clock", "Say Pathara", "Boscali wins"])
    story.say("Say Pathara", "Command: the trucks are in Pathara! They are unloading in the market square. Well done.")
    story.lose("Trucks lost", "", trucks, LOST, ["End clock", "Say trucks lost", "Primeva wins"])
    story.objectives[-1]["Hidden"] = True
    story.say("Say trucks lost", "Command: we've lost the convoy. Break off.")
    story.take("Kuria", ENEMY_HOME, ["End clock", "Say Kuria", "Boscali wins"], title="OR TAKE KURIA")
    story.say("Say Kuria", "Command: Kuria is ours! The road is safe all the way. Well done.")
    story.take("Badlands", HOME, ["End clock", "Say Badlands", "Primeva wins"], side=PRIMEVA)
    story.say("Say Badlands", "Command: Badlands has fallen. The convoy is on its own now.")
    story.stop("End clock", *clocks)
    story.stop("End hope", "Pathara", "Kuria", "Badlands", "Trucks lost")
    story.end("Boscali wins", 12)
    story.end("Primeva wins", 12)
    story.start("Begin", *briefs, "Rain", *raids, "Pass", "Bridge", "Road open", "At the latest", "Some trucks lost", "Trucks lost",
                "Kuria", "Badlands")

    (x, _, z), (enemy_x, _, enemy_z) = INVERNO[HOME][0], INVERNO[ENEMY_HOME][0]
    return story.mission(
        "Inland", INVERNO, RULES, DESCRIPTION, FUNDS, held={HOME: BOSCALI, ENEMY_HOME: PRIMEVA},
        views=[((x, 1900, z), 150), ((enemy_x, 1600, enemy_z), 210)],
        capturable=[name for name in INVERNO if name != TOWN],  # the convoy opens it
        environment={"timeOfDay": 7.0, "timeFactor": 1.0, "weatherIntensity": 0.55, "cloudAltitude": 3200.0,
                     "windSpeed": 4.0, "windHeading": 310.0})


if __name__ == "__main__":
    parts.write(OUT, build())
