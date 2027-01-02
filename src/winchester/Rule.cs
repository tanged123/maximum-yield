using UnityEngine;

namespace Winchester;

/// <summary>
/// When an aircraft is done fighting. Public, because the RTS mode asks it about the aircraft that fly its orders, by name:
/// keep <c>Winchester.Rule.IsSpent(Aircraft)</c> as it is.
/// </summary>
public static class Rule
{
    /// <summary>
    /// How long after its last launch an aircraft still fights, in seconds. Some missiles need the aircraft's radar or laser on the
    /// target until they hit.
    /// </summary>
    internal const float Guiding = 15f;

    /// <summary>
    /// Whether a computer-flown jet took off with missiles, bombs or rockets, has used them all and has only its gun left. Never true
    /// for helicopters, drones, aces, and aircraft that have work to do without missiles, such as an A-10 or a jammer.
    /// </summary>
    public static bool IsSpent(Aircraft aircraft)
    {
        if (!Plugin.IsOn || OtherMods.ReloadsInFlight || aircraft == null || aircraft.disabled || aircraft.Player != null) return false;
        // Cheapest first: almost every aircraft that is asked about still has something under its wings.
        if (!IsEmpty(aircraft) || UnitTables.FightsOn.Contains(aircraft.definition.jsonKey)) return false;
        return aircraft.pilots != null && aircraft.pilots.Length > 0 && aircraft.pilots[0].pilotType == Pilot.PilotType.Plane && !OtherMods.IsAce(aircraft);
    }

    private static bool IsEmpty(Aircraft aircraft)
    {
        bool hadSome = false;
        foreach (WeaponStation station in aircraft.weaponStations)
        {
            WeaponInfo weapon = station.WeaponInfo;
            if (weapon == null) continue;
            if (station.Cargo || weapon.cargo || weapon.troops || weapon.mountedUnit || weapon.sling)
            {
                if (station.Ammo > 0) return false; // something to deliver
                continue;
            }
            if (!IsStrike(weapon)) continue;
            if (station.Ammo > 0 || station.SalvoInProgress) return false;
            if (station.FullAmmo <= 0) continue;
            hadSome = true;
            if (Time.timeSinceLevelLoad - station.LastFiredTime < Guiding) return false;
        }
        return hadSome;
    }

    /// <summary>
    /// A weapon worth staying for: a missile, bomb, rocket or laser. The game's pilots never fire one without a rating, such as a
    /// camera pod, and a jammer alone doesn't make a fighter dangerous.
    /// </summary>
    private static bool IsStrike(WeaponInfo weapon)
    {
        RoleIdentity rating = weapon.effectiveness;
        return !weapon.gun && !weapon.jammer && !weapon.jato && rating.antiAir + rating.antiSurface + rating.antiMissile + rating.antiRadar > 0f;
    }
}
