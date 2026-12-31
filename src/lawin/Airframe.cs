using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MaximumYield.Shared.Deck;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lawin;

/// <summary>
/// Dresses a copy of the T/A-30 as a Lawin. The model comes in parts that are named after the T/A-30's. So all parts keep their scripts
/// and joints, go to where the Lawin has them, and get its shape, doors, lamps and landing gear. The T/A-30's two tail fins become the
/// left and right half of one. Its own surfaces stay as empty objects, because the game's scripts hold on to them.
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

    /// <summary>From the T/A-30's front and rear seat to the ones here.</summary>
    private static readonly Vector3 FrontShift = new Vector3(0f, -.08f, .55f), RearShift = new Vector3(0f, -.13f, .86f);
    /// <summary>The top row of the author's caption lights, and how much the T/A-30's warning strips shrink to fit on it.</summary>
    private static readonly Vector3 WarningsAt = new Vector3(0f, .4855f, 5.147f), WarningsSize = new Vector3(.18f, .6f, 1f);
    /// <summary>Where weapons hang, on the right side, and where the gun fires.</summary>
    private static readonly Vector3 InnerPlace = new Vector3(1.95f, .05f, .05f), OuterPlace = new Vector3(3.15f, -.01f, -.6f), TipPlace = new Vector3(4.36f, .1f, -.7f), GunPlace = new Vector3(0f, -.77f, 3.2f);
    /// <summary>The end of each half of the engine, where the game pushes.</summary>
    private static readonly Vector3 NozzleEnd = new Vector3(.15f, 0f, -5.5f);
    /// <summary>The T/A-30's hinges, and what moves with them here. In the order that <see cref="Linkage"/> has them.</summary>
    private static readonly (string Theirs, string Ours)[] Surfaces = { ("flap_", "flap_"), ("aileron_", "aileron_"), ("elevator_", "tail_"), ("rudder_", "rudder_") };

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Kit kit;
    private readonly Dictionary<string, AeroPart> parts;
    private readonly Dictionary<string, Transform> hinges = new Dictionary<string, Transform>(StringComparer.Ordinal);
    private readonly List<(Model.Piece Piece, Mesh[] Meshes, MeshRenderer Renderer)> shown = new List<(Model.Piece, Mesh[], MeshRenderer)>();
    /// <summary>Where every object of the T/A-30 is before anything moves, seen from the aircraft.</summary>
    private readonly Dictionary<Transform, Vector3> before;

    internal Transform Gun { get; private set; }
    /// <summary>Left before right.</summary>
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
    }

    /// <summary>A place of the model in the world. The model is measured from the aircraft's own middle.</summary>
    private Vector3 At(Vector3 place) => root.TransformPoint(place);

    private Vector3 At(float x, float y, float z) => At(new Vector3(x, y, z));

    private Vector3 At(Model.Mover mover) => At(mover.At[0], mover.At[1], mover.At[2]);

    internal void Dress()
    {
        int layer = Find(root, "fuselage_lod1").gameObject.layer;
        Renderer[] kept = Strip();
        Balance();
        foreach (Model.Solid solid in kit.Model.Solids)
        {
            AeroPart part = Part(solid.Part);
            part.GetComponent<MeshCollider>().sharedMesh = Meshes.Make(solid, root, part.transform);
        }
        MoveCrew();
        MakeHinges();
        foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces) shown.Add((piece, meshes, Show(piece, meshes[0], layer)));
        // The legs are down on the template, so their doors stand open.
        foreach (Model.Mover door in kit.Model.Movers.Values.Where(mover => IsDoor(mover.Name))) hinges[door.Name].localRotation = Quaternion.AngleAxis(door.Angle, Vector3.forward);
        foreach (AeroPart part in parts.Values)
            if (Damage(part) != null) Damage(part).renderers = Of(piece => piece.Sheet == Model.Sheet.Skin && Part(piece.Part) == part).ToList();
        // The canopy as the crew sees it opens with the one that others see.
        foreach (Renderer lid in Inside(aircraft).Where(renderer => renderer.name is "own_cockpit_lid" or "own_cockpit_lid paint")) lid.transform.SetParent(hinges["canopy"], true);
        // The crew sees the author's cockpit at its full width, which these would cut into.
        Outside(aircraft) = Of(piece => piece.Part is "nose" or "cockpit_F" or "cockpit_R");

        Detail detail = root.gameObject.AddComponent<Detail>();
        detail.Set(shown.Select(piece => piece.Renderer.GetComponent<MeshFilter>()).ToArray(), shown.SelectMany(piece => piece.Meshes).ToArray());
        MakeStations();
        // The game shows less from afar, and nothing at all from very far. Ours are listed in all steps.
        Renderer[] all = Of(_ => true);
        LODGroup steps = Part("cockpit_F").GetComponent<LODGroup>();
        LOD[] levels = steps.GetLODs();
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = (i == 0 ? all.Concat(kept) : all).ToArray();
        steps.SetLODs(levels);
        steps.size = 15.5f;
        steps.localReferencePoint = steps.transform.InverseTransformPoint(At(0f, 0f, 1.4f));
        Link(detail);
        MoveLamps();
        MoveEffects();
    }

    private Renderer[] Of(Func<Model.Piece, bool> wanted) => shown.Where(piece => wanted(piece.Piece)).Select(piece => (Renderer)piece.Renderer).ToArray();

    internal AeroPart Part(string name) => parts.TryGetValue(name, out AeroPart part) ? part : throw new InvalidOperationException($"the T/A-30 has no part named {name}");

    /// <summary>The first object of this name below another one. Names can repeat in different parts.</summary>
    internal static Transform Find(Transform below, string name) => below.GetComponentsInChildren<Transform>(true).FirstOrDefault(thing => thing.name == name)
        ?? throw new InvalidOperationException($"the T/A-30 has no {name} on its {below.name}");

    private static Transform Child(Transform parent, string name)
    {
        foreach (Transform child in parent)
            if (child.name == name) return child;
        throw new InvalidOperationException($"the T/A-30's {parent.name} has no {name}");
    }

    /// <summary>
    /// Empties the T/A-30's surfaces, and says which ones stay: the cockpit for the crew's own view, the crew and their seats, and the
    /// ladder and chocks beside a parked aircraft.
    /// </summary>
    private Renderer[] Strip()
    {
        var kept = new HashSet<Renderer>(Inside(aircraft));
        foreach (Transform thing in new[] { Child(Part("cockpit_F").transform, "pilot"), Child(Part("cockpit_R").transform, "WSO"), Find(root, "warningLights"), Find(root, "warningLightsTerrain") })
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
        if (emptied < 50) throw new InvalidOperationException($"only {emptied} of the T/A-30's surfaces were found");
        // The T/A-30's canopies would stick out of the lower one.
        foreach (string canopy in new[] { "canopyHinge_Fa", "canopyHinge_Ra" })
            foreach (MeshCollider shape in Find(root, canopy).GetComponentsInChildren<MeshCollider>(true)) shape.sharedMesh = null;
        return kept.Where(renderer => renderer is MeshRenderer or SkinnedMeshRenderer && !GroundEquipment(aircraft).Any(thing => renderer.transform.IsChildOf(thing.transform))).ToArray();
    }

    /// <summary>
    /// Puts every part where it weighs, and its lift where the Lawin's lifts. The game balances a part in the middle of its closed shape
    /// unless it has a mark, so each one gets a mark. Everything else is put in its place later.
    /// </summary>
    private void Balance()
    {
        // What carries another part comes first, because it takes the other one along.
        foreach (KeyValuePair<string, AeroPart> each in parts.OrderBy(each => Depth(each.Value.transform)))
        {
            AeroPart part = each.Value;
            string kind = PartRules.Bare(each.Key);
            PartRules.Entry rule = PartRules.Parts[kind];
            float side = PartRules.Side(each.Key) < 0 ? -1f : 1f;
            Vector3 weighs = new Vector3(rule.X * side, rule.Y, rule.Z), lifts = At(rule.LiftX * side, rule.LiftY, rule.LiftZ);
            if (part.transform != root) part.transform.position = At(kind == "nozzle" ? Mirrored(NozzleEnd, (int)side) : weighs);
            CentreOfMass(part) = Mark("balance", part.transform, weighs, Quaternion.identity);
            Transform hinge = PutHinge(each.Key, part.transform), normal = LiftNormal(part);
            // The game takes the direction of a fin's lift from this object, whose y then points to the side.
            if (kind is "vstab2" or "rudder") normal.rotation = root.rotation * Quaternion.LookRotation(Vector3.forward, side * Vector3.left);
            if (normal != null && normal != part.transform && normal != hinge)
            {
                normal.position = lifts;
                LiftCentre(part) = Vector3.zero;
            }
            else
            {
                LiftCentre(part) = (normal != null ? normal : part.transform).InverseTransformPoint(lifts);
            }
        }
    }

    /// <summary>
    /// The game turns a surface by turning an object of the T/A-30, about its x. It goes to the Lawin's hinge. Only the rudder's also has to
    /// lean another way: along the hinge of the one fin.
    /// </summary>
    /// <returns>The object, or null for a part that doesn't turn.</returns>
    private Transform PutHinge(string part, Transform below)
    {
        (string _, string ours) = Surfaces.FirstOrDefault(surface => part.StartsWith(surface.Theirs, StringComparison.Ordinal));
        if (ours == null) return null;
        Model.Mover mover = kit.Model.Movers[ours + part.Substring(part.Length - 1)];
        Transform hinge = Find(below, part + "_visible");
        hinge.position = At(mover);
        if (ours == "rudder_")
        {
            Vector3 along = new Vector3(mover.Line[0], mover.Line[1], mover.Line[2]).normalized;
            hinge.rotation = root.rotation * Quaternion.LookRotation(Vector3.Cross(along, Vector3.left), Vector3.left);
        }
        return hinge;
    }

    private static int Depth(Transform thing) => thing.parent == null ? 0 : 1 + Depth(thing.parent);

    /// <summary>Both seats go to where the Lawin has them, and its own cockpit takes the place of the T/A-30's.</summary>
    private void MoveCrew()
    {
        Transform front = Part("cockpit_F").transform, rear = Part("cockpit_R").transform;
        foreach (string name in new[] { "pilot", "cockpit_F", "canopyframe_FF", "canopyHinge_Fa", "targetscreen", "joystick", "throttle" }) Move(Child(front, name), FrontShift);
        foreach (string name in new[] { "WSO", "canopyHinge_Ra" }) Move(Child(rear, name), RearShift);
        // The front headrest would stand 10 cm out of the low canopy.
        Child(Child(front, "pilot"), "EjectionSeat").localScale = new Vector3(1f, .87f, 1f);
        DeckFitter.Fit(aircraft, front, kit.Cockpit);
        DeckFitter.MoveWarnings(root, front, Find(front, "warningLights"), Find(front, "warningLightsTerrain"), WarningsAt, WarningsSize);
        Move(Find(root, "ladder"), new Vector3(.45f, 0f, FrontShift.z));

        void Move(Transform thing, Vector3 by) => thing.position = root.TransformPoint(before[thing] + by);
    }

    private void MakeHinges()
    {
        // Gear doors have to be there before the legs, which open them.
        foreach (Model.Mover mover in kit.Model.Movers.Values.Where(mover => !IsLeg(mover.Name))) hinges.Add(mover.Name, Hinge(mover));
        var gear = new Undercarriage(root, kit.Model);
        foreach ((string end, string doors) in new[] { ("F", "gearF_L gearF_R"), ("L", "bay_L"), ("R", "bay_R") })
            gear.Fit(Find(root, $"gear_{end}_sprung").GetComponent<LandingGear>(), end, doors.Split(' ').Select(each => (hinges[each], kit.Model.Movers[each].Angle)));
        foreach (KeyValuePair<string, Transform> leg in gear.Holders) hinges.Add(leg.Key, leg.Value);
    }

    private static bool IsLeg(string mover) => mover.StartsWith("leg_", StringComparison.Ordinal) || mover.StartsWith("foot_", StringComparison.Ordinal) || mover.StartsWith("wheel_", StringComparison.Ordinal);

    private static bool IsDoor(string mover) => mover.StartsWith("gearF_", StringComparison.Ordinal) || mover.StartsWith("bay_", StringComparison.Ordinal);

    /// <summary>
    /// A hinge below an object that lies along its line. Everything turns about the axis that its line is nearest to: surfaces and the
    /// canopy about x, the rudder about y, doors about z. It rests at no angle.
    /// </summary>
    private Transform Hinge(Model.Mover mover)
    {
        var line = new Vector3(mover.Line[0], mover.Line[1], mover.Line[2]);
        Vector3 axis = Mathf.Abs(line.z) > .8f ? Vector3.forward : Mathf.Abs(line.y) > .8f ? Vector3.up : Vector3.right;
        Transform holder = new GameObject("FS9B_" + mover.Name).transform, hinge = new GameObject("hinge").transform;
        holder.SetParent(mover.Parent.Length > 0 ? hinges[mover.Parent] : Part(mover.Part).transform, false);
        holder.SetPositionAndRotation(At(mover), root.rotation * Quaternion.FromToRotation(axis, line));
        hinge.SetParent(holder, false);
        return hinge;
    }

    /// <summary>Puts a piece where the model has it and lets it move with its holder from there.</summary>
    private MeshRenderer Show(Model.Piece piece, Mesh mesh, int layer)
    {
        var thing = new GameObject($"FS9B_{piece.Part}_{piece.Holder}") { layer = layer };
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
        Transform mark = new GameObject("FS9B_" + name).transform;
        mark.SetParent(parent, false);
        mark.SetPositionAndRotation(At(place), root.rotation * turned);
        return mark;
    }

    private void MakeStations()
    {
        Gun = Mark("gun", root, GunPlace, Quaternion.identity);
        InnerPoints = Pylons("inner", "wing1_", InnerPlace);
        OuterPoints = Pylons("outer", "wing2_", OuterPlace);
        TipPoints = Pylons("tip", "wingtip_", TipPlace);

        Transform[] Pylons(string name, string part, Vector3 place) => new[] { -1, 1 }.Select(side => Mark(name, Part(part + Letter(side)).transform, Mirrored(place, side), Quaternion.identity)).ToArray();
    }

    private static string Letter(int side) => side < 0 ? "L" : "R";

    private static Vector3 Mirrored(Vector3 place, int side) => new Vector3(place.x * side, place.y, place.z);

    private void Link(Detail detail)
    {
        Linkage linkage = root.gameObject.AddComponent<Linkage>();
        (string Theirs, string Ours)[] all = new[] { "L", "R" }.SelectMany(side => Surfaces.Select(surface => (surface.Theirs + side, surface.Ours + side))).ToArray();
        linkage.SetSurfaces(detail, Find(root, "airbrake"), all.Select(surface => Find(root, surface.Theirs + "_visible")).ToArray(), all.Select(surface => hinges[surface.Ours]).ToArray(),
            all.Select(surface => kit.Model.Movers[surface.Ours].Angle).ToArray());
        linkage.SetCanopy(Part("cockpit_F").transform, Find(root, "canopyHinge_Fb"), Find(root, "canopyframe_F"), hinges["canopy"], kit.Model.Movers["canopy"].Angle, hinges["canopy"].GetComponentsInChildren<Renderer>(true));
        // The folded legs reach through the thin skin. What is behind a shut door isn't drawn.
        linkage.SetDoors(new[] { hinges["gearF_L"], hinges["bay_L"], hinges["bay_R"] }, new[] { hinges["leg_F"], hinges["leg_L"], hinges["leg_R"] });
    }

    /// <summary>All lamps and strips for formation flying are the Lawin's own. The game lights them as it lights the T/A-30's.</summary>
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
            string place = name switch
            {
                "navlight_L" => "wingtip_L", "navlight_R" => "wingtip_R", "slimelights_tail_L" => "vstab2_L", "slimelights_tail_R" => "vstab2_R", "slimelights_cockpit" => "cockpit_F",
                _ => throw new InvalidOperationException($"the T/A-30 has a new lamp, {name}")
            };
            renderer.SetValue(light, Of(piece => piece.Sheet == Model.Sheet.Light && piece.Part == place).Single());
            lights.SetValue(light, i);
        }
        foreach (int side in new[] { -1, 1 }) Find(root, "navlight_effects_" + Letter(side)).position = At(4.42f * side, .166f, .05f);
        Transform beam = Find(root, "gearlight_F");
        beam.SetParent(hinges["leg_F"], true);
        beam.position = At(0f, -.86f, 5.92f);
    }

    private void MoveEffects()
    {
        foreach (int side in new[] { -1, 1 })
        {
            string letter = Letter(side);
            Find(root, "wingtipvortex_" + letter).position = At(4.35f * side, .17f, -1.5f);
            // The T/A-30 has the left one on the right.
            Find(root, "wingVapor_" + letter).position = At(-1.3f * side, .55f, 1.1f);
            Find(root, "flareEjector_" + letter).position = At(.36f * side, .62f, -2.9f);
            Transform end = Find(root, "nozzletransform_" + letter);
            end.position = At(.15f * side, 0f, -5.9f);
            Find(end, "HeatBlur_" + letter).position = At(.15f * side, 0f, -6.2f);
        }
        // Outside the hull, so that the cameras don't look at its inside.
        Find(root, "targetCamForward").position = At(0f, -.72f, 7.2f);
        Find(root, "landingCamPoint").position = At(0f, -1.05f, 1f);
        Find(root, "targetCamRear").position = At(0f, .9f, -6.4f);
    }
}
