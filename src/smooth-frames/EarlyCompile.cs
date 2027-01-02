using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// The game turns each method of a mod into machine code when it first runs, so the first plane of a type stops the
    /// game while hundreds of methods are compiled. This does it before the flight: a few milliseconds in each frame of
    /// the main menu, and more in each frame of a loading screen, where nobody sees it.
    /// </summary>
    internal sealed class EarlyCompile : MonoBehaviour
    {
        private const float WaitInMenu = 8; // seconds, until the menu runs evenly
        private const double MenuSlice = 3, LoadingSlice = 25; // ms of each frame

        // Only components and changes to the game are prepared, except for these mods: an ace squadron arrives in the middle of a
        // battle, and the code that brings it is in ordinary classes.
        private static readonly HashSet<string> Whole = new HashSet<string> { "NOAcesHigh", "AceTiers" };

        private static readonly AccessTools.FieldRef<LoadingScreen> Screen = AccessTools.StaticFieldRefAccess<LoadingScreen>(AccessTools.Field(typeof(LoadingScreen), "i"));

        private static FieldInfo menuBattle;

        private IEnumerator Start()
        {
            menuBattle = SceneSearch.FindType("NOWT.NowtCore")?.GetField("MenuWorld", AccessTools.all);
            // Mods still add changes to the game while they load.
            while (!InMenu) yield return null;
            yield return new WaitForSecondsRealtime(WaitInMenu);

            var slice = Stopwatch.StartNew();
            double spent = 0, longest = 0;
            string slowest = "none";
            int compiled = 0, failed = 0;
            foreach (MethodBase method in Methods())
            {
                double before = slice.Elapsed.TotalMilliseconds;
                // Asking where a method's machine code is makes the game compile it.
                try { method.MethodHandle.GetFunctionPointer(); compiled++; }
                catch (Exception) { failed++; } // needs something that isn't installed, and would fail when used too
                double took = slice.Elapsed.TotalMilliseconds - before;
                if (took > longest)
                {
                    longest = took;
                    slowest = method.DeclaringType + "." + method.Name;
                }
                while (slice.Elapsed.TotalMilliseconds >= Room)
                {
                    spent += slice.Elapsed.TotalMilliseconds;
                    yield return null;
                    slice.Restart();
                }
            }
            spent += slice.Elapsed.TotalMilliseconds;
            Plugin.Log.LogInfo($"Compiled {compiled} methods of mods before they are needed, {failed} could not be: {spent / 1000:F1} s in all, longest {longest:F0} ms ({slowest}).");
            Destroy(this);
        }

        /// <summary>Also true in NOWT's battle behind the main menu, which is a mission to the game.</summary>
        private static bool InMenu => MainMenu.State == MainMenu.LoadingState.Loaded
            && (GameManager.gameState == GameState.Menu || menuBattle != null && (bool)menuBattle.GetValue(null));

        /// <summary>How many milliseconds of this frame may be used. None in flight.</summary>
        private static double Room
        {
            get
            {
                LoadingScreen screen = Screen();
                if (screen != null && screen.gameObject.activeInHierarchy) return LoadingSlice;
                return InMenu ? MenuSlice : 0;
            }
        }

        /// <summary>The methods of the mods' components, and what mods have added to the game's own methods.</summary>
        private static IEnumerable<MethodBase> Methods()
        {
            var seen = new HashSet<MethodBase>();
            Dictionary<Assembly, string> mods = Targets.Mods();
            foreach (KeyValuePair<Assembly, string> mod in mods)
            {
                if (mod.Value == Targets.Game) continue;
                bool whole = Whole.Contains(mod.Key.GetName().Name);
                foreach (Type type in Targets.TypesOf(mod.Key))
                {
                    MethodInfo[] methods;
                    try
                    {
                        if (!(whole || OfComponent(type)) || !Suits(type)) continue;
                        methods = type.GetMethods(Targets.Own);
                    }
                    catch (Exception) { continue; } // needs a type that isn't there
                    foreach (MethodInfo method in methods)
                        if (Suits(method) && seen.Add(method)) yield return method;
                }
            }
            foreach (MethodBase patched in Harmony.GetAllPatchedMethods().ToList())
            {
                HarmonyLib.Patches patches = Harmony.GetPatchInfo(patched);
                if (patches == null) continue;
                foreach (Patch patch in patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Finalizers))
                {
                    MethodInfo method = patch.PatchMethod;
                    if (method?.DeclaringType != null && mods.ContainsKey(method.DeclaringType.Assembly) && Suits(method.DeclaringType)
                        && Suits(method) && seen.Add(method)) yield return method;
                }
            }
        }

        /// <summary>A component, or one of the small classes that the C# compiler makes inside it for coroutines and the like.</summary>
        private static bool OfComponent(Type type)
        {
            for (; type != null; type = type.DeclaringType)
                if (Targets.Is(type, typeof(MonoBehaviour))) return true;
            return false;
        }

        // Compiling a method also sets up its class. A class that does so with code of its own may rely on being first used in flight.
        private static bool Suits(Type type) => !type.ContainsGenericParameters
            && (type.TypeInitializer == null || (type.Attributes & TypeAttributes.BeforeFieldInit) != 0);

        private static bool Suits(MethodInfo method)
        {
            try { return !method.IsAbstract && !method.ContainsGenericParameters && !(method is System.Reflection.Emit.DynamicMethod) && method.GetMethodBody() != null; }
            catch (Exception) { return false; }
        }
    }
}
