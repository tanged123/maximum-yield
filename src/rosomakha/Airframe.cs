using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MaximumYield.Shared.Deck;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rosomakha;

/// <summary>
/// Dresses a copy of the FS-20 as a Rosomakha. The model comes in parts that are named after the FS-20's. So all parts keep their joints,
/// lift and scripts, move apart to where the larger aircraft has them, and get the Rosomakha's shape, doors, lamps, landing gear, nozzles
/// and flames. The FS-20's own surfaces stay as empty objects, because the game's scripts hold on to them.
/// </summary>
internal sealed class Airframe
{
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Inside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Outside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, GameObject[]> GroundEquipment = AccessTools.FieldRefAccess<Aircraft, GameObject[]>("groundEquipment");
    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");
    private static readonly AccessTools.FieldRef<AeroPart, Transform> LiftNormal = AccessTools.FieldRefAccess<AeroPart, Transform>("liftNormal");
    private static readonly AccessTools.FieldRef<AeroPart, Vector3> LiftCentre = AccessTools.FieldRefAccess<AeroPart, Vector3>("centerOfLift");
    private static readonly AccessTools.FieldRef<UnitPart, Transform> CentreOfMass = AccessTools.FieldRefAccess<UnitPart, Transform>("centerOfMass");

    /// <summary>
    /// The model is measured from its own middle, which lies this far ahead of the aircraft's. All places below are the model's.
    /// </summary>
    private static readonly Vector3 Origin = new Vector3(0f, 0f, -2.1f);

    /// <summary>From the left seat to the right one.</summary>
    private static readonly Vector3 SecondSeat = new Vector3(.8f, 0f, 0f);

    /// <summary>The frame between the seats that the author made for the missile warning, from the aircraft's middle, and how much the FS-20's lamps shrink to fit.</summary>
    private static readonly Vector3 WarningsAt = new Vector3(0f, .597f, 6.592f), WarningsSize = new Vector3(.32f, .55f, 1f);

    /// <summary>Where the push of the engines leaves when they point back, the fans' middle, and the jets for rolling, on the right side.</summary>
    private static readonly Vector3 PushPlace = new Vector3(0f, -.35f, -5.72f), FanPlace = new Vector3(0f, -.75f, 5.04f), RollPlace = new Vector3(9.4f, -.01f, 1.64f);

    /// <summary>The FS-20's jointed exhaust, which stays as the one that pushes, reaches this much less far down here.</summary>
    private const float SwivelSize = .4f;

    /// <summary>The end of the right nozzle, and the sizes of the FS-20's flame and glowing ring that fit into it.</summary>
    private static readonly Vector3 NozzleEnd = new Vector3(.95f, -.35f, -5.6f), FlameSize = new Vector3(.58f, .88f, 1.3f), GlowSize = new Vector3(.72f, .72f, .72f);

    /// <summary>Where weapons hang, on the right side.</summary>
    private static readonly Vector3 GunPlace = new Vector3(1f, -1.18f, 2.43f), BellyPlace = new Vector3(.45f, -1.29f, -1.51f), ShoulderPlace = new Vector3(1.55f, -1.19f, 5.24f),
        InnerPlace = new Vector3(3.4f, -.21f, -.12f), OuterPlace = new Vector3(5.2f, -.25f, .6f), TipPlace = new Vector3(9.4f, -.16f, 1.74f);

    /// <summary>The twelve cells in the back: three rows of four, from the front and from the left.</summary>
    private const float CellHeight = .6f;
    private static readonly float[] CellRows = { 2.14f, -.56f, -3.26f }, CellColumns = { -.68f, -.22f, .22f, .68f };

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Kit kit;
    private readonly Dictionary<string, AeroPart> parts;
    private readonly Dictionary<string, Transform> hinges = new Dictionary<string, Transform>(StringComparer.Ordinal);
    private readonly List<(Model.Piece Piece, Mesh[] Meshes, MeshRenderer Renderer)> shown = new List<(Model.Piece, Mesh[], MeshRenderer)>();

    /// <summary>Where every object of the FS-20 is before anything moves, seen from the aircraft.</summary>
    private readonly Dictionary<Transform, Vector3> before;

    /// <summary>The shapes of the FS-20's flame and glowing ring, which are taken off with its other surfaces.</summary>
    private readonly Dictionary<Renderer, Mesh> fires;

    internal Transform Gun { get; private set; }
    internal Transform[] CellPoints { get; private set; }
    internal BayDoor[] CellHatches { get; private set; }

    /// <summary>Left before right.</summary>
    internal Transform[] BellyPoints { get; private set; }
    internal Transform[] ShoulderPoints { get; private set; }
    internal Transform[] InnerPoints { get; private set; }
    internal Transform[] OuterPoints { get; private set; }
    internal Transform[] TipPoints { get; private set; }

    internal Airframe(Aircraft aircraft, Kit kit)
    {
        this.aircraft = aircraft;
        this.kit = kit;
        root = aircraft.transform;
        parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(part => part.transform == root ? "$" : part.name, StringComparer.Ordinal);
        before = root.GetComponentsInChildren<Transform>(true).ToDictionary(thing => thing, thing => root.InverseTransformPoint(thing.position));
        fires = new[] { "afterburner_flame", "afterburner_nozzle" }.Select(name => Find(root, name)).ToDictionary(thing => (Renderer)thing.GetComponent<MeshRenderer>(), thing => thing.GetComponent<MeshFilter>().sharedMesh);
    }

    /// <summary>A place of the model in the world.</summary>
    private Vector3 At(Vector3 place) => root.TransformPoint(place + Origin);

    private Vector3 At(float x, float y, float z) => At(new Vector3(x, y, z));

    internal void Dress()
    {
        int layer = Find(root, "fuselage_LOD1").gameObject.layer;
        Renderer[] kept = Strip();
        foreach (AeroPart part in parts.Values) KeepBalance(part);
        Spread();
        foreach (Model.Solid solid in kit.Model.Solids)
        {
            AeroPart part = Part(solid.Part);
            part.GetComponent<MeshCollider>().sharedMesh = Meshes.Make(solid, root, part.transform);
        }
        Renderer[] second = MoveCrew();
        MakeHinges();
        foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces) shown.Add((piece, meshes, Show(piece, meshes[0], layer)));
        // The legs are down on the template, so their doors stand open.
        foreach (Model.Mover door in kit.Model.Movers.Values.Where(mover => mover.Name.StartsWith("gear", StringComparison.Ordinal))) hinges[door.Name].localRotation = Quaternion.AngleAxis(door.Angle, Vector3.forward);
        foreach (AeroPart part in parts.Values)
            if (Damage(part) != null) Damage(part).renderers = Of(piece => piece.Sheet == Model.Sheet.Skin && Part(piece.Part) == part).ToList();
        // The canopy's frame and glass, as the crew sees them, open with it.
        foreach (Renderer lid in Inside(aircraft).Where(renderer => renderer.name is "own_cockpit_lid" or "own_cockpit_canopy")) lid.transform.SetParent(hinges["canopy"], true);
        // From the inside, the cockpit covers these.
        Outside(aircraft) = Of(piece => piece.Part is "nose" or "cockpit" or "liftFan").Concat(second).ToArray();
        Detail detail = root.gameObject.AddComponent<Detail>();
        detail.Set(shown.Select(piece => piece.Renderer.GetComponent<MeshFilter>()).ToArray(), shown.SelectMany(piece => piece.Meshes).ToArray());

        MakeStations();
        Renderer[] fire = MoveExhausts();
        // The game shows less from afar, and nothing at all from very far. Ours are listed in all steps.
        Renderer[] all = Of(_ => true).Concat(fire).ToArray();
        LODGroup steps = Part("cockpit").GetComponent<LODGroup>();
        LOD[] levels = steps.GetLODs();
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = (i == 0 ? all.Concat(kept).Concat(second) : all).ToArray();
        steps.SetLODs(levels);
        steps.size = 27f;
        steps.localReferencePoint = steps.transform.InverseTransformPoint(root.position);
        MoveEngines();
        Link(detail, second, fire);
        MoveLamps();
        MoveEffects();
    }

    private Renderer[] Of(Func<Model.Piece, bool> wanted) => shown.Where(piece => wanted(piece.Piece)).Select(piece => (Renderer)piece.Renderer).ToArray();

    internal AeroPart Part(string name) => parts.TryGetValue(name, out AeroPart part) ? part : throw new InvalidOperationException($"the FS-20 has no part named {name}");

    /// <summary>The first object of this name below another one. Names can repeat in different parts.</summary>
    internal static Transform Find(Transform below, string name) => below.GetComponentsInChildren<Transform>(true).FirstOrDefault(thing => thing.name == name)
        ?? throw new InvalidOperationException($"the FS-20 has no {name} on its {below.name}");

    private static Transform Child(Transform parent, string name)
    {
        foreach (Transform child in parent)
            if (child.name == name) return child;
        throw new InvalidOperationException($"the FS-20's {parent.name} has no {name}");
    }

    /// <summary>
    /// Empties the FS-20's surfaces, and says which ones stay: the cockpit for the crew's own view, the crew and their seats, and the
    /// ladder and chocks beside a parked aircraft.
    /// </summary>
    private Renderer[] Strip()
    {
        var kept = new HashSet<Renderer>(Inside(aircraft));
        foreach (Transform thing in new[] { Child(Part("cockpit").transform, "pilot"), Find(root, "warningLights"), Find(root, "warningLightsTerrain") })
            kept.UnionWith(thing.GetComponentsInChildren<Renderer>(true));
        foreach (GameObject thing in GroundEquipment(aircraft)) kept.UnionWith(thing.GetComponentsInChildren<Renderer>(true));
        int emptied = 0;
        foreach (MeshRenderer renderer in aircraft.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (kept.Contains(renderer)) continue;
            renderer.enabled = false;
            if (renderer.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = null;
            emptied++;
        }
        if (emptied < 50) throw new InvalidOperationException($"only {emptied} of the FS-20's surfaces were found");
        return kept.Where(renderer => renderer is MeshRenderer or SkinnedMeshRenderer && !GroundEquipment(aircraft).Any(thing => renderer.transform.IsChildOf(thing.transform))).ToArray();
    }

    /// <summary>
    /// The game balances a part in the middle of its closed shape. The Rosomakha's shapes are others, so each part gets a mark where the
    /// FS-20's balances. Then the aircraft flies and stands on its wheels like the FS-20. After Boscali Summer's AirframeHitboxes.
    /// </summary>
    private void KeepBalance(AeroPart part)
    {
        if (CentreOfMass(part) != null) return;
        // Nothing under the switched-off template has a physical shape, so copies are weighed.
        var scales = new GameObject("KR37_scales");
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
            Transform mark = new GameObject("KR37_balance").transform;
            mark.SetParent(part.transform, false);
            mark.position = middle;
            CentreOfMass(part) = mark;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(scales);
        }
    }

    /// <summary>
    /// Moves the parts apart. Their weight, lift and joints go along, so the aircraft balances where the FS-20 does for its size.
    /// Everything that has a place of its own on the Rosomakha is put there later.
    /// </summary>
    private void Spread()
    {
        var grown = new Vector3(SizeRules.Span, 1f, SizeRules.Length);
        var marks = new List<(Transform Thing, Vector3 Place)>();
        foreach (AeroPart part in parts.Values)
        {
            foreach (Transform mark in new[] { CentreOfMass(part), LiftNormal(part) })
                if (mark != null && mark != root) marks.Add((mark, Vector3.Scale(root.InverseTransformPoint(mark.position), grown)));
            LiftCentre(part) = Vector3.Scale(LiftCentre(part), grown);
        }
        // What carries another part comes first, because it takes the other one along.
        foreach (AeroPart part in parts.Values.Where(part => part.transform != root).OrderBy(part => Depth(part.transform)))
            part.transform.position = root.TransformPoint(Vector3.Scale(before[part.transform], grown));
        foreach ((Transform thing, Vector3 place) in marks) thing.position = root.TransformPoint(place);
    }

    private static int Depth(Transform thing) => thing.parent == null ? 0 : 1 + Depth(thing.parent);

    /// <summary>The FS-20's pilot moves to the left seat of the KR-37's own cockpit. The right one gets a copy of the figure.</summary>
    private Renderer[] MoveCrew()
    {
        Transform cockpit = Part("cockpit").transform, pilot = Child(cockpit, "pilot");
        DeckFitter.Seat(aircraft, kit.Cockpit, new[] { pilot, Child(cockpit, "cockpit_int"), Child(cockpit, "canopyHinge") });
        Vector3 moved = root.InverseTransformPoint(pilot.position) - before[pilot];
        DeckFitter.Fit(aircraft, cockpit, kit.Cockpit);
        DeckFitter.MoveWarnings(root, cockpit, Find(cockpit, "warningLights"), Find(cockpit, "warningLightsTerrain"), WarningsAt, WarningsSize);
        // The headrests would stand 8 cm out of the canopy. The second seat is a copy of this one.
        Child(pilot, "EjectionSeat").localScale = new Vector3(1f, .89f, 1f);
        Transform ladder = Find(root, "ladder");
        ladder.position = root.TransformPoint(before[ladder] + new Vector3(-.5f, 0f, moved.z));

        Transform seat = Mark("second", cockpit, root.InverseTransformPoint(pilot.position) - Origin + SecondSeat, Quaternion.identity);
        seat.rotation = pilot.rotation;
        foreach (string name in new[] { "pilot", "EjectionSeat" })
        {
            GameObject copy = UnityEngine.Object.Instantiate(Child(pilot, name).gameObject, seat, false);
            copy.name = "KR37_second_" + name;
            foreach (Collider shape in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(shape);
        }
        Renderer[] second = seat.GetComponentsInChildren<Renderer>(true);
        DeckFitter.ShowNeighbour(aircraft, cockpit, seat);
        return second;
    }

    private void MakeHinges()
    {
        // What carries another one comes first in the model's list. Gear doors have to be there before the legs, which open them.
        foreach (Model.Mover mover in kit.Model.Movers.Values.Where(mover => !IsLeg(mover.Name))) hinges.Add(mover.Name, Hinge(mover));
        var gear = new Undercarriage(root, kit.Model);
        foreach ((string name, string end, string door) in new[] { ("gear_F", "F", "gearF_L gearF_R"), ("gear_L_sprung", "L", "gear_L gearin_L"), ("gear_R_sprung", "R", "gear_R gearin_R") })
            gear.Fit(Find(root, name).GetComponent<LandingGear>(), end, door.Split(' ').Select(each => (hinges[each], kit.Model.Movers[each].Angle)));
        foreach (KeyValuePair<string, Transform> leg in gear.Holders) hinges.Add(leg.Key, leg.Value);
    }

    private static bool IsLeg(string mover) => mover.StartsWith("leg_", StringComparison.Ordinal) || mover.StartsWith("foot_", StringComparison.Ordinal) || mover.StartsWith("wheel", StringComparison.Ordinal);

    /// <summary>
    /// A hinge below an object that lies along its line. Everything turns about the axis that its line is nearest to: surfaces, the second
    /// joint of the nozzles and the canopy about x, fans and rudders about y, doors and hatches about z. It rests at no angle.
    /// </summary>
    private Transform Hinge(Model.Mover mover)
    {
        var line = new Vector3(mover.Line[0], mover.Line[1], mover.Line[2]);
        Vector3 axis = Mathf.Abs(line.z) > .8f ? Vector3.forward : Mathf.Abs(line.y) > .8f ? Vector3.up : Vector3.right;
        Transform holder = new GameObject("KR37_" + mover.Name).transform, hinge = new GameObject("hinge").transform;
        holder.SetParent(mover.Parent.Length > 0 ? hinges[mover.Parent] : Part(mover.Part).transform, false);
        holder.SetPositionAndRotation(root.TransformPoint(new Vector3(mover.At[0], mover.At[1], mover.At[2])), root.rotation * Quaternion.FromToRotation(axis, line));
        hinge.SetParent(holder, false);
        return hinge;
    }

    /// <summary>Puts a piece where the model has it and lets it move with its holder from there.</summary>
    private MeshRenderer Show(Model.Piece piece, Mesh mesh, int layer)
    {
        var thing = new GameObject($"KR37_{piece.Part}_{piece.Holder}") { layer = layer };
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
        Transform mark = new GameObject("KR37_" + name).transform;
        mark.SetParent(parent, false);
        mark.SetPositionAndRotation(At(place), root.rotation * turned);
        return mark;
    }

    private void MakeStations()
    {
        Gun = Mark("gun", root, GunPlace, Quaternion.identity);
        // Upside down, the game's rails for bays push a missile up through its hatch.
        Quaternion over = Quaternion.Euler(0f, 0f, 180f);
        CellPoints = CellRows.SelectMany(z => CellColumns.Select(x => Mark("cell", root, new Vector3(x, CellHeight, z), over))).ToArray();
        CellHatches = CellPoints.Select((_, cell) => Stores.Door(hinges["hatch_" + (cell + 1)], kit.Model.Movers["hatch_" + (cell + 1)].Angle)).ToArray();
        BellyPoints = Pylons("belly", _ => "$", BellyPlace);
        ShoulderPoints = Pylons("shoulder", side => "wingRoot_" + side, ShoulderPlace);
        InnerPoints = Pylons("inner", side => "wing1a_" + side, InnerPlace);
        OuterPoints = Pylons("outer", side => "wing1a_" + side, OuterPlace);
        TipPoints = Pylons("tip", side => "wingtip_" + side, TipPlace);
        Transform[] Pylons(string name, Func<string, string> part, Vector3 place) => Sides(side => Mark(name, Part(part(Letter(side))).transform, Mirrored(place, side), Quaternion.identity));
    }

    private static T[] Sides<T>(Func<int, T> make) => new[] { make(-1), make(1) };

    private static string Letter(int side) => side < 0 ? "L" : "R";

    private static Vector3 Mirrored(Vector3 place, int side) => new Vector3(place.x * side, place.y, place.z);

    /// <summary>Puts the places where the game pushes on the aircraft where the Rosomakha's nozzles, fans and wingtip jets are.</summary>
    private void MoveEngines()
    {
        Transform duct = Find(root, "swivelDuct1"), push = Find(root, "thrustTransform");
        duct.localScale = new Vector3(SwivelSize, SwivelSize, SwivelSize);
        duct.position += At(PushPlace) - push.position;
        Transform fans = Find(root, "liftFan_blades");
        fans.position = Find(root, "liftFan_thrustTransform").position = At(FanPlace);
        foreach (int side in new[] { -1, 1 }) Find(root, "rollPost_" + Letter(side)).position = At(Mirrored(RollPlace, side));
        Transform haze = Find(root, "heat_haze");
        haze.localScale /= SwivelSize;
        haze.position = At(PushPlace);
    }

    /// <summary>
    /// The FS-20 has one flame and one glowing ring. Both get a new object in the right nozzle, which the game lights, and one in the left
    /// nozzle, which follows.
    /// </summary>
    /// <returns>The flame and the ring on the right, then those on the left.</returns>
    private Renderer[] MoveExhausts()
    {
        FieldInfo list = Field(typeof(JetNozzle), "afterburners");
        Type kind = list.FieldType.GetElementType();
        JetNozzle nozzle = Part("nozzle").GetComponent<JetNozzle>();
        var burners = (Array)list.GetValue(nozzle);
        object burner = burners.GetValue(0);
        FieldInfo flame = Field(kind, "flameRenderer"), ring = Field(kind, "nozzleGlowRenderer");
        var oldFlame = (MeshRenderer)flame.GetValue(burner);
        var oldRing = (MeshRenderer)ring.GetValue(burner);
        Vector3 ringMiddle = fires[oldRing].bounds.center;
        Renderer[] made = new[] { 1, -1 }.SelectMany(side => new Renderer[]
        {
            Copy("flame", side, oldFlame, FlameSize, Vector3.zero, 0f), Copy("glow", side, oldRing, GlowSize, -ringMiddle, .3f)
        }).ToArray();
        flame.SetValue(burner, made[0]);
        ring.SetValue(burner, made[1]);
        burners.SetValue(burner, 0);
        return made;

        Renderer Copy(string name, int side, MeshRenderer old, Vector3 size, Vector3 off, float deeper)
        {
            // The game sets the flame's own scale every frame, so its size is that of the object above it.
            Transform holder = Mark(name + "_size", hinges["seg3_" + Letter(side)], Mirrored(NozzleEnd, side) + new Vector3(0f, 0f, deeper), Quaternion.identity);
            holder.localScale = size;
            var thing = new GameObject("KR37_" + name) { layer = old.gameObject.layer };
            thing.transform.SetParent(holder, false);
            thing.transform.localPosition = off;
            thing.AddComponent<MeshFilter>().sharedMesh = fires[old];
            MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = old.sharedMaterials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = name == "glow";
            return renderer;
        }
    }

    private void Link(Detail detail, Renderer[] second, Renderer[] fire)
    {
        Linkage linkage = root.gameObject.AddComponent<Linkage>();
        var theirs = new List<Transform>();
        var sense = new List<float>();
        var ours = new List<Transform>();
        var most = new List<float>();
        foreach (string side in new[] { "L", "R" })
        {
            // In the order that Linkage has them.
            foreach ((string old, string name) in new[] { ($"elevator_{side}_hinge2", "flap_"), ($"aileron_{side}_hinge2", "aileron_"), ($"rudder_{side}_hinge", "rudder_") })
            {
                Transform hinge = Find(root, old);
                theirs.Add(hinge);
                sense.Add(Mathf.Sign(Vector3.Dot(hinge.right, name == "rudder_" ? root.up : root.right)));
                Ours(name + side);
            }
            Ours("tail_" + side);
            Ours("canard_" + side);
        }
        linkage.SetSurfaces(detail, theirs.ToArray(), sense.ToArray(), ours.ToArray(), most.ToArray());
        linkage.SetSlats(new[] { "L", "LL", "R", "RR" }.Select(name => Find(root, "slatHinge_" + name)).ToArray(), new[] { "slatin_L", "slatout_L", "slatin_R", "slatout_R" }.Select(name => hinges[name]).ToArray(),
            kit.Model.Movers["slatin_R"].Angle);

        string[] opening = kit.Model.Movers.Keys.Where(name => name.StartsWith("louvre_", StringComparison.Ordinal) || name.StartsWith("vane_", StringComparison.Ordinal) || name.StartsWith("liftdoor_", StringComparison.Ordinal)).ToArray();
        linkage.SetFans(Find(root, "fanDoor_LL_hinge"), Find(root, "liftFan_blades"), opening.Select(name => hinges[name]).ToArray(),
            opening.Select(name => (name.StartsWith("liftdoor_", StringComparison.Ordinal) ? Vector3.forward : Vector3.right) * kit.Model.Movers[name].Angle).ToArray(),
            Enumerable.Range(1, 4).Select(i => hinges["fan_" + i]).ToArray());
        linkage.SetNozzles(root, Find(root, "thrustTransform"), new[] { hinges["seg1_L"], hinges["seg1_R"] }, new[] { hinges["seg2_L"], hinges["seg2_R"] }, fire);
        linkage.SetRest(Find(root, "airbrakeHinge"), new[] { hinges["leg_L"], hinges["leg_R"] }, new[] { hinges["tailgear_L"], hinges["tailgear_R"] }, kit.Model.Movers["tailgear_L"].Angle);
        linkage.SetCanopy(Part("cockpit").transform, Find(root, "canopyHinge"), Find(root, "canopyFrame"), hinges["canopy"], hinges["canopy"].GetComponentsInChildren<Renderer>(true).Concat(second).ToArray());

        // The folded legs reach through the thin skin, and nobody sees into a closed cell. What is behind a shut door isn't drawn.
        string[] doors = { "gearF_L", "gear_L", "gear_R" };
        linkage.SetDoors(CellHatches.Select(hatch => hatch.transform).Concat(doors.Select(door => hinges[door])).ToArray(), CellPoints.Concat(new[] { hinges["leg_F"], hinges["leg_L"], hinges["leg_R"] }).ToArray());

        void Ours(string name)
        {
            ours.Add(hinges[name]);
            most.Add(kit.Model.Movers[name].Angle);
        }
    }

    /// <summary>All lamps and strips for formation flying are the Rosomakha's own. The game lights them as it lights the FS-20's.</summary>
    private void MoveLamps()
    {
        FieldInfo list = Field(typeof(NavLights), "navLights");
        Type kind = list.FieldType.GetElementType();
        FieldInfo renderer = Field(kind, "renderer"), part = Field(kind, "part");
        var lights = (Array)list.GetValue(aircraft.GetComponentInChildren<NavLights>(true));
        var places = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["slimeLights_FL"] = "tail_L", ["slimeLights_FR"] = "tail_R", ["slimeLights_RL"] = "vstab_L", ["slimeLights_RR"] = "vstab_R",
            ["navLight_L"] = "wingtip_L", ["navLight_R"] = "wingtip_R", ["gearLight_F"] = "intake"
        };
        for (int i = 0; i < lights.Length; i++)
        {
            object light = lights.GetValue(i);
            string name = ((Renderer)renderer.GetValue(light)).name;
            if (!places.TryGetValue(name, out string place)) throw new InvalidOperationException($"the FS-20 has a new lamp, {name}");
            renderer.SetValue(light, Of(piece => piece.Sheet == Model.Sheet.Light && piece.Part == place).Single());
            part.SetValue(light, Part(place));
            lights.SetValue(light, i);
        }
        foreach (int side in new[] { -1, 1 }) Find(root, $"navlight_{Letter(side)}_effects").position = At(9.51f * side, -.01f, 3.19f);
        Transform beam = Find(root, "gearLight_F_effects");
        beam.SetParent(hinges["leg_F"], true);
        beam.position = At(0f, -1.32f, 9.09f);
    }

    private void MoveEffects()
    {
        foreach (int side in new[] { -1, 1 })
        {
            string letter = Letter(side);
            Find(root, "wingtipvortex_" + letter).position = At(9.4f * side, 0f, -.1f);
            Find(root, "wingVapor_" + letter).position = At(3.4f * side, .2f, 1.4f);
            Find(root, side < 0 ? "flareEjector_L" : "flareEjector_r").position = At(1.95f * side, -.25f, -5.16f);
        }
        Find(root, "vaporCone").position = At(0f, 0f, 3.5f);
        Find(root, "backblastEffect").position = At(0f, 0f, -17.4f);
        // Outside the hull, so that the cameras don't look at its inside.
        Find(root, "cameraMount_F").position = At(0f, -1.08f, 9.29f);
        Find(root, "landingCamMount").position = At(0f, -1.1f, 9.14f);
        Find(root, "cameraMount_R").position = At(1.95f, .17f, -13.96f);
    }

    private static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
