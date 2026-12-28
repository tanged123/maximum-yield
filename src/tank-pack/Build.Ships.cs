using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TankPack;

/// <summary>Copies weapons and radars out of the game's ships.</summary>
internal sealed partial class Build
{
    private static Transform Ship(string ship, string path) =>
        Plugin.Book.ships.FirstOrDefault(s => s != null && s.jsonKey == ship)?.unitPrefab.transform.Find(path) ?? throw new InvalidOperationException($"the game has no {ship} with a {path}");

    /// <summary>A copy of one of a ship's parts, with its scripts, sounds and flashes but without its looks and its place in the ship's hull.</summary>
    private Transform Borrow(string ship, string path, Transform onto)
    {
        Transform theirs = Ship(ship, path), ours = Object.Instantiate(theirs.gameObject, onto, false).transform;
        ours.name = Vehicle.Key + " " + theirs.name;
        ours.localPosition = Vector3.zero;
        ours.localRotation = Quaternion.identity;
        KeepEffects(theirs, ours);
        // Joints before what they hold, or the engine refuses.
        Strip<Joint>(ours);
        Strip<UnitPart>(ours);
        Strip<Rigidbody>(ours);
        Strip<Collider>(ours);
        Strip<LODGroup>(ours);
        Renderer beam = ours.GetComponentInChildren<Laser>(true) is Laser laser ? Of.Laser.Beam[laser] : null;
        foreach (MeshRenderer look in ours.GetComponentsInChildren<MeshRenderer>(true))
            if (look != beam) Bare(look.transform);
        foreach (Transform part in ours.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = root.gameObject.layer;
        foreach (MonoBehaviour script in ours.GetComponentsInChildren<MonoBehaviour>(true)) Rewire(script, script.GetType(), ours, theirs.root, 0);
        return ours;
    }

    private static void Strip<T>(Transform from) where T : Component
    {
        foreach (T each in from.GetComponentsInChildren<T>(true)) Object.DestroyImmediate(each);
    }

    /// <summary>The game moves the smoke of a ship with the world, from a list on the ship. Ours goes on the vehicle's list.</summary>
    private void KeepEffects(Transform theirs, Transform ours)
    {
        SetGlobalParticles list = root.GetComponent<SetGlobalParticles>();
        if (list == null) return;
        var known = new HashSet<ParticleSystem>(theirs.root.GetComponentsInChildren<SetGlobalParticles>(true).SelectMany(s => Of.Effects.Systems[s]));
        // A copy has its parts in the same order.
        ParticleSystem[] first = theirs.GetComponentsInChildren<ParticleSystem>(true), copies = ours.GetComponentsInChildren<ParticleSystem>(true);
        Of.Effects.Systems[list].AddRange(copies.Where((copy, i) => known.Contains(first[i])));
    }

    /// <summary>
    /// A copied script still points at the ship wherever it used something outside the copied part. Those become our unit, its body
    /// and its hull, or nothing.
    /// </summary>
    private void Rewire(object owner, Type type, Transform ours, Transform ship, int depth)
    {
        for (; type != null && type != typeof(MonoBehaviour) && type != typeof(object); type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (field.IsNotSerialized || field.IsInitOnly || !field.IsPublic && !field.IsDefined(typeof(SerializeField))) continue;
                object old = field.GetValue(owner);
                if (old == null) continue;
                object now = Rewired(old, field.FieldType, ours, ship, depth);
                if (!ReferenceEquals(old, now) || field.FieldType.IsValueType) field.SetValue(owner, now);
            }
        }
    }

    private object Rewired(object value, Type type, Transform ours, Transform ship, int depth)
    {
        if (value is Object thing)
        {
            Transform at = thing is Component part && part != null ? part.transform : thing is GameObject go && go != null ? go.transform : null;
            // Things that belong to no ship, such as prefabs and sounds, stay.
            if (at == null || at.IsChildOf(ours) || at.root != ship) return value;
            if (type.IsInstanceOfType(unit)) return unit;
            if (type == typeof(Rigidbody)) return root.GetComponent<Rigidbody>();
            return type.IsAssignableFrom(typeof(UnitPart)) && typeof(UnitPart).IsAssignableFrom(type) ? root.GetComponent<UnitPart>() : null;
        }
        if (value is IList list)
        {
            Type inside = type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : typeof(object);
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null) list[i] = Rewired(list[i], inside, ours, ship, depth);
            return value;
        }
        // The game's own small classes inside a script. A struct comes boxed, so the changed box goes back in.
        if (depth < 4 && type.Assembly == typeof(Unit).Assembly && type.IsSerializable && !type.IsEnum) Rewire(value, type, ours, ship, depth + 1);
        return value;
    }
}
