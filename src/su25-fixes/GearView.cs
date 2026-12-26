using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace Su25Fixes;

/// <summary>
/// Our landing gear on one Su-25. It only shows: the game's own wheels, which nobody sees, still carry the aircraft, and the mod's
/// visible gear stays in place, not drawn.
/// </summary>
internal sealed class GearView : MonoBehaviour
{
    private const string Old = "Su25GearVisuals", PaintFile = "gear_paint.bin", GlossFile = "gear_gloss.bin";

    private static Task<byte[]> unpacking;
    private static List<(Data.Model model, Mesh mesh)> shapes;
    private static Material paint;
    private static Picture colour, gloss;

    private static readonly AccessTools.FieldRef<LandingGear, float>
        compression = AccessTools.FieldRefAccess<LandingGear, float>("compressionDistance"),
        speed = AccessTools.FieldRefAccess<LandingGear, float>("wheelSpeed"), radius = AccessTools.FieldRefAccess<LandingGear, float>("wheelRadius");
    private static readonly AccessTools.FieldRef<Aircraft, float> duration = AccessTools.FieldRefAccess<Aircraft, float>("gearTransitionDuration");

    /// <summary>One of the three legs, with what the game knows about it.</summary>
    private sealed class Leg
    {
        internal string Contact;
        internal LandingGear Gear;
        internal bool Broken;
        internal float Rise, Spin;
        internal readonly List<(string part, Transform shape)> Moving = new List<(string, Transform)>();
    }

    private Aircraft aircraft;
    private Leg[] legs;
    private float folded;
    private bool still, placed;

    internal static void Prepare() => unpacking = Task.Run(() => Data.Unpack("gear.bin"));

    internal static string Attach(Aircraft aircraft)
    {
        if (aircraft.GetComponent<GearView>() != null) return "is there already";
        Transform old = aircraft.transform.Find(Old), outside = aircraft.transform.Find(Shapes.Outside);
        if (old == null || outside == null) return "the mod's gear is missing, nothing changed";
        Load();
        MeshRenderer worn = old.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("GearDoor", StringComparison.Ordinal));
        if (worn == null) return "the mod's gear doors are missing, nothing changed";

        var view = aircraft.gameObject.AddComponent<GearView>();
        view.aircraft = aircraft;
        view.legs = new[] { new Leg { Contact = "gear_F_sprung" }, new Leg { Contact = "gear_L_sprung" }, new Leg { Contact = "gear_R_sprung" } };
        Transform nose = Holder(aircraft, "nose", false), left = Holder(aircraft, "left", false), right = Holder(aircraft, "right", true);
        foreach ((Data.Model model, Mesh mesh) in shapes)
        {
            // Names end in the side: N for the nose, L and R for one side, B for both.
            char side = model.Name[model.Name.Length - 1];
            if (side == 'N') view.Add(view.legs[0], nose, model, mesh, worn);
            if (side == 'L' || side == 'B') view.Add(view.legs[1], left, model, mesh, worn);
            if (side == 'R' || side == 'B') view.Add(view.legs[2], right, model, mesh, worn);
        }
        // Legs, bays and doors go with the part that carries them when that breaks off.
        LandingGear[] carried = aircraft.GetComponentsInChildren<LandingGear>(true);
        foreach ((Leg leg, Transform holder) in view.legs.Zip(new[] { nose, left, right }, (leg, holder) => (leg, holder)))
        {
            AeroPart carrier = carried.FirstOrDefault(gear => gear.name == leg.Contact)?.GetComponentInParent<AeroPart>(true);
            if (carrier != null) holder.SetParent(carrier.transform, true);
        }
        int hidden = 0;
        IEnumerable<MeshRenderer> gone = old.GetComponentsInChildren<MeshRenderer>(true)
            .Concat(outside.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("GearBox", StringComparison.Ordinal)))
            .Concat(aircraft.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("LeverUp", StringComparison.Ordinal)));
        foreach (MeshRenderer renderer in gone.Where(r => !r.name.StartsWith("Su-25 Fixes", StringComparison.Ordinal)).Distinct())
        {
            renderer.forceRenderingOff = true;
            hidden++;
        }
        return $"{view.legs.Sum(leg => leg.Moving.Count)} new parts for {hidden} old ones";
    }

    private static void Load()
    {
        if (shapes != null) return;
        byte[] data = unpacking.GetAwaiter().GetResult();
        using (var reader = new BinaryReader(new MemoryStream(Data.Unpack("keys.bin"))))
        {
            var keys = new Quaternion[reader.ReadInt32()];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            GearPose.Keys = keys;
        }
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader");
        paint = new Material(shader) { name = "Su-25 Fixes landing gear", enableInstancing = true };
        paint.SetColor("_BaseColor", new Color(.35f, .36f, .37f));        // until the pictures are there
        paint.SetFloat("_Smoothness", .35f);
        shapes = Data.ReadModels(data).Select(model => (model, model.Build())).ToList();
        unpacking = null;
        colour = new Picture(PaintFile, false);
        gloss = new Picture(GlossFile, true);
        Loader.Start(Continue);
    }

    /// <summary>Hands one picture a frame to the graphics card.</summary>
    private static bool Continue()
    {
        try
        {
            Picture next = colour.Texture == null ? colour : gloss;
            if (next.Unpacked) next.Upload();
            if (colour.Texture == null || gloss.Texture == null) return true;
            paint.SetTexture("_BaseMap", colour.Texture);
            paint.SetColor("_BaseColor", Color.white);
            paint.SetTexture("_MetallicGlossMap", gloss.Texture);
            paint.SetFloat("_Metallic", 1f);
            paint.SetFloat("_Smoothness", 1f);
            // The game is sure to have the kind of this shader that uses both pictures, so a flat relief goes with them.
            paint.SetTexture("_BumpMap", Skin.Single(Skin.Flat));
            paint.EnableKeyword("_METALLICSPECGLOSSMAP");
            paint.EnableKeyword("_NORMALMAP");
        }
        catch (Exception problem)
        {
            Plugin.Report("landing gear's paint", problem);
        }
        return false;
    }

    private static Transform Holder(Aircraft aircraft, string name, bool mirrored)
    {
        Transform holder = new GameObject("Su-25 Fixes gear " + name).transform;
        holder.SetParent(aircraft.transform, false);
        holder.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
        return holder;
    }

    private void Add(Leg leg, Transform holder, Data.Model model, Mesh mesh, MeshRenderer worn)
    {
        // The skin finds a door's place on the aircraft by its name.
        var shape = new GameObject(model.Skin ? model.Part + (holder.localScale.x < 0f ? "Right" : "Left") : "Su-25 Fixes " + model.Name) { layer = worn.gameObject.layer };
        shape.transform.SetParent(holder, false);
        shape.AddComponent<MeshFilter>().sharedMesh = mesh;
        shape.AddComponent<MeshRenderer>().sharedMaterial = model.Skin ? worn.sharedMaterial : paint;
        leg.Moving.Add((model.Part, shape.transform));
    }

    private void LateUpdate()
    {
        try
        {
            Step(Time.deltaTime);
        }
        catch (Exception problem)
        {
            enabled = false;
            Plugin.Report("landing gear's movement", problem);
        }
    }

    /// <summary>Which way the gear goes and how far it is. The whole move takes as long as the game gives it.</summary>
    internal static float Next(LandingGear.GearState state, float folded, float seconds, float whole, bool first)
    {
        bool up = state == LandingGear.GearState.LockedRetracted || state == LandingGear.GearState.Retracting;
        // An aircraft that appears in the air has its gear up at once.
        if (first && (state == LandingGear.GearState.LockedRetracted || state == LandingGear.GearState.LockedExtended || state == LandingGear.GearState.Uninitialized)) return up ? 1f : 0f;
        return Mathf.MoveTowards(folded, up ? 1f : 0f, seconds / Mathf.Max(whole, 1f));
    }

    private void Step(float seconds)
    {
        LandingGear.GearState state = aircraft.gearState;
        folded = Next(state, folded, seconds, duration(aircraft), !placed);
        // Nothing to do while the gear is up; one last step puts everything in place.
        bool rests = folded >= 1f;
        if (rests && still) return;
        still = rests;
        foreach (Leg leg in legs)
        {
            Measure(leg, seconds);
            foreach ((string part, Transform shape) in leg.Moving)
            {
                Place place = GearPose.Of(part, folded, leg.Rise, leg.Spin);
                shape.localPosition = place.At;
                shape.localRotation = place.Turn;
                shape.localScale = place.Size;
            }
        }
        placed = state != LandingGear.GearState.Uninitialized;
    }

    /// <summary>How far the ground pushes the wheel up, and how far the wheel has turned.</summary>
    private void Measure(Leg leg, float seconds)
    {
        if (leg.Broken) return;
        if (leg.Gear == null)
        {
            // In flight the game takes the legs' parts out of the aircraft; its own list still leads to them.
            leg.Gear = aircraft.GetComponentsInChildren<LandingGear>(true).Concat(aircraft.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<LandingGear>(true)))
                .FirstOrDefault(gear => gear.name == leg.Contact);
            if (leg.Gear == null)
            {
                leg.Broken = true;
                return;
            }
            leg.Gear.onGearBreak += _ => Break(leg);
        }
        // The aircraft comes down by as much as the game presses the spring in, so the wheel has to come up by as much.
        leg.Rise = compression(leg.Gear) * (1f - GearPose.Soft(folded / .15f));
        if (radius(leg.Gear) > 0f) leg.Spin = (leg.Spin + speed(leg.Gear) / radius(leg.Gear) * Mathf.Rad2Deg * seconds) % 360f;
    }

    /// <summary>The game breaks off a wheel. Leg and doors stay.</summary>
    private void Break(Leg leg)
    {
        leg.Broken = true;
        foreach ((string part, Transform shape) in leg.Moving)
            if (shape != null && (part == "wheel" || part == "arm" || part == "noseWheel" || part == "noseArm")) shape.gameObject.SetActive(false);
    }
}
