using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Some plane mods change how the wings of their own plane work by adding a component to its parts, and then ask every
    /// part of every plane in every physics step whether it has that component: with 60 planes about 1,800 parts, 60 times
    /// a second. Here the question is asked once per plane, and parts of a plane without any such component are passed over.
    /// </summary>
    internal static class PartMarkers
    {
        private static readonly (string Type, string Method)[] Askers =
        {
            ("Japensou.NuclearOption.Kr67Family.Kr67X2", "Area"),
            ("Japensou.NuclearOption.Kr67Family.Kr67Ekt", "WingJob"),
            ("Japensou.NuclearOption.Kr67Family.NgadWingSpoiler", "UpdateAerodynamics"),
            ("Fs20ExSplitControl", "MixInputs"),
            ("Fs20ENativeCanard", "MixInputs"),
        };

        // A mod may add its components a moment after the plane appears.
        private const float New = 3f, WhileNew = 0.25f, Later = 10f;

        private static readonly AccessTools.FieldRef<ControlSurface, Aircraft> Craft = AccessTools.FieldRefAccess<ControlSurface, Aircraft>("aircraft");

        private sealed class Answer
        {
            public bool Marked;
            public float Since, AskAgain;
        }

        /// <summary>The answers about one kind of component, and the plane asked about last: its parts come one after another.</summary>
        private static class Markers<T>
        {
            public static readonly ConditionalWeakTable<Unit, Answer> Answers = new ConditionalWeakTable<Unit, Answer>();
            public static Unit Last;
            public static float LastTime;
            public static bool LastMarked;
        }

        public static void Install(Harmony harmony)
        {
            var done = new List<string>();
            foreach ((string typeName, string methodName) in Askers)
            {
                MethodInfo method = SceneSearch.FindType(typeName)?.GetMethod(methodName, AccessTools.all);
                if (method == null) continue; // the mod isn't installed, or has changed
                try
                {
                    Plugin.Rewrite(harmony, method, typeof(PartMarkers), nameof(Replace));
                    done.Add($"{method.DeclaringType.Name}.{methodName}");
                }
                catch (Exception e) { Plugin.Log.LogWarning($"{typeName} still asks every part of every plane. {e.Message}"); }
            }
            Plugin.Log.LogInfo($"Mods that no longer ask every part of every plane: {(done.Count == 0 ? "none" : string.Join(", ", done))}.");
        }

        private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> code)
        {
            List<CodeInstruction> steps = code.ToList();
            CodeInstruction ask = steps.FirstOrDefault(s => s.operand is MethodInfo called && called.DeclaringType == typeof(Component) && called.Name == "TryGetComponent" && called.IsGenericMethod)
                ?? throw new NotSupportedException("it asks in a different way");
            ask.opcode = OpCodes.Call;
            ask.operand = AccessTools.Method(typeof(PartMarkers), nameof(TryGet)).MakeGenericMethod(((MethodInfo)ask.operand).GetGenericArguments());
            return steps;
        }

        /// <summary>In place of part.TryGetComponent(out marker).</summary>
        private static bool TryGet<T>(Component part, out T marker) where T : Component
        {
            Unit unit = part is AeroPart aero ? aero.parentUnit : part is ControlSurface surface ? Craft(surface) : null;
            if (unit is null) return part.TryGetComponent(out marker);
            float now = Time.fixedTime;
            if (!ReferenceEquals(unit, Markers<T>.Last) || now != Markers<T>.LastTime)
            {
                Markers<T>.LastMarked = Marked<T>(unit, now);
                Markers<T>.Last = unit;
                Markers<T>.LastTime = now;
            }
            if (Markers<T>.LastMarked) return part.TryGetComponent(out marker);
            marker = null;
            return false;
        }

        private static bool Marked<T>(Unit unit, float now) where T : Component
        {
            if (!Markers<T>.Answers.TryGetValue(unit, out Answer answer))
            {
                answer = new Answer { Since = now };
                Markers<T>.Answers.Add(unit, answer);
            }
            if (answer.Marked || now < answer.AskAgain) return answer.Marked;
            answer.AskAgain = now + (now - answer.Since < New ? WhileNew : Later);
            // A plane that is destroyed keeps its parts in the job for a moment.
            answer.Marked = !unit || unit.GetComponentInChildren<T>(true) || unit.partLookup.Any(p => p && p.GetComponentInChildren<T>(true));
            return answer.Marked;
        }
    }
}
