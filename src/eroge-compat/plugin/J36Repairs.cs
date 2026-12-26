using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace ErogeCompat
{
    /// <summary>
    /// Fills in the fields that 0.35 added to the J-36's prefab. Engine sounds and the 3D HUD come from the vanilla KR-67,
    /// which the mod already takes its other parts from. Only empty fields are touched.
    /// </summary>
    internal static class J36Repairs
    {
        private const string AircraftKey = "Eroge_J36_Yulong";
        private const string DonorPrefab = "Multirole1";

        public static void Run()
        {
            if (!Encyclopedia.Lookup.TryGetValue(AircraftKey, out UnitDefinition unit) || !(unit is AircraftDefinition definition))
            {
                Plugin.Log.LogInfo("J-36 not installed, nothing to repair");
                return;
            }
            AircraftDefinition donorDefinition = Encyclopedia.i.aircraft
                .FirstOrDefault(a => a && a.unitPrefab && a.unitPrefab.name == DonorPrefab);
            if (!donorDefinition)
            {
                Plugin.Log.LogError($"Vanilla aircraft {DonorPrefab} not found, the J-36 cannot be repaired");
                return;
            }

            Aircraft aircraft = definition.unitPrefab.GetComponent<Aircraft>();
            Aircraft donor = donorDefinition.unitPrefab.GetComponent<Aircraft>();
            Attempt("flight sounds", () => RepairFlightAudio(aircraft, donor));
            Attempt("engine sounds", () => RepairTurbojets(aircraft, donor));
            Attempt("afterburner sounds", () => RepairAfterburners(aircraft, donor));
            Attempt("terrain warning", () => RepairWarningLights(aircraft, donor));
            Attempt("loadouts and HUD", () => RepairParameters(definition.aircraftParameters, donorDefinition.aircraftParameters, aircraft));
            Attempt("lift points", () => RepairLiftPoints(aircraft));
            Attempt("paint", () => RepairPaint(aircraft, donor));
        }

        private static void Attempt(string what, Action repair)
        {
            try
            {
                repair();
                Plugin.Log.LogInfo($"J-36 {what}: checked");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"J-36 {what}: repair failed: {ex}");
            }
        }

        // ---- Sounds: 0.35 replaced each engine's single looping sound with near, far, intake and exhaust ones ----

        private static readonly string[] FlightAudioSources =
        {
            "turbineAirAudio", "intakeAirAudio", "intakeAirDistantAudio",
            "exhaustAirMaxAudio", "exhaustAirMinAudio", "exhaustAirDistantAudio",
        };

        private static readonly string[] FlightAudioSettings =
        {
            "turbineAirInteriorSound", "turbineAirExteriorSound", "turbineAirBasePitch", "turbineAirPitchRange", "flightSoundVolume",
        };

        private static void RepairFlightAudio(Aircraft aircraft, Aircraft donor)
        {
            if (Get<AudioSource>(aircraft, "distantAudio") || Get<AudioSource>(aircraft, "turbineAirAudio")) return;
            foreach (string field in FlightAudioSources)
                Set(aircraft, field, CloneSource(Get<AudioSource>(donor, field), aircraft.gameObject));
            CopyFields(donor, aircraft, FlightAudioSettings);
            Set(aircraft, "nozzles", aircraft.GetComponentsInChildren<JetNozzle>(true));
            Set(aircraft, "useDirectionalAudio", true);
        }

        private static readonly string[] TurbojetAudioSettings =
        {
            "interiorSpoolSound", "exteriorSpoolSound", "turbineAudioBasePitch", "turbineAudioPitchRange", "turbineAudioVolume",
        };

        private static void RepairTurbojets(Aircraft aircraft, Aircraft donor)
        {
            Turbojet donorJet = donor.GetComponentInChildren<Turbojet>(true);
            foreach (Turbojet jet in aircraft.GetComponentsInChildren<Turbojet>(true))
            {
                if (Get<AudioSource>(jet, "turbineSpoolAudio")) continue;
                Silence(jet.gameObject);
                foreach (string field in new[] { "turbineSpoolAudio", "turbineIntakeAudio" })
                    Set(jet, field, CloneSource(Get<AudioSource>(donorJet, field), jet.gameObject));
                CopyFields(donorJet, jet, TurbojetAudioSettings);
            }
        }

        private static readonly string[] AfterburnerAudioSettings = { "interiorSound", "exteriorSound", "afterburnerVolume" };

        private static void RepairAfterburners(Aircraft aircraft, Aircraft donor)
        {
            object donorBurner = donor.GetComponentsInChildren<JetNozzle>(true)
                .SelectMany(n => Get<Array>(n, "afterburners").Cast<object>()).First();
            foreach (JetNozzle nozzle in aircraft.GetComponentsInChildren<JetNozzle>(true))
            {
                object[] burners = Get<Array>(nozzle, "afterburners").Cast<object>().ToArray();
                if (burners.All(b => Get<AudioSource>(b, "distantSource"))) continue;
                Silence(nozzle.gameObject);
                foreach (object burner in burners)
                {
                    AudioSource old = Get<AudioSource>(burner, "source");
                    if (old) Silence(old.gameObject);
                    // The old near source is replaced too: 0.35 expects sources that start playing on their own.
                    foreach (string field in new[] { "source", "distantSource" })
                        Set(burner, field, CloneSource(Get<AudioSource>(donorBurner, field), nozzle.gameObject));
                    CopyFields(donorBurner, burner, AfterburnerAudioSettings);
                }
            }
        }

        /// <summary>Turns off 0.34 sound sources that nothing controls any more.</summary>
        private static void Silence(GameObject host)
        {
            foreach (AudioSource source in host.GetComponents<AudioSource>())
            {
                source.playOnAwake = false;
                source.volume = 0f;
                source.enabled = false;
            }
        }

        // ---- Cockpit, loadouts and HUD ----

        private static void RepairWarningLights(Aircraft aircraft, Aircraft donor)
        {
            CockpitWarningLights donorLights = donor.GetComponentInChildren<CockpitWarningLights>(true);
            foreach (CockpitWarningLights lights in aircraft.GetComponentsInChildren<CockpitWarningLights>(true))
                if (!Get<AudioClip>(lights, "terrainWarningClip"))
                    CopyFields(donorLights, lights, "terrainWarningClip");
        }

        private static void RepairParameters(AircraftParameters parameters, AircraftParameters donor, Aircraft aircraft)
        {
            if (!parameters.physicalHUDExtras) parameters.physicalHUDExtras = donor.physicalHUDExtras;

            // The mod's own default and AI loadouts are all empty, but 0.35 still needs one entry per hardpoint set.
            int sets = aircraft.weaponManager.hardpointSets.Length;
            if (parameters.DefaultPlayerLoadout == null || parameters.DefaultPlayerLoadout.mounts.Count != sets)
                parameters.DefaultPlayerLoadout = EmptyLoadout(sets);
            foreach (StandardLoadout standard in parameters.StandardLoadouts)
                if (standard.loadout == null || standard.loadout.mounts.Count != sets)
                    standard.loadout = EmptyLoadout(sets);
        }

        private static Loadout EmptyLoadout(int sets) =>
            new Loadout(Enumerable.Repeat(Loadout.Mount.Empty, sets).ToList());

        // ---- Flight ----

        private static readonly FieldInfo CenterOfLift = AccessTools.Field(typeof(AeroPart), "centerOfLift");

        /// <summary>
        /// The game adds each part's centre of lift to the place of its lift transform. The mod stored that place itself, so
        /// far from the camera, where the jet is one body, lift pulled at twice the distance and the game logged an error for
        /// 14 parts at every physics step. The mod's lift transforms are already in the right place, so nothing is added.
        /// Near the camera the mod works the value out itself.
        /// </summary>
        private static void RepairLiftPoints(Aircraft aircraft)
        {
            foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
                CenterOfLift.SetValue(part, Vector3.zero);
        }

        // ---- Paint ----

        private const string ModSkinShader = "J36/Aircraft Skin";
        private const string GameSkinShader = "Shader Graphs/AircraftSkin";

        /// <summary>
        /// The mod's own paint shader was compiled for the older Unity version. If this PC cannot run it, or the player asks
        /// for it, the game's paint shader is used instead: it has the same texture slots.
        /// </summary>
        private static void RepairPaint(Aircraft aircraft, Aircraft donor)
        {
            List<Material> skins = Materials(aircraft).Where(m => m.shader && m.shader.name == ModSkinShader).ToList();
            bool supported = skins.All(m => m.shader.isSupported);
            Plugin.Log.LogInfo($"J-36 paint: {skins.Count} materials, own shader supported: {supported}");
            if (skins.Count == 0 || (supported && !Plugin.UseGameSkinShader.Value)) return;

            Shader game = Materials(donor).Select(m => m.shader).FirstOrDefault(s => s && s.name == GameSkinShader)
                ?? Shader.Find(GameSkinShader)
                ?? throw new InvalidOperationException($"{GameSkinShader} not found");
            foreach (Material skin in skins) skin.shader = game;
            Plugin.Log.LogInfo("J-36 paint: using the game's shader");
        }

        private static IEnumerable<Material> Materials(Aircraft aircraft) =>
            aircraft.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct();

        // ---- Helpers ----

        private static AudioSource CloneSource(AudioSource from, GameObject host)
        {
            AudioSource to = host.AddComponent<AudioSource>();
            to.clip = from.clip;
            to.outputAudioMixerGroup = from.outputAudioMixerGroup;
            to.playOnAwake = from.playOnAwake;
            to.loop = from.loop;
            to.mute = from.mute;
            to.volume = from.volume;
            to.pitch = from.pitch;
            to.priority = from.priority;
            to.panStereo = from.panStereo;
            to.spatialBlend = from.spatialBlend;
            to.spatialize = from.spatialize;
            to.reverbZoneMix = from.reverbZoneMix;
            to.dopplerLevel = from.dopplerLevel;
            to.spread = from.spread;
            to.velocityUpdateMode = from.velocityUpdateMode;
            to.bypassEffects = from.bypassEffects;
            to.bypassListenerEffects = from.bypassListenerEffects;
            to.bypassReverbZones = from.bypassReverbZones;
            to.minDistance = from.minDistance;
            to.maxDistance = from.maxDistance;
            to.rolloffMode = from.rolloffMode;
            if (from.rolloffMode == AudioRolloffMode.Custom)
                to.SetCustomCurve(AudioSourceCurveType.CustomRolloff, from.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            to.enabled = from.enabled;
            return to;
        }

        private static void CopyFields(object from, object to, params string[] fields)
        {
            foreach (string field in fields) Set(to, field, Get<object>(from, field));
        }

        private static T Get<T>(object target, string field) where T : class => Field(target, field).GetValue(target) as T;

        private static void Set(object target, string field, object value) => Field(target, field).SetValue(target, value);

        private static FieldInfo Field(object target, string field) =>
            AccessTools.Field(target.GetType(), field) ?? throw new MissingFieldException(target.GetType().FullName, field);
    }
}
