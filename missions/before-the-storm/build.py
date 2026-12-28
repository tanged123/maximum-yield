#!/usr/bin/env python3
"""Writes the "Modpack Before the Storm" mission, a scenario for the Theater Command mod.

Usage: python missions/before-the-storm/build.py

README.md describes the mission. Edit the tables below, run this, commit the result.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import parts
import rts
from parts import BOSCALI, HVITSUND, PRIMEVA
from rts import DEPOT

OUT = Path(__file__).parent / "Modpack Before the Storm"

POLARIS, HOME, ENEMY_HOME, BLAIS, TORRDAL, MIDTISEN, VESTBREEN, STORVIDDA = (f"Hvitsund Strip {number}" for number in range(1, 9))

# Losing a home isn't the end by itself here: who holds Breen when the storm comes has won.
RULES = rts.rules(HOME, ENEMY_HOME, "GC Objectives Win")
# Millions for each side, beside two Gas Export Terminals that pay 25 a minute each. A research lab costs 600.
# A first guess, until a long match on an ordinary map has been measured.
FUNDS = 650

# ---------------------------------------------------------------- the clock, in minutes

STORM = 90
CALLS = [45, 20, 10, 5, 1]  # minutes left when the radio says so
WEATHER = [(30, 0.35, 5), (55, 0.55, 8), (72, 0.75, 12), (84, 0.95, 18)]  # minute, how bad from 0 to 1, wind in m/s
WEATHER_CHANGES = 5  # each time over so many minutes
FLANK_SETS_OFF, FLANK_CALL = 3, 8  # it needs about 17 minutes to Nordkapp
ICE_SETS_OFF, ICE_CALL = 40, 48  # about 20 minutes to Vestbreen

# ---------------------------------------------------------------- what stands there from the start

# Key, (x, height, z), heading. The airfield at Breen brings its own depot, and Nordkapp its own guns.
BASES = {
    BOSCALI: [(DEPOT, (-9431, 81.4, -19955), 0), ("Emplacement1_23mm", (-9221, 81.4, -20255), 90),
              ("Emplacement1_MANPADS", (-9641, 81.4, -20225), 300)],
    PRIMEVA: [("Emplacement1_23mm", (-11612, 1573.9, 21142), 200), ("Emplacement1_MANPADS", (-11324, 1573.9, 21053), 160),
              (DEPOT, (9061, 124.3, -18690), 200), ("Emplacement1_23mm", (9240, 124.3, -18706), 250),
              ("Emplacement1_MANPADS", (8893, 124.3, -18886), 250)],
}
# The income buildings. (x, height of the ground, z)
TERMINALS = {BOSCALI: [(-9551, 81.4, -19955), (-9671, 81.4, -19955)],
             PRIMEVA: [(-11446, 1573.9, 21072), (-11734, 1573.9, 21162)]}
# Theater Command leaves vehicles named "Column " or "Site " to the mission. Players see these names.
BREEN_GUARD = ["Linebreaker_SAM", "Linebreaker_SAM", "SPAAG2", "MBT1", "MBT1", "Linebreaker_IFV"]
BREEN_PLACES = [((-11427, 1573.9, 21423), 180), ((-11317, 1573.9, 21376), 180), ((-11538, 1573.9, 21469), 180),
                ((-11371, 1573.9, 20942), 200), ((-11337, 1573.9, 21482), 0), ((-11206, 1573.9, 21329), 90)]

# ---------------------------------------------------------------- columns and ships

# Where each one stands on the road, the first vehicle first: (x, height of the road, z), heading. 22 m between them.
VANGUARD_ROAD = [
    ((-11049.5, 95.1, -19424.3), 301), ((-11031.7, 94.6, -19437.1), 301), ((-11013.8, 94.3, -19449.9), 301),
    ((-10995.9, 93.8, -19462.7), 301), ((-10978.0, 93.2, -19475.5), 301), ((-10960.1, 92.6, -19488.2), 301),
    ((-10942.2, 91.8, -19501.0), 301), ((-10924.3, 91.0, -19513.8), 301), ((-10910.7, 90.1, -19530.1), 322)]
FLANK_ROAD = [
    ((-2408.2, 137.4, -18150.3), 269), ((-2386.3, 137.1, -18152.9), 269), ((-2364.5, 136.9, -18155.4), 269),
    ((-2342.6, 136.7, -18158.0), 269), ((-2320.8, 136.6, -18160.6), 269), ((-2299.0, 136.4, -18163.4), 284),
    ((-2278.5, 136.3, -18171.5), 284), ((-2258.0, 136.2, -18179.5), 284), ((-2237.6, 136.2, -18187.6), 284)]
ICE_ROAD = [
    ((-20468.1, 834.8, 2177.5), 69), ((-20489.0, 835.1, 2170.5), 69), ((-20510.0, 835.6, 2164.1), 73),
    ((-20531.2, 836.0, 2158.2), 73), ((-20552.4, 836.4, 2152.4), 73), ((-20573.6, 836.7, 2146.6), 73),
    ((-20594.8, 837.2, 2140.7), 73), ((-20616.0, 837.7, 2134.9), 73), ((-20637.2, 838.1, 2129.1), 73),
    ((-20658.5, 838.4, 2123.2), 73), ((-20679.7, 838.8, 2117.4), 73), ((-20700.9, 839.4, 2112.1), 85)]
VANGUARD = ["LCV45"] + ["MBT"] * 3 + ["AFV8_IFV"] * 2 + ["AFV8_APC"] * 2 + ["HLT-M"]
FLANK = ["MBT1"] * 3 + ["Linebreaker_IFV"] * 2 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Truck2-M"]
ICE = ["MBT1"] * 5 + ["Linebreaker_IFV"] * 3 + ["Linebreaker_APC"] * 2 + ["SPAAG1", "Linebreaker_SAM"]
# Key, x, z: off the coast, south of Nordkapp
CARRIER_GROUP = [("FleetCarrier1", -8000, -33000), ("Destroyer1", -6400, -34000), ("Frigate1", -9000, -31500)]

DESCRIPTION = """A scenario for Theater Command: open the command view and lead the whole army.

In ninety minutes the polar storm closes the ice for the winter. Whoever holds Breen then keeps the whole coast until spring.

You hold Nordkapp on the shore, with a carrier group behind you. Primeva has Breen, high on the ice, and Polaris Field on your \
flank, and a column from there is already on the road to you. The way up goes by Vestbreen and Blåis: seventy-five kilometres, \
which is hours of fighting for tanks alone. Bring troops up by air, while the weather still lets you.

Hold Breen when the clock runs out, and you win. Hold Breen and Polaris Field together, and you win at once. You lose if \
Nordkapp falls, or if Breen isn't yours when the storm comes.

One player or co-op. You can fly yourself whenever you like."""


def build():
    story = rts.Scenario()
    story.bases(BASES)
    story.terminals(TERMINALS)
    story.guards("Site guard", PRIMEVA, BREEN_GUARD, BREEN_PLACES)
    story.guards("Vanguard", BOSCALI, VANGUARD, VANGUARD_ROAD)
    story.fleet("Task force", BOSCALI, CARRIER_GROUP, 0)
    flank = story.column("Column Coast", PRIMEVA, FLANK, FLANK_ROAD, HVITSUND[HOME][0])
    ice = story.column("Column Ice", PRIMEVA, ICE, ICE_ROAD, HVITSUND[VESTBREEN][0])

    story.begin(["Begin"])
    briefs = story.brief(
        (6, "Command: the storm is ninety minutes away. When it comes, Breen must be ours."),
        (45, "Command: your vanguard is on the road north. Vestbreen is the first step."),
        (120, "Command: tanks are slow up there. Think about helicopters and transports early."))

    # Part 1: the two attacks. In between, the enemy's own commander does what it likes.
    attacks = story.attack("Coast", flank, FLANK_SETS_OFF, FLANK_CALL,
                           "Command: a column from Polaris Field is coming along the coast, about twelve minutes from Nordkapp.",
                           "Command: the coast road is clear. Polaris Field has little left to send.")
    attacks += story.attack("Ice", ice, ICE_SETS_OFF, ICE_CALL,
                            "Command: tanks are coming down off the ice, twelve minutes from Vestbreen. Hold that strip!",
                            "Command: their attack down the ice is broken. The way up is open.")
    for name, base, title, text in (
            ("Vestbreen", VESTBREEN, "TAKE VESTBREEN", "Command: Vestbreen is ours. Next is Blåis, thirty-three kilometres up the ice."),
            ("Blais", BLAIS, "TAKE BLÅIS", "Command: we hold Blåis. From there you can see Breen on a clear day."),
            ("Polaris", POLARIS, "", "Command: Polaris Field has fallen. Our flank is safe, and now they are alone up there.")):
        story.take(name, base, [f"Say {name}"], title=title)
        story.say(f"Say {name}", text)
    story.take("Breen", ENEMY_HOME, ["Say Breen", "Watch Breen"], title="TAKE BREEN AND HOLD IT")
    story.say("Say Breen", "Command: Breen is ours! Dig in, and don't let go of it until the storm is here.")
    story.start("Watch Breen", "Breen lost")
    story.take("Breen lost", ENEMY_HOME, ["Say Breen lost"], side=PRIMEVA)
    story.say("Say Breen lost", "Command: they have Breen again. Get it back before the storm!")

    # Part 2: the weather, and the clock.
    weather = []
    for number, (minute, bad, wind) in enumerate(WEATHER, 1):
        weather.append(f"Weather {number}")
        story.wait(weather[-1], 60 * minute, [f"Change weather {number}"])
        story.weather(f"Change weather {number}", WEATHER_CHANGES, weather=bad, windSpeed=float(wind),
                      cloudAltitude=2800.0 - 250 * number)
    clocks = ["Storm", *story.clock("The storm comes within {}", STORM, CALLS, "Weather station: {} until the storm.")]
    story.wait("Storm", 60 * STORM, ["End other ways", "Ask for Breen"])
    story.start("Ask for Breen", "Breen held", "Breen not held")
    story.take("Breen held", ENEMY_HOME, ["End doubt", "Say held", "Boscali wins"])
    story.stop("End doubt", "Breen not held")
    story.say("Say held", "Command: the storm is here, and Breen is ours. The coast is safe until spring. Well done.")
    story.wait("Breen not held", 5, ["End hope", "Say not held", "Primeva wins"], side=PRIMEVA)
    story.stop("End hope", "Breen held")
    story.say("Say not held", "Command: the storm is here, and Breen is theirs. Everyone back to the ships.")

    # The other ends.
    story.stop("End other ways", "Breen and Polaris", "Nordkapp", "Breen", "Breen lost")
    story.take("Breen and Polaris", [ENEMY_HOME, POLARIS], ["End clock", "Say both", "Boscali wins"],
               title="OR HOLD BREEN AND POLARIS FIELD TOGETHER")
    story.say("Say both", "Command: Breen and Polaris Field, both ours! They are leaving the ice. It's over.")
    story.take("Nordkapp", HOME, ["End clock", "Say Nordkapp", "Primeva wins"], side=PRIMEVA)
    story.say("Say Nordkapp", "Command: Nordkapp has fallen. The carrier takes on whoever can still fly.")
    story.stop("End clock", *clocks)
    story.end("Boscali wins", 12)
    story.end("Primeva wins", 12)
    story.start("Begin", *briefs, *attacks, "Vestbreen", "Blais", "Polaris", "Breen", "Breen and Polaris", "Nordkapp",
                "Storm", f"Within {STORM}", *weather)

    (x, _, z), (enemy_x, _, enemy_z) = HVITSUND[HOME][0], HVITSUND[ENEMY_HOME][0]
    return story.mission(
        "bs.hvitsund", HVITSUND, RULES, DESCRIPTION, FUNDS,
        held={HOME: BOSCALI, ENEMY_HOME: PRIMEVA, POLARIS: PRIMEVA},
        views=[((x, 1100, z), 340), ((enemy_x, 2600, enemy_z), 180)],
        # Ninety minutes take the clock from noon to the last light.
        environment={"timeOfDay": 11.0, "timeFactor": 1.0, "weatherIntensity": 0.1, "cloudAltitude": 2800.0,
                     "windSpeed": 3.0, "windHeading": 200.0})


if __name__ == "__main__":
    parts.write(OUT, build())
