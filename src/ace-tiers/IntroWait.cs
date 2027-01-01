using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace AceTiers
{
    /// <summary>
    /// An intro waits for the squadron's paint, but NO Aces High gives up after five seconds. Painting can take seven in a large
    /// battle, and the jets then changed colour in front of the camera.
    /// </summary>
    internal static class IntroWait
    {
        /// <summary>Seconds. The intro begins as soon as the jets are painted, so a longer limit costs nothing in most cases.</summary>
        internal const float Limit = 15f;
        private const float Before = 5f;

        private static MethodInfo painting;

        /// <summary>Throws if an update of the mod waits in another way, and then nothing is changed.</summary>
        internal static void Apply(Harmony harmony, Assembly mod)
        {
            painting = AccessTools.DeclaredMethod(mod.GetType("NOAcesHigh.LiveryForge", true), "Painting") ?? throw new MissingMethodException("LiveryForge", "Painting");
            MethodInfo tick = AccessTools.DeclaredMethod(mod.GetType("NOAcesHigh.IntroDirector", true), "Tick") ?? throw new MissingMethodException("IntroDirector", "Tick");
            harmony.Patch(tick, transpiler: new HarmonyMethod(typeof(IntroWait), nameof(Longer)));
        }

        /// <summary>The limit is the last number before the question whether the jets are still being painted.</summary>
        private static IEnumerable<CodeInstruction> Longer(IEnumerable<CodeInstruction> code)
        {
            List<CodeInstruction> all = code.ToList();
            int asked = all.FindIndex(step => step.Calls(painting));
            int limit = asked < 0 ? -1 : all.FindLastIndex(asked, step => step.opcode == OpCodes.Ldc_R4);
            if (limit < 0 || (float)all[limit].operand != Before) throw new InvalidOperationException("IntroDirector.Tick has no limit of five seconds for the paint");
            all[limit].operand = Limit;
            return all;
        }
    }
}
