using System.Linq;

namespace F15Eagle
{
    /// <summary>What tells the two aircraft of this plugin apart. Everything else they share.</summary>
    internal sealed class Variant
    {
        internal static readonly Variant Strike = new Variant
        {
            Key = "F15E_StrikeEagle", Name = "F-15E Strike Eagle", Code = "F-15E", NetworkId = 0x15E0EA61,
            Description = "The two-seat strike version of the F-15. Conformal tanks along the fuselage carry most of its bombs and extra fuel, " +
                "and the wing pylons take the heavy weapons. It has no thrust vectoring and turns worse with a full load, but it still defends itself well.",
            Price = 95f, Rank = 4, RadarSize = 0.75f, RadarRange = 45000f, AntiAir = 0.7f, AntiSurface = 0.8f,
            HasTanks = true, Paint = 0,
            EmptyMass = 14900f, Fuel = 7300f, MaxWeight = 36740f, Speed = 1600f, StallSpeed = 250f, Agility = 8f,
            Dry = 68000f, Burner = 46000f, DryFuel = 0.52f, BurnerFuel = 4.9f,
            Answer = new[] { 4f, 30f, 25f, 215f, 20f, 970f, 16.2f, 2.5f, 1480f, 4.1f, 6.2f, 215f, 23f, 2.3f, -0.05f, -0.11f }
        };

        /// <summary>Its key has a C in it because the first version was a single-seater. Missions and settings use it.</summary>
        internal static readonly Variant Plain = new Variant
        {
            Key = "F15C_Eagle", Name = "F-15D Eagle", Code = "F-15D", NetworkId = 0x15C0EA61,
            Description = "The classic air superiority fighter in its two-seat version, without the conformal tanks and targeting pods of the F-15E. " +
                "It is light, climbs hard and carries up to twelve missiles, but it has an older radar, no stealth and very little for ground targets.",
            Price = 75f, Rank = 3, RadarSize = 0.7f, RadarRange = 40000f, AntiAir = 0.9f, AntiSurface = 0.2f,
            HasTanks = false, Paint = 1,
            EmptyMass = 12973f, Fuel = 6100f, MaxWeight = 30845f, Speed = 1650f, StallSpeed = 230f, Agility = 9f,
            Dry = 65300f, Burner = 40400f, DryFuel = 0.5f, BurnerFuel = 4.6f,
            Answer = new[] { 4f, 30f, 25f, 225f, 20f, 1113f, 18.6f, 2.5f, 1679f, 4.57f, 6.2f, 245f, 26f, 2.3f, -0.05f, -0.11f }
        };

        internal static readonly Variant[] All = { Strike, Plain };

        internal string Key { get; private set; }
        internal string Name { get; private set; }
        internal string Code { get; private set; }
        internal string Description { get; private set; }

        /// <summary>How the network tells this aircraft from others. Any number will do that no other mod uses.</summary>
        internal int NetworkId { get; private set; }

        /// <summary>Millions, and the rank for a free one. Modpack Balance leaves both alone.</summary>
        internal float Price { get; private set; }
        internal int Rank { get; private set; }

        /// <summary>The F-15EX has 0.6, and sees a large fighter at 50 km.</summary>
        internal float RadarSize { get; private set; }
        internal float RadarRange { get; private set; }

        /// <summary>What it is good at. AI pilots judge a threat by this, and Equalizer chooses its job by it.</summary>
        internal float AntiAir { get; private set; }
        internal float AntiSurface { get; private set; }

        /// <summary>Conformal tanks with their weapon stations, and the two targeting pods.</summary>
        internal bool HasTanks { get; private set; }

        /// <summary>Which of the paints it wears unless the player picks the other.</summary>
        internal int Paint { get; private set; }

        /// <summary>Kilograms, km/h, and the G that the fly-by-wire allows.</summary>
        internal float EmptyMass { get; private set; }
        internal float Fuel { get; private set; }
        internal float MaxWeight { get; private set; }
        internal float Speed { get; private set; }
        internal float StallSpeed { get; private set; }
        internal float Agility { get; private set; }
        internal const float Pull = 9f;

        /// <summary>For each engine: newtons dry and what the afterburner adds, and kilograms of fuel a second for both.</summary>
        internal float Dry { get; private set; }
        internal float Burner { get; private set; }
        internal float DryFuel { get; private set; }
        internal float BurnerFuel { get; private set; }

        /// <summary>
        /// The pack's flight control tuning: how the aircraft should answer the stick, then what one unit of stick, rudder or
        /// drift does to it at 220 m/s. The plain one's were worked out from its weights and surfaces the way the pack did for
        /// the F-15EX. The heavier strike version answers 13% less.
        /// </summary>
        internal float[] Answer { get; private set; }

        internal static Variant Of(string key) => All.FirstOrDefault(variant => variant.Key == key);
    }
}
