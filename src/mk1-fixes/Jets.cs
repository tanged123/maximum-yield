using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// The Cordium engines: a flame behind each, afterburners in the last tenth of the throttle, and four lift jets in the belly. The
/// author's hover lifted the aircraft with nothing to see; the jets show where it comes from. Their doors open with the gear out
/// and the engines running, they burn harder as it climbs, blow up dust, and close flush with the gear in.
/// </summary>
internal sealed class Jets : MonoBehaviour, IThrustSource
{
    /// <summary>Seconds the doors take. The hover's lift comes and goes in the same time.</summary>
    internal const float DoorTime = 1.2f;

    /// <summary>
    /// In m/s, from <see cref="Top"/> up and at sea level. Above it the thrust fades, with and without the afterburners, so that level
    /// flight ends near 2750 km/h high up and near 1800 just above the sea. The author's engines push as hard at any height.
    /// </summary>
    internal const float FullUpTo = 700f, FullAtSea = 475f;

    /// <summary>In metres. From here up the limit rises no further.</summary>
    private const float Top = 11000f;

    /// <summary>Of one afterburner, in newtons and kg/s.</summary>
    internal const float BurnerThrust = 110000f, BurnerFuel = 0.5f;

    /// <summary>The afterburners come in over the last part of the throttle.</summary>
    internal const float BurnerFrom = 0.9f;

    /// <summary>With both lift jets of a pair at full power the game's dust is at its strongest.</summary>
    private const float DustThrust = 150000f;

    /// <summary>In metres above the ground: below it the aircraft stands on its wheels.</summary>
    private const float Standing = 1.5f;

    /// <summary>Middle of the right nozzle's mouth and of the right lift jets' mouths, in the aircraft's space (model/mechanics.py).</summary>
    internal static readonly Vector3 Mouth = new(1.78f, 0.105f, -10.98f), Front = new(0.44f, -0.44f, 2.97f), Rear = new(1.78f, -0.66f, -6.40f);

    /// <summary>How wide the flames are next to the one in model/flame.py.</summary>
    private const float MainSize = 0.9f, FrontSize = 0.58f, RearSize = 0.72f;

    /// <summary>The game's fighters whose afterburner sound fits, best first.</summary>
    private static readonly string[] Donors = { "Multirole1", "Fighter1", "SmallFighter1" };

    private static readonly Type Burner = AccessTools.Inner(typeof(JetNozzle), "Afterburner");
    private static readonly FieldInfo Burners = AccessTools.Field(typeof(JetNozzle), "afterburners"), Part = AccessTools.Field(typeof(JetNozzle), "part"),
        Outlet = AccessTools.Field(typeof(JetNozzle), "thrustTransform");
    private static Type engineType;
    private static FieldInfo engineLimit;
    private static MethodInfo interior;
    private static object donor;
    private static bool failed, told;

    /// <summary>The doors over the lift jets and the side each reaches to from its hinge. <see cref="Undercarriage"/> makes them.</summary>
    internal readonly List<(Transform Door, float Side)> Doors = new();

    private readonly List<(JetNozzle Nozzle, object Burner, UnitPart Part, Flame Flame)> engines = new();
    private readonly List<(UnitPart Part, Flame Flame, bool Front)> lifts = new();
    private readonly List<Light> glows = new();
    private readonly List<Component> turbines = new();
    private AudioSource sound;
    private Aircraft aircraft;
    private float open, shownOpen = -1f, lift;

    internal static string Find(Assembly mod)
    {
        engineType = mod.GetType("PWMk1.PWTurbojet");
        interior = engineType == null ? null : AccessTools.DeclaredMethod(engineType, "SetInteriorSounds");
        if (interior == null) return "no PWTurbojet.SetInteriorSounds";
        engineLimit = AccessTools.DeclaredField(engineType, "maxSpeed");
        if (engineLimit?.FieldType != typeof(float)) return "no PWTurbojet.maxSpeed";
        foreach (string field in new[] { "flameRenderer", "nozzleGlowRenderer", "source", "distantSource", "interiorSound", "exteriorSound", "afterburnerVolume", "smoothing", "throttleStart", "throttleEnd", "thrust", "fuelConsumption", "IRIntensity", "afterburnerAmount" })
            if (Burner == null || AccessTools.Field(Burner, field) == null) return "no JetNozzle.Afterburner." + field;
        return Burners == null || Part == null || Outlet == null ? "no JetNozzle.afterburners" : null;
    }

    /// <summary>The author's engines ignore whether the pilot listens from the cockpit, so their afterburners wouldn't be told.</summary>
    internal static void Install(Harmony harmony) => harmony.Patch(interior, postfix: new HarmonyMethod(typeof(Jets), nameof(AfterInterior)));

    private static void AfterInterior(Component __instance, bool __0)
    {
        if (!ByEngine.TryGetValue(__instance, out Jets jets) || jets == null) return;
        jets.inside = __0;
        foreach ((JetNozzle nozzle, object burner, _, _) in jets.engines)
            if (nozzle != null && burner != null) nozzle.SetInteriorSounds(__0);
    }

    /// <summary>In flight the game takes the parts out of the aircraft's object, so an engine can't look for it there.</summary>
    private static readonly Dictionary<Component, Jets> ByEngine = new();

    private bool inside;

    /// <summary>Takes an afterburner of one of the game's own fighters as a model.</summary>
    internal static void Prepare(Encyclopedia book)
    {
        donor = Donors.Select(key => book.aircraft.Find(unit => unit != null && unit.jsonKey == key)?.unitPrefab).Where(prefab => prefab != null)
            .SelectMany(prefab => prefab.GetComponentsInChildren<JetNozzle>(true)).Select(nozzle => Burners.GetValue(nozzle) as Array)
            .FirstOrDefault(list => list != null && list.Length > 0 && Get(list.GetValue(0), "source") is AudioSource source && source != null
                && Get(list.GetValue(0), "distantSource") is AudioSource far && far != null)?.GetValue(0);
        if (donor == null) Plugin.Log?.LogWarning("The Mk.1 has no afterburners: none of the game's fighters has one to copy");
    }

    private static object Get(object of, string field) => AccessTools.Field(Burner, field).GetValue(of);
    private static void Set(object of, string field, object value) => AccessTools.Field(Burner, field).SetValue(of, value);

    private void Awake()
    {
        if (!gameObject.scene.IsValid()) return; // the prefab itself, which is only being made
        aircraft = GetComponentInParent<Aircraft>();
        if (aircraft == null)
        {
            enabled = false;
            return;
        }
        try { Make(); }
        catch (Exception problem)
        {
            if (!failed) Plugin.Log?.LogError($"The Mk.1's engines stay without flames or afterburners: {problem}");
            failed = true;
        }
    }

    private void Make()
    {
        foreach (Component engine in aircraft.GetComponentsInChildren(engineType, true))
        {
            ByEngine[engine] = this;
            turbines.Add(engine);
        }
        Transform root = aircraft.transform;
        bool flames = Flame.Data != null && Flame.Light != null;
        float sides = 0f;
        foreach (JetNozzle nozzle in aircraft.GetComponentsInChildren<JetNozzle>(true))
        {
            // The author's nozzle objects are both in the middle of the aircraft. Only the points they push from are at the sides.
            var outlet = (Transform)Outlet.GetValue(nozzle);
            float side = Side(root.InverseTransformPoint(outlet.position).x);
            // The engine itself, which can come off. The author names the whole tail.
            UnitPart part = nozzle.GetComponentInParent<UnitPart>(true) ?? (UnitPart)Part.GetValue(nozzle);
            sides += side;
            Flame flame = flames ? new Flame(part.transform, root.TransformPoint(new Vector3(side * Mouth.x, Mouth.y, Mouth.z)), root.rotation, MainSize) : null;
            object burner = donor == null ? null : MakeBurner(nozzle, outlet);
            engines.Add((nozzle, burner, part, flame));
        }
        if (!told && flames)
        {
            if (engines.Count == 2 && sides == 0f) Plugin.Log?.LogInfo("The Mk.1 burns from both nozzles");
            else Plugin.Log?.LogWarning($"The Mk.1's {engines.Count} flames are not one at each nozzle");
            told = true;
        }
        if (flames)
        {
            Quaternion down = root.rotation * Quaternion.Euler(-90f, 0f, 0f); // its back, where the flame goes, points down
            foreach ((Vector3 place, string on, float size) in new[] { (Front, "PWMk1_fuselage_center", FrontSize), (Rear, "PWMk1_fuselage_tail", RearSize) })
            {
                UnitPart part = aircraft.GetComponentsInChildren<UnitPart>(true).FirstOrDefault(found => found.name == on);
                if (part == null) throw new InvalidOperationException("no part " + on);
                foreach (float side in new[] { 1f, -1f })
                    lifts.Add((part, new Flame(part.transform, root.TransformPoint(new Vector3(side * place.x, place.y, place.z)), down, size), place == Front));
                glows.Add(Glow(part.transform, root.TransformPoint(new Vector3(0f, place.y - 0.9f, place.z))));
            }
        }
        if (donor != null)
        {
            sound = Copy((AudioSource)Get(donor, "source"), (AudioClip)Get(donor, "exteriorSound"), "lift jets");
            aircraft.RegisterDopplerSound(sound);
        }
        RaiseDust();
    }

    private object MakeBurner(JetNozzle nozzle, Transform outlet)
    {
        object made = Activator.CreateInstance(Burner, true);
        foreach (string same in new[] { "interiorSound", "exteriorSound", "afterburnerVolume", "smoothing", "IRIntensity" }) Set(made, same, Get(donor, same));
        // The game draws a flame of its own on these two. They have no shape, so nothing is seen of it.
        foreach (string field in new[] { "flameRenderer", "nozzleGlowRenderer" })
        {
            var holder = new GameObject(Model.Ours + field);
            holder.transform.SetParent(nozzle.transform, false);
            var renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ((Renderer)Get(donor, field)).sharedMaterial;
            renderer.enabled = false;
            Set(made, field, renderer);
        }
        Set(made, "source", Copy((AudioSource)Get(donor, "source"), (AudioClip)Get(donor, "exteriorSound"), "afterburner", outlet));
        Set(made, "distantSource", Copy((AudioSource)Get(donor, "distantSource"), null, "afterburner far", outlet));
        Set(made, "throttleEnd", 1f);
        Set(made, "thrust", BurnerThrust);
        Set(made, "throttleStart", BurnerFrom);
        Set(made, "fuelConsumption", BurnerFuel);
        AccessTools.Method(Burner, "Setup").Invoke(made, new object[] { aircraft });
        var list = Array.CreateInstance(Burner, 1);
        list.SetValue(made, 0);
        Burners.SetValue(nozzle, list);
        nozzle.SetInteriorSounds(inside);
        return made;
    }

    private AudioSource Copy(AudioSource model, AudioClip clip, string name, Transform parent = null)
    {
        var holder = new GameObject(Model.Ours + name);
        holder.SetActive(false); // so that it starts to play with its clip in place
        holder.transform.SetParent(parent ?? transform, false);
        AudioSource source = holder.AddComponent<AudioSource>();
        source.clip = clip ?? model.clip;
        source.loop = true;
        source.playOnAwake = true;
        source.outputAudioMixerGroup = model.outputAudioMixerGroup;
        source.priority = model.priority;
        source.volume = 0f;
        source.pitch = model.pitch;
        source.dopplerLevel = model.dopplerLevel;
        source.minDistance = model.minDistance;
        source.maxDistance = model.maxDistance;
        source.rolloffMode = model.rolloffMode;
        foreach (AudioSourceCurveType curve in new[] { AudioSourceCurveType.CustomRolloff, AudioSourceCurveType.SpatialBlend, AudioSourceCurveType.Spread })
            if (curve != AudioSourceCurveType.CustomRolloff || model.rolloffMode == AudioRolloffMode.Custom) source.SetCustomCurve(curve, model.GetCustomCurve(curve));
        source.enabled = false;
        holder.SetActive(true);
        return source;
    }

    private static Light Glow(Transform parent, Vector3 place)
    {
        var holder = new GameObject(Model.Ours + "lift glow");
        holder.transform.position = place;
        holder.transform.SetParent(parent, true);
        var light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.55f, 0.2f);
        light.range = 9f;
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
    }

    /// <summary>The author's aircraft has the game's dust, but it looked for the ground behind the nozzles. Now it looks below the lift jets.</summary>
    private void RaiseDust()
    {
        Downwash dust = aircraft.GetComponentInChildren<Downwash>(true);
        if (dust == null || AccessTools.Field(typeof(Downwash), "downwashSources")?.GetValue(dust) is not Array sources) return;
        for (int i = 0; i < sources.Length; i++)
        {
            var outlet = new GameObject(Model.Ours + "lift outlet").transform;
            outlet.SetParent(transform, false);
            Vector3 place = i % 2 == 0 ? Front : Rear;
            outlet.SetPositionAndRotation(aircraft.transform.TransformPoint(new Vector3(0f, place.y, place.z)), aircraft.transform.rotation * Quaternion.Euler(-90f, 0f, 0f));
            object source = sources.GetValue(i);
            AccessTools.Field(source.GetType(), "castTransform").SetValue(source, outlet);
            AccessTools.Field(source.GetType(), "thrustSource").SetValue(source, this);
            AccessTools.Field(source.GetType(), "thrustSourceObject").SetValue(source, gameObject);
            AccessTools.Field(source.GetType(), "maxThrust").SetValue(source, DustThrust);
        }
    }

    /// <summary>For the game's dust only.</summary>
    public float GetThrust() => lift * DustThrust;

    /// <summary>For the game's dust only.</summary>
    public float GetMaxThrust() => DustThrust;

    private bool Hovering => aircraft.Ignition && aircraft.gearDeployed && !aircraft.disabled;

    private void FixedUpdate()
    {
        if (aircraft == null) return;
        bool hovering = Hovering;
        float limit = Limit(aircraft.transform.position.y - Datum.LocalSeaY);
        foreach (Component turbine in turbines)
            if (turbine != null) engineLimit.SetValue(turbine, limit);
        foreach ((_, object burner, _, _) in engines)
        {
            if (burner == null) continue;
            // With the gear out the mod cancels the engines' push, so the afterburners stay off.
            Set(burner, "throttleStart", hovering ? 2f : BurnerFrom);
            Set(burner, "throttleEnd", hovering ? 3f : 1f);
            Set(burner, "thrust", BurnerThrust * Fade(aircraft.speed, limit));
        }
    }

    /// <summary>The same as the author's engines do above their top speed.</summary>
    internal static float Fade(float speed, float limit) => Mathf.Clamp01(1f - 5f * (speed - limit) / limit);

    /// <summary>The speed up to which the engines push fully at this altitude, both as in <see cref="FullUpTo"/>.</summary>
    internal static float Limit(float altitude) => Mathf.Lerp(FullAtSea, FullUpTo, altitude / Top);

    /// <summary>1 for the right engine, -1 for the left. Something in the middle belongs to neither.</summary>
    internal static float Side(float right) => Mathf.Abs(right) < 0.1f ? throw new InvalidOperationException("an engine's outlet is in the middle") : Mathf.Sign(right);

    /// <summary>How hard the lift jets burn, 0 to 1. The lever is the climb lever: 0.5 holds the height.</summary>
    internal static float Lift(bool standing, float throttle, float lever)
    {
        float climb = Mathf.Clamp01((lever - 0.5f) * 2f), sink = Mathf.Clamp01((0.5f - lever) * 2f);
        return standing ? Mathf.Max(0.12f + 0.25f * throttle, climb) : 0.65f + 0.35f * climb - 0.25f * sink;
    }

    /// <summary>Brightness and length of a main flame, for the throttle the engine has reached and its afterburner.</summary>
    internal static (float Light, float Length) Main(float thrust, float burning) =>
        (Mathf.Lerp(Mathf.Lerp(0.05f, 0.3f, thrust), 1f, burning), Mathf.Lerp(Mathf.Lerp(0.08f, 0.3f, thrust), 1f, burning));

    private void LateUpdate()
    {
        if (aircraft == null) return;
        bool hovering = Hovering;
        open = Mathf.MoveTowards(open, hovering ? 1f : 0f, Time.deltaTime / DoorTime);
        if (open != shownOpen)
        {
            shownOpen = open;
            foreach ((Transform door, float side) in Doors)
                if (door != null) door.localRotation = Quaternion.Euler(0f, 0f, -side * Undercarriage.Open * Mathf.SmoothStep(0f, 1f, open));
        }
        ControlInputs inputs = aircraft.GetInputs();
        // The jets light up once the doors are out of their way.
        float wanted = hovering && open > 0.6f && inputs != null ? Lift(aircraft.radarAlt < Standing, inputs.throttle, inputs.customAxis1) : 0f;
        lift = Mathf.MoveTowards(lift, open <= 0.3f ? 0f : wanted, Time.deltaTime * (open <= 0.3f ? 5f : 1.5f));

        Camera eye = aircraft.displayDetail > 0.02f ? Camera.main : null;
        foreach ((JetNozzle nozzle, object burner, UnitPart part, Flame flame) in engines)
        {
            if (flame == null) continue;
            bool running = nozzle != null && part != null && !part.IsDetached() && nozzle.rpmRatio > 0.2f;
            (float light, float length) = Main(running ? nozzle.thrustRatio : 0f, burner == null || !running ? 0f : (float)Get(burner, "afterburnerAmount"));
            flame.Show(running ? light : 0f, length, eye);
        }
        foreach ((UnitPart part, Flame flame, bool front) in lifts)
            flame.Show(part == null || part.IsDetached() ? 0f : lift * 0.7f, (front ? 0.24f : 0.28f) * (0.5f + 0.6f * lift), eye);
        foreach (Light glow in glows)
        {
            if (glow == null) continue;
            glow.enabled = lift > 0.02f && eye != null;
            glow.intensity = 6f * lift;
        }
        if (sound == null) return;
        sound.enabled = lift > 0.01f && aircraft.displayDetail > 0.2f;
        sound.volume = lift * (inside ? 0.25f : 0.5f);
        sound.pitch = 1.1f + 0.25f * lift;
    }

    private void OnDestroy()
    {
        foreach (Component engine in ByEngine.Where(pair => pair.Value == this).Select(pair => pair.Key).ToList()) ByEngine.Remove(engine);
        foreach ((_, _, _, Flame flame) in engines) flame?.Destroy();
        foreach ((_, Flame flame, _) in lifts) flame.Destroy();
    }
}
