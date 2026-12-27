using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Each F-4E has about 74 pieces of skin, and each asks in every frame whether the part under it has come off. Pieces that
    /// are still in place now ask in every third frame, taking turns, so a piece follows its part at most two frames later.
    /// Pieces that have come off are left as they were. Only the looks depend on this, not the damage.
    /// </summary>
    internal static class PhantomDamage
    {
        private const string Node = "F4PhantomMod.F4DamageNode";
        private const int Turns = 3;

        public static void Install(Harmony harmony)
        {
            Type type = SceneSearch.FindType(Node);
            if (type == null) return; // not installed
            MethodInfo check = AccessTools.DeclaredMethod(type, "LateUpdate") ?? throw new MissingMethodException(Node, "LateUpdate");
            harmony.Patch(check, prefix: new HarmonyMethod(typeof(PhantomDamage), nameof(MyTurn)));
            Plugin.Log.LogInfo("The F-4E's undamaged skin is checked in every third frame.");
        }

        private static bool MyTurn(MonoBehaviour __instance, bool ___offsetsCaptured, bool ___hasDetachedVisual, bool ___hasDetachedIntoDebrisClone)
            => !___offsetsCaptured || ___hasDetachedVisual || ___hasDetachedIntoDebrisClone || IsTurn(__instance.GetInstanceID(), Time.frameCount);

        /// <summary>Unity numbers the pieces in regular steps, which could give all of them the same turn, so the number is scrambled first.</summary>
        internal static bool IsTurn(int id, int frame) => ((((uint)id * 2654435761u) >> 16) + (uint)frame) % Turns == 0;
    }
}
