using System;
using BepInEx;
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
    /// Repairs only touch fields that are still empty, and joints 0.35 reads differently, so an official 0.35 release of a
    /// mod is left alone.
    /// </summary>
    [BepInPlugin(Guid, "Legacy Mod Compat", "1.2.3")]
    [BepInDependency("com.nikkorap.blueprinter")]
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
                Lifeboats.Install();
            }
            catch (Exception ex)
            {
                Log.LogError($"Lifeboats may appear where no ship sank: {ex}");
            }
        }
    }
}
