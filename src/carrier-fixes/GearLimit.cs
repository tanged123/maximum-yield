using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// The J-36's struts may compress only 0.19 to 0.20 m, against 0.5 to 0.7 m on the game's own jets. Its springs carry its
/// weight easily, but its main gear breaks when it touches down at about 4 m/s, half of what the game's jets survive.
/// </summary>
internal static class GearLimit
{
    internal const string J36Key = "Eroge_J36_Yulong";

    // Gives the main gear about the FS-12's touchdown limit (7 to 9 m/s) and stays inside the 0.42 m nose strut's travel.
    internal const float J36LimitM = 0.4f;

    internal static void AfterAwake(Aircraft ___aircraft, ref float ___maxCompression)
    {
        if (Plugin.StrongerJ36Gear.Value && ___aircraft != null && ___aircraft.definition != null && ___aircraft.definition.jsonKey == J36Key)
            ___maxCompression = Mathf.Max(___maxCompression, J36LimitM);
    }
}
