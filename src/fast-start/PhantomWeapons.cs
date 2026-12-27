using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using Object = UnityEngine.Object;

namespace FastStart
{
    /// <summary>
    /// The F-4E Phantom looks through all weapons of all mods for those it can carry, three times while the game starts.
    /// For each weapon and pylon it asks anew whether the weapon is one it leaves out, by searching its names for dozens
    /// of words, and it compares every two labels with four regular expressions. The answers can't change while it
    /// looks, so here each is worked out once per search. What the plane may carry stays the same.
    /// </summary>
    internal static class PhantomWeapons
    {
        private static readonly Dictionary<Object, bool> LeftOut = new Dictionary<Object, bool>(), External = new Dictionary<Object, bool>();
        private static readonly Dictionary<Object, string> Names = new Dictionary<Object, string>();
        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>();
        private static readonly Stopwatch Clock = new Stopwatch();
        private static int depth;

        /// <summary>Called when all plugins have loaded.</summary>
        public static void Install()
        {
            Type loader = AccessTools.TypeByName("F4PhantomMod.F4Loader");
            if (loader == null) return; // not installed
            var harmony = new Harmony("tanged123.faststart.phantom");
            MethodInfo Find(string name) => AccessTools.DeclaredMethod(loader, name) ?? throw new MissingMethodException(loader.Name, name);
            void Remember(string method, string before, string after) => harmony.Patch(Find(method),
                prefix: Patcher.Method(typeof(PhantomWeapons), before), postfix: Patcher.Method(typeof(PhantomWeapons), after));
            try
            {
                Remember("IsExcludedWeapon", nameof(KnownLeftOut), nameof(NoteLeftOut));
                Remember("IsExternalStoreMount", nameof(KnownExternal), nameof(NoteExternal));
                Remember("GetMountDisplayName", nameof(KnownName), nameof(NoteName));
                Remember("NormalizeWeaponLabel", nameof(KnownLabel), nameof(NoteLabel));
                // Sorts the weapons by the planes that carry them, which some of the answers depend on.
                harmony.Patch(Find("RefreshMountOwnershipIndex"), postfix: Patcher.Method(typeof(PhantomWeapons), nameof(Forget)));
                foreach (string search in new[] { "SyncThirdPartyWeapons", "BuildF4StandardLoadouts" })
                    harmony.Patch(Find(search), prefix: Patcher.Method(typeof(PhantomWeapons), nameof(Begin)), finalizer: Patcher.Method(typeof(PhantomWeapons), nameof(End)));
            }
            catch
            {
                harmony.UnpatchSelf();
                throw;
            }
        }

        private static void Begin()
        {
            if (depth++ > 0) return;
            Forget();
            Clock.Restart();
        }

        private static void End()
        {
            if (--depth > 0) return;
            Patcher.Log.LogInfo($"F-4E: went through {LeftOut.Count} weapons in {Clock.ElapsedMilliseconds} ms.");
            Forget();
        }

        private static void Forget()
        {
            LeftOut.Clear();
            External.Clear();
            Names.Clear();
            Labels.Clear();
        }

        private static bool Known<TKey, T>(Dictionary<TKey, T> answers, TKey of, ref T answer) where TKey : class =>
            depth > 0 && !(of is null) && answers.TryGetValue(of, out T known) && Set(ref answer, known);

        private static bool Set<T>(ref T answer, T known)
        {
            answer = known;
            return true;
        }

        private static void Note<TKey, T>(Dictionary<TKey, T> answers, TKey of, T answer) where TKey : class
        {
            if (depth > 0 && !(of is null)) answers[of] = answer;
        }

        // Before: skips the mod's own method if the answer is known. After: keeps the answer.
        private static bool KnownLeftOut(Object __0, ref bool __result) => !Known(LeftOut, __0, ref __result);
        private static void NoteLeftOut(Object __0, bool __result) => Note(LeftOut, __0, __result);
        private static bool KnownExternal(Object __0, ref bool __result) => !Known(External, __0, ref __result);
        private static void NoteExternal(Object __0, bool __result) => Note(External, __0, __result);
        private static bool KnownName(Object __0, ref string __result) => !Known(Names, __0, ref __result);
        private static void NoteName(Object __0, string __result) => Note(Names, __0, __result);
        private static bool KnownLabel(string __0, ref string __result) => !Known(Labels, __0, ref __result);
        private static void NoteLabel(string __0, string __result) => Note(Labels, __0, __result);
    }
}
