using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace SmoothFrames
{
    /// <summary>Puts the calls to <see cref="Meter"/> into a method.</summary>
    internal static class TimerPatch
    {
        private static readonly Dictionary<MethodBase, int> Ids = new Dictionary<MethodBase, int>();

        public static void Install(Harmony harmony, MethodBase method, int id)
        {
            Ids[method] = id;
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(TimerPatch), nameof(AddTimer)) { priority = Priority.Last });
        }

        /// <summary>Puts Meter.Enter at the start of a method and Meter.Exit before each return.</summary>
        internal static IEnumerable<CodeInstruction> AddTimer(IEnumerable<CodeInstruction> code, MethodBase original)
        {
            int id = Ids[original];
            yield return new CodeInstruction(OpCodes.Ldc_I4, id);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Meter), nameof(Meter.Enter)));
            foreach (CodeInstruction step in code)
            {
                if (step.opcode == OpCodes.Ret)
                {
                    // Jumps to the return, and the end of a try block there, now lead to the timer.
                    yield return new CodeInstruction(OpCodes.Ldc_I4, id).MoveLabelsFrom(step).MoveBlocksFrom(step);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Meter), nameof(Meter.Exit)));
                }
                yield return step;
            }
        }
    }
}
