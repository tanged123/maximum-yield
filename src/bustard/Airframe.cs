using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MaximumYield.Shared.Deck;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bustard;

/// <summary>
/// Dresses a copy of the CI-22 as a Bustard. The model comes in parts that are named after the CI-22's. So all parts keep their scripts,
/// go to where the larger aircraft has them, and get the Bustard's shape, doors, lamps, landing gear and propellers. The twin tail booms
/// of the CI-22 become the left and right half of one tail. Its own surfaces stay as empty objects, because the game's scripts hold on
/// to them.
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

    /// <summary>The model is measured from a point this far behind the aircraft's own middle. All places below are the model's.</summary>
    private static readonly Vector3 Origin = new Vector3(0f, 0f, .2f);
    /// <summary>From the CI-22's rear seat to the right one here. The pilot goes to where the cockpit was drawn for.</summary>
    private static readonly Vector3 SecondShift = new Vector3(.43f, -.322f, 1.192f);
    /// <summary>On top of the panel, before the pilot, and how much the CI-22's warning strips shrink to fit there.</summary>
    private static readonly Vector3 WarningsAt = new Vector3(-.43f, -.18f, 3.87f), WarningsSize = new Vector3(.35f, .6f, 1f);
    /// <summary>Where weapons hang and guns stand, on the right side.</summary>
    private static readonly Vector3 InnerPlace = new Vector3(3.75f, .44f, .35f), OuterPlace = new Vector3(6.3f, .42f, .35f), DoorGunPlace = new Vector3(.86f, -.42f, -1.95f);
    /// <summary>The middle of the hold's floor.</summary>
    private static readonly Vector3 HoldFloor = new Vector3(0f, -1.17f, -.65f);
    /// <summary>Hinges of doors that the game's bay door script turns, which only knows an object's own z.</summary>
    private static readonly HashSet<string> Doors = new HashSet<string>(StringComparer.Ordinal) { "ramp", "aftdoor" };

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Kit kit;
    private readonly Dictionary<string, AeroPart> parts;
    private readonly Dictionary<string, Transform> hinges = new Dictionary<string, Transform>(StringComparer.Ordinal);
    private readonly List<(Model.Piece Piece, Mesh[] Meshes, MeshRenderer Renderer)> shown = new List<(Model.Piece, Mesh[], MeshRenderer)>();
    /// <summary>Where every object of the CI-22 is before anything moves, seen from the aircraft.</summary>
    private readonly Dictionary<Transform, Vector3> before;
    private readonly Propellers propellers;

    internal Transform Hold { get; private set; }
    /// <summary>The ramp first, because the game waits for it, then the door above it.</summary>
    internal BayDoor[] HoldDoors { get; private set; }
    /// <summary>Left before right.</summary>
    internal Transform[] DoorGuns { get; private set; }
    internal Transform[] InnerPoints { get; private set; }
    internal Transform[] OuterPoints { get; private set; }

    internal Airframe(Aircraft aircraft, Kit kit)
    {
        this.aircraft = aircraft;
        this.kit = kit;
        root = aircraft.transform;
        propellers = new Propellers(aircraft);
        parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(part => part.transform == root ? "$" : part.name, StringComparer.Ordinal);
        before = root.GetComponentsInChildren<Transform>(true).ToDictionary(thing => thing, thing => root.InverseTransformPoint(thing.position));
    }

    /// <summary>A place of the model in the world.</summary>
    private Vector3 At(Vector3 place) => root.TransformPoint(place + Origin);

    private Vector3 At(float x, float y, float z) => At(new Vector3(x, y, z));

    internal void Dress()
    {
        int layer = Find(root, "fuselage_LOD1").gameObject.layer;
        Renderer[] kept = Strip();
        Rebuild();
        Balance();
        foreach (Model.Solid solid in kit.Model.Solids)
        {
            AeroPart part = Part(solid.Part);
            MeshCollider[] shapes = part.GetComponents<MeshCollider>();
            // A wing of the CI-22 can have two shapes.
            foreach (MeshCollider spare in shapes.Skip(1)) UnityEngine.Object.DestroyImmediate(spare);
            MeshCollider shape = shapes.FirstOrDefault() ?? AddShape(part);
            shape.sharedMesh = Meshes.Make(solid, root, part.transform);
        }
        Renderer[] second = MoveCrew();
        MakeHinges();
        foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces)
            if (!Propellers.IsBlade(piece.Holder)) shown.Add((piece, meshes, Show(piece, meshes[0], layer)));
        Renderer[] blades = propellers.AddBlades(kit, layer);
        foreach (AeroPart part in parts.Values)
            if (Damage(part) != null) Damage(part).renderers = Of(piece => piece.Sheet == Model.Sheet.Skin && Part(piece.Part) == part).ToList();

        // From the inside, the cockpit covers these.
        Outside(aircraft) = Of(piece => piece.Part is "cockpit_F" or "cockpit_R").Concat(second).ToArray();

        Detail detail = root.gameObject.AddComponent<Detail>();
        detail.Set(shown.Select(piece => piece.Renderer.GetComponent<MeshFilter>()).ToArray(), shown.SelectMany(piece => piece.Meshes).ToArray());
        MakeStations();
        // The game shows less from afar, and nothing at all from very far. Ours are listed in all steps.
        Renderer[] all = Of(_ => true).Concat(blades).Concat(propellers.Discs).ToArray();
        LODGroup steps = Part("cockpit_F").GetComponent<LODGroup>();
        LOD[] levels = steps.GetLODs();
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = (i == 0 ? all.Concat(kept).Distinct() : all).ToArray();
        steps.SetLODs(levels);
        steps.size = 17f;
        steps.localReferencePoint = steps.transform.InverseTransformPoint(root.position);
        propellers.MoveEngines(At);
        Link(detail);
        MoveLamps();
        MoveEffects();
    }

    private Renderer[] Of(Func<Model.Piece, bool> wanted) => shown.Where(piece => wanted(piece.Piece)).Select(piece => (Renderer)piece.Renderer).ToArray();

    internal AeroPart Part(string name) => parts.TryGetValue(name, out AeroPart part) ? part : throw new InvalidOperationException($"the CI-22 has no part named {name}");

    /// <summary>The first object of this name below another one. Names can repeat in different parts.</summary>
    internal static Transform Find(Transform below, string name) => below.GetComponentsInChildren<Transform>(true).FirstOrDefault(thing => thing.name == name)
        ?? throw new InvalidOperationException($"the CI-22 has no {name} on its {below.name}");

    /// <summary>
    /// Empties the CI-22's surfaces, and says which ones stay: the cockpit for the crew's own view, the crew, the blurred propellers, and
    /// the ladder and chocks beside a parked aircraft.
    /// </summary>
    private Renderer[] Strip()
    {
        var kept = new HashSet<Renderer>(Inside(aircraft));
        foreach (string crew in new[] { "pilotRenderer", "WSOrenderer", "warninglightMissile", "warninglightTerrain" }) kept.UnionWith(Find(root, crew).GetComponentsInChildren<Renderer>(true));
        kept.UnionWith(propellers.Discs);
        foreach (GameObject thing in GroundEquipment(aircraft)) kept.UnionWith(thing.GetComponentsInChildren<Renderer>(true));
        int emptied = 0;
        foreach (Renderer renderer in aircraft.GetComponentsInChildren<Renderer>(true))
        {
            if (kept.Contains(renderer) || !(renderer is MeshRenderer or SkinnedMeshRenderer)) continue;
            renderer.enabled = false;
            if (renderer is SkinnedMeshRenderer leg) leg.sharedMesh = null;
            else if (renderer.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = null;
            emptied++;
        }
        if (emptied < 50) throw new InvalidOperationException($"only {emptied} of the CI-22's surfaces were found");
        // The canopies of the CI-22 would stick out of the roof.
        foreach (string canopy in new[] { "canopyHingeFa", "canopyHingeRa" })
            foreach (MeshCollider shape in Find(root, canopy).GetComponentsInChildren<MeshCollider>(true)) shape.sharedMesh = null;
        // They would go on bending legs that nobody sees.
        foreach (LandingGear gear in aircraft.GetComponentsInChildren<LandingGear>(true))
            if (gear.TryGetComponent(out Animator bending)) bending.enabled = false;
        return kept.Where(renderer => renderer is MeshRenderer or SkinnedMeshRenderer && !propellers.Discs.Contains(renderer) && !GroundEquipment(aircraft).Any(thing => renderer.transform.IsChildOf(thing.transform))).ToArray();
    }

    /// <summary>The propellers sit on the inner wings here, and so do the inner flaps. What breaks off takes along what hangs on it.</summary>
    private void Rebuild()
    {
        AeroPart hull = Part("$");
        foreach (string side in new[] { "L", "R" })
        {
            AeroPart wing = Part("wing1_" + side), hub = Part("propHub_" + side), flap = Part("flap_" + side);
            hub.transform.SetParent(wing.transform, true);
            flap.transform.SetParent(wing.transform, true);
            Fasten(hub, wing, hull);
            Fasten(flap, wing);
        }

        static void Fasten(AeroPart part, params AeroPart[] by)
        {
            FieldInfo list = Handling.Field(typeof(AeroPart), "joints");
            var old = (PartJoint[])list.GetValue(part);
            if (old == null || old.Length == 0) throw new InvalidOperationException($"the CI-22's {part.name} has no joint");
            list.SetValue(part, by.Select(other => new PartJoint
            {
                connectedPart = other, solverIterations = old[0].solverIterations, breakForce = old.Max(joint => joint.breakForce), breakTorque = old.Max(joint => joint.breakTorque),
                breakSound = old[0].breakSound
            }).ToArray());
        }
    }

    /// <summary>
    /// Puts every part where it weighs, and its lift where the Bustard's lifts. The game balances a part in the middle of its closed shape
    /// unless it has a mark, so each one gets a mark. Everything else is put in its place later.
    /// </summary>
    private void Balance()
    {
        // What carries another part comes first, because it takes the other one along.
        foreach (KeyValuePair<string, AeroPart> each in parts.OrderBy(each => Depth(each.Value.transform)))
        {
            AeroPart part = each.Value;
            PartRules.Entry rule = PartRules.Parts[PartRules.Bare(each.Key)];
            float side = PartRules.Side(each.Key) < 0 ? -1f : 1f;
            Vector3 weighs = At(rule.X * side, rule.Y, rule.Z), lifts = At(rule.LiftX * side, rule.LiftY, rule.LiftZ);
            if (part.transform != root) part.transform.position = propellers.IsHub(part) ? At(Propellers.Place.x * side, Propellers.Place.y, Propellers.Place.z) : weighs;
            CentreOfMass(part) = Mark("balance", part.transform, new Vector3(rule.X * side, rule.Y, rule.Z), Quaternion.identity);
            Transform normal = LiftNormal(part);
            if (normal != null && normal != part.transform)
            {
                normal.position = lifts;
                LiftCentre(part) = Vector3.zero;
            }
            else
            {
                LiftCentre(part) = part.transform.InverseTransformPoint(lifts);
            }
        }
    }

    private static int Depth(Transform thing) => thing.parent == null ? 0 : 1 + Depth(thing.parent);

    private MeshCollider AddShape(AeroPart part)
    {
        MeshCollider shape = part.gameObject.AddComponent<MeshCollider>();
        shape.convex = true;
        shape.sharedMaterial = Part("fuselage").GetComponent<MeshCollider>().sharedMaterial;
        return shape;
    }

    /// <summary>The pilot goes to the left seat, and the second crew member beside them. The Bustard's own cockpit takes the place of the CI-22's.</summary>
    /// <returns>The second crew member, who is only seen from outside.</returns>
    private Renderer[] MoveCrew()
    {
        Transform front = Part("cockpit_F").transform, rear = Part("cockpit_R").transform;
        DeckFitter.Seat(aircraft, kit.Cockpit, new[] { "pilot", "cockpit_F_interior", "targetScreen", "canopyHingeFa", "intlight1" }.Select(name => Find(front, name)));
        Transform second = Find(rear, "WSO");
        second.position = root.TransformPoint(before[second] + SecondShift);
        DeckFitter.Fit(aircraft, front, kit.Cockpit);
        DeckFitter.ShowNeighbour(aircraft, front, second);
        DeckFitter.MoveWarnings(root, front, Find(front, "warninglightMissile"), Find(front, "warninglightTerrain"), WarningsAt, WarningsSize);
        Transform ladder = Find(root, "ladder");
        ladder.position = root.TransformPoint(before[ladder] + new Vector3(-.3f, 0f, 1.35f));
        return Find(second, "WSOrenderer").GetComponentsInChildren<Renderer>(true);
    }

    private void MakeHinges()
    {
        propellers.Fit(At);
        var gear = new Undercarriage(root, kit.Model);
        foreach ((string name, string end) in new[] { ("COIN_gear_F", "F"), ("COIN_gear_L", "L"), ("COIN_gear_R", "R") })
            gear.Fit(aircraft.GetComponentsInChildren<LandingGear>(true).Single(leg => leg.name == name), end);
        foreach (KeyValuePair<string, Transform> leg in gear.Holders) hinges.Add(leg.Key, leg.Value);
        // What carries another one comes first in the model's list.
        foreach (Model.Mover mover in kit.Model.Movers.Values)
            if (!hinges.ContainsKey(mover.Name) && !Propellers.IsBlade(mover.Name)) hinges.Add(mover.Name, Hinge(mover));
    }

    /// <summary>
    /// A hinge below an object that lies along its line. It turns about the axis that its line is nearest to: surfaces about x, rudders
    /// about y, propellers and blowers about z. The hold's doors always turn about their z. It rests at no angle.
    /// </summary>
    private Transform Hinge(Model.Mover mover)
    {
        var line = new Vector3(mover.Line[0], mover.Line[1], mover.Line[2]);
        Vector3 axis = Doors.Contains(mover.Name) || Mathf.Abs(line.z) > .8f ? Vector3.forward : Mathf.Abs(line.y) > .8f ? Vector3.up : Vector3.right;
        Transform holder = new GameObject("UC48_" + mover.Name).transform, hinge = new GameObject("hinge").transform;
        Transform carrier = mover.Parent.Length > 0 ? hinges[mover.Parent] : mover.Name.StartsWith("prop_", StringComparison.Ordinal) ? propellers.Spinner(Part(mover.Part)) : Part(mover.Part).transform;
        holder.SetParent(carrier, false);
        holder.SetPositionAndRotation(root.TransformPoint(new Vector3(mover.At[0], mover.At[1], mover.At[2])), root.rotation * Quaternion.FromToRotation(axis, line));
        hinge.SetParent(holder, false);
        return hinge;
    }

    /// <summary>Puts a piece where the model has it and lets it move with its holder from there.</summary>
    private MeshRenderer Show(Model.Piece piece, Mesh mesh, int layer)
    {
        var thing = new GameObject($"UC48_{piece.Part}_{piece.Holder}") { layer = layer };
        thing.transform.SetParent(root, false);
        thing.transform.SetParent(piece.Holder.Length > 0 ? hinges[piece.Holder] : Part(piece.Part).transform, true);
        thing.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = kit.For(piece.Sheet);
        if (piece.Sheet is Model.Sheet.Light or Model.Sheet.Glass) renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    private Transform Mark(string name, Transform parent, Vector3 place, Quaternion turned)
    {
        Transform mark = new GameObject("UC48_" + name).transform;
        mark.SetParent(parent, false);
        mark.SetPositionAndRotation(At(place), root.rotation * turned);
        return mark;
    }

    private void MakeStations()
    {
        Hold = Mark("hold", root, HoldFloor, Quaternion.identity);
        HoldDoors = new[] { Stores.Door(hinges["ramp"], -kit.Model.Movers["ramp"].Angle), Stores.Door(hinges["aftdoor"], -kit.Model.Movers["aftdoor"].Angle) };
        // The Ibis's door guns point outwards and a little ahead, and so do these.
        DoorGuns = Sides(side => Mark("doorgun", Part("pylon_" + Letter(side)).transform, Mirrored(DoorGunPlace, side), Quaternion.LookRotation(new Vector3(.87f * side, 0f, .5f), Vector3.up)));
        InnerPoints = Pylons("inner", "wing2_", InnerPlace);
        OuterPoints = Pylons("outer", "wing3_", OuterPlace);

        Transform[] Pylons(string name, string part, Vector3 place) => Sides(side => Mark(name, Part(part + Letter(side)).transform, Mirrored(place, side), Quaternion.identity));
    }

    private static T[] Sides<T>(Func<int, T> make) => new[] { make(-1), make(1) };

    private static string Letter(int side) => side < 0 ? "L" : "R";

    private static Vector3 Mirrored(Vector3 place, int side) => new Vector3(place.x * side, place.y, place.z);

    private void Link(Detail detail)
    {
        Linkage linkage = root.gameObject.AddComponent<Linkage>();
        string[] sides = { "L", "R" };
        linkage.SetTheirs(aircraft, detail,
            sides.Select(side => Find(root, $"aileron_{side}_visible")).ToArray(), sides.Select(side => Find(root, $"flap_{side}_visible")).ToArray(),
            sides.Select(side => Find(root, $"rudder_{side}_visible")).ToArray(), Find(root, "elevator_visible"),
            sides.Select(side => Mathf.Sign(Vector3.Dot(Find(root, $"rudder_{side}_visible").right, root.up))).ToArray());
        string[] turning = { "flapfore_", "flapaft_", "outfore_", "outaft_", "spoiler_", "rudder_", "rudderaft_" };
        linkage.SetSurfaces(sides.SelectMany(side => turning.Select(name => hinges[name + side])).ToArray(), turning.Select(name => kit.Model.Movers[name + "R"].Angle).ToArray(), hinges["elevator"],
            kit.Model.Movers["elevator"].Angle);
        linkage.SetBlowers(sides.SelectMany(side => Enumerable.Range(1, 4).SelectMany(i => new[] { hinges[$"blower_{side}{i}"], hinges[$"fan_{side}{i}"] })).ToArray(),
            Of(piece => piece.Holder.StartsWith("fan_", StringComparison.Ordinal)), Of(piece => piece.Holder.StartsWith("folded_", StringComparison.Ordinal)));
        linkage.SetDoors(sides.Select(side => hinges["door_" + side]).ToArray(), DoorGuns);
    }

    /// <summary>The lamps are the Bustard's own. The game lights them as it lights the CI-22's.</summary>
    private void MoveLamps()
    {
        FieldInfo list = Handling.Field(typeof(NavLights), "navLights");
        FieldInfo renderer = Handling.Field(list.FieldType.GetElementType(), "renderer");
        var lights = (Array)list.GetValue(aircraft.GetComponentInChildren<NavLights>(true));
        for (int i = 0; i < lights.Length; i++)
        {
            object light = lights.GetValue(i);
            string name = ((Renderer)renderer.GetValue(light)).name;
            // The landing light is only a beam, which moves below.
            if (name == "gearlight_F") continue;
            string tip = name switch { "navLight_L" => "wingtip_L", "navLight_R" => "wingtip_R", _ => throw new InvalidOperationException($"the CI-22 has a new lamp, {name}") };
            renderer.SetValue(light, Of(piece => piece.Sheet == Model.Sheet.Light && piece.Part == tip).Single());
            lights.SetValue(light, i);
        }
        foreach (int side in new[] { -1, 1 }) Find(root, $"navlight_{Letter(side)}_effects").position = At(8.52f * side, .61f, .22f);
        Transform beam = Find(root, "gearlight_F");
        beam.SetParent(hinges["leg_F"], true);
        beam.position = At(0f, -1.34f, 4.92f);
    }

    private void MoveEffects()
    {
        foreach (int side in new[] { -1, 1 })
        {
            Find(root, "wingtipvortex_" + Letter(side)).position = At(8.5f * side, .6f, -.4f);
            Find(root, "flareEjector_" + Letter(side)).position = At(1.12f * side, -.9f, -2.5f);
        }
        Find(root, "radarAlt").position = At(0f, -1.55f, 2.4f);
        // Outside the hull, so that the cameras don't look at its inside.
        Find(root, "targetCamForward").position = At(0f, -1.55f, 5.3f);
        Find(root, "landingCamPoint").position = At(0f, -1.6f, 1.6f);
        Find(root, "targetCamRear").position = At(0f, .5f, -9f);
    }
}
