using System;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Effects.VolumetricClouds;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarHorizon;

/// <summary>
/// Lightning inside the clouds. The game's own flash is one huge light in the open air below the clouds, which shows as a white ball,
/// and a thin bolt that ends halfway down. Its place, its timing and its thunder stay; the light becomes a flicker inside the clouds.
/// Dawn's storms have thunder for flashes inside the clouds but no light in the game's clouds, so they get the same flicker. Where one of
/// Dawn's bolts comes down, the clouds above it and the ground around it light up.
/// </summary>
internal static class Storms
{
    private const string DirectorName = "BoscaliSummer.Features.Weather.Runtime.LightningDirector";

    /// <summary>Flashes of Dawn farther away than this are left dark. Its thunder is heard as far.</summary>
    private const float Farthest = 25000f;

    private static readonly System.Random random = new System.Random();
    private static Func<bool> on;
    private static bool withDawn, complained;
    private static StormLights lights;

    // Dawn's lightning, read through its private parts.
    private static Func<object, int> strikeCount;
    private static FieldInfo slots, slotEvent, slotValid, x, z, bottom, cloudBase, time;
    private static readonly float[] seen = new float[8];
    private static int lastCount;

    internal static void Install(Harmony harmony, Func<bool> setting)
    {
        on = setting;
        MethodInfo strike = AccessTools.DeclaredMethod(typeof(Lightning), "GenerateStrike") ?? throw new MissingMemberException("Not found: GenerateStrike");
        harmony.Patch(strike, postfix: new HarmonyMethod(typeof(Storms), nameof(AfterStrike)));
    }

    internal static void InstallDawn(Harmony harmony, Func<bool> setting)
    {
        on = setting;
        Type director = AccessTools.TypeByName(DirectorName) ?? throw new MissingMemberException("Not found: " + DirectorName);
        slots = Field(director, "strikes");
        Type slot = slots.FieldType.GetElementType();
        slotEvent = Field(slot, "Event");
        slotValid = Field(slot, "Valid");
        Type strike = slotEvent.FieldType;
        x = Field(strike, "X");
        z = Field(strike, "Z");
        bottom = Field(strike, "BottomY");
        cloudBase = Field(strike, "Base");
        time = Field(strike, "Time");
        MethodInfo count = AccessTools.DeclaredPropertyGetter(director, "Strikes") ?? throw new MissingMemberException("Not found: Strikes");
        ParameterExpression it = Expression.Parameter(typeof(object));
        strikeCount = Expression.Lambda<Func<object, int>>(Expression.Call(Expression.Convert(it, director), count), it).Compile();
        MethodInfo tick = AccessTools.DeclaredMethod(director, "Tick") ?? throw new MissingMemberException("Not found: Tick");
        if (!Array.Exists(tick.GetParameters(), p => p.Name == "reducedFlashes" && p.ParameterType == typeof(bool)))
            throw new MissingMemberException("Not found: Tick with reducedFlashes");
        harmony.Patch(tick, postfix: new HarmonyMethod(typeof(Storms), nameof(AfterTick)));
        withDawn = true;
    }

    private static FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingMemberException("Not found: " + name);

    /// <summary>
    /// Where the game's strike is, over the ground. The game adds the strike's place to the sum of its 30 points before it divides by 30,
    /// so its light ends up a little off.
    /// </summary>
    internal static Vector3 StrikePlace(Vector3 light, Vector3 origin) => (light * 30f - origin) / 31f;

    private static void AfterStrike(Lightning __instance)
    {
        // The game's simpler clouds can't be lit from inside, so they keep the game's flash.
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        if (!on() || level == null || !level.useVolumetricClouds) return;
        try
        {
            Vector3 place = StrikePlace(__instance.flashLight.transform.localPosition, Datum.originPosition);
            if (!Ready(__instance)) return;
            lights.Flash(new Flash(random, random.NextDouble() < .5), new Vector3(place.x, level.cloudHeight, place.z));
            __instance.flashLight.enabled = false;
            __instance.flashLight.intensity = 0f;
            // Without Dawn this is the only bolt there is.
            if (withDawn) __instance.lightningSystem.Clear();
        }
        catch (Exception e) { Complain(e); }
    }

    private static void AfterTick(object __instance, bool reducedFlashes)
    {
        int count = strikeCount(__instance);
        if (count == lastCount) return;
        lastCount = count;
        LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
        if (reducedFlashes || !on() || level == null || !level.useVolumetricClouds || level.volumetricLightning == null) return;
        try
        {
            if (!Ready(level.volumetricLightning)) return;
            var all = (Array)slots.GetValue(__instance);
            for (int i = 0; i < all.Length && i < seen.Length; i++)
            {
                object slot = all.GetValue(i);
                if (!(bool)slotValid.GetValue(slot)) continue;
                object strike = slotEvent.GetValue(slot);
                float when = (float)time.GetValue(strike);
                if (when == seen[i]) continue;
                seen[i] = when;
                var place = new Vector3((float)x.GetValue(strike), level.cloudHeight, (float)z.GetValue(strike));
                Camera camera = Camera.main;
                if (camera == null || (place - Datum.origin.InverseTransformPoint(camera.transform.position)).sqrMagnitude > Farthest * Farthest) continue;
                if ((float)bottom.GetValue(strike) < (float)cloudBase.GetValue(strike)) lights.Ground(place);
                else lights.Flash(new Flash(random, random.NextDouble() < .5), place);
            }
        }
        catch (Exception e) { Complain(e); }
    }

    // Everything hangs on the map's origin, which goes away with the map.
    private static bool Ready(Lightning game)
    {
        if (lights != null) return true;
        if (Datum.origin == null) return false;
        var root = new GameObject("FarHorizonStorm");
        root.transform.SetParent(Datum.origin, false);
        lights = root.AddComponent<StormLights>();
        lights.Build(game.lightningSystem.GetComponent<ParticleSystemRenderer>().trailMaterial);
        return true;
    }

    private static void Complain(Exception e)
    {
        if (complained) return;
        complained = true;
        Plugin.Log?.LogWarning("Lightning: a flash stays as the game has it. " + e.Message);
    }
}

/// <summary>The lights and bolts of the flashes that are on now. They are made once and used again.</summary>
internal sealed class StormLights : MonoBehaviour
{
    /// <summary>The game's clouds take 16 lights at once, explosions included.</summary>
    internal const int Flashes = 3, Grounds = 2;

    private const int BoltsEach = 4;

    // The game counts a light in the clouds twice.
    private const float InClouds = 2f;

    /// <summary>The cloud above a bolt that comes down is brighter than any flash inside the clouds.</summary>
    internal const float Entry = 1.6f * FarHorizon.Flash.Strength;
    private const float EntryHeight = 1300f, GroundStrength = 1.5e6f, GroundReach = 6000f, GroundLength = .8f;

    private static readonly Color white = new Color(.82f, .88f, 1f);

    private sealed class Slot
    {
        internal Flash Flash;
        internal float Age;
        internal Transform Root;
        internal readonly Light[] Lights = new Light[FarHorizon.Flash.Spots];
        internal readonly LineRenderer[] Bolts = new LineRenderer[BoltsEach];
    }

    private sealed class Strike
    {
        internal float Age = GroundLength;
        internal Transform Root;
        internal Light Cloud, Ground;
    }

    private readonly Slot[] slots = new Slot[Flashes];
    private readonly Strike[] strikes = new Strike[Grounds];
    private Material bolt;

    /// <summary>The bolts use the shader of the game's own, which its clouds cover, with a colour that shines but doesn't flood the view.</summary>
    internal void Build(Material game)
    {
        bolt = new Material(game);
        bolt.SetColor("_EmissionColor", new Color(5f, 6f, 9f, 1f));
        for (int s = 0; s < Flashes; s++)
        {
            var slot = slots[s] = new Slot { Root = Child("Flash", transform) };
            for (int i = 0; i < slot.Lights.Length; i++) slot.Lights[i] = Lamp(slot.Root, FarHorizon.Flash.Reach, InClouds);
            for (int i = 0; i < BoltsEach; i++) slot.Bolts[i] = Line(slot.Root, i == 0 ? 1f : .6f);
            slot.Root.gameObject.SetActive(false);
        }
        for (int s = 0; s < Grounds; s++)
        {
            var strike = strikes[s] = new Strike { Root = Child("Strike", transform) };
            strike.Cloud = Lamp(strike.Root, FarHorizon.Flash.Reach, InClouds);
            // Lights the ground only. In the haze below the clouds it would be a white ball again.
            strike.Ground = Lamp(strike.Root, GroundReach, 0f);
            strike.Root.gameObject.SetActive(false);
        }
        enabled = false;
    }

    /// <summary>Starts a flash around this place on the cloud base. With three going already, it is left out.</summary>
    internal void Flash(Flash flash, Vector3 place)
    {
        Slot slot = Array.Find(slots, s => s.Flash == null);
        if (slot == null) return;
        slot.Flash = flash;
        slot.Age = 0f;
        slot.Root.localPosition = place;
        for (int i = 0; i < slot.Lights.Length; i++) slot.Lights[i].transform.localPosition = flash.Lights[i];
        for (int i = 0; i < BoltsEach; i++)
        {
            bool used = i < flash.Bolts.Count;
            slot.Bolts[i].enabled = used;
            if (!used) continue;
            slot.Bolts[i].positionCount = flash.Bolts[i].Length;
            slot.Bolts[i].SetPositions(flash.Bolts[i]);
        }
        slot.Root.gameObject.SetActive(true);
        enabled = true;
        Show(slot);
    }

    /// <summary>Lights the clouds and the ground where a bolt comes down from this place on the cloud base.</summary>
    internal void Ground(Vector3 place)
    {
        Strike strike = Array.Find(strikes, s => s.Age >= GroundLength);
        if (strike == null) return;
        strike.Age = 0f;
        strike.Root.localPosition = place;
        strike.Cloud.transform.localPosition = Vector3.up * EntryHeight;
        strike.Ground.transform.localPosition = Vector3.down * (place.y * .5f);
        strike.Root.gameObject.SetActive(true);
        enabled = true;
        Show(strike);
    }

    /// <summary>The rhythm of Dawn's own bolts, so that bolt and light flicker together.</summary>
    internal static float Stroke(float age)
    {
        float sum = Mathf.Exp(-age / .09f);
        if (age >= .12f) sum += .6f * Mathf.Exp((.12f - age) / .12f);
        if (age >= .38f) sum += .45f * Mathf.Exp((.38f - age) / .1f);
        return Mathf.Min(sum, 1f);
    }

    private void Update()
    {
        bool busy = false;
        foreach (Slot slot in slots)
        {
            if (slot.Flash == null) continue;
            slot.Age += Time.deltaTime;
            if (slot.Age >= FarHorizon.Flash.Length)
            {
                slot.Flash = null;
                slot.Root.gameObject.SetActive(false);
                continue;
            }
            busy = true;
            Show(slot);
        }
        foreach (Strike strike in strikes)
        {
            if (strike.Age >= GroundLength) continue;
            strike.Age += Time.deltaTime;
            if (strike.Age >= GroundLength)
            {
                strike.Root.gameObject.SetActive(false);
                continue;
            }
            busy = true;
            Show(strike);
        }
        if (!busy) enabled = false;
    }

    private static void Show(Slot slot)
    {
        Camera camera = Camera.main;
        for (int i = 0; i < slot.Lights.Length; i++)
            Set(slot.Lights[i], FarHorizon.Flash.Strength / InClouds * slot.Flash.Brightness(i, slot.Age), camera);
        if (slot.Flash.Bolts.Count == 0 || camera == null) return;
        // At least a pixel and a half wide, or far bolts would break up into dots.
        float distance = Vector3.Distance(camera.transform.position, slot.Root.position);
        float pixel = 2f * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * distance / Mathf.Max(1, camera.pixelHeight);
        float width = Mathf.Max(6f, pixel * 1.5f);
        var colour = new Color(1f, 1f, 1f, slot.Flash.Brightest(slot.Age));
        foreach (LineRenderer line in slot.Bolts)
        {
            line.widthMultiplier = width;
            line.startColor = line.endColor = colour;
        }
    }

    private static void Show(Strike strike)
    {
        Camera camera = Camera.main;
        float stroke = Stroke(strike.Age);
        Set(strike.Cloud, Entry / InClouds * stroke, camera);
        Set(strike.Ground, GroundStrength * stroke, camera);
    }

    private static void Set(Light light, float strength, Camera camera)
    {
        if (camera != null) strength *= FarHorizon.Flash.NearCamera(Vector3.Distance(camera.transform.position, light.transform.position));
        light.intensity = strength;
        light.enabled = strength > 1000f;
    }

    private static Transform Child(string name, Transform parent)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static Light Lamp(Transform parent, float reach, float inClouds)
    {
        Light light = Child("Light", parent).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = white;
        light.range = reach;
        light.shadows = LightShadows.None;
        light.intensity = 0f;
        if (inClouds > 0f) light.gameObject.AddComponent<VolumetricCloudLocalLight>().cloudInfluence = inClouds;
        return light;
    }

    private LineRenderer Line(Transform parent, float width)
    {
        LineRenderer line = Child("Bolt", parent).gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = bolt;
        line.useWorldSpace = false;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, width * .4f));
        return line;
    }

    private void OnDestroy()
    {
        if (bolt != null) Destroy(bolt);
    }
}
