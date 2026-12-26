using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace FastStart
{
    /// <summary>
    /// When the game closes, many mods take their patches out again, and Harmony builds the patched method anew for
    /// every one of them. The process is about to end, so once the game is quitting the patches simply stay in.
    /// Taking patches out at any other time works as before.
    /// </summary>
    internal static class QuickExit
    {
        private static volatile bool quitting;

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(Harmony).Assembly.GetType("HarmonyLib.PatchFunctions"), "UnpatchConditional"),
                prefix: Patcher.Method(typeof(QuickExit), nameof(BeforeUnpatchMany)));
            var one = Patcher.Method(typeof(QuickExit), nameof(BeforeUnpatchOne));
            harmony.Patch(AccessTools.Method(typeof(PatchProcessor), "Unpatch", new[] { typeof(MethodInfo) }), prefix: one);
            harmony.Patch(AccessTools.Method(typeof(PatchProcessor), "Unpatch", new[] { typeof(HarmonyPatchType), typeof(string) }), prefix: one);
        }

        /// <summary>
        /// Called once Unity is loaded. By reflection, like all of Unity here. The event comes before any mod is taken down.
        /// </summary>
        public static void ListenForQuit()
        {
            EventInfo quit = Type.GetType("UnityEngine.Application, UnityEngine.CoreModule")?.GetEvent("quitting")
                ?? throw new MissingMemberException("Application.quitting");
            quit.AddEventHandler(null, new Action(OnQuitting));
        }

        private static void OnQuitting()
        {
            quitting = true;
            StartupLog.FollowExit();
        }

        private static bool BeforeUnpatchMany() => !quitting;

        private static bool BeforeUnpatchOne(PatchProcessor __instance, ref PatchProcessor __result)
        {
            if (!quitting) return true;
            __result = __instance;
            return false;
        }
    }
}
