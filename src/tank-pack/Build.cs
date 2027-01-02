using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TankPack;

/// <summary>
/// Makes one vehicle out of a copy of one of the game's: our shapes and paint on its parts, its own armor and weight.
/// The copy waits under a switched-off object, so none of its scripts run. The weapons come later, in Build.Weapons.cs.
/// </summary>
internal sealed partial class Build
{
    /// <summary>How much of the screen's height a vehicle fills when its simpler shape takes over, and when it is left out. As the game's tanks.</summary>
    private const float FarFrom = .0329f, NothingFrom = .0015f;
    /// <summary>The springs of the game's tanks, for each kilogram.</summary>
    private const float Stiffness = 3000000f / 59000f;

    internal readonly Vehicle Vehicle;
    internal readonly VehicleDefinition Definition;
    internal readonly float Mass;

    private readonly TankFile file;
    private readonly IReadOnlyDictionary<string, VehicleDefinition> game;
    private readonly GroundVehicle unit;
    private readonly Transform root;
    private readonly Material paint;
    private readonly List<Renderer> near = new List<Renderer>(), far = new List<Renderer>();
    private Turret turret;
    private Weapon weapon;
    /// <summary>What weighs and is armored on its own, on top of the hull: the turret, or the box of the drone truck.</summary>
    private UnitPart upper;

    /// <param name="holder">The switched-off object.</param>
    /// <param name="read">Reads one of our files by its name.</param>
    internal Build(Vehicle vehicle, IReadOnlyDictionary<string, VehicleDefinition> game, Transform holder, Func<string, TankFile> read)
    {
        Vehicle = vehicle;
        this.game = game;
        file = read(vehicle.File);
        VehicleDefinition from = game[vehicle.Base];
        GameObject copy = Object.Instantiate(from.unitPrefab, holder, false);
        copy.name = vehicle.Key;
        root = copy.transform;
        root.localPosition = Vector3.zero;
        unit = copy.GetComponent<GroundVehicle>();
        copy.GetComponent<NetworkIdentity>().PrefabHash = vehicle.NetworkId;
        paint = Paint(copy.GetComponent<MeshRenderer>().sharedMaterial, file, vehicle.Key);

        if (vehicle.Body != null) vehicle.Body(this);
        else switch (vehicle.Base)
        {
            case "MBT": Tank(); break;
            case "AFV8_IFV": Carrier(); break;
            case "Truck2-MLRS": Launcher(); break;
            case "Truck2-LADS": Director(); break;
            case "Truck2-TBM": Truck(); break;
            default: throw new InvalidOperationException(vehicle.Base + " is not a vehicle this plugin knows how to change");
        }
        if (vehicle.HullMass > 0)
        {
            if (vehicle.Body == null && vehicle.Base != "MBT") OnTracks(game["MBT"]);
            Hull();
            LeaveWreck(game["MBT"]);
        }
        if (vehicle.Base == "AFV8_IFV")
        {
            Of.Vehicle.Parachute[unit] = Of.Vehicle.Parachute[game["UGV1_grenade"].unitPrefab.GetComponent<GroundVehicle>()];
            copy.AddComponent<SidePaint>().Primeva = Paint(paint, read(vehicle.File + "_primeva"), vehicle.Key + " Primeva");
            copy.GetComponent<SidePaint>().Boscali = paint;
        }
        SeeFromAfar();
        Tidy();

        Definition = Object.Instantiate(from);
        Mass = vehicle.HullMass > 0 ? (vehicle.HullMass + vehicle.TurretMass) * 1000f : from.mass;
        Describe();
        unit.definition = Definition;
        copy.SetActive(true);
    }

    private void Describe()
    {
        Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
        foreach (KeyValuePair<string, TankFile.Shape> part in file.Solid)
        {
            Bounds b = part.Value.Bounds();
            file.Pivots.TryGetValue(part.Key, out Vector3 pivot);
            low = Vector3.Min(low, b.min + pivot);
            high = Vector3.Max(high, b.max + pivot);
        }
        Definition.name = Definition.jsonKey = Vehicle.Key;
        Definition.unitName = unit.unitName = Vehicle.Name;
        Definition.code = Vehicle.Code;
        Definition.description = Vehicle.About;
        Definition.value = Vehicle.Price;
        Definition.armorTier = Vehicle.ArmourClass;
        Definition.damageTolerance = Vehicle.Toughness;
        Definition.vehicleType = Vehicle.Type;
        Definition.roleIdentity = Vehicle.Role ?? Definition.roleIdentity;
        Definition.unitPrefab = root.gameObject;
        if (Vehicle.HullMass > 0)
        {
            Definition.length = high.z - low.z;
            Definition.width = high.x - low.x;
            Definition.height = high.y + Vehicle.Ride;
            // The game stands a parked vehicle this high over the ground, without its springs.
            Definition.spawnOffset = new Vector3(0f, file.Near.TryGetValue("belt left", out TankFile.Shape belt) ? -belt.Bounds().min.y : Vehicle.Ride, 0f);
            Definition.CanSlingLoad = Vehicle.HullMass < 10;
        }
    }

    // ---- the game's five vehicles ----

    /// <summary>The game's tank keeps all its parts and gets our shapes.</summary>
    private void Tank()
    {
        Transform top = Find("MBT_turret"), gun = Find("MBT_turret/MBT_gun"), barrel = gun.Find("barrel");
        turret = top.GetComponent<Turret>();
        weapon = gun.GetComponent<Gun>();
        Object.DestroyImmediate(Find("MBT_chassis_LOD1").gameObject);
        Object.DestroyImmediate(top.Find("MBT_turret_LOD1").gameObject);
        Put(top, "turret", "chassis");
        Put(gun, "gun", "turret");
        Wear(root, "chassis");
        Wear(top, "turret");
        Wear(gun, "gun");
        if (file.Near.ContainsKey("barrel")) Wear(barrel, "barrel");
        else Bare(barrel);
        Transform mount = top.Find("mgTurret"), machineGun = mount.Find("mgGun");
        if (Vehicle.NoTurret) mount.SetParent(root, false);
        Put(mount, "mg", Vehicle.NoTurret ? "chassis" : "turret");
        Put(machineGun, "mggun", "mg");
        Wear(mount, "mg");
        Wear(machineGun, "mggun");
        machineGun.Find("mgGun_muzzle").localPosition = new Vector3(0f, 0f, file.Near["mggun"].Bounds().max.z);
        Solid(top, "turret");
        EyesOn(top, "scanner");

        // The weak spots: the ammunition in the back of the turret, and the engine in the back of the hull.
        Bounds t = file.Solid["turret"].Bounds(), h = file.Solid["chassis"].Bounds();
        Transform ammunition = top.Find("mbt_turretAmmo");
        ammunition.localPosition = Vector3.zero;
        Box(ammunition, new Vector3(t.center.x, t.center.y, t.min.z + t.size.z * .22f), new Vector3(t.size.x * .7f, t.size.y * .6f, t.size.z * .3f));
        Transform engine = Find("MBT_engine");
        engine.localPosition = Vector3.zero;
        Box(engine, new Vector3(0f, h.center.y, h.min.z + h.size.z * .14f), new Vector3(h.size.x * .7f, h.size.y * .6f, h.size.z * .2f));
        Belts(Find("MBT_tread").GetComponent<MeshRenderer>());
    }

    /// <summary>The game's eight-wheeled gun carrier lends its turret with a gun and a missile launcher.</summary>
    private void Carrier()
    {
        root.localPosition = Vector3.zero;
        Transform top = Find("turret"), gun = top.Find("gun");
        turret = top.GetComponent<Turret>();
        weapon = gun.GetComponent<Gun>();
        Put(top, "turret", "chassis");
        Put(gun, "gun", "turret");
        Wear(root, "chassis");
        Wear(top, "turret");
        Wear(gun, "gun");
        Solid(top, "turret");
        EyesOn(top, "scanner");
        // The tubes tilt with the gun.
        top.Find("missileLauncher").SetParent(gun, false);
        gun.Find("missileLauncher").localPosition = Vector3.zero;
        gun.Find("missileLauncher").localRotation = Quaternion.identity;
    }

    /// <summary>The game's rocket truck lends its launcher, and the way it drives up, stops, fires and moves on.</summary>
    private void Launcher()
    {
        Transform platform = Find("MLRS_platform"), top = platform.Find("Turret"), tubes = top.Find("launcherElevation");
        turret = top.GetComponent<Turret>();
        weapon = tubes.GetComponent<MissileLauncher>();
        Fold(Enumerable.Empty<object>());
        Object.DestroyImmediate(platform.Find("legs").gameObject);
        Object.DestroyImmediate(top.Find("cylinder").gameObject);
        Object.DestroyImmediate(tubes.Find("Piston").gameObject);
        Bare(platform);
        platform.localPosition = Vector3.zero;
        Put(top, "turret", "chassis");
        Put(tubes, "gun", "turret");
        Wear(root, "chassis");
        Wear(top, "turret");
        Wear(tubes, "gun");
        Solid(top, "turret");
        Solid(tubes, "gun");
        EyesOn(root, "scanner");
        if (!file.Near.ContainsKey("mg")) return;
        // The Pereh's machine gun is for show.
        Transform mount = Child(top, "machine gun"), machineGun = Child(mount, "barrel");
        Put(mount, "mg", "turret");
        Put(machineGun, "mggun", "mg");
        Wear(mount, "mg");
        Wear(machineGun, "mggun");
    }

    /// <summary>The game's laser truck lends its turret, which watches the sky for itself. It needs no legs, so it works on the move.</summary>
    private void Director()
    {
        Transform top = Find("laser_turret"), head = top.Find("laser_barrel");
        turret = top.GetComponent<Turret>();
        weapon = head.GetComponent<Laser>();
        Fold(Enumerable.Empty<object>());
        Object.DestroyImmediate(Find("upfit").gameObject);
        Put(top, "turret", "chassis");
        Put(head, "gun", "turret");
        Wear(root, "chassis");
        Wear(top, "turret");
        Wear(head, "gun");
        Solid(top, "turret");
    }

    /// <summary>The game's missile truck stays as it is, but for the part that tilts.</summary>
    private void Truck()
    {
        Transform bed = Find("upfit"), rack = bed.Find("TEL");
        turret = bed.GetComponent<Turret>();
        weapon = rack.GetComponent<MissileLauncher>();
        Wear(rack, "gun");
        BoxCollider box = rack.GetComponent<BoxCollider>();
        Bounds b = file.Solid["gun"].Bounds();
        box.center = b.center;
        box.size = b.size;
    }

    // ---- what they share ----

    private Transform Find(string path) => root.Find(path) ?? throw new InvalidOperationException($"the game's {Vehicle.Base} has no {path}");

    private Transform Child(Transform parent, string name)
    {
        var child = new GameObject(name) { layer = root.gameObject.layer };
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    /// <summary>Moves a part to where ours turns.</summary>
    private void Put(Transform part, string pivot, string over)
    {
        part.localPosition = file.Pivots[pivot] - file.Pivots[over];
        part.localRotation = Quaternion.identity;
        part.localScale = Vector3.one;
    }

    /// <summary>Our shape and paint on a part, in place of the game's, and the simple shape below it.</summary>
    private void Wear(Transform part, string shape)
    {
        near.Add(Show(part, file.Near[shape].Upload($"{Vehicle.Key} {shape}"), paint));
        // Most of the trucks have no simple shape in the game either.
        if (Vehicle.HullMass == 0 && root.GetComponent<LODGroup>().lodCount < 2 || !file.Far.TryGetValue(shape, out TankFile.Shape simple)) return;
        far.Add(Show(Child(part, shape + " far"), simple.Upload($"{Vehicle.Key} {shape} far"), paint));
    }

    private Renderer Show(Transform part, Mesh mesh, Material material)
    {
        MeshFilter filter = part.TryGetComponent(out MeshFilter old) ? old : part.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        if (!part.TryGetComponent(out MeshRenderer renderer))
        {
            renderer = part.gameObject.AddComponent<MeshRenderer>();
            MeshRenderer like = root.GetComponent<MeshRenderer>();
            renderer.renderingLayerMask = like.renderingLayerMask;
            renderer.shadowCastingMode = like.shadowCastingMode;
            renderer.receiveShadows = like.receiveShadows;
            renderer.lightProbeUsage = like.lightProbeUsage;
            renderer.reflectionProbeUsage = like.reflectionProbeUsage;
        }
        renderer.sharedMaterials = new[] { material };
        return renderer;
    }

    private static void Bare(Transform part)
    {
        if (part.TryGetComponent(out MeshRenderer renderer)) Object.DestroyImmediate(renderer);
        if (part.TryGetComponent(out MeshFilter filter)) Object.DestroyImmediate(filter);
    }

    /// <summary>What shells hit: our own closed shape in place of the game's boxes.</summary>
    private void Solid(Transform part, string shape)
    {
        PhysicsMaterial feel = null;
        foreach (Collider old in part.GetComponents<Collider>())
        {
            feel ??= old.sharedMaterial;
            Object.DestroyImmediate(old);
        }
        AddSolid(part, shape, feel);
    }

    private void AddSolid(Transform part, string shape, PhysicsMaterial feel)
    {
        var solid = part.gameObject.AddComponent<MeshCollider>();
        solid.convex = true;
        solid.sharedMaterial = feel;
        solid.sharedMesh = file.Solid[shape].Upload($"{Vehicle.Key} {shape} solid", solid: true);
    }

    private static void Box(Transform part, Vector3 center, Vector3 size)
    {
        var box = part.GetComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    /// <summary>The point the crew looks from, just over the highest part.</summary>
    private void EyesOn(Transform part, string name)
    {
        string over = part == root ? "chassis" : "turret";
        part.Find(name).localPosition = new Vector3(0f, Mathf.Max(file.Solid["turret"].Bounds().max.y + file.Pivots["turret"].y, file.Solid["chassis"].Bounds().max.y) - file.Pivots[over].y + .25f, file.Pivots["turret"].z - file.Pivots[over].z);
    }

    // ---- what folds away while a vehicle drives. The game's own class for it is private. ----

    private static readonly Type FoldingKind = Of.Vehicle.Folding.Kind.GetElementType();
    /// <summary>The radar that a folding part switches on once it is up.</summary>
    private static readonly FieldInfo FoldingRadar = AccessTools.Field(FoldingKind, "radar");

    private void Fold(IEnumerable<object> parts)
    {
        object[] all = parts.ToArray();
        Array own = Array.CreateInstance(FoldingKind, all.Length);
        all.CopyTo(own, 0);
        Of.Vehicle.Folding[unit] = own;
    }

    /// <param name="rate">How much of the way it moves in a second.</param>
    private static object NewFolding(Transform part, float rate, Vector3 stowed, Vector3 deployed)
    {
        object folding = Activator.CreateInstance(FoldingKind, true);
        SetFolding(folding, "transform", part);
        SetFolding(folding, "deployRate", rate);
        SetFolding(folding, "positionStowed", stowed);
        SetFolding(folding, "positionDeployed", deployed);
        return folding;
    }

    private static void SetFolding(object folding, string field, object value) => AccessTools.Field(FoldingKind, field).SetValue(folding, value);

    /// <summary>Tracks, springs and engine of the game's tank, for the vehicles made from trucks.</summary>
    private void OnTracks(VehicleDefinition tank)
    {
        foreach (GameObject wheel in Of.Vehicle.Wheels[unit]) Object.DestroyImmediate(wheel);
        Of.Vehicle.Wheels[unit] = Array.Empty<GameObject>();
        Belts((MeshRenderer)Show(Child(root, "tracks"), null, tank.unitPrefab.transform.Find("MBT_tread").GetComponent<MeshRenderer>().sharedMaterial));

        GroundVehicle like = tank.unitPrefab.GetComponent<GroundVehicle>();
        if (Vehicle.HullMass < 10) return;
        foreach (Hidden<GroundVehicle, AudioSource> sound in new[] { Of.Vehicle.Idle, Of.Vehicle.Drive })
        {
            AudioSource ours = sound[unit], tanks = sound[like];
            ours.clip = tanks.clip;
            ours.volume = tanks.volume;
            ours.minDistance = tanks.minDistance;
            ours.maxDistance = tanks.maxDistance;
        }
        foreach (Hidden<GroundVehicle, float> pitch in new[] { Of.Vehicle.MinPitch, Of.Vehicle.MaxPitch, Of.Vehicle.PitchRise }) pitch[unit] = pitch[like];
    }

    /// <summary>Both belts as one shape, because the game rolls one picture along.</summary>
    private void Belts(MeshRenderer renderer)
    {
        TankFile.Shape left = file.Near["belt left"], right = file.Near["belt right"];
        var both = new TankFile.Shape
        {
            Points = left.Points.Concat(right.Points).ToArray(), Normals = left.Normals.Concat(right.Normals).ToArray(), Places = left.Places.Concat(right.Places).ToArray(),
            Corners = left.Corners.Concat(right.Corners.Select(c => (ushort)(c + left.Points.Length))).ToArray(),
        };
        renderer.transform.localPosition = Vector3.zero;
        renderer.transform.localRotation = Quaternion.identity;
        renderer.GetComponent<MeshFilter>().sharedMesh = both.Upload(Vehicle.Key + " tracks");
        near.Add(renderer);
        Of.Vehicle.Tracks[unit] = renderer;
    }

    private void Hull()
    {
        // The switched-off box is the one the game rests a vehicle on under a parachute or a hook.
        Bounds hull = file.Solid["chassis"].Bounds();
        PhysicsMaterial feel = root.GetComponent<Collider>().sharedMaterial;
        Solid(root, "chassis");
        Collider solid = root.GetComponent<MeshCollider>();
        solid.sharedMaterial = feel;
        // A hull of several blocks: those that don't turn on their own.
        foreach (string block in file.Solid.Keys.Where(k => !file.Pivots.ContainsKey(k))) AddSolid(root, block, feel);
        var floor = root.gameObject.AddComponent<BoxCollider>();
        floor.enabled = false;
        floor.sharedMaterial = feel;
        floor.center = new Vector3(0f, -Vehicle.Ride * .5f, hull.center.z);
        floor.size = new Vector3(hull.size.x * .9f, Vehicle.Ride, hull.size.z * .75f);

        UnitPart body = root.GetComponent<UnitPart>(), top = upper != null ? upper : turret.GetComponent<UnitPart>();
        body.mass = Vehicle.HullMass * 1000f;
        Armour(body, Vehicle.HullArmour);
        Armour(top, Vehicle.TurretArmour);
        // What rides on the turret counts with it.
        foreach (UnitPart part in root.GetComponentsInChildren<UnitPart>(true))
            if (part != body) part.mass = part == top ? Vehicle.TurretMass * 1000f : 0f;
        UnitPart head = weapon == null ? null : weapon.GetComponent<UnitPart>();
        if (head != null) Armour(head, Vehicle.TurretArmour);

        float mass = (Vehicle.HullMass + Vehicle.TurretMass) * 1000f, spring = mass * Stiffness;
        root.GetComponent<Rigidbody>().mass = mass;
        Of.Vehicle.Spring[unit] = spring;
        Of.Vehicle.Damping[unit] = spring * .1f;
        // It sinks into its springs by its own weight and then stands at our height.
        Of.Vehicle.Travel[unit] = Vehicle.Ride + 9.81f / Stiffness;
        Of.Vehicle.Road[unit] = Vehicle.Road;
        Of.Vehicle.OffRoad[unit] = Vehicle.OffRoad;
    }

    private void Armour(UnitPart part, float thick)
    {
        ArmorProperties armour = Of.Part.Armour[part];
        armour.pierceArmor = thick;
        // Blast works on a tank as on the game's; thin plates give way sooner.
        armour.blastArmor = Mathf.Clamp(thick * 1.1f, 100f, 800f);
        armour.pierceTolerance = 4f * Vehicle.Bulk;
        armour.blastTolerance = (thick < 300f ? 2.5f : 4f) * Vehicle.Bulk;
        armour.fireArmor = 10f;
        armour.fireTolerance = 5f;
        armour.overpressureLimit = 18f;
    }

    private void SeeFromAfar()
    {
        LODGroup group = root.GetComponent<LODGroup>();
        if (Vehicle.HullMass > 0) group.SetLODs(new[] { new LOD(FarFrom, near.ToArray()), new LOD(NothingFrom, far.ToArray()) });
        else
        {
            LOD[] steps = group.GetLODs();
            for (int i = 0; i < steps.Length; i++) steps[i].renderers = steps[i].renderers.Where(r => r != null).Union(i == 0 ? near : far).ToArray();
            group.SetLODs(steps);
        }
        group.RecalculateBounds();
    }

    /// <summary>The game's scripts keep lists of what they switch off or color. Nothing removed may stay in them.</summary>
    private void Tidy()
    {
        foreach (SetGlobalParticles effects in root.GetComponentsInChildren<SetGlobalParticles>(true)) Of.Effects.Systems[effects].RemoveAll(p => p == null);
        foreach (UnitPart part in root.GetComponentsInChildren<UnitPart>(true))
        {
            Of.Part.Marks[part]?.renderers.RemoveAll(r => r == null);
            GameObject[] lost = Of.Part.Lost[part];
            if (lost != null) Of.Part.Lost[part] = lost.Where(o => o != null).ToArray();
        }
        foreach (Turret each in root.GetComponentsInChildren<Turret>(true)) Of.Turret.Needs[each] = Of.Turret.Needs[each].Where(p => p != null).ToArray();
    }

    /// <summary>Burnt out, with the turret knocked round and the gun hanging.</summary>
    private void LeaveWreck(VehicleDefinition tank)
    {
        if (Vehicle.HullMass < 10)
        {
            // Too small to leave one. The game's own robots just break up.
            Of.Vehicle.Wreck[unit] = null;
            return;
        }
        GameObject wreck = Object.Instantiate(Of.Vehicle.Wreck[tank.unitPrefab.GetComponent<GroundVehicle>()], root.parent, false);
        wreck.name = Vehicle.Key + "_destroyed";
        foreach (Transform old in wreck.transform.Cast<Transform>().Where(t => t.GetComponent<MeshRenderer>() != null).ToArray()) Object.DestroyImmediate(old.gameObject);
        Bare(wreck.transform);
        Material burnt = Burnt();

        Dictionary<string, Transform> pieces = Vehicle.Body == null ? BlownOpen(wreck.transform) : AsItStood(wreck.transform);
        var steps = new[] { new List<Renderer>(), new List<Renderer>() };
        foreach (KeyValuePair<string, Transform> piece in pieces)
        {
            if (file.Near.TryGetValue(piece.Key, out TankFile.Shape close)) steps[0].Add(Show(Child(piece.Value, piece.Key), close.Upload($"{Vehicle.Key} {piece.Key}"), burnt));
            if (file.Far.TryGetValue(piece.Key, out TankFile.Shape simple)) steps[1].Add(Show(Child(piece.Value, piece.Key + " far"), simple.Upload($"{Vehicle.Key} {piece.Key} far"), burnt));
        }
        LODGroup group = wreck.GetComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(.0193f, steps[0].ToArray()), new LOD(NothingFrom, steps[1].ToArray()) });
        group.RecalculateBounds();
        Bounds hull = file.Solid["chassis"].Bounds();
        Box(wreck.transform, new Vector3(0f, (hull.max.y + .5f - Vehicle.Ride) * .5f, hull.center.z), new Vector3(hull.size.x, hull.max.y + .5f + Vehicle.Ride, hull.size.z));
        Of.Vehicle.Wreck[unit] = wreck;
    }

    private Material Burnt()
    {
        var burnt = new Material(paint) { name = Vehicle.Key + " burnt", hideFlags = HideFlags.DontUnloadUnusedAsset };
        burnt.SetColor("_BaseColor", new Color(.17f, .15f, .14f));
        burnt.SetFloat("_Smoothness", .15f);
        burnt.SetFloat("_GlossMapScale", .15f);
        return burnt;
    }

    private Dictionary<string, Transform> BlownOpen(Transform wreck)
    {
        Transform body = Child(wreck, "hull"), top = Child(wreck, "turret"), gun = Child(top, "gun");
        Put(top, "turret", "chassis");
        Put(gun, "gun", "turret");
        top.localPosition += new Vector3(.12f, .04f, -.1f);
        top.localRotation = Quaternion.Euler(-3f, 24f, 4f);
        gun.localRotation = Quaternion.Euler(6f, 0f, 0f);
        return new Dictionary<string, Transform> { ["chassis"] = body, ["turret"] = top, ["gun"] = gun, ["barrel"] = gun };
    }

    /// <summary>Every part where it was, for vehicles that are no tanks.</summary>
    private Dictionary<string, Transform> AsItStood(Transform wreck)
    {
        var pieces = new Dictionary<string, Transform>();
        foreach (string part in file.Near.Keys.Where(file.Pivots.ContainsKey))
        {
            pieces[part] = Child(wreck, part);
            Put(pieces[part], part, "chassis");
        }
        return pieces;
    }

    /// <summary>A copy of a material of the game's with our pictures in place of all of its own.</summary>
    private static Material Paint(Material like, TankFile file, string name)
    {
        var paint = new Material(like) { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
        foreach (string use in paint.GetTexturePropertyNames()) paint.SetTexture(use, null);
        foreach (TankFile.Picture picture in file.Paint) paint.SetTexture(picture.Use, picture.Upload(name));
        if (paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex", paint.GetTexture("_BaseMap"));
        paint.SetColor("_BaseColor", Color.white);
        paint.EnableKeyword("_NORMALMAP");
        paint.EnableKeyword("_METALLICSPECGLOSSMAP");
        paint.EnableKeyword("_OCCLUSIONMAP");
        return paint;
    }
}
