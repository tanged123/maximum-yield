using System.Collections.Generic;

namespace Lawin;

/// <summary>
/// What every part of the Lawin weighs, how much it lifts and slows, and where. The T/A-30 is about as heavy, but its engines, wheels and
/// wings are elsewhere, so nothing of it is scaled: each part gets its own numbers. They balance the empty aircraft, full tanks and a load
/// under the wings all ahead of the lift. Only numbers. model/speeds.py reads them and works out how it flies.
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
        ["$"] = new Entry(900f, 1.5f, .1f, 0f, -.15f, .6f, 0f, 0f, .4f),
        ["cockpit_R"] = new Entry(520f, .8f, .04f, 0f, -.1f, 3.1f, 0f, 0f, 2.8f),
        ["cockpit_F"] = new Entry(620f, 1f, .08f, 0f, -.1f, 5.1f, 0f, 0f, 4.8f),
        ["nose"] = new Entry(200f, 0f, .04f, 0f, -.25f, 7.2f),
        ["fuselage_R"] = new Entry(150f, 1f, .02f, 0f, .4f, -2.3f, 0f, .4f, -1.5f),
        ["tail"] = new Entry(160f, 0f, .06f, 0f, 0f, -5.1f),
        ["wingroot1"] = new Entry(60f, 1f, 0f, 1.1f, .35f, 1.8f),
        ["wingroot2"] = new Entry(200f, 3.4f, .01f, 1.25f, .33f, .1f, 1.25f, .33f, .3f),
        ["wing1"] = new Entry(190f, 6f, .01f, 2.2f, .28f, -.2f, 2.2f, .28f, .2f),
        ["wing2"] = new Entry(110f, 4.2f, .01f, 3.4f, .22f, -.6f, 3.4f, .22f, -.15f),
        ["wingtip"] = new Entry(40f, 1.6f, .01f, 4.2f, .17f, -.9f, 4.2f, .17f, -.8f),
        ["aileron"] = new Entry(30f, 1.8f, 0f, 3.5f, .2f, -1.6f, 3.5f, .2f, -1f),
        ["flap"] = new Entry(40f, 1.8f, .01f, 2f, .29f, -1.5f, 2f, .29f, -.7f),
        ["engine"] = new Entry(620f, 0f, .02f, .35f, -.1f, -2.8f),
        ["intake"] = new Entry(120f, .4f, .06f, .85f, -.05f, 1.9f),
        ["nozzle"] = new Entry(100f, 0f, .02f, .3f, 0f, -4.9f),
        ["hstab"] = new Entry(30f, .5f, .005f, .42f, -.6f, -4.3f),
        ["elevator"] = new Entry(50f, 2.6f, .01f, 1.4f, -.12f, -5.2f, 1.4f, -.12f, -5.1f),
        ["vstab1"] = new Entry(40f, 0f, .01f, .05f, 1f, -4f),
        ["vstab2"] = new Entry(25f, 1.5f, .02f, .05f, 1.9f, -4.6f, .05f, 1.7f, -4.4f),
        ["rudder"] = new Entry(15f, 1f, 0f, .05f, 1.6f, -5.3f)
    };

    /// <summary>Of the whole aircraft, in kg: without fuel and load, and the fuel.</summary>
    internal const float EmptyWeight = 5890f, Fuel = 2300f;

    /// <summary>What each tank holds (kg): two behind the cockpit, one beside each half of the engine and two in each wing.</summary>
    internal const float FrontTank = 500f, RearTank = 300f, BackTank = 200f, EngineTank = 250f, RootTank = 200f, WingTank = 200f;

    /// <summary>Of each half of the engine, in N.</summary>
    internal const float Thrust = 38000f;

    /// <summary>What each flap adds to the wing when it is down (m²).</summary>
    internal const float FlapArea = 3f;

    /// <summary>The name of a part without its side: "wing1" for "wing1_L". "cockpit_R" and "fuselage_R" are rear parts and have none.</summary>
    internal static string Bare(string part) => part != "cockpit_R" && part != "fuselage_R" && (part.EndsWith("_L") || part.EndsWith("_R")) ? part.Substring(0, part.Length - 2) : part;

    /// <summary>-1 for a part on the left, 1 for one on the right, 0 for one in the middle.</summary>
    internal static int Side(string part) => Bare(part) == part ? 0 : part.EndsWith("_L") ? -1 : 1;
}
