using System.Reflection;
using HarmonyLib;
using Undertow.Platform;
using UnityEngine;

namespace UndertowCompat;

/// <summary>
/// Keeps Undertow's submarines alive under the mod Nuclear Ocean. That mod replaces how ships float, and it sinks every ship
/// that lies more than about 2 m deep, which for a submarine means every dive. Undertow's own exception for its
/// submarines doesn't help, because Nuclear Ocean's rule runs as well.
/// Nuclear Ocean leaves ships on lakes to the game, so here its question "is this inland water?" gets a yes for a
/// submarine. Each of its rules for ships asks with the ship's exact position.
/// </summary>
internal static class Ocean
{
    internal const string Guid = "neutral.nuclearocean";

    internal static void Install(Harmony harmony, Assembly mod)
    {
        harmony.Patch(Patching.Method(Patching.Type(mod, "NuclearOcean.WaveField"), "GetLocalWaterSurfaceY"),
            postfix: Patching.Own(typeof(Ocean), nameof(AfterWaterLookup)));
    }

    private static void AfterWaterLookup(Vector3 worldPos, ref bool isInlandWater)
    {
        if (!isInlandWater) isInlandWater = IsSubmarineAt(worldPos);
    }

    private static bool IsSubmarineAt(Vector3 position)
    {
        foreach (SubmarinePlatform submarine in SubmarineRegistry.All)
        {
            if (submarine != null && submarine.Ship != null && submarine.Ship.transform.position == position) return true;
        }
        return false;
    }
}
