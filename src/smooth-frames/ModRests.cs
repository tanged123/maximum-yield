using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Work that some mods repeat in every frame or physics step although nobody could tell if it came less often.
    /// </summary>
    internal static class ModRests
    {
        private const int CabinSteps = 5, FarFrames = 6;
        private const float FarAway = 1500f, CommandPoll = 1f;

        private static AccessTools.FieldRef<object, float> nextPoll;
        private static int step;
        private static float stepTime;

        public static void Install(Harmony harmony)
        {
            var done = new List<string>();
            Try("carried infantry squads", "NOInfantry.Squads.CabinPhysics", "FixedUpdate", nameof(CabinTurn), null);
            Try("the BT-01's rotor blur", "RotorLook", "Smear", nameof(SeenRotor), null);
            Try("Overwatch's names", "Overwatch.Game.GameAdapter", "DisplayName", nameof(ShortName), null);
            Type poller = SceneSearch.FindType("Overwatch.Game.StatePoller");
            if (poller != null)
            {
                try { nextPoll = AccessTools.FieldRefAccess<float>(poller, "_nextPollTime"); }
                catch (Exception e) { Plugin.Log.LogWarning($"Overwatch still looks at every unit twice a second. {e.Message}"); }
                if (nextPoll != null) Try("Overwatch's looks at every unit", "Overwatch.Game.StatePoller", "Tick", nameof(BeforePoll), nameof(AfterPoll));
            }
            Plugin.Log.LogInfo($"Mods that do less where it can't be seen: {(done.Count == 0 ? "none" : string.Join(", ", done))}.");

            void Try(string what, string typeName, string methodName, string before, string after)
            {
                Type type = SceneSearch.FindType(typeName);
                if (type == null) return; // the mod isn't installed
                MethodInfo method = type.GetMethod(methodName, AccessTools.all);
                try
                {
                    if (method == null) throw new MissingMethodException(typeName, methodName);
                    harmony.Patch(method, prefix: new HarmonyMethod(typeof(ModRests), before), postfix: after == null ? null : new HarmonyMethod(typeof(ModRests), after));
                    done.Add(what);
                }
                catch (Exception e) { Plugin.Log.LogWarning($"As before: {what}. {e.Message}"); }
            }
        }

        /// <summary>
        /// A squad inside a vehicle has its bodies and colliders switched off, and NO Infantry makes sure of that in every
        /// physics step. Each squad now takes its turn in every fifth. One that gets in or out is still watched in every step.
        /// </summary>
        private static bool CabinTurn(MonoBehaviour __instance, bool ___hard)
        {
            if (!___hard) return true;
            if (Time.fixedTime != stepTime)
            {
                stepTime = Time.fixedTime;
                step++;
            }
            return ((__instance.GetInstanceID() + step) & int.MaxValue) % CabinSteps == 0;
        }

        /// <summary>The BT-01 works out 1,440 points of its rotor's blur in every frame, also when no camera sees it.</summary>
        private static bool SeenRotor(MeshRenderer ___disc)
        {
            if (!___disc.isVisible) return false;
            CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
            return camera == null || Time.frameCount % FarFrames == 0 || FastMath.InRange(camera.transform.position, ___disc.transform.position, FarAway);
        }

        /// <summary>Overwatch asks Unity for the object's name, which makes a new text each time, although the unit type has one.</summary>
        private static bool ShortName(Unit __0, ref string __result)
        {
            if (__0 == null || __0.definition == null || string.IsNullOrEmpty(__0.definition.unitName)) return true;
            __result = __0.definition.unitName;
            return false;
        }

        private static void BeforePoll(object __instance, out float __state) => __state = nextPoll(__instance);

        /// <summary>
        /// Overwatch looks at every unit on the map twice a second, for the radio. Without an aircraft of the player's, as when
        /// commanding, once a second is enough: a call can come half a second later.
        /// </summary>
        private static void AfterPoll(object __instance, float __state)
        {
            ref float next = ref nextPoll(__instance);
            if (next == __state || next <= 0f) return; // it didn't look, or was told to start again
            if (!GameManager.GetLocalAircraft(out Aircraft own) || own == null) next = Mathf.Max(next, Time.unscaledTime + CommandPoll);
        }
    }
}
