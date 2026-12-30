using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Looks.Su25;

/// <summary>
/// A whole cockpit for the pilot's own view. The mod's floor, side walls and canopy frames are on the game's list of things to hide
/// while one sits inside, so from the seat one looks at the ground through them. This puts a shell of the same shape on the other
/// list, with the equipment that its consoles lack, a stick and throttles. The mod's instruments, seat and sight stay.
/// </summary>
internal static class Cabin
{
    /// <summary>What model/cabin_bake.py wrote. The stick and the throttles are drawn about their own pivots.</summary>
    private const string Shapes = "cabin.bin", Paint = "cabin_paint.bin", Labels = "cabin_labels.bin", Tub = "tub", Panels = "panels", Stick = "stick", Throttles = "throttle";

    /// <summary>Those pivots, in the aircraft's axes as everything here. The same as in model/cabin.py.</summary>
    private static readonly Vector3 stickAt = new Vector3(0f, .05f, 3.79f), throttlesAt = new Vector3(-.305f, .3419f, 3.4867f);

    /// <summary>How far the throttles go forward, in degrees. The game turns the hidden lever of the aircraft it was made from by 3.</summary>
    private const float Travel = 44f;

    /// <summary>What our shell replaces, below the mod's cockpit.</summary>
    private static readonly string[] replaced = { "Cockpit_root/Panel", "Cockpit_root/Hub", "FrontArchInner_Interior", "CanopyArchInner_Interior" };

    internal static readonly string[] Files = { Shapes, Paint, Labels };

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> insides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
    private static readonly System.Reflection.FieldInfo throttles = AccessTools.Field(typeof(Cockpit), "throttles");
    private static Look look;
    private static Part part;
    private static ModelFile shapes;
    private static Material paint, labels;

    internal static void Install(Look owner, Part ours)
    {
        look = owner;
        part = ours;
        shapes = new ModelFile(look.At(Shapes));
    }

    internal static IEnumerable<bool> Steps() => shapes.Steps();

    /// <summary>Gets the pictures, and paints with them once both are there. Until then everything has the mod's plain green.</summary>
    internal static void Fetch() =>
        Pictures.Want(typeof(Cabin), new[] { new Pictures.Source(look.At(Paint), linear: false), new Pictures.Source(look.At(Labels), linear: false) }, Dress, part.Stop);

    internal static string Attach(Aircraft aircraft)
    {
        Transform cockpit = aircraft.GetComponentsInChildren<AeroPart>(true).FirstOrDefault(found => found.name == "cockpit")?.transform, cabin = cockpit?.Find("Su25Cockpit"), stick = cockpit?.Find("cockpit_int/joystick"), lever = cockpit?.Find("cockpit_int/throttleZero/throttle");
        Cockpit moves = cockpit?.GetComponentsInChildren<Cockpit>(true).FirstOrDefault();
        if (cabin == null || stick == null || lever == null || moves == null) return "the mod's cockpit is missing, nothing changed";
        MeshRenderer[] old = replaced.Select(name => cabin.Find(name)?.GetComponent<MeshRenderer>()).ToArray();
        if (old.Any(renderer => renderer == null)) return "a part of the mod's cockpit is missing, nothing changed";
        Dictionary<string, Mesh> meshes = shapes.All.ToDictionary(model => model.Name, model => model.Mesh);

        MeshRenderer like = old[0];
        if (paint == null)
        {
            paint = new Material(like.sharedMaterial) { name = "Looks Su-25 cockpit" };
            labels = new Material(like.sharedMaterial) { name = "Looks Su-25 cockpit labels" };
        }
        Place(stick, aircraft, stickAt);
        Place(lever, aircraft, throttlesAt);
        if (throttles.GetValue(moves) is Array moved)
            foreach (object throttle in moved) AccessTools.Field(throttle.GetType(), "range").SetValue(throttle, Travel);
        var made = new List<Renderer> { Show(Tub, cabin, Vector3.zero, paint), Show(Panels, cabin, Vector3.zero, labels), Show(Stick, stick, stickAt, paint), Show(Throttles, lever, throttlesAt, paint) };
        foreach (MeshRenderer renderer in old) renderer.gameObject.SetActive(false);
        insides(aircraft) = insides(aircraft).Where(renderer => renderer != null && !old.Contains(renderer)).Concat(made).ToArray();
        Fetch();
        return $"{made.Count} shapes in place of {old.Length}";

        Renderer Show(string name, Transform under, Vector3 at, Material material)
        {
            var shape = new GameObject("Looks " + name) { layer = like.gameObject.layer };
            shape.transform.SetParent(under, false);
            Place(shape.transform, aircraft, at);
            shape.AddComponent<MeshFilter>().sharedMesh = meshes[name];
            MeshRenderer renderer = shape.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = like.enabled;
            return renderer;
        }
    }

    /// <summary>Puts something where it belongs on the aircraft, whatever it hangs on. The game's levers, without a shape in this mod, go to where ours turn.</summary>
    private static void Place(Transform thing, Aircraft aircraft, Vector3 at)
    {
        thing.position = aircraft.transform.TransformPoint(at);
        thing.rotation = aircraft.transform.rotation;
    }

    private static void Dress()
    {
        if (paint == null) return;    // no aircraft has shown it yet
        Wear(paint, Paint);
        Wear(labels, Labels);

        static void Wear(Material material, string file)
        {
            material.SetTexture("_BaseMap", Pictures.Get(look.At(file)));
            material.SetColor("_BaseColor", Color.white);
        }
    }
}
