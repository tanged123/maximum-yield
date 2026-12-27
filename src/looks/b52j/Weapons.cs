using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Looks.B52j;

/// <summary>
/// Turns the mod's weapons nose first. Version 0.9.2 hangs what is seen of a weapon turned by half a circle below the weapon itself,
/// so its bombs and missiles fly tail first, with the engine's flame at the nose. Only the drawing is turned, in the templates that
/// the game copies: how a weapon flies and hits stays the same. The AGM-154 is drawn the other way round and already right.
/// </summary>
internal static class Weapons
{
    /// <summary>What the mod calls the part that shows the weapon, and how its racks' keys start.</summary>
    private const string Model = "B52_model", Racks = "B52_", AlreadyRight = "B52_AGM154";

    private static readonly HashSet<WeaponMount> done = new HashSet<WeaponMount>();
    private static Look look;
    private static Part weapons;
    private static bool reported;

    internal static void Install(Harmony harmony, Look owner)
    {
        look = owner;
        weapons = new Part(owner, "weapons");
        harmony.Patch(Find.Method(typeof(WeaponMount), nameof(WeaponMount.Initialize)), postfix: Find.Own(typeof(Weapons), nameof(AfterInitialize)));
        harmony.Patch(Find.Method(typeof(Hardpoint), nameof(Hardpoint.SpawnMount)), prefix: Find.Own(typeof(Weapons), nameof(BeforeSpawn)));
    }

    /// <summary>The game goes through all racks once they are loaded, before any is shown.</summary>
    private static void AfterInitialize(WeaponMount __instance) => Try(__instance);

    /// <summary>For a rack that was added later.</summary>
    private static void BeforeSpawn(Loadout.Mount mount) => Try(mount.WeaponMount);

    private static bool Ours(string key) =>
        key != null && key.StartsWith(Racks, StringComparison.Ordinal) && !key.StartsWith(AlreadyRight, StringComparison.Ordinal);

    private static void Try(WeaponMount rack)
    {
        if (weapons.Stopped || rack is null || !Ours(rack.jsonKey) || !done.Add(rack)) return;
        weapons.Do(() =>
        {
            // The weapons on the rack, and the one that flies after the launch.
            Turn(rack.prefab);
            if (rack.info != null) Turn(rack.info.weaponPrefab);
        });
    }

    private static void Turn(GameObject template)
    {
        if (template == null) return;
        foreach (MeshFilter shape in template.GetComponentsInChildren<MeshFilter>(true))
        {
            Transform part = shape.transform;
            // Several racks share a missile, and the Rapid Dragon plugin turns the two that it uses: what is right is left alone.
            if (part.name != Model || shape.sharedMesh == null || !Backwards(part.localRotation)) continue;
            part.localPosition = Place(part.localPosition, part.localScale, shape.sharedMesh.bounds.center);
            part.localRotation = Quaternion.identity;
            if (!reported) look.Say("weapons: turned nose first");
            reported = true;
        }
    }

    private static bool Backwards(Quaternion rotation) => (rotation * Vector3.forward).z < -.9f;

    /// <summary>Where the part goes so that the middle of its mesh stays in its place when half a circle is taken back.</summary>
    private static Vector3 Place(Vector3 place, Vector3 scale, Vector3 middle) =>
        place - 2f * new Vector3(scale.x * middle.x, 0f, scale.z * middle.z);
}
