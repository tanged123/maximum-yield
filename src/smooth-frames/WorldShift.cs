using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Once the camera is 1,024 m from the centre of the scene, the game moves the whole world back under it, about
    /// 17 ms each time. At 2,048 m it does so half as often. Positions are then still exact to about a tenth of a
    /// millimetre.
    /// </summary>
    internal static class WorldShift
    {
        private const float Farthest = 2048f;
        private static bool logged;
        private static readonly AccessTools.FieldRef<FloatingOrigin, float> Threshold = AccessTools.FieldRefAccess<FloatingOrigin, float>("threshold");

        public static void Install(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(FloatingOrigin), "Awake"), postfix: new HarmonyMethod(typeof(WorldShift), nameof(SetDistance)));

        private static void SetDistance(FloatingOrigin __instance)
        {
            float distance = Threshold(__instance);
            if (distance >= Farthest) return;
            Threshold(__instance) = Mathf.Min(distance * 2f, Farthest);
            if (logged) return;
            logged = true;
            Plugin.Log.LogInfo($"The world moves back to its centre after {Threshold(__instance):F0} m instead of {distance:F0} m.");
        }
    }
}
