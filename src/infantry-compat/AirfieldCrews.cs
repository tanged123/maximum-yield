using System;
using System.Reflection;
using HarmonyLib;

namespace InfantryCompat;

/// <summary>
/// From 0.9.31 on the mod puts service crews with carts at every airfield near the camera, and beside every aircraft that starts
/// parked. They are only for show, so they are left out like the crews on ships. Older versions have none.
/// </summary>
internal static class AirfieldCrews
{
    internal static void LeaveOut(Harmony harmony, Assembly infantry)
    {
        Type crews = infantry.GetType("NOInfantry.Squads.AirfieldCrew");
        if (crews == null) return;
        harmony.Patch(Patching.Method(crews, "Discover"), Patching.Own(typeof(Patching), nameof(Patching.Skip)));
        Patching.Remove(harmony, Patching.Type(infantry, "GroundAircraftSpawn"));
    }
}
