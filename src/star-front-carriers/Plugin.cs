using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace StarFrontCarriers
{
    /// <summary>
    /// Lets the Macmillan superplanes carry Star Front's ASM-9A Mjolnir, the only weapon that reaches a satellite,
    /// on the back or under the belly. Star Front's own file is not changed.
    /// </summary>
    [BepInPlugin(Guid, "Star Front Carriers", "1.4.0")]
    [BepInDependency(StarFront, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "tanged123.starfrontcarriers";
        private const string StarFront = "com.baanish.nuclearoption.starfront";

        internal static ManualLogSource Log;

        private static CentrePlaces places;

        private void Awake()
        {
            Log = Logger;
            places = CentrePlaces.Find();
            if (places == null) return;

            // The superplanes are built at different moments while the game loads, so both places are needed. Last in
            // line, because Star Front adds the missile in the first one.
            var hook = new HarmonyMethod(typeof(Plugin), nameof(ListReady)) { priority = int.MinValue };
            var harmony = new Harmony(Guid);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: hook);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), nameof(Encyclopedia.SortByValue)), postfix: hook);
            FitModels(harmony);
            KeepOffer(harmony);
        }

        /// <summary>
        /// Star Front 0.1.8 asks the aircraft around a station whether it takes the missile. A station of an aircraft that a
        /// plugin built may not know its aircraft, and would lose the missile. Older versions don't ask.
        /// </summary>
        private static void KeepOffer(Harmony harmony)
        {
            System.Reflection.MethodInfo takes = CentrePlaces.Takes();
            if (takes == null) return;
            try
            {
                harmony.Patch(takes, postfix: new HarmonyMethod(typeof(Plugin), nameof(Taken)));
            }
            catch (Exception ex)
            {
                Log.LogWarning($"Star Front alone decides which superplanes carry the Mjolnir: {ex.Message}");
            }
        }

        private static void Taken(HardpointSet __0, ref bool __result)
        {
            if (!__result) __result = CentrePlaces.IsFitted(__0);
        }

        /// <summary>Only the looks depend on this, so the missile still works if a later Star Front changes it.</summary>
        private static void FitModels(Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(AccessTools.TypeByName("StarFront.RaceUnits"), "Model", new[] { typeof(GameObject), typeof(string), typeof(Quaternion) }),
                    prefix: new HarmonyMethod(typeof(Plugin), nameof(ModelWanted)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(HardpointSet), nameof(HardpointSet.SpawnMounts)),
                    postfix: new HarmonyMethod(typeof(Plugin), nameof(MountsSpawned)));
            }
            catch (Exception ex)
            {
                Log.LogWarning($"The Mjolnir hangs without its adapter on the superplanes: {ex.Message}");
            }
        }

        private static void ModelWanted(ref string __1, ref Quaternion __2)
        {
            CentrePlaces.UseAdapter(ref __1, ref __2);
        }

        private static void MountsSpawned(Aircraft aircraft, Loadout.Mount mount)
        {
            CentrePlaces.Tilt(aircraft, mount);
        }

        private static void ListReady(Encyclopedia __instance)
        {
            try
            {
                foreach (string line in places.Apply(__instance)) Log.LogInfo(line);
            }
            catch (Exception ex)
            {
                Log.LogError($"Could not fit the Mjolnir to the superplanes: {ex}");
            }
        }
    }
}
