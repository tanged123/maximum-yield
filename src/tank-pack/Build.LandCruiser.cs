using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TankPack;

/// <summary>
/// The land cruiser: the game's tank as a hull with tracks and two big turrets, and the smaller weapons and the radar of the
/// game's ships, copied out of them in Build.Ships.cs.
/// </summary>
internal sealed partial class Build
{
    // The missile cells in the roof, in rows from side to side, as island() in model/kolos.py draws them.
    private const int CellColumns = 6, CellRows = 4;
    private static readonly Vector3 FirstCell = new Vector3(-1.8f, 7.19f, -6.36f), CellStep = new Vector3(.72f, 0f, .67f);

    internal void LandCruiser()
    {
        Transform fore = Find("MBT_turret");
        turret = fore.GetComponent<Turret>();
        weapon = fore.Find("MBT_gun").GetComponent<Gun>();
        Object.DestroyImmediate(Find("MBT_chassis_LOD1").gameObject);
        foreach (string spare in new[] { "MBT_turret_LOD1", "mgTurret", "mbt_turretAmmo" }) Object.DestroyImmediate(fore.Find(spare).gameObject);
        Bare(fore.Find("MBT_gun/barrel"));
        Wear(root, "chassis");

        // The crew looks out over the bridge, whichever way the turret points.
        var eyes = root.GetComponentInChildren<TargetDetector>(true);
        Transform lookout = fore.Find("scanner");
        lookout.SetParent(root, false);
        lookout.localPosition = file.Pivots["radar"] + new Vector3(0f, 1.5f, 0f);
        lookout.localRotation = Quaternion.identity;
        Of.Detector.Range[eyes] = 9000f;

        // A turret counts its angles from the front of what it stands on. So the aft one stands on a mount that faces backward.
        Transform mount = Child(root, "aft mount");
        Put(mount, "turret_aft", "chassis");
        mount.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Transform aft = Object.Instantiate(fore.gameObject, mount, false).transform;
        aft.name = "aft turret";
        foreach (TargetDetector second in aft.GetComponentsInChildren<TargetDetector>(true)) Object.DestroyImmediate(second);
        // The game then finds the hull above the mount by itself.
        aft.GetComponent<UnitPart>().parentUnit = null;
        foreach (string part in new[] { "turret_aft", "gun_aft" }) file.Change(part, s => s.Turned());

        Put(fore, "turret", "chassis");
        aft.localPosition = Vector3.zero;
        foreach (UnitPart part in fore.GetComponentsInChildren<UnitPart>(true).Concat(aft.GetComponentsInChildren<UnitPart>(true))) Armour(part, Vehicle.TurretArmour);
        BigTurret(turret, "turret", "gun");
        BigTurret(aft.GetComponent<Turret>(), "turret_aft", "gun_aft");

        Radar radar = NavalRadar();
        foreach (string corner in new[] { "ciws0L", "ciws0R", "ciws1L", "ciws1R" }) SmallGun(corner, radar, eyes);
        NavalLaser(radar, eyes);
        // Sixteen cells hold missiles against aircraft, the other eight against targets on the ground.
        Cells("Frigate1", "VLS_midship/SAMLauncherMidship", first: 0, count: 16, interval: 2f, reload: 40f);
        Cells("Corvette1", "bow1/missileStation2", first: 16, count: 8, interval: 1.5f, reload: 60f);

        Bounds hull = file.Solid["chassis"].Bounds();
        Transform engine = Find("MBT_engine");
        engine.localPosition = Vector3.zero;
        Box(engine, new Vector3(0f, hull.center.y, hull.min.z + hull.size.z * .1f), new Vector3(hull.size.x * .7f, hull.size.y * .6f, hull.size.z * .15f));
        Belts(Find("MBT_tread").GetComponent<MeshRenderer>());
    }

    /// <summary>Two railguns side by side with the shells of the game's destroyer.</summary>
    private void BigTurret(Turret on, string shape, string guns)
    {
        Transform top = on.transform;
        var gun = top.Find("MBT_gun").GetComponent<Gun>();
        Transform ships = Ship("Destroyer1", "Hull_CF/Hull_CFF/turret_F");
        var railgun = ships.GetComponentInChildren<Gun>(true);
        gun.transform.localPosition = file.Pivots[guns] - file.Pivots[shape];
        gun.transform.localRotation = Quaternion.identity;
        Wear(top, shape);
        Wear(gun.transform, guns);
        Solid(top, shape);
        Solid(gun.transform, guns);
        Rails(gun, railgun.info, railgun, "155mm Railgun", range: 45000, reload: 5, rounds: 120);
        Of.Gun.Spread[gun] = Of.Gun.Spread[railgun];
        Of.Gun.ShellLife[gun] = Of.Gun.ShellLife[railgun];
        Muzzles(gun, file.Shots);

        Of.Turret.Solver[on] = Of.Turret.Solver[ships.GetComponentInChildren<Turret>(true)];
        Of.Turret.Search[on] = (Enum)Enum.ToObject(Of.Turret.Search.Kind, Of.Datalink);
        // Further round they would point at the bridge.
        Of.Turret.TurnRange[on] = 120f;
        Of.Turret.TurnRate[on] = 25f;
        Of.Turret.TiltRate[on] = 20f;
        Of.Turret.Lowest[on] = -3f;
        Of.Turret.Highest[on] = 45f;
        Of.Turret.Needs[on] = new[] { on.GetComponent<UnitPart>() };
        Of.Turret.Stations[on] = new[] { Station(gun) };
    }

    private Radar NavalRadar()
    {
        Transform antenna = Borrow("Frigate1", "frigate1_hull_F/frigate1_radar/frigate1_antenna", root);
        var radar = antenna.GetComponentInChildren<Radar>(true);
        Put(antenna, "radar", "chassis");
        Transform panel = Child(antenna, "panel");
        Wear(panel, "radar");
        Of.Detector.Unit[radar] = unit;
        Of.Detector.Part[radar] = root.GetComponent<UnitPart>();
        Of.Detector.Scanner[radar] = panel;
        Of.Detector.Shared[radar] = true;
        Type kind = Of.Detector.Spins.Kind.GetElementType();
        object spin = Activator.CreateInstance(kind, true);
        Of.Detector.SpinPart.SetValue(spin, panel);
        Of.Detector.SpinSpeed.SetValue(spin, new Vector3(0f, 90f, 0f));
        Array spins = Array.CreateInstance(kind, 1);
        spins.SetValue(spin, 0);
        Of.Detector.Spins[radar] = spins;
        radar.RadarParameters.maxRange = 60000f;
        return radar;
    }

    /// <summary>A destroyer's small gun on a corner of the citadel. It looks outward and turns 120 degrees to each side.</summary>
    private void SmallGun(string corner, params TargetDetector[] eyes)
    {
        Vector3 at = file.Pivots[corner];
        Transform mount = Child(root, corner);
        mount.localPosition = at;
        mount.localRotation = Quaternion.Euler(0f, Mathf.Sign(at.x) * (at.z > 0f ? 45f : 135f), 0f);
        Transform top = Borrow("Destroyer1", "Hull_CF/Hull_FL/CIWS_FL", mount), barrel = top.Find("cannon");
        var gun = top.GetComponentInChildren<Gun>(true);
        barrel.localPosition = file.Pivots[corner + "_gun"] - at;
        barrel.localRotation = Quaternion.identity;
        Wear(top, corner);
        Wear(barrel, corner + "_gun");
        Muzzles(gun, new[] { gun.transform.InverseTransformPoint(barrel.TransformPoint(new Vector3(0f, 0f, file.Near[corner + "_gun"].Bounds().max.z))) });
        gun.velocityInherit = root.GetComponent<Rigidbody>();
        Of.Turret.TurnRange[Crew(top, gun, eyes)] = 120f;
    }

    private void NavalLaser(params TargetDetector[] eyes)
    {
        Transform top = Borrow("SmallCarrier1", "smallCarrier1_hull_R/smallCarrier1_hull_RL/smallCarrier1_hull_RRL/laser_turret", root), head = top.Find("laser_barrel");
        var laser = top.GetComponentInChildren<Laser>(true);
        Put(top, "laser", "chassis");
        Put(head, "laser_gun", "laser");
        Wear(top, "laser");
        Wear(head, "laser_gun");
        Of.Laser.Aim[laser].position = head.TransformPoint(new Vector3(0f, 0f, file.Near["laser_gun"].Bounds().max.z));
        // A ground vehicle has no power supply for it to draw on.
        Of.Laser.OwnPower[laser] = true;
        Crew(top, laser, eyes);
    }

    private void Cells(string ship, string path, int first, int count, float interval, float reload)
    {
        Transform bank = Borrow(ship, path, root);
        bank.localPosition = Vector3.zero;
        bank.localRotation = Quaternion.identity;
        var launcher = bank.GetComponentInChildren<MissileLauncher>(true);
        // Straight up. Its tubes point where it points.
        launcher.transform.SetPositionAndRotation(root.position, root.rotation * Quaternion.Euler(-90f, 0f, 0f));
        Load(launcher, Enumerable.Range(first, count).Select(CellAt).Select(p => new Vector3(p.x, -p.z, p.y)).ToArray(), count, interval, reload);
        Turret crew = Crew(bank, launcher);
        Of.Turret.NoAiming[crew] = true;
        Of.Turret.Search[crew] = (Enum)Enum.ToObject(Of.Turret.Search.Kind, Of.Datalink);
    }

    internal static Vector3 CellAt(int number) => FirstCell + new Vector3(number / CellRows * CellStep.x, 0f, number % CellRows * CellStep.z);

    /// <summary>A borrowed turret as our own, firing its one weapon at what these detectors see.</summary>
    private Turret Crew(Transform top, Weapon with, params TargetDetector[] eyes)
    {
        var crew = top.GetComponentInChildren<Turret>(true);
        with.attachedUnit = unit;
        Of.Turret.Unit[crew] = unit;
        Of.Turret.Control[crew] = null;
        Of.Turret.Search[crew] = (Enum)Enum.ToObject(Of.Turret.Search.Kind, Of.OwnEyes);
        Of.Turret.Eyes[crew] = eyes.ToList();
        Of.Turret.Cones[crew] = Array.Empty<FiringCone>();
        Of.Turret.Needs[crew] = new[] { root.GetComponent<UnitPart>() };
        Of.Turret.Stations[crew] = new[] { Station(with) };
        return crew;
    }
}
