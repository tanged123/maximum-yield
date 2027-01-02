using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;

namespace LegacyModCompat
{
    /// <summary>
    /// Makes Blueprinter mods built for Nuclear Option 0.34 work on 0.35, without changing their files:
    /// NO_1509_ShipPack, KR-33 Agni, FQ-106 Kestrel, A-10E Thunderbolt II, AH-31 Kukri, Multi-Missile and General's GroundEx1.
    ///
    /// Two steps:
    ///  1. While Blueprinter links the mods to game assets, <see cref="AssetRenames"/> redirects names that 0.35 changed.
    ///  2. Once Blueprinter is done, <see cref="PrefabRepairs"/> fills in component fields that 0.35 added or renamed.
    /// <see cref="WarheadEffects"/> covers missiles of any mod that lack an explosion effect.
    /// <see cref="Lifeboats"/> keeps another mod's lifeboats to ships that sank.
    /// <see cref="DestroyedTurrets"/> stops destroyed turrets from choosing targets, for mods that add to that choice.
    /// <see cref="MissingWarningLights"/> lets players fly aircraft that have no cockpit warning lights.
    /// <see cref="HiddenGunPod"/> takes the shapes out of the pod that the Fenrir's built-in cannons are made of.
    /// <see cref="OrlanHull"/> keeps the Cold War Naval Pack's ships on the game's hull.
    /// <see cref="CanopyGlass"/> clears canopies that 0.35 shows fogged from the pilot's seat, in aircraft of any mod.
    /// <see cref="MetalSkin"/> makes modded aircraft look and sound like metal when hit.
    /// <see cref="WingVapour"/> makes the JF-17's wing vapour in hard turns fast streaks instead of two sheets,
    /// and <see cref="DragonVapour"/> does the same for the J-20A's round puffs.
    /// Repairs only touch fields that are still empty, and joints 0.35 reads differently, so an official 0.35 release of a
    /// mod is left alone.
    /// </summary>
    [BepInPlugin(Guid, "Legacy Mod Compat", "1.7.1")]
    [BepInDependency("com.nikkorap.blueprinter")]
    // Only for the order: these have to be there already when this one looks for them.
    [BepInDependency(CanopyGlass.Before, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(OrlanHull.Pack, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(WingVapour.Thunder, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(DragonVapour.Dragon, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "tanged123.legacymodcompat";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            try
            {
                new Harmony(Guid).PatchAll(typeof(AssetRenames));
            }
            catch (Exception ex)
            {
                // The prefab repairs still work without the renames; only some effects and sounds are lost.
                Log.LogError($"Could not hook Blueprinter, some effects will be missing: {ex}");
            }

            try
            {
                new Harmony(Guid).PatchAll(typeof(WarheadEffects));
            }
            catch (Exception ex)
            {
                Log.LogError($"Warheads without an explosion of their own will do no blast damage: {ex}");
            }

            try
            {
                new Harmony(Guid).PatchAll(typeof(DestroyedTurrets));
            }
            catch (Exception ex)
            {
                Log.LogError($"Destroyed turrets of modded ships may still cause errors: {ex}");
            }

            try
            {
                new Harmony(Guid).PatchAll(typeof(MissingWarningLights));
            }
            catch (Exception ex)
            {
                Log.LogError($"The camera may stay behind when a player takes an aircraft without warning lights: {ex}");
            }

            try
            {
                new Harmony(Guid).PatchAll(typeof(HiddenGunPod));
            }
            catch (Exception ex)
            {
                Log.LogError($"A gun pod may hang below the Fenrir: {ex}");
            }

            try
            {
                OrlanHull.Install(new Harmony(Guid));
            }
            catch (Exception ex)
            {
                Log.LogError($"The Cold War Naval Pack's Orlan may be built on another mod's hull: {ex}");
            }

            try
            {
                if (Chainloader.PluginInfos.ContainsKey(CanopyGlass.Before)) Log.LogInfo("Cockpit Glass is still installed and clears the canopies");
                else CanopyGlass.Install(new Harmony(Guid), Config);
            }
            catch (Exception ex)
            {
                Log.LogError($"Fogged canopies stay as their mods made them: {ex}");
            }

            try
            {
                WingVapour.Install(new Harmony(Guid));
            }
            catch (Exception ex)
            {
                Log.LogError($"The JF-17's wing vapour stays in two layers: {ex}");
            }

            try
            {
                DragonVapour.Install(new Harmony(Guid));
            }
            catch (Exception ex)
            {
                Log.LogError($"The J-20A's wing vapour stays as its mod makes it: {ex}");
            }

            Api.StateChanged += OnBlueprinterState;
            OnBlueprinterState(Api.CurrentState);
        }

        private static void OnBlueprinterState(Api.State state)
        {
            if (state != Api.State.Ready) return;
            Api.StateChanged -= OnBlueprinterState;
            PrefabRepairs.Run();
            try
            {
                MetalSkin.Install(new Harmony(Guid));
            }
            catch (Exception ex)
            {
                Log.LogError($"Some modded aircraft look like concrete when hit: {ex}");
            }

            try
            {
                Lifeboats.Install();
            }
            catch (Exception ex)
            {
                Log.LogError($"Lifeboats may appear where no ship sank: {ex}");
            }
        }
    }
}
