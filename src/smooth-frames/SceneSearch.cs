using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SmoothFrames
{
    /// <summary>
    /// Unity's FindObjectsOfType walks every object in memory, which takes about 11 ms with this many mods. Some mods
    /// call it again and again during a flight, and each time is a hitch. In those mods' methods the call is replaced
    /// by one that answers from a list of the objects of that kind, kept up to date as they are created.
    /// </summary>
    internal static class SceneSearch
    {
        private const int ChecksPerScene = 2;

        /// <summary>The kinds of object that are listed, with a method of its own that runs for each one before a search can find it.</summary>
        private static readonly (string Type, string Message)[] Kinds =
        {
            ("Aircraft", "Awake"), ("Ship", "Awake"), ("Airbase", "Awake"), ("Downwash", "Awake"), ("FlightHud", "Awake"),
            ("PilotDismounted", "Awake"),
            ("AircraftSelectionMenu", "OnEnable"),
            ("Centurion.CenturionSystems", "BindWingPodCapacitor"), // called as soon as the mod has made one
        };

        /// <summary>The methods that search during a flight, and how often.</summary>
        private static readonly (string Type, string Method)[] Searchers =
        {
            ("Reasonix.J20.WingVapor.NativeJetwashRegistry", "Scan"), // J-20 up to 0.1.0: four times a second
            ("PB22Trident.PB22Runtime", "Scan"), // PB-22: every two seconds
            ("MiG29Instruments.Scanner", "Update"), // MiG-29: every two seconds
            ("MiG29SMTInstruments.Scanner", "Update"), // MiG-29SMT: every two seconds
            ("Akula941.CargoResupply", "RefreshBase"), // submarines: every second and a half
            ("Akula941.SubController", "NearFriendlyBase"),
            ("Akula941.SubController", "NearFriendlyShip"),
            ("Overwatch.Game.WeaponPatchHelpers", "IsLocalPlayerAircraft"), // when an AI aircraft fires or rearms while there is no HUD
            ("Undertow.Content.SurfaceHangarDoor", "MenuPreview"), // Undertow's ships: twice a second each, whenever the hangar menu isn't there
            ("Undertow.Content.SurfaceFittings", "AircraftSelectionOpen"),
            ("SuperBuccaneerS1A.Systems", "UpdateEjectionClearance"), // Super Buccaneer: ten times a second for ten seconds after its crew ejects
            ("Centurion.DroneRelease", "CarrierAbove"), // Centurion: when an AI pilot changes its mind
        };

        private sealed class Kind
        {
            public readonly List<Component> Seen = new List<Component>();
            public int ChecksLeft = ChecksPerScene;
            public bool Wrong;
        }

        private static readonly Dictionary<Type, Kind> Lists = new Dictionary<Type, Kind>();

        /// <summary>How many searches Replace found in the method it was given last.</summary>
        private static int replaced;

        /// <summary>Must run before the first Update of any mod: a method that already runs may have been built into its caller.</summary>
        public static void Install(Harmony harmony)
        {
            foreach ((string name, string message) in Kinds)
            {
                Type type = FindType(name);
                if (type == null) continue; // the mod isn't installed
                MethodInfo made = AccessTools.DeclaredMethod(type, message);
                if (made == null)
                {
                    Plugin.Log.LogWarning($"{name} has no {message}, so searches for it still go through the whole scene.");
                    continue;
                }
                var kind = new Kind();
                harmony.Patch(made,
                    prefix: new HarmonyMethod(typeof(SceneSearch), nameof(Created)) { priority = Priority.First });
                kind.Seen.AddRange(Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>());
                Lists[type] = kind;
            }
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                foreach (Kind kind in Lists.Values) kind.ChecksLeft = ChecksPerScene;
            };

            var done = new List<string>();
            foreach ((string typeName, string methodName) in Searchers)
            {
                MethodInfo method = FindType(typeName)?.GetMethod(methodName, AccessTools.all);
                if (method == null) continue; // the mod isn't installed, or has changed
                try
                {
                    Plugin.Rewrite(harmony, method, typeof(SceneSearch), nameof(Replace));
                    if (replaced == 0) Plugin.Log.LogInfo($"{typeName}.{methodName} no longer searches the scene, so it is left as it is.");
                    else done.Add($"{typeName}.{methodName}");
                }
                catch (Exception e) { Plugin.Log.LogWarning($"{typeName} still searches the whole scene. {e.Message}"); }
            }
            Plugin.Log.LogInfo($"Scene searches answered from a list: {(done.Count == 0 ? "none" : string.Join(", ", done))}.");
        }

        /// <summary>A loaded type. AccessTools.TypeByName lists every type of every mod first, which is slow.</summary>
        internal static Type FindType(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name, false)).FirstOrDefault(t => t != null);

        private static void Created(Component __instance)
        {
            foreach (KeyValuePair<Type, Kind> kind in Lists)
                if (kind.Key.IsInstanceOfType(__instance) && !kind.Value.Seen.Contains(__instance)) kind.Value.Seen.Add(__instance);
        }

        private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> code)
        {
            replaced = 0;
            foreach (CodeInstruction step in code)
            {
                if (step.opcode == OpCodes.Call && step.operand is MethodInfo called && called.DeclaringType == typeof(Object) && For(called) is MethodInfo ours)
                {
                    step.operand = ours;
                    replaced++;
                }
                yield return step;
            }
        }

        private static MethodInfo For(MethodInfo called)
        {
            Type[] given = called.GetParameters().Select(p => p.ParameterType).ToArray();
            if (!called.IsGenericMethod)
                return called.Name == "FindObjectsOfType" && given.Length == 1 ? AccessTools.Method(typeof(SceneSearch), nameof(AllOf)) : null;
            if (called.Name == "FindObjectsByType" && given.Length == 1 && given[0] == typeof(FindObjectsSortMode))
                return AccessTools.Method(typeof(SceneSearch), nameof(AllBy)).MakeGenericMethod(called.GetGenericArguments());
            if (given.Length != 0) return null;
            string name = called.Name == "FindObjectsOfType" ? nameof(All) : called.Name == "FindObjectOfType" || called.Name == "FindFirstObjectByType" ? nameof(First) : null;
            return name == null ? null : AccessTools.Method(typeof(SceneSearch), name).MakeGenericMethod(called.GetGenericArguments());
        }

        private static T[] All<T>() where T : Object => AllOf(typeof(T)).Cast<T>().ToArray();

        /// <summary>For FindObjectsByType. Always sorted, which a caller that asks for no order doesn't mind.</summary>
        private static T[] AllBy<T>(FindObjectsSortMode sort) where T : Object => All<T>();

        private static T First<T>() where T : Object => AllOf(typeof(T)).FirstOrDefault() as T;

        private static Object[] Unity(Type type) => Object.FindObjectsByType(type, FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);

        /// <summary>What Object.FindObjectsOfType(type) returns: the active objects, in the order of their ids.</summary>
        internal static Object[] AllOf(Type type)
        {
            if (type == null || !Lists.TryGetValue(type, out Kind kind) || kind.Wrong) return Unity(type);
            kind.Seen.RemoveAll(c => c == null);
            Object[] found = kind.Seen.Where(c => c.gameObject.activeInHierarchy && (c.hideFlags & HideFlags.DontSave) != HideFlags.DontSave)
                .OrderBy(c => c.GetInstanceID()).ToArray<Object>();
            // Now and then, compare with Unity's own answer.
            if (kind.ChecksLeft <= 0) return found;
            kind.ChecksLeft--;
            Object[] real = Unity(type);
            if (new HashSet<Object>(real).SetEquals(found)) return found;
            kind.Wrong = true;
            Plugin.Log.LogWarning($"The list of {type.Name} had {found.Length} objects and Unity found {real.Length}. Searching the whole scene again from now on.");
            return real;
        }
    }
}
