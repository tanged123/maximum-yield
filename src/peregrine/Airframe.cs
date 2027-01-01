using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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

    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]>
        SeenFromSeat = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers"), SeenFromOutside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");

    private const string Canopy = "NX_Canopy_Frame", Screens = "dome";

    /// <summary>What our wings take the place of: the Huntsman's skin there, our own longer wing on it, and what is inside the flaps that
    /// end earlier than they did, and a seal between two of them that would show beside the hull's rounded corner.</summary>
    private static readonly Regex WingSkin = new Regex(
        @"^(NX_(Wing_(Root|Mid|Outer|LERX)|Elevon_(Inner|Outer|OuterUpper|OuterLower)|Slat_(Inner|Mid|Outer)|Tiperon)_[LR](_Mesh)?"
        + @"|(CS_Elevon_Outer(Upper|Lower)|FOLD_Tiperon)_[LR] FR-88|NX_Elevon_\w+_CSTR|NX_Struct_Honey_Elevon_\w+|NX_Seal_Wing_Mid_[LR])$");

    /// <summary>What else the Huntsman's wings are made of. It doesn't turn, so it can't be seen during a sweep.</summary>
    private static readonly Regex InsideWing = new Regex(
        @"^(NX_(Wing_(Root|Mid|Outer|LERX)|Slat_(Inner|Mid|Outer)|Tiperon)_[LR](_Mesh)?_(CAP|[CP]STRB?)|NX_(Wing|Elevon|Slat|Tiperon)_\w+_LOD1"
        + @"|NX_Seal_Wing_(Root|Outer)_[LR]|NX_Struct_(Wing|Honey|Hyd)\w+)$");

    /// <summary>These move by themselves while the wings are spread.</summary>
    private static readonly Regex Flap = new Regex("^(NX_(Elevon|Slat|Tiperon)|CS_Elevon|FOLD_Tiperon)_");

    /// <summary>The Huntsman's lamps, a sensor and vapour trails, which go along with a sweeping wing.</summary>
    private static readonly string[] Riders = { "NX_NavLight_", "NX_FormationLight_Wing_", "wingtip_*_nxhelper", "wingVapor_*_nxhelper", "NX_Apertures_Wing_Mid_*_Seal" };

    /// <summary>Where the wing turns, on the right side.</summary>
    private static readonly Vector3 WingPivot = new Vector3(3.0584f, 0f, -.5572f);

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Shapes shapes;
    private readonly WingShapes wings;
    private readonly Paint paint;
    private readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();

    /// <summary>What is still drawn from far away, and what isn't.</summary>
    private readonly List<Renderer> large = new List<Renderer>(), small = new List<Renderer>(), near = new List<Renderer>(), afar = new List<Renderer>();

    internal Airframe(Aircraft aircraft, Shapes shapes, WingShapes wings, Paint paint)
    {
        this.aircraft = aircraft;
        this.shapes = shapes;
        this.wings = wings;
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
        CloseCockpit();
        AddBays();
        SwingWing[] sweeping = { AddWing("R"), AddWing("L") };
        root.gameObject.AddComponent<Scramjet>().Set(aircraft, AddExhausts(), sweeping);
        root.gameObject.AddComponent<SweepGauge>().Set(sweeping);
        ShowFromAfar();
        var outfit = root.gameObject.AddComponent<Outfit>();
        outfit.Set(paint.Standard);
        outfit.enabled = false;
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
        foreach (Shapes.Piece piece in shapes.Pieces.Where(piece => piece.Part != Canopy && parts.ContainsKey(piece.Part)))
            large.Add(Add(piece, Part(piece.Part), piece.Part + " FR-88"));
    }

    /// <summary>
    /// The pilot sees the outside on screens. From outside, the canopy's glass becomes part of the hull, with a few sensors. From the
    /// seat it stays as clear as it is, and the seams between the screens are drawn around the Huntsman's own cockpit.
    /// </summary>
    private void CloseCockpit()
    {
        Transform glass = Part("NX_Canopy_Glass_Ext");
        MeshFilter cover = glass.GetComponent<MeshFilter>();
        cover.sharedMesh = Meshes.Cover(cover.sharedMesh);
        Renderer painted = glass.GetComponent<Renderer>();
        painted.sharedMaterials = new[] { paint.Parts };
        ShowDamage(painted);
        Renderer[] sensors = shapes.Pieces.Where(piece => piece.Part == Canopy).Select(piece => Add(piece, Part(Canopy), "canopy sensors")).ToArray();
        small.AddRange(sensors);
        SeenFromOutside(aircraft) = SeenFromOutside(aircraft).Concat(sensors).ToArray();

        Transform screens = Pivot("Screens", Part("NX_Fuselage_Cockpit"), Vector3.zero);
        screens.gameObject.layer = Part("NX_Canopy_Glass_Int").gameObject.layer;
        MeshRenderer seams = Draw(screens.gameObject, Meshes.Make(Own(Screens)), paint.Seams);
        seams.shadowCastingMode = ShadowCastingMode.Off;
        seams.enabled = false;
        SeenFromSeat(aircraft) = SeenFromSeat(aircraft).Append(seams).ToArray();
    }

    private SwingWing AddWing(string side)
    {
        bool left = side == "L";
        Renderer[] before = new[] { "NX_Wing_Root_", "NX_Wing_LERX_" }.SelectMany(name => Part(name + side).GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();
        Renderer[] ordinary = before.Where(renderer => WingSkin.IsMatch(renderer.name)).ToArray();
        // Our longer wing has no simpler shape for the distance, so that one is still drawn there.
        Renderer[] longer = ordinary.Where(renderer => large.Remove(renderer)).ToArray();
        near.AddRange(longer);
        Renderer[] longerAfar = longer.Select(renderer => (Renderer)Draw(Under(renderer.transform), renderer.GetComponent<MeshFilter>().sharedMesh, renderer.sharedMaterial)).ToArray();
        afar.AddRange(longerAfar);

        var pivots = new Dictionary<Transform, Transform>();
        var belongs = new HashSet<UnitPart>();
        List<SkinnedMeshRenderer> skin = new(), lining = new(), skinAfar = new();
        var riders = new List<SwingWing.Rider>();
        foreach (WingShapes.Piece piece in wings.Pieces.Where(piece => piece.Side != (left ? 1 : -1)))
        {
            string name = piece.Part.Replace("*", side);
            UnitPart part = Part(name).GetComponentInParent<UnitPart>(true);
            belongs.Add(part);
            Transform holder = Part(CarrierOf(name) + side);
            belongs.Add(holder.GetComponent<UnitPart>());
            if (piece.Turns) holder = PivotOn(holder);
            bool flap = Flap.IsMatch(name);
            var made = new GameObject("swing " + name) { layer = holder.gameObject.layer };
            made.transform.SetParent(flap ? Part(name) : holder, false);
            made.transform.SetPositionAndRotation(root.position, root.rotation);
            if (flap) riders.Add(new SwingWing.Rider(made.transform, holder, OnTip(made.transform)));
            Mesh mesh = Meshes.Bending(piece, wings.Stages, left && piece.Side == 0);
            (piece.Lining ? lining : skin).Add(Bending(made, mesh, piece, part));
            if (!piece.Lining) skinAfar.Add(Bending(Under(made.transform), mesh, piece, part));
        }
        near.AddRange(skin);
        near.AddRange(lining);
        afar.AddRange(skinAfar);

        riders.AddRange(Riders.Select(name => Part(name.Contains("*") ? name.Replace("*", side) : name + side))
            .Select(rider => new SwingWing.Rider(rider, PivotOn(rider.GetComponentInParent<UnitPart>(true).transform), OnTip(rider))));
        SwingWing wing = root.gameObject.AddComponent<SwingWing>();
        var hinge = new GameObject("FR88 sweep " + side).transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(left ? -WingPivot.x : WingPivot.x, WingPivot.y, WingPivot.z);
        hinge.localRotation = Quaternion.LookRotation(left ? Vector3.down : Vector3.up, Vector3.forward);
        wing.Set(belongs.ToArray(), Part("NX_Wing_Root_" + side).GetComponent<UnitPart>(), hinge, new SwingWing.Looks
        {
            Ordinary = ordinary, Inside = before.Where(renderer => renderer.enabled && InsideWing.IsMatch(renderer.name)).Concat(longerAfar).ToArray(),
            Skin = skin.ToArray(), Lining = lining.ToArray(), Afar = skinAfar.ToArray(),
        }, pivots.Values.ToArray(), riders.ToArray(), left);
        return wing;

        static bool OnTip(Transform rider) => rider.GetComponentInParent<UnitPart>(true).name.StartsWith("NX_Tiperon_", StringComparison.Ordinal);

        Transform PivotOn(Transform holder)
        {
            if (!pivots.TryGetValue(holder, out Transform pivot))
                pivots.Add(holder, pivot = Pivot("Sweep", holder, new Vector3(left ? -WingPivot.x : WingPivot.x, WingPivot.y, WingPivot.z)));
            return pivot;
        }
    }

    private SkinnedMeshRenderer Bending(GameObject on, Mesh mesh, WingShapes.Piece piece, UnitPart part)
    {
        SkinnedMeshRenderer renderer = on.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = mesh;
        Bounds room = mesh.bounds;
        room.Expand(1f);
        renderer.localBounds = room;
        renderer.sharedMaterial = piece.OfHull ? paint.Hull : paint.Parts;
        ShowDamage(renderer, part);
        return renderer;
    }

    private static GameObject Under(Transform holder)
    {
        var made = new GameObject(holder.name + " afar") { layer = holder.gameObject.layer };
        made.transform.SetParent(holder, false);
        return made;
    }

    /// <summary>The fixed part of the wing that a piece belongs to, also when it is on a flap or slat.</summary>
    private static string CarrierOf(string name) =>
        name.StartsWith("NX_Wing_LERX", StringComparison.Ordinal) ? "NX_Wing_LERX_"
        : name.StartsWith("NX_Wing_Root", StringComparison.Ordinal) || name.StartsWith("NX_Elevon_Inner", StringComparison.Ordinal) ? "NX_Wing_Root_"
        : name.StartsWith("NX_Wing_Mid", StringComparison.Ordinal) || name.StartsWith("NX_Slat_Inner", StringComparison.Ordinal)
            || name.StartsWith("NX_Slat_Mid", StringComparison.Ordinal) ? "NX_Wing_Mid_"
        : "NX_Wing_Outer_";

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
    private static void ShowDamage(Renderer renderer) => ShowDamage(renderer, renderer.GetComponentInParent<UnitPart>(true));

    private static void ShowDamage(Renderer renderer, UnitPart part)
    {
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
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = levels[i].renderers.Concat(large).Concat(i == 0 ? small.Concat(near) : afar).ToArray();
        group.SetLODs(levels);
    }
}
