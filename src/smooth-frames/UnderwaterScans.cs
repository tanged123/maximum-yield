using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmoothFrames
{
    /// <summary>
    /// While a camera is under water, Undertow looks for all smoke, trails, lines, lights and lens flares in the scene,
    /// to hide those that are above the surface: five searches at once, about 18 ms together, up to seven times a second
    /// and again after every other camera that draws. Here it does one of the five at a time and remembers the rest.
    /// What appears while the camera is under water is hidden up to a second later than before.
    /// </summary>
    internal static class UnderwaterScans
    {
        private const string Undertow = "Undertow.Display.UnderwaterAtmosphere";
        private const int Searches = 5;
        private const float Between = 0.15f; // seconds from one search to the next
        private const float TooOld = 2f; // the camera was out of the water in the meantime: search again at once

        private static readonly Dictionary<Type, float> SearchedAt = new Dictionary<Type, float>();
        private static readonly Dictionary<Type, List<(Renderer Item, bool AtSurface)>> Effects = new Dictionary<Type, List<(Renderer, bool)>>();
        private static readonly Dictionary<Type, Object[]> Lights = new Dictionary<Type, Object[]>();
        private static float lastSearch = float.NegativeInfinity;

        private static MethodInfo collect;
        private static FieldInfo effectList, surfaceSet;

        public static void Install(Harmony harmony)
        {
            Type type = SceneSearch.FindType(Undertow);
            if (type == null) return; // not installed
            collect = AccessTools.DeclaredMethod(type, "Collect") ?? throw new MissingMethodException(Undertow, "Collect");
            effectList = AccessTools.DeclaredField(type, "particleList");
            surfaceSet = AccessTools.DeclaredField(type, "surfaceParts");
            if (effectList?.FieldType != typeof(List<Renderer>) || surfaceSet?.FieldType != typeof(HashSet<Renderer>))
                throw new MissingFieldException(Undertow, "particleList or surfaceParts");
            Plugin.Rewrite(harmony, AccessTools.DeclaredMethod(type, "ScanEffects") ?? throw new MissingMethodException(Undertow, "ScanEffects"),
                typeof(UnderwaterScans), nameof(Replace));
            Plugin.Log.LogInfo("Undertow searches for one kind of effect at a time under water.");
        }

        private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> code)
        {
            int replaced = 0;
            foreach (CodeInstruction step in code)
            {
                if (step.operand is MethodInfo called && Ours(called) is MethodInfo ours)
                {
                    step.opcode = OpCodes.Call;
                    step.operand = ours;
                    replaced++;
                }
                yield return step;
            }
            if (replaced != Searches) throw new InvalidOperationException($"Undertow makes {replaced} searches instead of {Searches}.");
        }

        private static MethodInfo Ours(MethodInfo called)
        {
            if (called.IsGenericMethod && called.GetGenericMethodDefinition() == collect)
                return AccessTools.Method(typeof(UnderwaterScans), nameof(Collect)).MakeGenericMethod(called.GetGenericArguments());
            if (called.DeclaringType != typeof(Object) || called.Name != "FindObjectsByType") return null;
            return called.IsGenericMethod
                ? AccessTools.Method(typeof(UnderwaterScans), nameof(FindBy)).MakeGenericMethod(called.GetGenericArguments())
                : AccessTools.Method(typeof(UnderwaterScans), nameof(Find));
        }

        /// <summary>Whether this kind is searched for now: when it was never or long ago, or when it is the one whose turn it is.</summary>
        private static bool Due(Type kind)
        {
            float now = Time.unscaledTime;
            bool known = SearchedAt.TryGetValue(kind, out float last) && now - last < TooOld;
            if (known && (now - lastSearch < Between || last > SearchedAt.Values.Min())) return false;
            SearchedAt[kind] = lastSearch = now;
            return true;
        }

        /// <summary>In place of Undertow's Collect, which adds the effects of one kind to its two collections.</summary>
        private static void Collect<T>(object atmosphere) where T : Renderer
        {
            var list = (List<Renderer>)effectList.GetValue(atmosphere);
            var surface = (HashSet<Renderer>)surfaceSet.GetValue(atmosphere);
            if (Due(typeof(T)))
            {
                int before = list.Count;
                collect.MakeGenericMethod(typeof(T)).Invoke(atmosphere, null);
                Effects[typeof(T)] = list.Skip(before).Select(item => (item, surface.Contains(item))).ToList();
                return;
            }
            foreach ((Renderer item, bool atSurface) in Effects[typeof(T)])
            {
                if (!item || !item.gameObject.activeInHierarchy) continue;
                list.Add(item);
                if (atSurface) surface.Add(item);
            }
        }

        private static T[] FindBy<T>(FindObjectsSortMode sort) where T : Object => Find(typeof(T), sort).Cast<T>().ToArray();

        private static Object[] Find(Type type, FindObjectsSortMode sort)
        {
            if (Due(type)) return Lights[type] = Object.FindObjectsByType(type, sort);
            return Lights[type].Where(item => item && ((Component)item).gameObject.activeInHierarchy).ToArray();
        }
    }
}
