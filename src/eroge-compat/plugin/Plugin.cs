using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;

namespace ErogeCompat
{
    /// <summary>
    /// Makes Eroge's J-36 Yulong 0.0.17 and Type 004 0.0.3, both built for Nuclear Option 0.34, work on 0.35.
    ///
    /// The code of both mods is converted ahead of time (see porter/Program.cs) and calls <see cref="Legacy"/>.
    /// This plugin covers what is left, the J-36's model file:
    ///  1. While Blueprinter links it to game assets, <see cref="AssetRenames"/> redirects names that 0.35 changed.
    ///  2. Once Blueprinter is done, <see cref="J36Repairs"/> fills in the fields that 0.35 added.
    ///  3. <see cref="CockpitRepairs"/> adds the cockpit pieces 0.35 expects, when a cockpit is created.
    /// </summary>
    [BepInPlugin(Guid, "Eroge Compat", "1.0.1")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "tanged123.erogecompat";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> UseGameSkinShader;

        private void Awake()
        {
            Log = Logger;
            UseGameSkinShader = Config.Bind("J-36", "Use game skin shader", false,
                "Turn on if the J-36's body looks pink, black or invisible. It then uses the game's own aircraft paint shader. Needs a restart.");

            var harmony = new Harmony(Guid);
            foreach (Type patch in new[] { typeof(AssetRenames), typeof(CockpitRepairs) })
            {
                try
                {
                    harmony.PatchAll(patch);
                }
                catch (Exception ex)
                {
                    Log.LogError($"{patch.Name} could not be installed: {ex}");
                }
            }

            Api.StateChanged += OnBlueprinterState;
            OnBlueprinterState(Api.CurrentState);
        }

        private static void OnBlueprinterState(Api.State state)
        {
            if (state != Api.State.Ready) return;
            Api.StateChanged -= OnBlueprinterState;
            J36Repairs.Run();
        }
    }
}
