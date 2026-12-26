using System;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CourierFixes;

/// <summary>
/// Gives the Courier and Bastion the engine sounds and exhaust haze of the game's own C-75. Their mod was made for an older
/// game, where every engine carried its own sound. Now the aircraft mixes one set of jet sounds by the direction you hear
/// it from, and only with a switch the mod leaves off. The mod then copies its sounds from the first aircraft it comes
/// across, which in a large pack can be anything.
/// </summary>
internal static class Engines
{
    /// <summary>The C-75, a jet transport. Any other of the game's jets does when it has no such sounds.</summary>
    private const string Donor = "CargoJet1";

    private static readonly string[] Sources =
        { "distantAudio", "turbineAirAudio", "intakeAirAudio", "intakeAirDistantAudio", "exhaustAirMaxAudio", "exhaustAirMinAudio", "exhaustAirDistantAudio" };
    private static readonly string[] Values =
        { "turbineAirInteriorSound", "turbineAirExteriorSound", "turbineAirBasePitch", "turbineAirPitchRange", "flightSoundVolume" };
    private static readonly string[] FanSources = { "turbineSpoolAudio", "turbineIntakeAudio" };
    private static readonly string[] FanValues =
        { "interiorSpoolSound", "exteriorSpoolSound", "turbineAudioBasePitch", "turbineAudioPitchRange", "turbineAudioVolume" };
    private static readonly (string field, float value)[] HazeValues =
    {
        ("sizeMin", HazeRules.SizeIdle), ("sizeMax", HazeRules.SizeFull),
        ("speedMin", HazeRules.SpeedIdle), ("speedMax", HazeRules.SpeedFull),
        ("lifeMin", HazeRules.LifeIdle), ("lifeMax", HazeRules.LifeFull),
        ("opacityMin", HazeRules.OpacityIdle), ("opacityMax", HazeRules.OpacityFull),
    };

    private static ManualLogSource log;
    private static string reported;

    /// <summary>Returns what went wrong, or null.</summary>
    internal static string Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        string missing = Sources.Concat(Values).Concat(new[] { "useDirectionalAudio", "nozzles" }).FirstOrDefault(name => AccessTools.DeclaredField(typeof(Aircraft), name) == null)
            ?? FanSources.Concat(FanValues).FirstOrDefault(name => AccessTools.DeclaredField(typeof(Turbofan), name) == null);
        Type haze = AccessTools.DeclaredField(typeof(JetNozzle), "heatHaze")?.FieldType;
        if (haze == null || AccessTools.DeclaredField(typeof(JetNozzle), "thrustTransform") == null) missing = missing ?? "heatHaze";
        else missing = missing ?? HazeValues.Select(value => value.field).Concat(new[] { "system" }).FirstOrDefault(name => AccessTools.DeclaredField(haze, name) == null);
        MethodInfo awake = AccessTools.DeclaredMethod(typeof(Aircraft), "Awake");
        if (missing != null || awake == null) return $"the game's aircraft have no {missing ?? "Awake"}";
        harmony.Patch(awake, prefix: new HarmonyMethod(typeof(Engines), nameof(BeforeAwake)));
        return null;
    }

    /// <summary>Before the aircraft announces its sounds to the game.</summary>
    private static void BeforeAwake(Aircraft __instance)
    {
        string key = __instance.definition != null ? __instance.definition.jsonKey : null;
        if (key != Plugin.CourierKey && key != Plugin.BastionKey) return;
        string result;
        try
        {
            Aircraft donor = FindDonor();
            result = donor == null ? "no jet to take engine sounds from" : Borrow(__instance, donor);
        }
        catch (Exception problem)
        {
            // An aircraft without engine sounds is better than one that doesn't appear.
            result = "engine sounds: " + problem;
        }
        if (result != reported) log?.LogInfo("Courier and Bastion engines: " + result);
        reported = result;
    }

    private static Aircraft FindDonor()
    {
        if (Encyclopedia.i == null) return null;
        return Encyclopedia.i.aircraft
            .Where(definition => definition != null && definition.unitPrefab != null && definition.jsonKey != Plugin.CourierKey && definition.jsonKey != Plugin.BastionKey)
            .OrderBy(definition => definition.jsonKey == Donor ? 0 : 1)
            .Select(definition => definition.unitPrefab.GetComponent<Aircraft>())
            .FirstOrDefault(Suits);
    }

    private static bool Suits(Aircraft donor) =>
        donor != null && (bool)Read(donor, "useDirectionalAudio") && Sources.Skip(1).All(name => Has(donor, name)) && Fan(donor) != null;

    private static Turbofan Fan(Aircraft donor) =>
        donor.GetComponentsInChildren<Turbofan>(true).FirstOrDefault(fan => FanSources.All(name => Has(fan, name)));

    private static string Borrow(Aircraft aircraft, Aircraft donor)
    {
        foreach (string name in Sources) CopySource(aircraft, donor, name);
        foreach (string name in Values) Write(aircraft, name, Read(donor, name));
        // The mod looks no further once it finds this one, so it has to be there even where the donor has none.
        if (!Has(aircraft, "distantAudio")) Write(aircraft, "distantAudio", Read(aircraft, "exhaustAirDistantAudio"));

        JetNozzle[] nozzles = aircraft.GetComponentsInChildren<JetNozzle>(true);
        if (nozzles.Length == 0) return "no engine nozzles found";
        Write(aircraft, "nozzles", nozzles);
        Write(aircraft, "useDirectionalAudio", true);

        Turbofan model = Fan(donor);
        Turbofan[] fans = aircraft.GetComponentsInChildren<Turbofan>(true);
        foreach (Turbofan fan in fans)
        {
            foreach (string name in FanSources) CopySource(fan, model, name);
            foreach (string name in FanValues) Write(fan, name, Read(model, name));
        }

        string haze = Plugin.Haze.Value ? Haze(nozzles, donor) : NoHaze(nozzles);
        return $"sounds of the {donor.definition.unitName} on {fans.Length} engines, {haze}";
    }

    private static string Haze(JetNozzle[] nozzles, Aircraft donor)
    {
        JetNozzle model = donor.GetComponentsInChildren<JetNozzle>(true).FirstOrDefault(nozzle => Particles(Read(nozzle, "heatHaze")) != null);
        if (model == null) return "which has no exhaust haze to give";
        ParticleSystem system = Particles(Read(model, "heatHaze"));
        NoHaze(nozzles);
        foreach (JetNozzle nozzle in nozzles)
        {
            var outlet = (Transform)Read(nozzle, "thrustTransform");
            ParticleSystem copy = UnityEngine.Object.Instantiate(system, outlet, false);
            copy.name = "Exhaust haze";
            // The puffs leave along the system's own forward axis: turned to the back, then down a little.
            copy.transform.localPosition = new Vector3(0f, 0f, -HazeRules.Start);
            copy.transform.localRotation = Quaternion.Euler(HazeRules.Tilt, 180f, 0f);
            copy.transform.localScale = Vector3.one;
            Shape(copy);
            copy.gameObject.SetActive(true);

            object own = Read(model, "heatHaze"); // a fresh box: the field is a struct
            Write(own, "system", copy);
            foreach ((string field, float value) in HazeValues) Write(own, field, value);
            // The nozzle does this in its own Awake, which may have run already.
            AccessTools.DeclaredMethod(own.GetType(), "Initialize").Invoke(own, null);
            Write(nozzle, "heatHaze", own);
        }
        return $"exhaust haze on {nozzles.Length}, {HazeRules.Reach(0f):0.#} to {HazeRules.Reach(1f):0.#} m long";
    }

    /// <summary>Takes off what makes the C-75's haze wander: its wide start, side drift, wind, and puffs drawn out by speed.</summary>
    private static void Shape(ParticleSystem system)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.radius = HazeRules.Radius;
        shape.angle = HazeRules.Spread;
        ParticleSystem.ForceOverLifetimeModule drift = system.forceOverLifetime;
        drift.enabled = false;
        ParticleSystem.ExternalForcesModule wind = system.externalForces;
        wind.enabled = false;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        if (renderer != null) renderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    /// <summary>Switches off the haze that the mod left on the engines.</summary>
    private static string NoHaze(JetNozzle[] nozzles)
    {
        foreach (JetNozzle nozzle in nozzles)
        {
            ParticleSystem old = Particles(Read(nozzle, "heatHaze"));
            if (old == null) continue;
            old.gameObject.SetActive(false);
            object own = Read(nozzle, "heatHaze");
            Write(own, "system", null); // or the nozzle keeps starting it
            Write(nozzle, "heatHaze", own);
        }
        return "no exhaust haze";
    }

    private static ParticleSystem Particles(object haze)
    {
        var system = Read(haze, "system") as ParticleSystem;
        return system != null ? system : null; // Unity's own test: a missing one is not a C# null
    }

    private static bool Has(object owner, string field) => Read(owner, field) is AudioSource source && source != null;

    private static object Read(object owner, string field) => AccessTools.DeclaredField(owner.GetType(), field).GetValue(owner);

    private static void Write(object owner, string field, object value) => AccessTools.DeclaredField(owner.GetType(), field).SetValue(owner, value);

    /// <summary>Puts a copy of the donor's source on the owner, in place of what the mod may have put there.</summary>
    private static void CopySource(Component owner, Component donor, string field)
    {
        if (!Has(donor, field)) return;
        var model = (AudioSource)Read(donor, field);
        if (Has(owner, field))
        {
            GameObject old = ((AudioSource)Read(owner, field)).gameObject;
            if (old.name.StartsWith("Courier_", StringComparison.Ordinal)) UnityEngine.Object.Destroy(old);
        }

        var holder = new GameObject("Engine " + field);
        holder.SetActive(false); // so that it starts to play with its clip in place
        holder.transform.SetParent(owner.transform, false);
        AudioSource source = holder.AddComponent<AudioSource>();
        source.clip = model.clip;
        source.loop = model.loop;
        source.playOnAwake = model.playOnAwake;
        source.outputAudioMixerGroup = model.outputAudioMixerGroup;
        source.priority = model.priority;
        source.volume = model.volume;
        source.pitch = model.pitch;
        source.dopplerLevel = model.dopplerLevel;
        source.minDistance = model.minDistance;
        source.maxDistance = model.maxDistance;
        source.rolloffMode = model.rolloffMode;
        if (model.rolloffMode == AudioRolloffMode.Custom)
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, model.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
        source.SetCustomCurve(AudioSourceCurveType.SpatialBlend, model.GetCustomCurve(AudioSourceCurveType.SpatialBlend));
        source.SetCustomCurve(AudioSourceCurveType.Spread, model.GetCustomCurve(AudioSourceCurveType.Spread));
        source.enabled = model.enabled;
        holder.SetActive(true);
        Write(owner, field, source);
    }
}
