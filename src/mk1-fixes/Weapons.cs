namespace Mk1Fixes;

/// <summary>Names, descriptions, prices and weights of the four weapons, which the author left empty or at zero.</summary>
internal static class Weapons
{
    /// <summary>In millions. A salvo of 32 small missiles costs 2.5; compare 14 for one Multi-Purpose Burst Missile.</summary>
    internal const float BurstPrice = 10f;

    /// <summary>In millions. Compare 28 for the GPO-N (1.5kt), whose blast it has, and 15 for the AIR-2 Genie.</summary>
    internal const float RailgunShotPrice = 6f;

    internal static void Describe(WeaponMount railgun, WeaponMount burst, WeaponMount bomb, WeaponMount missile)
    {
        if (railgun?.info != null)
        {
            Name(railgun.info, "Cordium Railgun", "Railgun",
                "One shot at 3000 m/s that aims itself at the selected target while it is within 5 degrees of the nose. "
                + "It goes off like a 1.5 kiloton bomb, shock wave included, on what it hits or as it passes close to an enemy. Friends inside the blast are hurt too. "
                + $"Within {Railgun.ArmedFrom / 1000f:0.0} km only a direct hit sets it off. Range 30 km, 20 seconds between shots.");
            railgun.mountName = $"Cordium Railgun (1.5kt), {Tuning.Shots} rounds";
            railgun.ammo = Tuning.Shots;
            railgun.info.costPerRound = RailgunShotPrice;
            // Weapons whose rounds weigh nothing get none back, neither from the base nor from Ace Combat Reloads.
            railgun.info.massPerRound = 160f;
            railgun.mass = 1860f; // 900 kg and 6 rounds of 160 kg
            railgun.info.targetRequirements.maxRange = 30000f;
            railgun.info.pierceDamage = 2500f;
            railgun.info.blastDamage = Railgun.Yield; // only shown: the hangar reads the yield here
            railgun.info.muzzleVelocity = railgun.info.maxSpeed = 3000f;
        }
        if (burst?.info != null)
        {
            Name(burst.info, "BML-U Burst Missile Launcher", "BML-U",
                "Fires 32 small optically guided missiles upwards, spread over all selected targets within 7 km. "
                + "Jets above 1400 km/h are hard for them to hit, and air defences can shoot them down. Four salvos, 20 seconds apart. "
                + $"It also fires by itself at missiles that home in on you, {Defence.PerThreat} at each, and opens a new salvo for them when it has to.");
            burst.mountName = $"BML-U ({Tuning.Salvos} x {4 * Tuning.CellsPerBank} missiles)";
            burst.ammo = Tuning.Salvos;
            burst.emptyCost = BurstPrice;
            burst.info.massPerRound = 320f; // a salvo
            burst.mass = 1280f; // 128 missiles of 10 kg
            burst.info.effectiveness.antiSurface = burst.info.effectiveness.antiAir = 0.5f;
            burst.info.targetRequirements.maxRange = 7000f;
            burst.info.targetRequirements.minAlignment = 180f;
            burst.info.pierceDamage = 600f;
            burst.info.blastDamage = 40f;
        }
        if (bomb?.info != null)
        {
            Name(bomb.info, "EUFB (250kt)", "EUFB",
                "Experimental Uranium Freefall Bomb with 250 kilotons, one under each side. Free fall: be far away when it goes off.");
            bomb.mountName = "EUFB (250kt)";
        }
        if (missile?.info != null)
            missile.info.description = "The RAM-45 of the air defence ships and trucks, carried by an aircraft. Radar guided, range 15 km.";
    }

    private static void Name(WeaponInfo info, string name, string shortName, string description) =>
        (info.weaponName, info.shortName, info.description) = (name, shortName, description);
}
