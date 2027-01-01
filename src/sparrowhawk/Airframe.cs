using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MaximumYield.Shared.Deck;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sparrowhawk;

/// <summary>
/// Dresses a copy of the VT-7 as a Sparrowhawk. The model comes in parts that are named after the VT-7's. So all parts keep their
/// physics, joints, lift and scripts, and get the Sparrowhawk's shape, doors, lamps, landing gear and rotors. The VT-7's own surfaces
/// stay as empty objects, because the game's scripts hold on to them.
/// </summary>
internal sealed class Airframe
{
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Inside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Outside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, GameObject[]> GroundEquipment = AccessTools.FieldRefAccess<Aircraft, GameObject[]>("groundEquipment");
    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");
    private static readonly AccessTools.FieldRef<UnitPart, Transform> CentreOfMass = AccessTools.FieldRefAccess<UnitPart, Transform>("centerOfMass");

    /// <summary>The second crew member sits further back and higher than in the VT-7. The pilot goes to where the cockpit was drawn for.</summary>
    private static readonly Vector3 CrewShift = new Vector3(0f, .36f, -1.94f);

    /// <summary>On top of the panel, and how much the VT-7's warning strips shrink to fit there.</summary>
    private static readonly Vector3 WarningsAt = new Vector3(0f, .475f, 3.07f), WarningsSize = new Vector3(.5f, .5f, 1f);

    /// <summary>The rotors reach this far from their hubs (m).</summary>
    internal const float RotorRadius = 3.64f;

    /// <summary>Where the game's 20 mm turret is hung, so that its gun turns where the model's does.</summary>
    private static readonly Vector3 GunPlace = new Vector3(0f, -.28f, 3.98f), GunTip = new Vector3(0f, -.621f, 5.2f);

    /// <summary>Where weapons hang, on the right side: inside the side door, in the belly, and under the stub wing.</summary>
    private static readonly Vector3 SidePlace = new Vector3(.9f, .3f, -.1f), BellyPlace = new Vector3(0f, -.12f, -.1f), StubPlace = new Vector3(1.7f, -.6f, -.1f);

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Kit kit;
    private readonly Dictionary<string, AeroPart> parts;
    private readonly Dictionary<string, Transform> hinges = new Dictionary<string, Transform>(StringComparer.Ordinal);
    private Undercarriage.Leg[] legs = Array.Empty<Undercarriage.Leg>();
    private readonly List<(Model.Piece Piece, Mesh[] Meshes, MeshRenderer Renderer)> shown = new List<(Model.Piece, Mesh[], MeshRenderer)>();

    internal Transform GunStation { get; private set; }
    internal Transform BellyPoint { get; private set; }

    /// <summary>Left before right.</summary>
    internal Transform[] SidePoints { get; private set; }
    internal Transform[] StubPoints { get; private set; }
    internal BayDoor[] SideDoors { get; private set; }
    internal BayDoor[] BellyDoors { get; private set; }

    internal Airframe(Aircraft aircraft, Kit kit)
    {
        this.aircraft = aircraft;
        this.kit = kit;
        root = aircraft.transform;
        parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(part => part.transform == root ? "$" : part.name, StringComparer.Ordinal);
    }

    internal void Dress()
    {
        int layer = Find(root, "fuselage_LOD1").gameObject.layer;
        Renderer[] kept = Strip();
        foreach (AeroPart part in parts.Values) KeepBalance(part);
        foreach (Model.Solid solid in kit.Model.Solids)
        {
            AeroPart part = Part(solid.Part);
            part.GetComponent<MeshCollider>().sharedMesh = Meshes.Make(solid, root, part.transform);
        }
        MoveCrew();
        MakeHinges();
        foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces) shown.Add((piece, meshes, Show(piece, meshes[0], layer)));
        foreach (AeroPart part in parts.Values)
            if (Damage(part) != null) Damage(part).renderers = Of(piece => piece.Sheet == Model.Sheet.Skin && Part(piece.Part) == part).ToList();
        // From the inside, the pilot sees through these, as if on screens.
        Outside(aircraft) = Of(piece => piece.Part is "nose" or "cockpit_F" or "cockpit_R");
        Detail detail = root.gameObject.AddComponent<Detail>();
        detail.Set(shown.Select(piece => piece.Renderer.GetComponent<MeshFilter>()).ToArray(), shown.SelectMany(piece => piece.Meshes).ToArray());

        MakeStations();
        Renderer[] discs = AddRotors(layer);
        // The game shows less from afar, and nothing at all from very far. Ours are listed in all steps.
        Renderer[] all = Of(_ => true).Concat(discs).ToArray();
        LODGroup steps = Part("cockpit_F").GetComponent<LODGroup>();
        LOD[] levels = steps.GetLODs();
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = (i == 0 ? all.Concat(kept) : all).ToArray();
        steps.SetLODs(levels);
        Link(detail);
        MoveLamps();
        MoveEffects();
    }

    private Renderer[] Of(Func<Model.Piece, bool> wanted) => shown.Where(piece => wanted(piece.Piece)).Select(piece => (Renderer)piece.Renderer).ToArray();

    internal AeroPart Part(string name) => parts.TryGetValue(name, out AeroPart part) ? part : throw new InvalidOperationException($"the VT-7 has no part named {name}");

    /// <summary>The first object of this name below another one. Names can repeat in different parts.</summary>
    internal static Transform Find(Transform below, string name) => below.GetComponentsInChildren<Transform>(true).FirstOrDefault(thing => thing.name == name)
        ?? throw new InvalidOperationException($"the VT-7 has no {name} on its {below.name}");

    private static Transform Child(Transform parent, string name)
    {
        foreach (Transform child in parent)
            if (child.name == name) return child;
        throw new InvalidOperationException($"the VT-7's {parent.name} has no {name}");
    }

    /// <summary>
    /// Empties the VT-7's surfaces, and says which ones stay: the cockpit for the crew's own view, the crew and their seats, and the
    /// ladder and chocks beside a parked aircraft.
    /// </summary>
    private Renderer[] Strip()
    {
        var kept = new HashSet<Renderer>(Inside(aircraft));
        foreach (Transform thing in new[] { Child(Part("cockpit_F").transform, "pilot"), Child(Part("cockpit_R").transform, "WSO"), Find(root, "warningLights"), Find(root, "warningLightsTerrain") })
            kept.UnionWith(thing.GetComponentsInChildren<Renderer>(true));
        foreach (string name in new[] { "navlight_L", "navlight_R" }) kept.Add(Find(root, name).GetComponent<Renderer>());
        foreach (GameObject thing in GroundEquipment(aircraft)) kept.UnionWith(thing.GetComponentsInChildren<Renderer>(true));
        int emptied = 0;
        foreach (MeshRenderer renderer in aircraft.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (kept.Contains(renderer)) continue;
            renderer.enabled = false;
            if (renderer.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = null;
            emptied++;
        }
        if (emptied < 50) throw new InvalidOperationException($"only {emptied} of the VT-7's surfaces were found");
        return kept.Where(renderer => renderer is MeshRenderer or SkinnedMeshRenderer && !GroundEquipment(aircraft).Any(thing => renderer.transform.IsChildOf(thing.transform))).ToArray();
    }

    /// <summary>
    /// The game balances a part in the middle of its closed shape. The Sparrowhawk's shapes are others, so each part gets a mark where the
    /// VT-7's balances. Then the aircraft flies and stands on its wheels like the VT-7. After Boscali Summer's AirframeHitboxes.
    /// </summary>
    private void KeepBalance(AeroPart part)
    {
        if (CentreOfMass(part) != null) return;
        // Nothing under the switched-off template has a physical shape, so copies are weighed.
        var scales = new GameObject("RH68_scales");
        try
        {
            scales.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
            foreach (MeshCollider shape in part.GetComponentsInChildren<MeshCollider>(true))
            {
                if (!shape.enabled || shape.isTrigger || shape.GetComponentInParent<AeroPart>(true) != part) continue;
                var copy = new GameObject("shape");
                copy.transform.SetParent(scales.transform, false);
                copy.transform.SetPositionAndRotation(shape.transform.position, shape.transform.rotation);
                copy.transform.localScale = shape.transform.lossyScale;
                MeshCollider weighed = copy.AddComponent<MeshCollider>();
                weighed.convex = true;
                weighed.sharedMesh = shape.sharedMesh;
            }
            Vector3 middle = scales.AddComponent<Rigidbody>().worldCenterOfMass;
            float off = Vector3.Distance(middle, part.transform.position);
            if (float.IsNaN(off) || off > 8f)
            {
                Plugin.Log.LogWarning($"The {part.name} could not be weighed, so the game balances it itself.");
                return;
            }
            Transform mark = new GameObject("RH68_balance").transform;
            mark.SetParent(part.transform, false);
            mark.position = middle;
            CentreOfMass(part) = mark;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(scales);
        }
    }

    private void MoveCrew()
    {
        Vector3 shift = root.TransformVector(CrewShift);
        Transform front = Part("cockpit_F").transform, rear = Part("cockpit_R").transform;
        DeckFitter.Seat(aircraft, kit.Cockpit, new[] { "pilot", "cockpit_F_int", "canopyHinge_F1" }.Select(name => Child(front, name)));
        DeckFitter.Fit(aircraft, front, kit.Cockpit);
        DeckFitter.MoveWarnings(root, front, Find(root, "warningLights"), Find(root, "warningLightsTerrain"), WarningsAt, WarningsSize);
        foreach (string name in new[] { "WSO", "cockpit_R_int_simple", "canopyHinge_R" }) Child(rear, name).position += shift;
        // The headrest would stand 3 cm out of the canopy.
        Child(Child(rear, "WSO"), "EjectionSeat").localScale = new Vector3(1f, .95f, 1f);
        Find(root, "ladder").position += root.TransformVector(new Vector3(0f, 0f, CrewShift.z));
    }

    private void MakeHinges()
    {
        // What carries another one comes first in the model's list. Gear doors have to be there before the legs, which open them.
        foreach (Model.Mover mover in kit.Model.Movers.Values.Where(mover => !IsLeg(mover.Name))) hinges.Add(mover.Name, Hinge(mover));
        var gear = new Undercarriage(root, kit.Model);
        foreach ((string name, string end, string door) in new[] { ("VTOLTrainer1_gear_F_sprung", "F", "gearF_L gearF_R"), ("gear_L_sprung1", "L", "gear_L"), ("VTOLTrainer1_gear_R_sprung", "R", "gear_R") })
            gear.Fit(Find(root, name).GetComponent<LandingGear>(), end, door.Split(' ').Select(each => hinges[each]).ToArray());
        legs = gear.Legs.ToArray();
        foreach (KeyValuePair<string, Transform> leg in gear.Holders) hinges.Add(leg.Key, leg.Value);
    }

    private static bool IsLeg(string mover) => mover.StartsWith("leg_", StringComparison.Ordinal) || mover.StartsWith("foot_", StringComparison.Ordinal) || mover.StartsWith("wheel_", StringComparison.Ordinal);

    /// <summary>
    /// A hinge below an object that lies along its line. Everything turns about the axis that its line is nearest to: engines, surfaces
    /// and the gun's pitch about x, doors and rotors about z, the gun and the camera ball about y. It rests at no angle. Only the gear
    /// doors, which the model has open, are at no angle when they are shut.
    /// </summary>
    private Transform Hinge(Model.Mover mover)
    {
        var line = new Vector3(mover.Line[0], mover.Line[1], mover.Line[2]);
        Vector3 axis = Mathf.Abs(line.z) > .8f ? Vector3.forward : Mathf.Abs(line.y) > .8f ? Vector3.up : Vector3.right;
        Transform holder = new GameObject("RH68_" + mover.Name).transform, hinge = new GameObject("hinge").transform;
        holder.SetParent(mover.Parent.Length > 0 ? hinges[mover.Parent] : Part(mover.Part).transform, false);
        holder.SetPositionAndRotation(root.TransformPoint(new Vector3(mover.At[0], mover.At[1], mover.At[2])), root.rotation * Quaternion.FromToRotation(axis, line));
        hinge.SetParent(holder, false);
        if (IsGearDoor(mover.Name))
        {
            holder.rotation *= Quaternion.AngleAxis(mover.Angle, axis);
            hinge.localRotation = Quaternion.AngleAxis(-mover.Angle, axis);
        }
        return hinge;
    }

    private static bool IsGearDoor(string mover) => mover.StartsWith("gear", StringComparison.Ordinal);

    /// <summary>Puts a piece where the model has it and lets it move with its holder from there.</summary>
    private MeshRenderer Show(Model.Piece piece, Mesh mesh, int layer)
    {
        var thing = new GameObject($"RH68_{piece.Part}_{piece.Holder}") { layer = layer };
        thing.transform.SetParent(root, false);
        thing.transform.SetParent(piece.Holder.Length > 0 ? hinges[piece.Holder] : Part(piece.Part).transform, true);
        thing.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = kit.For(piece.Sheet);
        if (piece.Sheet == Model.Sheet.Light) renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    private Transform Mark(string name, Transform parent, Vector3 place, Quaternion turned)
    {
        Transform mark = new GameObject("RH68_" + name).transform;
        mark.SetParent(parent, false);
        mark.SetPositionAndRotation(root.TransformPoint(place), root.rotation * turned);
        return mark;
    }

    private void MakeStations()
    {
        GunStation = Mark("gun", Part("nose").transform, GunPlace, Quaternion.identity);
        BellyPoint = Mark("belly", root, BellyPlace, Quaternion.identity);
        // Weapons in the side bays lie on their sides on the doors, and swing out with them.
        SidePoints = Sides(side => Mark("side", hinges["flank_" + Letter(side)], Mirrored(SidePlace, side), Quaternion.Euler(0f, 0f, -90f * side)));
        StubPoints = Sides(side => Mark("stub", Part("intake_" + Letter(side)).transform, Mirrored(StubPlace, side), Quaternion.identity));
        SideDoors = Sides(side => Door("flank_" + Letter(side)));
        BellyDoors = Sides(side => Door("belly_" + Letter(side)));
        BayDoor Door(string name) => Stores.Door(hinges[name], kit.Model.Movers[name].Angle);
    }

    private static T[] Sides<T>(Func<int, T> make) => new[] { make(-1), make(1) };

    private static string Letter(int side) => side < 0 ? "L" : "R";

    private static Vector3 Mirrored(Vector3 place, int side) => new Vector3(place.x * side, place.y, place.z);

    private Renderer[] AddRotors(int layer)
    {
        Renderer[] discs = Sides(side =>
        {
            Transform hub = hinges["rotor_" + Letter(side)], engine = hinges["nacelle_" + Letter(side)];
            var disc = new GameObject("RH68_disc") { layer = layer };
            disc.transform.SetParent(engine, false);
            disc.transform.SetPositionAndRotation(hub.position, root.rotation);
            float size = RotorRadius / kit.Rotor.DiscRadius;
            disc.transform.localScale = new Vector3(size, size, size);
            disc.AddComponent<MeshFilter>().sharedMesh = kit.Rotor.Disc;
            MeshRenderer renderer = disc.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = kit.Rotor.DiscMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
            return (Renderer)renderer;
        });
        var noise = new GameObject("RH68_rotor_sound");
        noise.transform.SetParent(root, false);
        root.gameObject.AddComponent<Rotors>().Set(aircraft, Sides(side => (UnitPart)Part("wingtip_" + Letter(side))), Sides(side => hinges["nacelle_" + Letter(side)]),
            Sides(side => hinges["rotor_" + Letter(side)]), Sides(side => Of(piece => piece.Holder == "blades_" + Letter(side)).Single()), discs, kit.Rotor.AddSound(noise));
        return discs;
    }

    private void Link(Detail detail)
    {
        Linkage linkage = root.gameObject.AddComponent<Linkage>();
        var theirs = new Transform[Linkage.Hinges];
        var sense = new float[Linkage.Hinges];
        var ours = new Transform[Linkage.Surfaces];
        var most = new float[Linkage.Surfaces];
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "L" : "R";
            foreach ((int at, string old, string name) in new[] { (Linkage.Flap, "flap", "inner"), (Linkage.Aileron, "aileron", "outer"), (Linkage.Tail, "elevator", "fin") })
            {
                int entry = i * Linkage.Side + at;
                theirs[entry] = Find(root, $"{old}_{side}_hinge2");
                sense[entry] = Mathf.Sign(Vector3.Dot(theirs[entry].right, root.right));
                ours[entry] = hinges[$"{name}_{side}"];
                most[entry] = kit.Model.Movers[$"{name}_{side}"].Angle;
            }
        }
        theirs[Linkage.Rudder] = Find(root, "rudder_hinge2");
        sense[Linkage.Rudder] = Mathf.Sign(Vector3.Dot(theirs[Linkage.Rudder].right, root.up));
        linkage.SetSurfaces(aircraft, detail, theirs, sense, ours, most);

        // The hull is thinner than its folded legs and full bays, so what is behind a shut door isn't drawn.
        string[] doors = { "flank_L", "flank_R", "belly_L", "gearF_L", "gear_L", "gear_R" };
        linkage.SetDoors(doors.Select(door => hinges[door]).ToArray(), doors.Select(_ => Quaternion.identity).ToArray(),
            new[] { SidePoints[0], SidePoints[1], BellyPoint, hinges["fold_F"], hinges["fold_L"], hinges["fold_R"] });
        linkage.SetLegs(legs, Undercarriage.MainFold, Undercarriage.Pulled);
        linkage.SetGun(GunStation, hinges["yoke"], hinges["cradle"], hinges["barrels"], Mark("muzzle", hinges["cradle"], GunTip, Quaternion.identity), hinges["ball"]);
    }

    /// <summary>The wingtip lamps and the landing light move over. One strip for formation flying is the Sparrowhawk's own, and the VT-7's others go.</summary>
    private void MoveLamps()
    {
        foreach (int side in new[] { -1, 1 })
        {
            Transform lamp = Find(root, "navlight_" + Letter(side));
            lamp.SetParent(Part("wingtip_" + Letter(side)).transform, true);
            // The lamp's glass is drawn 0.29 m out from its object, 0.09 m up and 0.39 m ahead.
            lamp.position = root.TransformPoint(5.73f * side, 1.21f, -.99f);
        }
        Find(root, "gearLight_F_effects").position = root.TransformPoint(0f, -.75f, 2.75f);

        FieldInfo list = Field(typeof(NavLights), "navLights");
        Type kind = list.FieldType.GetElementType();
        FieldInfo renderer = Field(kind, "renderer"), part = Field(kind, "part");
        NavLights lights = aircraft.GetComponentInChildren<NavLights>(true);
        var stay = new List<object>();
        foreach (object light in (Array)list.GetValue(lights))
        {
            string name = ((Renderer)renderer.GetValue(light))?.name ?? "";
            if (name is "slimelights_tail" or "slimelights_fin") continue;
            if (name == "slimelights_F")
            {
                renderer.SetValue(light, Of(piece => piece.Sheet == Model.Sheet.Light).Single());
                part.SetValue(light, Part("nose"));
            }
            else if (name.StartsWith("navlight_", StringComparison.Ordinal))
            {
                part.SetValue(light, Part("wingtip_" + name.Substring(name.Length - 1)));
            }
            stay.Add(light);
        }
        Array left = Array.CreateInstance(kind, stay.Count);
        for (int i = 0; i < stay.Count; i++) left.SetValue(stay[i], i);
        list.SetValue(lights, left);
    }

    private void MoveEffects()
    {
        foreach (int side in new[] { -1, 1 })
        {
            string letter = Letter(side);
            Find(root, "wingtipvortex_" + letter).position = root.TransformPoint(5.54f * side, 1.3f, -1.9f);
            Find(root, "wingVapor_" + letter).position = root.TransformPoint(2.5f * side, 1.4f, -.4f);
            Find(root, "flareEjector_" + letter).position = root.TransformPoint(.95f * side, .7f, -3.8f);
        }
        Find(root, "heat_haze").position = root.TransformPoint(0f, .7f, -7.7f);
        // Outside the hull, so that the cameras don't look at its inside.
        Find(root, "camPoint_F").position = root.TransformPoint(0f, -.75f, 5f);
        Find(root, "camPoint_R").position = root.TransformPoint(0f, .4f, -7.9f);
        Find(root, "landingCamPoint").position = root.TransformPoint(0f, -.7f, -1.6f);
    }

    private static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
