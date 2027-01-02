using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine.Rendering.Universal;

namespace SmoothFrames
{
    /// <summary>Removes frame time that buys nothing, and measures which mod uses how much of each frame.</summary>
    [BepInPlugin("tanged123.smoothframes", "Smooth Frames", "1.35.10")]
    [BepInDependency("com.nikkorap.blueprinter", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            ConfigEntry<bool> measure = Config.Bind("Measuring", "Measure Next Flight", false,
                "Time every mod during the next flight and write BepInEx/frame-cost.log. Costs a little frame rate, and turns itself off after ten minutes of flight.");
            harmony = new Harmony("tanged123.smoothframes");
            try
            {
                harmony.Patch(
                    AccessTools.Method(typeof(ScriptableRenderPass), nameof(ScriptableRenderPass.RecordRenderGraph)),
                    prefix: new HarmonyMethod(typeof(Plugin), nameof(SkipWarning)));
            }
            catch (Exception e) { Log.LogWarning("Drawing steps that do nothing still write to the log every frame. " + e.Message); }
            try { LighterModels.Install(harmony, Path.GetDirectoryName(Info.Location)); }
            catch (Exception e) { Log.LogWarning("Lighter models: not used. " + e.Message); }
            if (Config.Bind("Sound", "Quiet While Loading", true,
                    "Turn the sound off while the loading screen shows. Otherwise it repeats the last moment each time the game stands still.").Value)
            {
                try { LoadingSound.Install(harmony, gameObject); }
                catch (Exception e) { Log.LogWarning("Sound stays on while loading. " + e.Message); }
            }
            if (Config.Bind("Reflections", "Redraw Only When The Sky Changes", true,
                    "The game redraws what shiny surfaces reflect once a second, which makes two frames late each time. With this on it does so when the sun, weather or your height near the clouds changes, and otherwise every ten seconds.").Value)
            {
                try { Reflections.Install(harmony); }
                catch (Exception e) { Log.LogWarning("Reflections are still redrawn every second. " + e.Message); }
            }
            if (Config.Bind("World", "Move The World Half As Often", true,
                    "As you fly, the game keeps moving the whole world back to its centre, about 17 ms each time. With this on it waits until you are 2 km away instead of 1 km.").Value)
            {
                try { WorldShift.Install(harmony); }
                catch (Exception e) { Log.LogWarning("The world still moves every kilometre. " + e.Message); }
            }
            try { PartWarnings.Install(harmony); }
            catch (Exception e) { Log.LogWarning("The game's errors about far away parts are still all written. " + e.Message); }
            try { PartBodies.Install(harmony, gameObject); }
            catch (Exception e) { Log.LogWarning("A part that breaks off at the wrong moment can still stop the air forces of all planes. " + e.Message); }
            try { SilentSounds.Install(harmony); }
            catch (Exception e) { Log.LogWarning("Some switched-off sounds still write to the log every frame. " + e.Message); }
            gameObject.AddComponent<PointerErrors>();
            gameObject.AddComponent<SoundWatch>();
            gameObject.AddComponent<SlowWatch>();
            PictureTest.Wanted = Config.Bind("Measuring", "Picture Test", false,
                "In the next pause in which the graphics card is slow, leave out one part of the picture after the other and write to the log what each costs. The picture flickers for about ten seconds. Turns itself off when it is through.");
            gameObject.AddComponent<PictureTest>();
            if (Config.Bind("Loading", "Compile Mods Early", true,
                    "Prepare the mods' code in the main menu and on loading screens, instead of when the first plane of a type launches, which stops the game for a moment.").Value)
                gameObject.AddComponent<EarlyCompile>();
            if (measure.Value) gameObject.AddComponent<FrameCost>().Done = () => measure.Value = false;
        }

        // Every plugin is loaded by now, and none has had its first Update.
        private void Start()
        {
            try { SceneSearch.Install(harmony); }
            catch (Exception e) { Log.LogWarning("Mods that search the whole scene still do. " + e.Message); }
            try { UnderwaterScans.Install(harmony); }
            catch (Exception e) { Log.LogWarning("Undertow still searches the whole scene under water. " + e); }
            try { BayDoorBoxes.Install(harmony); }
            catch (Exception e) { Log.LogWarning("Each new Bastion still stops the game while its bay is measured. " + e); }
            if (Config.Bind("Loading", "Cut Ships Once", true,
                    "Prepare the sections Undertow's ships break into while the first mission loads, about a second or two. Otherwise the game stops for 0.5 to 0.9 seconds for every such ship that is put to sea.").Value)
            {
                try
                {
                    if (ShipSections.Install(harmony))
                        MissionLoading.Prepare(harmony, ShipSections.Steps(), line => Log.LogInfo("Undertow's ships " + line),
                            problem => Log.LogWarning("Undertow's ships couldn't be prepared, the first of each class stops the game for a moment. " + problem));
                }
                catch (Exception e) { Log.LogWarning("Undertow still cuts up the hull of each of its ships. " + e); }
            }
            try { PhantomGear.Install(harmony); }
            catch (Exception e) { Log.LogWarning("The F-4E's landing gear is still redone in every frame. " + e); }
            try { PhantomDamage.Install(harmony); }
            catch (Exception e) { Log.LogWarning("The F-4E's whole skin is still checked in every frame. " + e); }
            try { PhantomWords.Install(harmony); }
            catch (Exception e) { Log.LogWarning("The F-4E still stops the game while it looks for the weapons it can carry. " + e.Message); }
            try { MissileDonors.Install(harmony); }
            catch (Exception e) { Log.LogWarning("The PL-10 to PL-17 still search all of memory at every launch. " + e); }
            try { SharpPaints.Install(harmony); }
            catch (Exception e) { Log.LogWarning("The sharper Brawler's, Vagrant's and Chicane's paints are still filled before they are read. " + e); }
            try { PartMarkers.Install(harmony); }
            catch (Exception e) { Log.LogWarning("Some mods still ask every part of every plane whether it is theirs. " + e); }
            if (Config.Bind("Battle", "Less Unseen Mod Work", true,
                    "Let NO Infantry's squads inside vehicles, the BT-01's rotor blur and Overwatch's looks at every unit work less often where nobody can tell. Overwatch's calls can come half a second later while you have no aircraft.").Value)
            {
                try { ModRests.Install(harmony); }
                catch (Exception e) { Log.LogWarning("Some mods still do work in every frame that can't be seen. " + e); }
            }
            if (Config.Bind("Battle", "Shared Contact Searches", true,
                    "Look up once a frame where each enemy is that the turrets of a side search through. The result is the same, and is compared with the game's.").Value)
            {
                try { ContactSearch.Install(harmony); }
                catch (Exception e) { Log.LogWarning("Every turret still looks up all enemies by itself. " + e); }
            }
            if (Config.Bind("Flight", "Shorter Flight Sums", true,
                    "Leave the changes of plane mods out for planes that aren't theirs, and push a distant plane once instead of once for each of its parts. The result is the same, and is compared with the long way's.").Value)
            {
                try { FlightSums.Install(harmony); }
                catch (Exception e) { Log.LogWarning("Every part of every plane still takes the long way through the flight sums. " + e); }
            }
            if (Config.Bind("Flight", "Shorter Rotor Sums", true,
                    "Work out the forces on helicopter rotors with plain numbers instead of moving the blades dozens of times a step. The result is the same, and is compared with the game's.").Value)
            {
                try { Rotors.Install(harmony); }
                catch (Exception e) { Log.LogWarning("Helicopter rotors are still worked out the game's way. " + e); }
            }
        }

        /// <summary>
        /// Changes a method's code. A change that doesn't fit is taken back: it would otherwise stay on the list, and make
        /// every later change of that method fail, by any mod.
        /// </summary>
        internal static void Rewrite(Harmony harmony, MethodBase method, Type type, string change)
        {
            try { harmony.Patch(method, transpiler: new HarmonyMethod(type, change)); }
            catch (Exception e)
            {
                harmony.Unpatch(method, AccessTools.Method(type, change));
                throw new NotSupportedException($"{method.DeclaringType?.Name}.{method.Name} could not be changed: {e.GetBaseException().Message}", e);
            }
        }

        /// <summary>
        /// Unity calls this for a drawing step written for its old renderer, which it no longer runs. All it does is
        /// write the same warning to the log, every frame for every camera (Unified Better Night's street light haze).
        /// </summary>
        private static bool SkipWarning() => false;
    }
}
