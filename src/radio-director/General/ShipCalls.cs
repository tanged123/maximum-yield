using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// A ship under fire tells Overwatch's controller about every hit and every leak, each time with the same few recordings.
    /// Here each kind of report rests for a while after somebody made it. Calls for help, warnings and a sinking ship always get through.
    /// </summary>
    internal static class ShipCalls
    {
        private const float Rest = 240f;

        private static readonly Dictionary<string, float> heard = new Dictionary<string, float>();

        public static void Install(Harmony harmony)
        {
            Type director = AccessTools.TypeByName("Overwatch.Comms.CommsDirector");
            if (director == null) return; // Overwatch isn't installed
            MethodInfo send = AccessTools.GetDeclaredMethods(director).FirstOrDefault(m => m.Name.EndsWith(".NavalSend", StringComparison.Ordinal));
            ParameterInfo[] args = send?.GetParameters();
            if (args == null || send.ReturnType != typeof(bool) || args.Length != 7 || args[1].ParameterType != typeof(string) || args[6].ParameterType != typeof(bool))
            {
                Plugin.Log.LogWarning("Overwatch changed: its ships report every hit.");
                return;
            }
            harmony.Patch(send, prefix: new HarmonyMethod(typeof(ShipCalls), nameof(Before)), postfix: new HarmonyMethod(typeof(ShipCalls), nameof(After)));
        }

        public static void NewMission() => heard.Clear();

        /// <summary>Whether this is a report that can wait. Overwatch offers it again until it is too old to matter.</summary>
        internal static bool Routine(string key, bool controller) => !controller && key != null
            && (key == "hit" || key == "status_damaged" || key == "condition_fire" || key == "condition_flood" || key == "condition_combined" || key == "condition_control");

        private static bool Before(string __1, bool __6, ref bool __result)
        {
            if (!Routine(__1, __6) || !heard.TryGetValue(__1, out float last) || UnityEngine.Time.realtimeSinceStartup - last > Rest) return true;
            __result = false;
            return false;
        }

        private static void After(string __1, bool __6, bool __result)
        {
            if (__result && Routine(__1, __6)) heard[__1] = UnityEngine.Time.realtimeSinceStartup;
        }
    }
}
