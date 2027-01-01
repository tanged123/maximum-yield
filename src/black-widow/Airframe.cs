using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MaximumYield.Shared.Deck;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackWidow;

/// <summary>
/// Dresses a copy of the KR-67 as a YF-23. The two have almost the same layout: every part of the KR-67 has its counterpart in
/// the same place. So all parts keep their physics, joints, lift and scripts, and get the YF-23's shape, hinge lines, wheels,
/// lamps and exhausts. The KR-67's own surfaces stay as empty objects, because the game's scripts hold on to them.
/// </summary>
internal sealed class Airframe
{
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Inside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> Outside = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");
    private static readonly AccessTools.FieldRef<Aircraft, GameObject[]> GroundEquipment = AccessTools.FieldRefAccess<Aircraft, GameObject[]>("groundEquipment");
    private static readonly AccessTools.FieldRef<Canopy, Renderer[]> Glass = AccessTools.FieldRefAccess<Canopy, Renderer[]>("glassRenderers");
    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");
    private static readonly AccessTools.FieldRef<AeroPart, Transform> LiftNormal = AccessTools.FieldRefAccess<AeroPart, Transform>("liftNormal");
    private static readonly AccessTools.FieldRef<LandingGear, Transform> CastPoint = AccessTools.FieldRefAccess<LandingGear, Transform>("castPoint");
    private static readonly AccessTools.FieldRef<LandingGear, float>
        WheelRadius = AccessTools.FieldRefAccess<LandingGear, float>("wheelRadius"), Travel = AccessTools.FieldRefAccess<LandingGear, float>("suspensionTravel"),
        Spring = AccessTools.FieldRefAccess<LandingGear, float>("springRate"), Damping = AccessTools.FieldRefAccess<LandingGear, float>("dampingRate");

    private static readonly string[] Legs = { "gear_F_sprung", "gear_L_sprung", "gear_R_sprung" };

    /// <summary>How large the wheels are: the nose wheel and the two main wheels.</summary>
    private static readonly float[] Radii = { 0.25f, 0.35f, 0.35f };

    /// <summary>The author made no throttle, so the KR-67's stands on the left console, this far from its place there.</summary>
    private static readonly Vector3 ThrottleShift = new Vector3(-0.045f, -0.245f, 0.04f);

    private static readonly Vector3 WarningsAt = new Vector3(0f, 0.943f, 6.885f), WarningsSize = new Vector3(0.24f, 0.6f, 1f);

    /// <summary>How far the KR-67's front gear door, which carries the landing light, turns when it opens, in degrees.</summary>
    private const float LampDoorOpen = -86.57f;

    private readonly Aircraft aircraft;
    private readonly Transform root;
    private readonly Kit kit;
    private readonly Dictionary<string, AeroPart> parts;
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
        Renderer[] inside = MoveCockpit();
        TurnHinges();
        MoveGear();
        foreach ((Model.Piece piece, Mesh[] meshes) in kit.Pieces) shown.Add((piece, meshes, Show(piece, meshes[0], Holder(piece), layer)));

        Renderer[] skins = Of(piece => piece.Sheet == "skin");
        foreach (AeroPart part in parts.Values)
            if (Damage(part) != null) Damage(part).renderers = skins.Where(skin => skin.GetComponentInParent<AeroPart>(true) == part).ToList();
        root.gameObject.AddComponent<Livery>().Set(skins);
        Outside(aircraft) = Of(piece => piece.Holder is "inside" or "windscreen" or "canopy");
        foreach (Canopy canopy in aircraft.GetComponentsInChildren<Canopy>(true)) Glass(canopy) = Glass(canopy).Concat(Of(piece => piece.Sheet == "canopy")).Concat(inside.Where(renderer => renderer.sharedMaterial.name.StartsWith("Multirole1_glass_int", StringComparison.Ordinal))).ToArray();
        root.gameObject.AddComponent<GearView>().Set(aircraft, Legs.Select(name => Find(root, name).GetComponent<LandingGear>()).ToArray(),
            shown.Where(piece => piece.Piece.Holder.StartsWith("gear:", StringComparison.Ordinal)).Select(piece => (piece.Piece.Holder.Substring(5), LegOf(piece.Piece), piece.Renderer.transform)).ToArray());
        root.gameObject.AddComponent<Detail>().Set(shown.Select(piece => piece.Renderer.GetComponent<MeshFilter>()).ToArray(), shown.SelectMany(piece => piece.Meshes).ToArray());

        // The game shows less from afar, and nothing at all from very far. Ours are listed in both steps.
        Renderer[] all = Of(_ => true);
        LODGroup steps = Part("cockpit").GetComponent<LODGroup>();
        LOD[] levels = steps.GetLODs();
        for (int i = 0; i < levels.Length; i++) levels[i].renderers = (i == 0 ? all.Concat(kept) : all).ToArray();
        steps.SetLODs(levels);

        MoveLamps();
        MoveExhausts();
        MoveEffects();
        foreach (Model.Solid solid in kit.Model.Solids)
        {
            AeroPart part = Part(solid.Part);
            part.GetComponent<MeshCollider>().sharedMesh = Meshes.Make(solid, root, part.transform);
        }
    }

    private Renderer[] Of(Func<Model.Piece, bool> wanted) => shown.Where(piece => wanted(piece.Piece)).Select(piece => (Renderer)piece.Renderer).ToArray();

    internal AeroPart Part(string name) => parts.TryGetValue(name, out AeroPart part) ? part : throw new InvalidOperationException($"the KR-67 has no part named {name}");

    /// <summary>The first object of this name below another one. Names can repeat in different parts.</summary>
    internal static Transform Find(Transform below, string name) => below.GetComponentsInChildren<Transform>(true).FirstOrDefault(thing => thing.name == name)
        ?? throw new InvalidOperationException($"the KR-67 has no {name} on its {below.name}");

    /// <summary>
    /// Empties the KR-67's surfaces, and says which ones stay: the cockpit for the pilot's own view, the pilot and seat, and the
    /// ladder and chocks beside a parked aircraft.
    /// </summary>
    private Renderer[] Strip()
    {
        var kept = new HashSet<Renderer>(Inside(aircraft));
        foreach (string name in new[] { "pilot", "warningLights", "warningLights_terrain" }) kept.UnionWith(Find(Part("cockpit").transform, name).GetComponentsInChildren<Renderer>(true));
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
        return kept.Where(renderer => renderer != null && !GroundEquipment(aircraft).Any(thing => renderer.transform.IsChildOf(thing.transform))).ToArray();
    }

    /// <summary>Seats the pilot in the YF-23's own cockpit, and returns what they see of it.</summary>
    private Renderer[] MoveCockpit()
    {
        Transform cockpit = Part("cockpit").transform, frame = Find(cockpit, "canopyFrame_R"), hinge = Find(cockpit, "canopyHinge");
        DeckFitter.Seat(aircraft, kit.Cockpit, new[] { "pilot", "canopyFrame_F", "cockpit_int", "tacScreen", "canopyHinge" }.Select(name => Child(cockpit, name)));
        Transform throttle = Find(cockpit, "throttle");
        throttle.position = root.TransformPoint(root.InverseTransformPoint(throttle.position) + ThrottleShift);
        Renderer[] inside = DeckFitter.Fit(aircraft, cockpit, kit.Cockpit, throttle.GetComponent<Renderer>());
        // On top of the radio panel.
        DeckFitter.MoveWarnings(root, cockpit, Find(cockpit, "warningLights"), Find(cockpit, "warningLights_terrain"), WarningsAt, WarningsSize);
        // The canopy opens about its back edge. The KR-67's slides instead, about a point far below.
        Vector3 place = frame.position;
        hinge.position = root.TransformPoint(0f, 0.80f, 4.95f);
        frame.position = place;
        foreach (Canopy canopy in aircraft.GetComponentsInChildren<Canopy>(true))
        {
            var hinges = (Array)Field(typeof(Canopy), "canopyHinges").GetValue(canopy);
            object first = hinges.GetValue(0);
            Field(first.GetType(), "hingeAngle").SetValue(first, -32f);
            hinges.SetValue(first, 0);
        }
        return inside;
    }

    private static Transform Child(Transform parent, string name)
    {
        foreach (Transform child in parent)
            if (child.name == name) return child;
        throw new InvalidOperationException($"the KR-67's {parent.name} has no {name}");
    }

    /// <summary>Lays the hinges of all moving surfaces along the YF-23's own lines. How far and which way they turn stays the game's.</summary>
    private void TurnHinges()
    {
        foreach (string side in new[] { "L", "R" })
        {
            foreach ((string part, string hinge) in new[] { ("elevator_", "elevatorHinge_"), ("aileron_", "aileron_hinge_") })
            {
                AeroPart surface = Part(part + side);
                Pose lift = PoseOf(LiftNormal(surface));
                KeepLift(surface, Lay(Find(surface.transform, hinge + side), kit.Model.Hinges[part + side]), lift);
            }
            // The flap turns in three steps, one below the other: as an aileron, as a flap, and split in two as an airbrake.
            Transform flap = Part("flap_" + side).transform;
            Transform second = Find(flap, "flap_hinge_" + side + "2");
            Pose before = PoseOf(second);
            Lay(Find(flap, "flap_hinge_" + side + "1"), kit.Model.Hinges["flap_" + side]);
            foreach (string name in new[] { "flap_hinge_" + side + "2", "flap_hinge_upper_" + side, "flap_hinge_lower_" + side }) Rest(Find(flap, name));
            KeepLift(Part("flap_" + side), second, before);

            foreach ((string part, string inner) in new[] { ("wing1_F", side + "2"), ("wing2_F", side + side + "2") })
            {
                Transform edge = Part(part + side).transform;
                Lay(Find(edge, "leadingEdgeHinge_" + side + "1"), kit.Model.Hinges[part + side]);
                Rest(Find(edge, "leadingEdgeHinge_" + inner));
            }
            // Doors turn about their z. Both were made for a door that is flat when closed.
            Model.Hinge door = kit.Model.Hinges["bay_" + side];
            Transform outer = Find(root, "weaponDoor_F" + side + "_hinge1");
            outer.SetPositionAndRotation(root.TransformPoint(At(door)), root.rotation);
            Rest(Find(outer, "weaponDoor_F" + side + "_hinge2"));
        }
    }

    /// <summary>Puts a hinge on a line, with its x along it, pointing the way it did before.</summary>
    private Transform Lay(Transform hinge, Model.Hinge line)
    {
        Vector3 x = root.TransformDirection(new Vector3(line.Line[0], line.Line[1], line.Line[2])).normalized;
        if (Vector3.Dot(x, hinge.right) < 0f) x = -x;
        Vector3 z = Vector3.Cross(x, hinge.up).normalized;
        hinge.SetPositionAndRotation(root.TransformPoint(At(line)), Quaternion.LookRotation(z, Vector3.Cross(z, x)));
        return hinge;
    }

    private static Vector3 At(Model.Hinge line) => new Vector3(line.At[0], line.At[1], line.At[2]);

    private static Pose PoseOf(Transform thing) => new Pose(thing.position, thing.rotation);

    private static void Rest(Transform thing)
    {
        thing.localPosition = Vector3.zero;
        thing.localRotation = Quaternion.identity;
    }

    /// <summary>The air acts where it did and in the same direction, but now turns with the new hinge.</summary>
    private static void KeepLift(AeroPart part, Transform hinge, Pose before)
    {
        var lift = new GameObject(part.name + "_lift").transform;
        lift.SetParent(hinge, false);
        lift.SetPositionAndRotation(before.position, before.rotation);
        LiftNormal(part) = lift;
    }

    /// <summary>Puts the wheels that carry the aircraft where the YF-23 has its own, with springs that give as much as its struts.</summary>
    private void MoveGear()
    {
        for (int i = 0; i < Legs.Length; i++)
        {
            LandingGear gear = Find(root, Legs[i]).GetComponent<LandingGear>();
            Model.Wheel wheel = kit.Model.Wheels[i];
            var middle = new Vector3(wheel.Middle[0], wheel.Middle[1], wheel.Middle[2]);
            foreach (GameObject chocks in GroundEquipment(aircraft).Where(thing => thing.GetComponentInParent<LandingGear>(true) == gear))
            {
                // Smaller ones for the smaller wheels, on the same ground.
                float size = Radii[i] / WheelRadius(gear);
                Vector3 wasOn = root.InverseTransformPoint(Find(gear.transform, "wheel_" + "FLR"[i]).position) + Vector3.down * WheelRadius(gear);
                Vector3 place = root.InverseTransformPoint(chocks.transform.position);
                chocks.transform.position = root.TransformPoint(middle + Vector3.down * Radii[i] + (place - wasOn) * size);
                chocks.transform.localScale *= size;
            }
            WheelRadius(gear) = Radii[i];
            CastPoint(gear).position = root.TransformPoint(middle + Vector3.up * (Travel(gear) - Radii[i]));
            if (i == 0) continue;
            Spring(gear) = 800000f;
            Damping(gear) = 100000f;
        }
    }

    private int LegOf(Model.Piece piece) => piece.Part switch { "cockpit" => 0, "gearbay_L" => 1, _ => 2 };

    /// <summary>What a piece hangs on.</summary>
    private Transform Holder(Model.Piece piece)
    {
        Transform part = Part(piece.Part).transform;
        string side = piece.Part.Substring(piece.Part.Length - 1);
        switch (piece.Holder)
        {
            case "": case "inside": case "windscreen": return part;
            case "canopy": return Find(part, "canopyFrame_R");
            case "upper": case "lower": return Find(part, $"flap_hinge_{piece.Holder}_{side}");
            case "edge": return Find(part, "leadingEdgeHinge_" + (piece.Part.StartsWith("wing1", StringComparison.Ordinal) ? side : side + side) + "2");
            case "hinge": return Find(part, piece.Part.StartsWith("aileron", StringComparison.Ordinal) ? "aileron_hinge_" + side : "elevatorHinge_" + side);
            case "bay_L": return Find(part, "weaponDoor_FL_hinge2");
            case "bay_R": return Find(part, "weaponDoor_FR_hinge2");
            case "light_L": case "light_R": return piece.Part == "cockpit" ? part : Find(part, "elevatorHinge_" + side);
            case "gun": case "nozzle_01": case "nozzle_02": case "nozzle_03": return Pivot(part, piece.Holder);
        }
        if (!piece.Holder.StartsWith("gear:", StringComparison.Ordinal)) throw new InvalidOperationException($"no place for the {piece.Holder} of {piece.Part}");
        // Landing gear moves in the aircraft's axes, wherever its part is.
        Transform holder = part.Find("YF23_gear");
        if (holder != null) return holder;
        holder = new GameObject("YF23_gear").transform;
        holder.SetParent(part, false);
        holder.SetPositionAndRotation(root.position, root.rotation);
        return holder;
    }

    /// <summary>A hinge that the KR-67 has no counterpart for. See Covers.cs.</summary>
    private Transform Pivot(Transform part, string name)
    {
        Transform pivot = part.Find("YF23_" + name);
        if (pivot != null) return pivot;
        Model.Hinge line = kit.Model.Hinges[name];
        pivot = new GameObject("YF23_" + name).transform;
        pivot.SetParent(part, false);
        Vector3 at = At(line);
        // One hinge line serves both nozzles.
        if (name != "gun") at.x = part.name.EndsWith("L", StringComparison.Ordinal) ? -Mathf.Abs(at.x) : Mathf.Abs(at.x);
        pivot.SetPositionAndRotation(root.TransformPoint(at), root.rotation);
        return pivot;
    }

    /// <summary>Puts a piece where the model has it and lets it move with its holder from there.</summary>
    private MeshRenderer Show(Model.Piece piece, Mesh mesh, Transform holder, int layer)
    {
        var thing = new GameObject($"YF23_{piece.Part}_{piece.Holder.Replace(':', '_')}") { layer = layer };
        thing.transform.SetParent(root, false);
        thing.transform.SetParent(holder, true);
        thing.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = piece.Sheet switch { "skin" => kit.Paint.Skins[0], "light" => kit.Unlit, _ => kit.Canopy };
        if (piece.Sheet != "skin") renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    /// <summary>The wingtip lamps and the landing light move over, and the strips for formation flying are laid on the new skin.</summary>
    private void MoveLamps()
    {
        foreach (string side in new[] { "L", "R" })
        {
            float sign = side == "L" ? -1f : 1f;
            // The lamp's glass is drawn 0.74 m out from its object and 0.66 m ahead.
            Find(root, "navlight_" + side).position += root.TransformVector(new Vector3(-0.51f * sign, -0.035f, -0.33f));
        }
        Transform lamp = Find(root, "gearLight_F");
        lamp.SetParent(Find(root, "gear_F_sprung"), true);
        lamp.position += root.TransformVector(new Vector3(0.1f, -0.75f, 0.42f));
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
                renderer.SetValue(light, Of(piece => piece.Sheet == "light" && piece.Part == wearer && piece.Holder == "light_" + side).Single());
                part.SetValue(light, Part(wearer));
                all.SetValue(light, i);
            }
        }
    }

    /// <summary>
    /// The flames burn low in the troughs, and flatter than the KR-67's. The engines push from where they did, so that the
    /// aircraft balances the same.
    /// </summary>
    private void MoveExhausts()
    {
        FieldInfo list = Field(typeof(JetNozzle), "afterburners");
        FieldInfo flame = Field(list.FieldType.GetElementType(), "flameRenderer");
        var flaps = new List<Transform>();
        foreach (string side in new[] { "L", "R" })
        {
            float sign = side == "L" ? -1f : 1f;
            Transform nozzle = Part("nozzle_" + side).transform;
            MeshRenderer old = Find(nozzle, "thrustTransform_" + side).GetComponent<MeshRenderer>();
            // The game sets the flame's own scale every frame, so its size is that of the object above it.
            Transform size = new GameObject("YF23_flame").transform;
            size.SetParent(nozzle, false);
            size.SetPositionAndRotation(root.TransformPoint(1.21f * sign, 0.27f, -6.75f), old.transform.rotation);
            size.localScale = new Vector3(0.6f, 0.45f, 1f);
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
            Transform glow = Find(nozzle, "afterburner_glow_" + side);
            glow.position = root.TransformPoint(1.21f * sign, 0.27f, -6.15f);
            glow.localScale = Vector3.Scale(glow.localScale, new Vector3(0.75f, 0.6f, 0.6f));
            Find(nozzle, "heat_haze_" + side).position = root.TransformPoint(1.21f * sign, 0.35f, -8.2f);
            flaps.Add(nozzle.Find("YF23_nozzle_01"));
            flaps.Add(nozzle.Find("YF23_nozzle_02"));
            flaps.Add(nozzle.Find("YF23_nozzle_03"));
        }
        root.gameObject.AddComponent<Covers>().Set(aircraft, flaps.ToArray(), Part("gearbay_R").transform.Find("YF23_gun"));
    }

    private void MoveEffects()
    {
        foreach (string side in new[] { "L", "R" })
        {
            float sign = side == "L" ? -1f : 1f;
            Find(root, "wingtipvortex_" + side).position = root.TransformPoint(6.55f * sign, 0f, -2.2f);
            Find(root, "flareEjector_" + side).position = root.TransformPoint(1.39f * sign, 0.92f, -3.99f);
        }
    }

    private static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
}
