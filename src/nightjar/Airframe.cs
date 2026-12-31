using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nightjar;

/// <summary>
/// Dresses a copy of the KR-67 as a Nightjar. The model comes in parts that are named after the KR-67's, and its wheels stand where
/// the KR-67 has its own. So all parts keep their physics, joints, lift and scripts, and get the Nightjar's shape, doors, lamps and
/// exhausts. The KR-67's own surfaces stay as empty objects, because the game's scripts hold on to them. Its landing gear stays.
/// </summary>
internal sealed class Airframe
{
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Inside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Outside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, GameObject[]> GroundEquipment = AccessTools.FieldRefAccess<Aircraft, GameObject[]>("groundEquipment");
    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");
    private static readonly AccessTools.FieldRef<UnitPart, Transform> CentreOfMass = AccessTools.FieldRefAccess<UnitPart, Transform>("centerOfMass");
    private static readonly AccessTools.FieldRef<LandingGear, Transform> GearHinge = AccessTools.FieldRefAccess<LandingGear, Transform>("gearHinge");
    private static readonly AccessTools.FieldRef<LandingGear, Vector3> FoldMotion = AccessTools.FieldRefAccess<LandingGear, Vector3>("hingeFoldMotion");
    private static readonly AccessTools.FieldRef<LandingGear, float>
        FoldDegrees = AccessTools.FieldRefAccess<LandingGear, float>("foldDegrees"), StrutRotation = AccessTools.FieldRefAccess<LandingGear, float>("strutRotation");

    /// <summary>How much further ahead the ladder stands beside a parked aircraft.</summary>
    private const float LadderAhead = 2.35f;

    /// <summary>The nose leg stands this much further ahead, and the main legs this much further out.</summary>
    private const float NoseGearAhead = 3.05f, MainGearOut = 1.07f;

    /// <summary>The legs hang below the hull, so their hinges rise into the wells while they fold (m).</summary>
    private const float NoseGearLift = .45f, MainGearLift = .22f;

    /// <summary>
    /// The main wheels fold backwards and turn flat. The KR-67's fold forwards. The leg's own middle is where a mirrored brace has to go round.
    /// </summary>
    private const float MainGearFold = 92f, MainGearTurn = 90f, MainGearZ = -1.27f;

    /// <summary>The middle of the right exhaust's opening, and its width and height compared with those of the KR-67's flame.</summary>
    private static readonly Vector3 Slot = new Vector3(2.02f, -.2f, -6.5f), SlotSize = new Vector3(1.2f, .68f, 1f);

    /// <summary>How far the KR-67's doors open, in degrees. They differ even within a pair.</summary>
    private static readonly Dictionary<string, float> DoorTravel = new Dictionary<string, float>(StringComparer.Ordinal)
    {
        ["weaponDoor_FL_hinge2"] = 100f, ["weaponDoor_FR_hinge2"] = 100f, ["weaponDoor_RL_hinge2"] = 100f, ["weaponDoor_RR_hinge2"] = 100f,
        ["sideBayDoor_L_hinge2"] = 50f, ["sideBayDoor_R_hinge2"] = 50f, ["sideBayDoor_LL_hinge2"] = 80f, ["sideBayDoor_RR_hinge2"] = 80f,
        ["gearDoor_FRL_hinge2"] = 90f, ["gearDoor_FRR_hinge2"] = 90f, ["gearDoor_L_hinge2"] = 100f, ["gearDoor_R_hinge2"] = 100f,
        ["gearDoor_LL_hinge2"] = 60f, ["gearDoor_RR_hinge2"] = 60f
    };

    /// <summary>What is behind a door, once for each bay and each well. The wing is thin, so parts of a folded leg would stick out of it.</summary>
    private static readonly Dictionary<string, string> Loads = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["BayF0"] = "weaponBay_F", ["BayR0"] = "weaponBay_R", ["BayL0"] = "sideWeaponBay_L", ["BayS0"] = "sideWeaponBay_R",
        ["GearF0"] = "gearHinge_F", ["GearL0"] = "gearHinge_L", ["GearR0"] = "gearHinge_R"
    };

    /// <summary>How far the KR-67's front gear door, which carries the landing light, turns when it opens, in degrees.</summary>
    private const float LampDoorOpen = -86.57f;

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Kit kit;
    private readonly Dictionary<string, AeroPart> parts;
    private readonly Dictionary<string, Transform> hinges = new Dictionary<string, Transform>(StringComparer.Ordinal);
    private readonly List<(Model.Piece Piece, Mesh[] Meshes, MeshRenderer Renderer)> shown = new List<(Model.Piece, Mesh[], MeshRenderer)>();

    internal Airframe(Aircraft aircraft, Kit kit)
    {
        this.aircraft = aircraft;
        this.kit = kit;
        root = aircraft.transform;
        parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(part => part.transform == root ? "$" : part.name, StringComparer.Ordinal);
    }

    internal void Dress()
    {
        int layer = Part("fuselage_F").GetComponentInChildren<MeshRenderer>(true).gameObject.layer;
        Renderer[] kept = Strip();
        foreach (AeroPart part in parts.Values) KeepBalance(part);
        foreach (Model.Solid solid in kit.Model.Solids)
        {
            AeroPart part = Part(solid.Part);
            part.GetComponent<MeshCollider>().sharedMesh = Meshes.Make(solid, root, part.transform);
        }

        // The pilot sits where the flight deck was drawn around them.
        Vector3 seat = root.TransformPoint(FlightDeck.Eye) - ((Unit)aircraft).cockpitViewPoint.position;
        foreach (string name in new[] { "pilot", "canopyFrame_F", "cockpit_int", "tacScreen", "canopyHinge" }) Child(Part("cockpit").transform, name).position += seat;
        HideCrew();
        MoveGear();
        foreach (Model.Mover mover in kit.Model.Movers.Values) hinges.Add(mover.Name, Hinge(mover));
        foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces) shown.Add((piece, meshes, Show(piece, meshes[0], layer)));

        foreach (AeroPart part in parts.Values)
            if (Damage(part) != null) Damage(part).renderers = Of(piece => !piece.Light && Part(piece.Part) == part).ToList();
        // From the inside the closed nose would cover the view, so only what lies ahead of the windows stays.
        bool Front(Model.Piece piece) => piece.Part is "cockpit" or "nose" or "fuselage_F";
        Outside(aircraft) = Of(Front);
        Renderer[] ahead = kit.Pieces.Where(one => Front(one.Piece) && !one.Piece.Light).Select(one => (one.Piece, Shape: one.Piece.Shapes[0].Ahead(FlightDeck.NoseFrom)))
            .Where(one => one.Shape != null).Select(one => (Renderer)Show(one.Piece, Meshes.Make(one.Shape, "XF-72 nose ahead"), layer)).ToArray();
        Inside(aircraft) = FlightDeck.Fit(aircraft, Part("cockpit").transform, kit.Cabin).Concat(ahead).ToArray();
        // The game shows these when somebody looks out of the cockpit, and hides them again afterwards.
        foreach (Renderer renderer in Inside(aircraft)) renderer.enabled = false;
        Detail detail = root.gameObject.AddComponent<Detail>();
        detail.Set(shown.Select(piece => piece.Renderer.GetComponent<MeshFilter>()).ToArray(), shown.SelectMany(piece => piece.Meshes).ToArray());

        // The game shows less from afar, and nothing at all from very far. Ours are listed in both steps.
        Renderer[] all = Of(_ => true);
        LODGroup steps = Part("cockpit").GetComponent<LODGroup>();
        LOD[] levels = steps.GetLODs();
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = (i == 0 ? all.Concat(kept) : all).ToArray();
        steps.SetLODs(levels);

        Link(detail);
        MoveLamps();
        MoveExhausts();
        MoveEffects();
    }

    private Renderer[] Of(Func<Model.Piece, bool> wanted) => shown.Where(piece => wanted(piece.Piece)).Select(piece => (Renderer)piece.Renderer).ToArray();

    internal AeroPart Part(string name) => parts.TryGetValue(name, out AeroPart part) ? part : throw new InvalidOperationException($"the KR-67 has no part named {name}");

    /// <summary>The first object of this name below another one. Names can repeat in different parts.</summary>
    internal static Transform Find(Transform below, string name) => below.GetComponentsInChildren<Transform>(true).FirstOrDefault(thing => thing.name == name)
        ?? throw new InvalidOperationException($"the KR-67 has no {name} on its {below.name}");

    private static Transform Child(Transform parent, string name)
    {
        foreach (Transform child in parent)
            if (child.name == name) return child;
        throw new InvalidOperationException($"the KR-67's {parent.name} has no {name}");
    }

    /// <summary>
    /// Empties the KR-67's surfaces, and says which ones stay: the cockpit for the pilot's own view, the pilot and seat, the landing
    /// gear, and the ladder and chocks beside a parked aircraft.
    /// </summary>
    private Renderer[] Strip()
    {
        var kept = new HashSet<Renderer>(Inside(aircraft));
        foreach (string name in new[] { "pilot", "warningLights", "warningLights_terrain" }) kept.UnionWith(Find(Part("cockpit").transform, name).GetComponentsInChildren<Renderer>(true));
        foreach (LandingGear gear in aircraft.GetComponentsInChildren<LandingGear>(true)) kept.UnionWith(gear.GetComponentsInChildren<Renderer>(true));
        foreach (GameObject thing in GroundEquipment(aircraft)) kept.UnionWith(thing.GetComponentsInChildren<Renderer>(true));
        foreach (string name in new[] { "navlight_L", "navlight_R" }) kept.Add(Find(root, name).GetComponent<Renderer>());
        int emptied = 0;
        foreach (MeshRenderer renderer in aircraft.GetComponentsInChildren<MeshRenderer>(true))
        {
            // The exhausts' flames get their own place later.
            if (kept.Contains(renderer) || renderer.name.StartsWith("thrustTransform", StringComparison.Ordinal) || renderer.name.StartsWith("afterburner_glow", StringComparison.Ordinal)) continue;
            renderer.enabled = false;
            if (renderer.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = null;
            emptied++;
        }
        if (emptied < 60) throw new InvalidOperationException($"only {emptied} of the KR-67's surfaces were found");
        return kept.Where(renderer => renderer is MeshRenderer or SkinnedMeshRenderer && !GroundEquipment(aircraft).Any(thing => renderer.transform.IsChildOf(thing.transform))).ToArray();
    }

    /// <summary>
    /// The hull is closed and too thin for the KR-67's pilot and seat, whose feet would hang 0.4 m below the belly. Nobody can see them
    /// from outside, so the pilot loses their shape. The seat and the KR-67's cockpit go too, because the Nightjar has its own. Whoever
    /// ejects is a separate figure of the game's with a seat of its own.
    /// </summary>
    private void HideCrew()
    {
        Transform pilot = Child(Part("cockpit").transform, "pilot");
        // The game switches this one on and off with the view, so it is emptied instead of switched off.
        foreach (SkinnedMeshRenderer figure in pilot.GetComponentsInChildren<SkinnedMeshRenderer>(true)) figure.sharedMesh = null;
        foreach (Renderer renderer in Inside(aircraft).Concat(pilot.GetComponentsInChildren<MeshRenderer>(true)))
        {
            renderer.enabled = false;
            if (renderer.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = null;
        }
    }

    /// <summary>
    /// The game balances a part in the middle of its closed shape. The Nightjar's shapes are others, so each part gets a mark where the
    /// KR-67's balances. Then the aircraft flies and stands on its wheels like the KR-67. After Boscali Summer's AirframeHitboxes.
    /// </summary>
    private void KeepBalance(AeroPart part)
    {
        if (CentreOfMass(part) != null) return;
        // Nothing under the switched-off template has a physical shape, so copies are weighed.
        var scales = new GameObject("XF72_scales");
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
            Transform mark = new GameObject("XF72_balance").transform;
            mark.SetParent(part.transform, false);
            mark.position = middle;
            CentreOfMass(part) = mark;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(scales);
        }
    }

    /// <summary>The KR-67's landing gear, moved to the Nightjar's wells and folded so that it fits into them.</summary>
    private void MoveGear()
    {
        LandingGear nose = Find(root, "gear_F_sprung").GetComponent<LandingGear>();
        Vector3 ahead = root.TransformVector(new Vector3(0f, 0f, NoseGearAhead));
        GearHinge(nose).position += ahead;
        Find(root, "gear_F_armTarget").position += ahead;
        FoldMotion(nose) = Up(GearHinge(nose), NoseGearLift);

        foreach ((string side, float sign) in new[] { ("L", -1f), ("R", 1f) })
        {
            LandingGear gear = Find(root, $"gear_{side}_sprung").GetComponent<LandingGear>();
            Transform hinge = GearHinge(gear), target = Find(root, $"gear_{side}_armTarget"), arm = Find(hinge, $"gear_{side}_arm");
            Vector3 outwards = root.TransformVector(new Vector3(MainGearOut * sign, 0f, 0f));
            hinge.parent.position += outwards;
            target.position = Mirrored(target.position) + outwards;
            arm.position = Mirrored(arm.position);
            FoldDegrees(gear) = MainGearFold;
            StrutRotation(gear) = MainGearTurn * sign;
            FoldMotion(gear) = Up(hinge, MainGearLift);
        }

        Vector3 Up(Transform hinge, float lift) => hinge.parent.InverseTransformVector(root.TransformVector(new Vector3(0f, lift, 0f)));

        // The brace leaves the leg on the side that it folds to.
        Vector3 Mirrored(Vector3 place)
        {
            Vector3 at = root.InverseTransformPoint(place);
            at.z = 2f * MainGearZ - at.z;
            return root.TransformPoint(at);
        }
    }

    /// <summary>A hinge that rests at no angle, below an object that lies along its line. Doors turn about its z, surfaces about its x.</summary>
    private Transform Hinge(Model.Mover mover)
    {
        var line = new Vector3(mover.Line[0], mover.Line[1], mover.Line[2]);
        Transform holder = new GameObject("XF72_" + mover.Name).transform, hinge = new GameObject("hinge").transform;
        holder.SetParent(Part(mover.Part).transform, false);
        holder.SetPositionAndRotation(root.TransformPoint(new Vector3(mover.At[0], mover.At[1], mover.At[2])),
            root.rotation * Quaternion.FromToRotation(mover.Source.Length > 0 ? Vector3.forward : Vector3.right, line));
        hinge.SetParent(holder, false);
        return hinge;
    }

    /// <summary>Puts a piece where the model has it and lets it move with its holder from there.</summary>
    private MeshRenderer Show(Model.Piece piece, Mesh mesh, int layer)
    {
        var thing = new GameObject($"XF72_{piece.Part}_{piece.Holder}") { layer = layer };
        thing.transform.SetParent(root, false);
        thing.transform.SetParent(hinges.TryGetValue(piece.Holder, out Transform hinge) ? hinge : Part(piece.Part).transform, true);
        thing.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = piece.Light ? kit.Unlit : kit.Skin;
        if (piece.Light) renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    private void Link(Detail detail)
    {
        Linkage linkage = root.gameObject.AddComponent<Linkage>();
        Model.Mover[] doors = kit.Model.Movers.Values.Where(mover => mover.Source.Length > 0).ToArray();
        linkage.SetDoors(doors.Select(door => hinges[door.Name]).ToArray(), doors.Select(door => Find(root, door.Source)).ToArray(),
            doors.Select(door => DoorTravel[door.Source]).ToArray(), doors.Select(door => door.Angle).ToArray(),
            doors.Select(door => Loads.TryGetValue(door.Name, out string load) ? Find(root, load) : null).ToArray());

        var theirs = new Transform[2 * Linkage.Hinges];
        var ours = new Transform[2 * Linkage.Surfaces];
        var most = new float[ours.Length];
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "L" : "R";
            int from = i * Linkage.Hinges;
            theirs[from + Linkage.Aileron] = Find(root, "aileron_hinge_" + side);
            theirs[from + Linkage.Flap] = Find(root, $"flap_hinge_{side}1");
            theirs[from + Linkage.FlapDown] = Find(root, $"flap_hinge_{side}2");
            theirs[from + Linkage.FlapUpper] = Find(root, "flap_hinge_upper_" + side);
            theirs[from + Linkage.Tail] = Find(root, "elevatorHinge_" + side);
            foreach ((int at, string name) in new[] { (Linkage.Inner, "inner_"), (Linkage.Outer, "outer_"), (Linkage.Fin, "fin_") })
            {
                ours[i * Linkage.Surfaces + at] = hinges[name + side];
                most[i * Linkage.Surfaces + at] = kit.Model.Movers[name + side].Angle;
            }
        }
        linkage.SetSurfaces(detail, theirs, ours, most);
    }

    /// <summary>The wingtip lamps and the landing light move over, and the strips for formation flying are the Nightjar's own.</summary>
    private void MoveLamps()
    {
        foreach (string side in new[] { "L", "R" })
        {
            // The lamp's glass is drawn 0.74 m out from its object and 0.66 m ahead.
            Find(root, "navlight_" + side).position = root.TransformPoint(5.11f * (side == "L" ? -1f : 1f), .04f, -4.16f);
        }
        Transform lamp = Find(root, "gearLight_F"), leg = Find(root, "gear_F_sprung");
        lamp.SetParent(leg, true);
        lamp.position = leg.position + root.TransformVector(new Vector3(.1f, .24f, .68f));
        // The KR-67's lamp hangs on a door and looks down until that door opens. On the leg it would shine onto the leg, so it is turned
        // as the open door turns it, about the light itself, which stays where it is.
        Transform beam = Find(lamp, "gearLight_F_effects");
        Vector3 at = beam.position;
        lamp.localRotation = Quaternion.Euler(LampDoorOpen, 0f, 0f);
        lamp.position += at - beam.position;

        FieldInfo list = Field(typeof(NavLights), "navLights");
        Type kind = list.FieldType.GetElementType();
        FieldInfo renderer = Field(kind, "renderer"), part = Field(kind, "part");
        foreach (NavLights lights in aircraft.GetComponentsInChildren<NavLights>(true))
        {
            var all = (Array)list.GetValue(lights);
            for (int i = 0; i < all.Length; i++)
            {
                object light = all.GetValue(i);
                var old = (Renderer)renderer.GetValue(light);
                if (old == null || !old.name.StartsWith("slimelight_", StringComparison.Ordinal)) continue;
                // slimelight_FL: front or rear, left or right.
                string side = old.name.Substring(old.name.Length - 1), wearer = old.name[old.name.Length - 2] == 'F' ? "cockpit" : "elevator_" + side;
                renderer.SetValue(light, Of(piece => piece.Light && piece.Part == wearer && piece.Holder.EndsWith("_" + side, StringComparison.Ordinal)).Single());
                part.SetValue(light, Part(wearer));
                all.SetValue(light, i);
            }
        }
    }

    /// <summary>
    /// The flames fill the openings of the exhausts and leave them in the same shape. The engines push from where they did, so that the aircraft balances the same.
    /// </summary>
    private void MoveExhausts()
    {
        FieldInfo list = Field(typeof(JetNozzle), "afterburners");
        FieldInfo flame = Field(list.FieldType.GetElementType(), "flameRenderer");
        Mesh fire = Meshes.Make(FireShape.Make(), "XF-72 fire");
        foreach (string side in new[] { "L", "R" })
        {
            Vector3 Place(float up, float back) => root.TransformPoint(Slot.x * (side == "L" ? -1f : 1f), Slot.y + up, Slot.z - back);
            Transform nozzle = Part("nozzle_" + side).transform;
            MeshRenderer old = Find(nozzle, "thrustTransform_" + side).GetComponent<MeshRenderer>();
            // The game sets the flame's own scale every frame, so its size is that of the object above it.
            Transform size = new GameObject("XF72_flame").transform;
            size.SetParent(nozzle, false);
            size.SetPositionAndRotation(Place(0f, 0f), old.transform.rotation);
            size.localScale = SlotSize;
            var burning = new GameObject("flame") { layer = old.gameObject.layer };
            burning.transform.SetParent(size, false);
            burning.AddComponent<MeshFilter>().sharedMesh = old.GetComponent<MeshFilter>().sharedMesh;
            MeshRenderer renderer = burning.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = old.sharedMaterials;
            renderer.shadowCastingMode = old.shadowCastingMode;
            renderer.enabled = false;
            old.enabled = false;
            old.GetComponent<MeshFilter>().sharedMesh = null;

            var burners = (Array)list.GetValue(nozzle.GetComponent<JetNozzle>());
            for (int i = 0; i < burners.Length; i++)
            {
                object burner = burners.GetValue(i);
                flame.SetValue(burner, renderer);
                burners.SetValue(burner, i);
            }
            var scram = new GameObject("XF72_scramflame") { layer = old.gameObject.layer };
            scram.transform.SetParent(nozzle, false);
            scram.transform.SetPositionAndRotation(Place(0f, 0f), root.rotation);
            scram.AddComponent<MeshFilter>();
            MeshRenderer light = scram.AddComponent<MeshRenderer>();
            light.sharedMaterial = kit.Flame;
            light.shadowCastingMode = ShadowCastingMode.Off;
            light.receiveShadows = false;
            light.enabled = false;
            scram.AddComponent<ScramFlame>().Set(root.GetComponent<HighSpeed>(), Part("nozzle_" + side), light, renderer);

            Transform glow = Find(nozzle, "afterburner_glow_" + side);
            glow.SetPositionAndRotation(root.TransformPoint(Slot.x * (side == "L" ? -1f : 1f), 0f, 0f), root.rotation);
            glow.localScale = Vector3.one;
            glow.GetComponent<MeshFilter>().sharedMesh = fire;
            Find(nozzle, "heat_haze_" + side).position = Place(.05f, 1.95f);
        }
    }

    private void MoveEffects()
    {
        foreach (string side in new[] { "L", "R" })
        {
            float sign = side == "L" ? -1f : 1f;
            Find(root, "wingtipvortex_" + side).position = root.TransformPoint(5.87f * sign, .1f, -3.78f);
            Find(root, "wingVapor_" + side).position = root.TransformPoint(3.2f * sign, .4f, -.4f);
            Find(root, "flareEjector_" + side).position = root.TransformPoint(1.39f * sign, .68f, -1.24f);
        }
        // Below the nose, so that the targeting camera doesn't look at the inside of the hull.
        Find(root, "targetCamForward").position = root.TransformPoint(0f, -.12f, 11f);
        Find(root, "ladder").position += root.TransformVector(new Vector3(0f, 0f, LadderAhead));
    }

    private static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
