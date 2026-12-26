using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// In simplified flight the game writes an error, with the calls that led to it, for every part whose lift acts
    /// far from the aircraft's middle, at every physics step. One modded jet wrote 193,000 of them in one flight. The
    /// game applies the lift all the same, so the message is all that this limits: the first few are written.
    /// </summary>
    internal static class PartWarnings
    {
        internal const int Most = 10;
        private static int written;

        public static void Install(Harmony harmony) =>
            Plugin.Rewrite(harmony, AccessTools.Method(typeof(AeroPart), nameof(AeroPart.ApplyJobFields)), typeof(PartWarnings), nameof(LimitMessage));

        // The Centurion mod changes the distance check in front of the message, so this only touches the message.
        private static IEnumerable<CodeInstruction> LimitMessage(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo write = AccessTools.Method(typeof(Debug), nameof(Debug.LogError), new[] { typeof(object), typeof(Object) });
            List<CodeInstruction> code = instructions.ToList();
            int messages = code.Count(instruction => instruction.Calls(write));
            if (messages != 1) throw new System.NotSupportedException($"the game writes {messages} errors there instead of one");
            return code.MethodReplacer(write, AccessTools.Method(typeof(PartWarnings), nameof(Write)));
        }

        private static void Write(object message, Object part)
        {
            if (written >= Most) return;
            Debug.LogError(message, part);
            if (++written == Most) Plugin.Log.LogInfo("More \"trying to apply force\" errors are left out: they change nothing in the game and cost time.");
        }
    }
}
