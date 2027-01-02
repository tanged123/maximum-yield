using System.Collections.Generic;
using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// Makes landing gear survive more.
/// The J-36's struts may compress only 0.19 to 0.20 m, against 0.5 to 0.7 m on the game's own jets. Its springs carry its
/// weight easily, but its main gear breaks when it touches down at about 4 m/s, half of what the game's jets survive.
/// The MiG-29s and the A-10E lost their legs on AI take-offs, when the nose or tail came down hard on the runway.
/// </summary>
internal static class GearLimit
{
    internal const string J36Key = "Eroge_J36_Yulong";

    // Gives the main gear about the FS-12's touchdown limit (7 to 9 m/s) and stays inside the 0.42 m nose strut's travel.
    internal const float J36LimitM = 0.4f;

    /// <summary>
    /// How much stiffer the springs and dampers of the sturdy types are. With the longer limit below, the MiG-29's main gear
    /// survives a drop at about 17 m/s instead of 10. Its joints still hold: a hard landing loads them to a quarter of their limit.
    /// </summary>
    internal const float Stiffer = 1.5f;

    /// <summary>The share of its travel a strut of the sturdy types may use before it breaks. At the end of it the wheel finds no ground.</summary>
    internal const float UsableTravel = 0.98f;

    private static readonly HashSet<string> Sturdy = new() { "mig29_Fulcrum", "mig29smt_Fulcrum", "MY_MiG29K", "A10E_Thunderbolt" };

    internal static bool IsSturdy(Aircraft aircraft) =>
        Plugin.SturdyGear.Value && aircraft != null && aircraft.definition != null && Sturdy.Contains(aircraft.definition.jsonKey);

    internal static void AfterAwake(Aircraft ___aircraft, float ___suspensionTravel, ref float ___maxCompression, ref float ___springRate, ref float ___dampingRate)
    {
        if (Plugin.StrongerJ36Gear.Value && ___aircraft != null && ___aircraft.definition != null && ___aircraft.definition.jsonKey == J36Key)
            ___maxCompression = Mathf.Max(___maxCompression, J36LimitM);
        if (!IsSturdy(___aircraft))
            return;
        ___maxCompression = Mathf.Max(___maxCompression, ___suspensionTravel * UsableTravel);
        ___springRate *= Stiffer;
        ___dampingRate *= Stiffer;
    }
}
