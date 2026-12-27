using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Peregrine;

/// <summary>Turns a copy of the Huntsman into the FR-88: enlarges, paints and adds to it, and takes away what it doesn't have.</summary>
internal sealed class Airframe
{
    /// <summary>
    /// The Huntsman's plugin switches these on where it finds their markers: missile defence, the turning laser under the nose with
    /// its shutter, and weapons that it puts together from other packs. The FR-88's own lasers take their markers over.
    /// </summary>
    private static readonly string[] Unwanted = { "NXHADES", "LASERPOD_", "LASERSHUTTER_", "PACKST." };

    /// <summary>The belly laser's moving parts. Its shutter stays, closed.</summary>
    private static readonly string[] BellyLaser = { "LASER_TurretRoll", "LASER_StrutCyl_L", "LASER_StrutCyl_R" };

    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Shapes shapes;
    private readonly Paint paint;
    private readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();

    /// <summary>What is still drawn from far away, and what isn't.</summary>
    private readonly List<Renderer> large = new List<Renderer>(), small = new List<Renderer>();

    internal Airframe(Aircraft aircraft, Shapes shapes, Paint paint)
    {
        this.aircraft = aircraft;
        this.shapes = shapes;
        this.paint = paint;
        root = aircraft.transform;
        foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
            if (!parts.ContainsKey(part.name)) parts.Add(part.name, part);
    }

    internal void Dress()
    {
        TakeAway();
        Enlarge();
        Repaint();
        AddSurfaces();
        AddCanards();
        AddBays();
        root.gameObject.AddComponent<Scramjet>().Set(aircraft, AddExhausts());
        ShowFromAfar();
    }

    private Transform Part(string name) =>
        parts.TryGetValue(name, out Transform part) ? part : throw new InvalidOperationException($"the Huntsman has no {name} any more");

    private void TakeAway()
    {
        foreach (Transform marker in root.Cast<Transform>().Where(child => Unwanted.Any(name => child.name.StartsWith(name, StringComparison.Ordinal))).ToArray())
            UnityEngine.Object.DestroyImmediate(marker.gameObject);
        foreach (Renderer piece in BellyLaser.SelectMany(name => Part(name).GetComponentsInChildren<Renderer>(true))) piece.enabled = false;
        // The towed decoy looks for its two doors by name.
        foreach (string side in new[] { "L", "R" }) Part("CMDOOR_Echo_1_" + side).name = "Closed door " + side;
    }

    private void Enlarge()
    {
        var done = new Dictionary<(Mesh, Matrix4x4), Mesh>();
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            Matrix4x4 place = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            if (!done.TryGetValue((mesh, place), out Mesh warped)) done.Add((mesh, place), warped = Meshes.Warped(mesh, place));
            if (warped != null) filter.sharedMesh = warped;
        }
    }

    private void Repaint()
    {
        int hull = 0, tiles = 0;
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            bool far = renderer.name.EndsWith("_LOD1", StringComparison.Ordinal);
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                switch (materials[i].name)
                {
                    case "M_NXS_Skin": materials[i] = paint.Hull; hull++; break;
                    case "M_NX_ExhaustLiner": case "NX_ExhaustLiner": materials[i] = paint.Tiles; tiles++; break;
                    default: if (far) materials[i] = paint.Far; break;
                }
            }
            renderer.sharedMaterials = materials;
        }
        if (hull == 0 || tiles < 2) throw new InvalidOperationException($"the Huntsman's skin has changed ({hull} painted parts, {tiles} exhausts)");
    }

    private void AddSurfaces()
    {
        foreach (Shapes.Piece piece in shapes.Pieces.Where(piece => parts.ContainsKey(piece.Part)))
            large.Add(Add(piece, Part(piece.Part), piece.Part + " FR-88"));
    }

    private void AddCanards()
    {
        // Each turns about the middle of its root, on the part of the hull that carries it.
        var pivots = new List<Transform>();
        foreach (string side in new[] { "R", "L" })
        {
            Transform pivot = Pivot("Canard " + side, Part("NX_Intake_" + side), new Vector3(side == "R" ? 1.75f : -1.75f, 0f, 3.4f));
            large.Add(Add(Own("canard_" + side), pivot, "canard " + side));
            pivots.Add(pivot);
        }
        root.gameObject.AddComponent<Canards>().Set(aircraft, pivots.ToArray());
    }

    private void AddBays()
    {
        var bays = new List<MicroBay>();
        foreach (string side in new[] { "R", "L" })
        {
            float sign = side == "R" ? 1f : -1f;
            Transform engine = Part("NX_Engine_" + side);
            Transform bay = Pivot("Launcher " + side, engine, Vector3.zero);
            foreach (Shapes.Piece piece in shapes.Pieces.Where(piece => piece.Part == "bay_" + side)) small.Add(Add(piece, bay, "launcher"));

            Mesh cap = Meshes.Make(Own("cap_" + side));
            Transform[] caps = shapes.Cells.Select((cell, i) =>
            {
                Transform nose = Pivot("nose " + i, bay, new Vector3(cell[0] * sign, cell[1], cell[2]));
                nose.rotation = root.rotation * Quaternion.LookRotation(Vector3.up, Vector3.back);
                small.Add(Draw(nose.gameObject, cap, paint.Parts));
                return nose;
            }).ToArray();

            Transform[] doors = shapes.Doors.Select((hinge, i) =>
            {
                Vector3 from = new Vector3(hinge[0] * sign, hinge[1], hinge[2]), to = new Vector3(hinge[3] * sign, hinge[4], hinge[5]);
                Transform door = Pivot("door " + i, bay, from);
                door.rotation = root.rotation * Quaternion.LookRotation(to - from, Vector3.up);
                small.Add(Add(Own($"door_{side}{i}"), door, "door"));
                return door;
            }).ToArray();
            MicroBay launcher = engine.gameObject.AddComponent<MicroBay>();
            launcher.Set(engine.GetComponent<UnitPart>(), bay.gameObject, caps, doors, sign);
            bays.Add(launcher);
        }
        root.gameObject.AddComponent<MicroRack>().Set(bays.ToArray());
    }

    private Exhaust[] AddExhausts() => new[] { "R", "L" }.Select(side =>
    {
        bool mirrored = side == "L";
        Transform aft = Part("NX_Engine_Aft_" + side);
        Transform holder = Pivot("Exhaust " + side, aft, Vector3.zero);
        MeshRenderer flaps = Drawn("flaps", Vector3.zero, paint.Tiles), rim = Drawn("rim", Vector3.zero, paint.Rim);
        float[] centre = shapes.Flame.Centre;
        MeshRenderer flame = Drawn("flame", new Vector3(mirrored ? -centre[0] : centre[0], centre[1], centre[2]), paint.Flame);
        flame.shadowCastingMode = ShadowCastingMode.Off;
        flame.receiveShadows = false;
        flame.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
        small.Add(flaps);
        small.Add(rim);
        large.Add(flame);
        Renderer[] tiled = aft.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer != flaps && renderer.sharedMaterials.Contains(paint.Tiles)).ToArray();
        // The Huntsman's own afterburner flame would shine through ours.
        Renderer[] ordinary = { Part("NX_Afterburner_" + side).GetComponent<Renderer>(), Part("NX_GlowEffect_" + side).GetComponent<Renderer>() };
        Exhaust exhaust = holder.gameObject.AddComponent<Exhaust>();
        exhaust.Set(aft.GetComponent<UnitPart>(), mirrored, flaps, rim, flame, tiled, tiled.Select(renderer => Array.IndexOf(renderer.sharedMaterials, paint.Tiles)).ToArray(), ordinary);
        Exhaust.Shapes = shapes;
        return exhaust;

        MeshRenderer Drawn(string name, Vector3 place, Material material)
        {
            MeshRenderer renderer = Draw(Pivot(name, holder, place).gameObject, null, material);
            renderer.enabled = false;
            return renderer;
        }
    }).ToArray();

    private Shapes.Piece Own(string name) => shapes.Pieces.Single(piece => piece.Part == name);

    /// <summary>An empty object on this part of the aircraft, at a place in the aircraft's axes and turned like the aircraft.</summary>
    private Transform Pivot(string name, Transform holder, Vector3 place)
    {
        var made = new GameObject(name) { layer = holder.gameObject.layer };
        made.transform.SetParent(holder, false);
        made.transform.SetPositionAndRotation(root.TransformPoint(place), root.rotation);
        return made.transform;
    }

    /// <summary>Draws a shape where it belongs on the aircraft, but as part of this holder.</summary>
    private Renderer Add(Shapes.Piece piece, Transform holder, string name)
    {
        var made = new GameObject(name) { layer = holder.gameObject.layer };
        made.transform.SetParent(holder, false);
        made.transform.SetPositionAndRotation(root.position, root.rotation);
        Material material = piece.Sheet == Shapes.Sheet.Skin ? paint.Parts : piece.Sheet == Shapes.Sheet.Glow ? paint.Strips : paint.Window;
        Renderer renderer = Draw(made, Meshes.Make(piece), material);
        if (piece.Sheet == Shapes.Sheet.Skin) ShowDamage(renderer);
        return renderer;
    }

    private static MeshRenderer Draw(GameObject on, Mesh mesh, Material material)
    {
        on.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = on.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    /// <summary>Bullet holes and soot appear on it together with the part that it sits on.</summary>
    private static void ShowDamage(Renderer renderer)
    {
        UnitPart part = renderer.GetComponentInParent<UnitPart>(true);
        DamageMaterial shown = part != null ? Damage(part) : null;
        if (shown == null) return;
        // The game adds the part's own surface only to an empty list.
        if (shown.renderers.Count == 0 && part.TryGetComponent(out Renderer own)) shown.renderers.Add(own);
        shown.renderers.Add(renderer);
    }

    private void ShowFromAfar()
    {
        LODGroup group = root.GetComponent<LODGroup>();
        if (group == null) return;
        LOD[] levels = group.GetLODs();
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = levels[i].renderers.Concat(large).Concat(i == 0 ? small : Enumerable.Empty<Renderer>()).ToArray();
        group.SetLODs(levels);
    }
}
