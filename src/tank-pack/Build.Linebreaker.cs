using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TankPack;

/// <summary>
/// The Linebreaker's howitzer and jammer. Both keep the hull, the tracks and the armor of the game's Linebreaker. Only what stands on
/// the roof is ours.
/// </summary>
internal sealed partial class Build
{
    /// <summary>The turret of the gun carrier, with our shapes and the gun, the aim and the habits of the game's artillery truck.</summary>
    internal void Howitzer()
    {
        GameObject truck = game["HLT-MART"].unitPrefab;
        var theirDriver = truck.GetComponentInChildren<MobileArtilleryAI>(true);
        Turret theirs = Of.Artillery.Turret[theirDriver];
        var theirGun = (Gun)theirs.GetWeapon();

        Transform top = Find("IFV_turret"), cradle = top.Find("IFV_gun"), barrel = cradle.Find("barrel");
        turret = top.GetComponent<Turret>();
        var gun = cradle.GetComponent<Gun>();
        weapon = gun;
        foreach (Weapon spare in top.GetComponentsInChildren<Weapon>(true).Where(w => w != weapon).ToArray())
        {
            if (spare.transform == top || cradle.IsChildOf(spare.transform)) Object.DestroyImmediate(spare);
            else Object.DestroyImmediate(spare.gameObject);
        }
        // The simple shapes of the game's turret, and whatever else it wears.
        foreach (MeshRenderer look in top.GetComponentsInChildren<MeshRenderer>(true)) Bare(look.transform);

        Put(top, "turret", "chassis");
        Put(cradle, "gun", "turret");
        Put(barrel, "barrel", "gun");
        Wear(top, "turret");
        Wear(cradle, "gun");
        Wear(barrel, "barrel");
        Transform mount = Child(top, "machine gun"), machineGun = Child(mount, "barrel");
        Put(mount, "mg", "turret");
        Put(machineGun, "mggun", "mg");
        Wear(mount, "mg");
        Wear(machineGun, "mggun");
        Solid(top, "turret");
        foreach (TargetDetector eyes in top.GetComponentsInChildren<TargetDetector>(true))
        {
            Transform lookout = Of.Detector.Scanner[eyes];
            if (lookout != null && lookout != top && lookout.IsChildOf(top)) lookout.position = top.TransformPoint(new Vector3(0f, file.Solid["turret"].Bounds().max.y + .25f, 0f));
        }

        Imitate(gun, theirGun);
        TargetRequirements reach = theirGun.info.targetRequirements;
        gun.info = Like(theirGun.info, "152mm Howitzer", reach.minRange, reach.maxRange);
        Of.Gun.Recoils[gun] = barrel;
        FlashOf(theirGun, gun);
        Muzzles(gun, file.Shots);

        Imitate(turret, theirs);
        Of.Turret.Unit[turret] = unit;
        Of.Turret.Control[turret] = null;
        Of.Turret.Cones[turret] = Array.Empty<FiringCone>();
        Of.Turret.Tilts[turret] = cradle;
        Of.Turret.TurnRange[turret] = 10000f;
        Of.Turret.Stations[turret] = new[] { Station(gun) };

        var driver = root.gameObject.AddComponent<MobileArtilleryAI>();
        Of.Artillery.Turret[driver] = turret;
        Of.Artillery.Vehicle[driver] = unit;
        Of.Artillery.Least[driver] = Of.Artillery.Least[theirDriver];
        Of.Artillery.Most[driver] = Of.Artillery.Most[theirDriver];
        Of.Vehicle.SeeksObjectives[unit] = false;
        WreckWithTurret();
    }

    /// <summary>The troop carrier keeps its machine gun. Our jammer stands behind it.</summary>
    internal void RoofJammer(float range)
    {
        Transform foot = Child(root, "jammer"), table = Child(foot, "turntable"), panels = Child(table, "panels");
        Put(table, "turret", "chassis");
        Put(panels, "gun", "turret");
        Wear(foot, "chassis");
        Wear(table, "turret");
        Wear(panels, "gun");
        panels.localRotation = Quaternion.Euler(-10f, 0f, 0f);
        // Hits on it count for the hull, which is the part that all colliders of the vehicle's own object belong to.
        PhysicsMaterial feel = root.GetComponent<Collider>().sharedMaterial;
        file.Solid["gun"] = file.Solid["gun"].Moved(file.Pivots["gun"]);
        AddSolid(root, "gun", feel);

        var jammer = root.gameObject.AddComponent<RoofJammer>();
        jammer.Table = table;
        jammer.Panels = panels;
        jammer.Range = range;
    }

    /// <summary>Gives a script all settings of another one of its kind, but nothing that is a part of the other's vehicle.</summary>
    private static void Imitate(MonoBehaviour ours, MonoBehaviour theirs)
    {
        for (Type type = ours.GetType(); type != typeof(MonoBehaviour); type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (field.IsNotSerialized || field.IsInitOnly || !field.IsPublic && !field.IsDefined(typeof(SerializeField))) continue;
                object value = field.GetValue(theirs);
                if (!HasParts(value, field.FieldType, 0)) field.SetValue(ours, value);
            }
        }
    }

    /// <summary>Whether a setting is, or holds, something that stands in a scene or a vehicle. Assets such as sounds and effects don't.</summary>
    private static bool HasParts(object value, Type type, int depth)
    {
        if (typeof(Component).IsAssignableFrom(type)) return true;
        if (value is GameObject thing) return thing != null && thing.transform.parent != null;
        if (value == null || value is Object || type.IsPrimitive || type.IsEnum || value is string) return false;
        if (value is IList list)
        {
            Type inside = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
            return typeof(Component).IsAssignableFrom(inside) || list.Cast<object>().Any(each => HasParts(each, inside, depth + 1));
        }
        return depth < 4 && type.Assembly == typeof(Unit).Assembly
            && type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(f => (f.IsPublic || f.IsDefined(typeof(SerializeField))) && HasParts(f.GetValue(value), f.FieldType, depth + 1));
    }

    /// <summary>The flash and smoke of another gun in place of this one's own.</summary>
    private void FlashOf(Gun theirs, Gun ours)
    {
        SetGlobalParticles list = root.GetComponent<SetGlobalParticles>();
        foreach (ParticleSystem old in Of.Gun.Flashes[ours].Where(p => p != null)) old.Stop();
        ParticleSystem[] first = Of.Gun.Flashes[theirs];
        ParticleSystem[] copies = first.Select(p => Object.Instantiate(p.gameObject, ours.transform, false).GetComponent<ParticleSystem>()).ToArray();
        for (int i = 0; i < copies.Length; i++)
        {
            copies[i].transform.localRotation = Quaternion.Inverse(theirs.transform.rotation) * first[i].transform.rotation;
            // One flash can hold another as its child, which then came along already.
            foreach (ParticleSystem inner in copies[i].GetComponentsInChildren<ParticleSystem>(true))
                if (inner != copies[i] && first.Any(p => p != first[i] && p.transform.IsChildOf(first[i].transform) && p.name == inner.name)) Object.DestroyImmediate(inner.gameObject);
        }
        Of.Gun.Flashes[ours] = copies;
        if (list != null) Of.Effects.Systems[list].AddRange(copies);
    }

    /// <summary>The burnt-out troop carrier, which has no turret of its own, under our turret.</summary>
    private void WreckWithTurret()
    {
        GameObject wreck = Object.Instantiate(Of.Vehicle.Wreck[game["Linebreaker_APC"].unitPrefab.GetComponent<GroundVehicle>()], root.parent, false);
        wreck.name = Vehicle.Key + "_destroyed";
        Material burnt = Burnt();
        foreach (var piece in BlownOpen(wreck.transform).Where(p => p.Key != "chassis"))
            Show(Child(piece.Value, piece.Key), file.Near[piece.Key].Upload($"{Vehicle.Key} {piece.Key}"), burnt);
        LODGroup group = wreck.GetComponent<LODGroup>();
        if (group != null) group.RecalculateBounds();
        Of.Vehicle.Wreck[unit] = wreck;
    }
}
