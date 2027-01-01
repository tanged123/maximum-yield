using System.Collections.Generic;

namespace Bustard;

/// <summary>
/// What every part of the Bustard weighs, how much it lifts and slows, and where. The CI-22 is a third as heavy and has other shapes,
/// so nothing of it is scaled: each part gets its own numbers. They balance the empty aircraft, a full tank and a load in the hold all
/// ahead of the wings' lift. Only numbers. model/speeds.py reads them and works out how it flies.
/// </summary>
internal static class PartRules
{
    /// <summary>One part, seen from above the right side. Places are the model's, in metres, and are mirrored for the left side.</summary>
    internal readonly struct Entry
    {
        /// <summary>In kg, m² and m².</summary>
        internal readonly float Mass, Wing, Drag;
        /// <summary>Where it weighs, and where it lifts.</summary>
        internal readonly float X, Y, Z, LiftX, LiftY, LiftZ;

        internal Entry(float mass, float wing, float drag, float x, float y, float z)
            : this(mass, wing, drag, x, y, z, x, y, z) { }

        internal Entry(float mass, float wing, float drag, float x, float y, float z, float liftX, float liftY, float liftZ)
        {
            Mass = mass;
            Wing = wing;
            Drag = drag;
            X = x;
            Y = y;
            Z = z;
            LiftX = liftX;
            LiftY = liftY;
            LiftZ = liftZ;
        }
    }

    /// <summary>By the part's name without its side. "$" is the aircraft itself.</summary>
    internal static readonly Dictionary<string, Entry> Parts = new Dictionary<string, Entry>
    {
        ["$"] = new Entry(1000f, 0f, .5f, 0f, -.2f, -.4f),
        ["propHub"] = new Entry(450f, 0f, .2f, 2.66f, .4f, 1.2f),
        ["cockpit_R"] = new Entry(450f, 1f, .1f, 0f, -.3f, 2.4f, 0f, -.3f, 3f),
        ["cockpit_F"] = new Entry(500f, 0f, .25f, 0f, -.5f, 3.5f),
        ["nose"] = new Entry(150f, 0f, .2f, 0f, -.8f, 5.1f),
        ["fuselage"] = new Entry(500f, 4f, .15f, 0f, -1f, -.3f, 0f, -1f, .7f),
        ["pylon"] = new Entry(100f, .5f, .03f, 1f, -.4f, -1.9f),
        ["intake"] = new Entry(300f, 0f, .05f, 0f, .9f, -.3f),
        ["wing1"] = new Entry(250f, 12f, .03f, 2.4f, .86f, -.1f),
        ["wing2"] = new Entry(180f, 8f, .02f, 4.9f, .8f, 0f),
        ["wing3"] = new Entry(110f, 8f, .02f, 6.9f, .76f, 0f),
        ["wingtip"] = new Entry(40f, 1f, .01f, 8.3f, .7f, .1f),
        ["aileron"] = new Entry(50f, 6f, 0f, 7f, .75f, -.8f, 7f, .75f, -.6f),
        ["flap"] = new Entry(60f, 3f, 0f, 3.5f, .8f, -1f, 3.5f, .8f, -.6f),
        ["nacelle"] = new Entry(280f, 0f, .25f, 1.4f, -1.3f, -.5f),
        ["tailboom"] = new Entry(180f, 0f, .08f, .4f, -.2f, -5.2f),
        ["vstab1"] = new Entry(60f, 1.6f, .01f, .05f, 1.6f, -6.2f),
        ["vstab2"] = new Entry(20f, .7f, 0f, .05f, .9f, -4.5f),
        ["rudder"] = new Entry(25f, 1.3f, 0f, .05f, 1.55f, -7.9f, .05f, 1.55f, -8.1f),
        ["hstab"] = new Entry(90f, 3.5f, .03f, 0f, 2.65f, -7.6f),
        ["elevator"] = new Entry(40f, 4f, .02f, 0f, 2.62f, -8.4f, 0f, 2.62f, -8.5f)
    };

    /// <summary>Of the whole aircraft, in kg: without fuel and load, and the fuel.</summary>
    internal const float EmptyWeight = 6640f, Fuel = 1500f;

    /// <summary>What each tank holds (kg): two under the floor of the hold, and one in the inner and middle part of each wing.</summary>
    internal const float FrontTank = 300f, FloorTank = 300f, InnerTank = 300f, MiddleTank = 150f;

    /// <summary>The main legs' springs and dampers: newtons for each metre, and for each metre a second.</summary>
    internal const float MainSpring = 360000f, MainDamping = 40000f;

    /// <summary>
    /// How much stronger than the CI-22's the joints of the side pods are, which carry the main legs. Three times, as for the other
    /// parts, was less than a leg can push at a bump, and it tore the pod off. Now the leg gives way first.
    /// </summary>
    internal const float StrongerPod = 8f;

    /// <summary>What each flap adds to the wing when it is down, with the blowers that keep the air on it (m²).</summary>
    internal const float FlapArea = 7f;

    /// <summary>Of each engine (W), its propeller's reach (m), speed (rpm) and most torque (Nm).</summary>
    internal const float Power = 2.0e6f, Reach = 1.45f, Turns = 2100f, Torque = 16000f;

    /// <summary>The name of a part without its side: "wing1" for "wing1_L". "cockpit_R" is the rear cockpit and has none.</summary>
    internal static string Bare(string part) => part != "cockpit_R" && (part.EndsWith("_L") || part.EndsWith("_R")) ? part.Substring(0, part.Length - 2) : part;

    /// <summary>-1 for a part on the left, 1 for one on the right, 0 for one in the middle.</summary>
    internal static int Side(string part) => Bare(part) == part ? 0 : part.EndsWith("_L") ? -1 : 1;
}
