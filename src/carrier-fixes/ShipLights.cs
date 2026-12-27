using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// The Charles de Gaulle is built from the Penumbra carrier. The hull is swapped, but the navigation lights only move in with
/// the ship's length. The Penumbra's island stands on another spot, so its pair hangs in the air beside the smaller ship.
/// This puts them on the new island and bow, before the first ship appears.
/// </summary>
internal static class ShipLights
{
    /// <summary>
    /// Places in metres, seen from the ship model's own origin: starboard, up, forward. Measured on the mod's hull: the
    /// island's walls are 9.0 and 25.4 m to starboard at bridge height, and the deck is 19.4 m up.
    /// </summary>
    internal static readonly Dictionary<string, Vector3> Places = new Dictionary<string, Vector3>
    {
        ["nav_light_red"] = new Vector3(8.7f, 34f, 42f),
        ["nav_light_green"] = new Vector3(25.65f, 34f, 42f),
        ["bow_nav_light_red"] = new Vector3(-12.2f, 19.6f, 120f),
        ["bow_nav_light_green"] = new Vector3(13.2f, 19.6f, 120f),
    };

    internal const string HullName = "R91Damage";

    /// <summary>Runs after the mod has fitted the new hull and its deck lights. The first argument is the ship's prefab.</summary>
    internal static void AfterFitting(Transform __0)
    {
        if (Plugin.LightsOnHull.Value) Place(__0.Find(HullName), __0.GetComponentsInChildren<Transform>(true));
    }

    /// <summary>Moves the four lights among these parts to their places on the hull, or none of them if one is missing.</summary>
    internal static void Place(Transform hull, IEnumerable<Transform> parts)
    {
        Transform[] lights = parts.Where(part => Places.ContainsKey(part.name)).ToArray();
        if (hull == null || lights.Length != Places.Count)
        {
            Plugin.Log.LogWarning($"Charles de Gaulle: found {lights.Length} of {Places.Count} navigation lights{(hull == null ? " and no hull" : "")}, so they stay where they are.");
            return;
        }
        foreach (Transform light in lights) light.position = hull.TransformPoint(Places[light.name]);
        Plugin.Log.LogInfo($"Charles de Gaulle: put {lights.Length} navigation lights on its bow and island");
    }
}
