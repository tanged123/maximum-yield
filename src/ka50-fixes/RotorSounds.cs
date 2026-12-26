using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Ka50Fixes;

/// <summary>
/// Gives the Ka-50 the rotor and turbine sounds of the game's own coaxial helicopter, the UH-90 Ibis. The mod makes its
/// own from short, dull loops that fade from 15 m on, so in the outside view it is hardly heard next to the game's
/// helicopters, which carry at full volume for 50 m and have a separate sound for far away. The mod's two sources are
/// muted. Its warnings, voices, wind and landing gear stay.
/// </summary>
internal sealed class RotorSounds : MonoBehaviour
{
    /// <summary>The UH-90 Ibis. It has two rotors on one mast too.</summary>
    private const string Donor = "UtilityHelo1";

    /// <summary>Megawatts the Ka-50's engines give at full power (Coaxial.Run in the mod).</summary>
    private const float FullPower = 3.28f;

    /// <summary>The top of the mast, between the two rotors.</summary>
    private static readonly Vector3 Hub = new Vector3(0f, 2.03f, 0.82f);

    private static AccessTools.FieldRef<object, float> gasRpm, powerMegawatts;
    private static ManualLogSource log;
    private static bool? reported;

    private sealed class Loop
    {
        public AudioSource source;
        public AudioClip outside, cockpit;
        public float volume, pitch;
    }

    private readonly List<Loop> rotors = new List<Loop>(), turbines = new List<Loop>();
    private AudioSource distant;
    private bool inCockpit;

    /// <summary>Returns what is missing in the mod, or null when the patch is in place.</summary>
    internal static string Install(Harmony harmony, Assembly mod, ManualLogSource logger)
    {
        log = logger;
        Type audio = mod.GetType("BlackShark.Annunciator"), rotor = mod.GetType("BlackShark.Coaxial");
        MethodInfo run = audio == null ? null : AccessTools.DeclaredMethod(audio, "Run");
        if (run == null || rotor == null) return "no sound update";
        string[] names = run.GetParameters().Select(parameter => parameter.Name).ToArray();
        if (!new[] { "sim", "rpm", "inside", "isPlayer" }.All(names.Contains)) return "other sound inputs";
        if (new[] { "rotor", "turbine" }.Any(name => AccessTools.DeclaredField(audio, name)?.FieldType != typeof(AudioSource)))
            return "no rotor or turbine sound";
        if (new[] { "gasRPM", "powerMW" }.Any(name => AccessTools.DeclaredField(rotor, name)?.FieldType != typeof(float)))
            return "no engine speed or power";

        gasRpm = AccessTools.FieldRefAccess<float>(rotor, "gasRPM");
        powerMegawatts = AccessTools.FieldRefAccess<float>(rotor, "powerMW");
        harmony.Patch(run, postfix: new HarmonyMethod(typeof(RotorSounds), nameof(AfterRun)));
        return null;
    }

    /// <summary>The mod calls Run once a frame for each Ka-50 in a mission, but not for the one in the hangar view.</summary>
    private static void AfterRun(MonoBehaviour __instance, object sim, float rpm, bool inside, bool isPlayer,
        AudioSource ___rotor, AudioSource ___turbine)
    {
        if (!__instance.TryGetComponent(out RotorSounds sounds))
        {
            sounds = __instance.gameObject.AddComponent<RotorSounds>();
            sounds.enabled = sounds.Borrow();
            if (sounds.enabled) ___rotor.mute = ___turbine.mute = true;
        }
        if (sounds.enabled) sounds.Play(rpm, TurbineSpeed(sim), Power(sim), inside && isPlayer);
    }

    internal static float TurbineSpeed(object sim) => gasRpm(sim);

    /// <summary>1 is full power.</summary>
    internal static float Power(object sim) => powerMegawatts(sim) / FullPower;

    /// <summary>False when the donor has no sounds to give; the Ka-50 then keeps its own.</summary>
    private bool Borrow()
    {
        string problem = null;
        // The mod tests a copy of its aircraft while the game is still loading, when the list may not be there yet.
        UnitDefinition definition = null;
        Encyclopedia.Lookup?.TryGetValue(Donor, out definition);
        if (definition is not AircraftDefinition ibis || ibis.unitPrefab == null)
            problem = "not found";
        else
        {
            Transform hub = new GameObject("Ka50 rotor sounds").transform;
            hub.SetParent(transform, false);
            hub.localPosition = Hub;
            foreach (RotorShaft shaft in ibis.unitPrefab.GetComponentsInChildren<RotorShaft>(true))
                Add(rotors, hub, Read<AudioSource>(shaft, "rotorSource"), Read<AudioClip>(shaft, "exteriorSound"),
                    Read<AudioClip>(shaft, "interiorSound"), Read<float>(shaft, "volume"), Read<float>(shaft, "pitch"));
            foreach (TurbineEngine engine in ibis.unitPrefab.GetComponentsInChildren<TurbineEngine>(true))
            {
                AudioSource model = engine.GetComponent<AudioSource>();
                AudioClip clip = model == null ? null : model.clip;
                Add(turbines, hub, model, clip, clip, Read<float>(engine, "volume"), Read<float>(engine, "pitch"));
            }
            if (ibis.unitPrefab.TryGetComponent(out Aircraft aircraft))
            {
                AudioSource model = Read<AudioSource>(aircraft, "distantAudio");
                if (model != null && model.clip != null) distant = Copy(model, hub, model.clip);
            }
            if (rotors.Count == 0) problem = "has no rotor sound";
        }
        if (reported != (problem == null))
        {
            if (problem == null) log?.LogInfo($"Rotor sounds of the UH-90 Ibis: {rotors.Count} rotors, {turbines.Count} turbines, distant {(distant != null ? "yes" : "no")}");
            else log?.LogWarning($"The UH-90 Ibis {problem}, so the Ka-50 keeps its own, quieter rotor sounds");
        }
        reported = problem == null;
        return problem == null;
    }

    private static T Read<T>(object owner, string field) => (T)AccessTools.DeclaredField(owner.GetType(), field).GetValue(owner);

    private static void Add(List<Loop> loops, Transform parent, AudioSource model, AudioClip outside, AudioClip cockpit, float volume, float pitch)
    {
        if (model == null || outside == null) return;
        loops.Add(new Loop
        {
            source = Copy(model, parent, outside), outside = outside, cockpit = cockpit != null ? cockpit : outside, volume = volume, pitch = pitch,
        });
    }

    /// <summary>A silent, looping source that carries as far as the model does.</summary>
    private static AudioSource Copy(AudioSource model, Transform parent, AudioClip clip)
    {
        AudioSource source = parent.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0f;
        source.outputAudioMixerGroup = model.outputAudioMixerGroup;
        source.priority = model.priority;
        source.dopplerLevel = model.dopplerLevel;
        source.minDistance = model.minDistance;
        source.maxDistance = model.maxDistance;
        source.rolloffMode = model.rolloffMode;
        if (model.rolloffMode == AudioRolloffMode.Custom)
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, model.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
        source.SetCustomCurve(AudioSourceCurveType.SpatialBlend, model.GetCustomCurve(AudioSourceCurveType.SpatialBlend));
        source.SetCustomCurve(AudioSourceCurveType.Spread, model.GetCustomCurve(AudioSourceCurveType.Spread));
        Start(source, clip);
        return source;
    }

    /// <summary>Starts at a random place, as the game does, so that two sources with one clip don't sound like one.</summary>
    private static void Start(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.time = UnityEngine.Random.Range(0f, clip.length * 0.99f);
        source.Play();
    }

    private void Play(float rotorSpeed, float turbineSpeed, float power, bool cockpit)
    {
        if (cockpit != inCockpit)
        {
            inCockpit = cockpit;
            foreach (Loop loop in rotors) Start(loop.source, cockpit ? loop.cockpit : loop.outside);
        }
        foreach (Loop loop in rotors) Set(loop.source, RotorMix(rotorSpeed, loop.volume, loop.pitch));
        foreach (Loop loop in turbines) Set(loop.source, TurbineMix(turbineSpeed, power, loop.volume, loop.pitch));
        if (distant != null) Set(distant, DistantMix(rotorSpeed));
    }

    private static void Set(AudioSource source, (float volume, float pitch) mix) => (source.volume, source.pitch) = mix;

    /// <summary>As RotorShaft.AnimateRotor.</summary>
    internal static (float volume, float pitch) RotorMix(float speed, float volume, float pitch) =>
        (Mathf.Clamp01(speed * volume), speed * pitch);

    /// <summary>As TurbineEngine.Animate with the engine running.</summary>
    internal static (float volume, float pitch) TurbineMix(float speed, float power, float volume, float pitch)
    {
        power = Mathf.Clamp01(power);
        // An engine that stands still has to be silent and must not keep the idle pitch.
        return (Mathf.Clamp01(speed * (0.25f + 0.75f * power) * volume), Mathf.Max(0f, speed * (1f + pitch) - power * pitch));
    }

    /// <summary>As Aircraft.UpdateAudio. The clip's own curve keeps it silent up close.</summary>
    internal static (float volume, float pitch) DistantMix(float speed) => (Mathf.Clamp01(speed * 2f), speed * 1.1f);
}
