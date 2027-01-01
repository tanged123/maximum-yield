using System;
using System.Linq;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The micromissile: a short range heat seeker, made from the game's IRM-S2 with its seeker and flight. It is smaller, reaches less
/// far, does less damage and turns harder. Thirty-two of them sit in the engine humps and leave through the top.
/// </summary>
internal static class Micromissiles
{
    internal const int NetworkId = 1318588467;
    /// <summary>The first letter of a loaded missile's name says on which side it is.</summary>
    internal const string Sides = "RL";

    private const string Key = "MY_FR88_micromissiles", MissileKey = "MY_micromissile", Donor = "AAM3_single_internal";
    private const float Mass = 12f, Price = .1f, Reach = 5000f, Thrust = .75f, Turn = 1.3f, Damage = .8f, FrameMass = 60f;
    private const float RailDelay = .3f, RailSpeed = 14f, RailLength = 1.2f, Tilt = 12f;
    private const string Text = "Small heat-seeking missile for close range. One does little, so they are fired in numbers, but no more than four at the same target at a time.";

    internal static WeaponMount Mount { get; private set; }
    internal static MissileDefinition Definition { get; private set; }
    internal static WeaponInfo Info { get; private set; }

    internal static WeaponMount Build(Shapes shapes, Paint paint, Transform templates)
    {
        if (!Encyclopedia.WeaponLookup.TryGetValue(Donor, out WeaponMount donor)) throw new InvalidOperationException($"the game has no {Donor} any more");
        Info = UnityEngine.Object.Instantiate(donor.info);
        Info.name = "MY_micromissile_info";
        Info.weaponName = "Micromissile";
        Info.shortName = "MICRO";
        Info.description = Text;
        Info.fireInterval = .18f;
        Info.blastDamage = Damage * (float)AccessTools.Field(typeof(Missile), "blastYield").GetValue(Smallest());
        Info.pierceDamage = 0f;
        Info.targetRequirements.maxRange = Reach;
        Info.effectiveness.antiAir = .7f;
        Info.effectiveness.antiMissile = 0f;
        Info.weaponPrefab = MakeMissile(donor.info.weaponPrefab, templates, Meshes.Make(shapes.Pieces.Single(piece => piece.Part == "missile_R")), paint.Parts);

        var prefab = new GameObject(Key);
        prefab.transform.SetParent(templates, false);
        prefab.AddComponent<MicroLoad>();
        GameObject sample = donor.prefab.GetComponentInChildren<MountedMissile>(true).gameObject;
        // One from the right, one from the left, from front to back.
        for (int i = 0; i < 2 * shapes.Cells.Length; i++)
        {
            float[] cell = shapes.Cells[i / 2];
            GameObject one = UnityEngine.Object.Instantiate(sample, prefab.transform, false);
            one.name = $"{Sides[i % 2]} micromissile {i / 2}";
            // It waits below the doors, nose a little up.
            one.transform.localPosition = new Vector3(i % 2 == 0 ? cell[0] : -cell[0], cell[1] - .15f, cell[2]);
            one.transform.localRotation = Quaternion.Euler(-Tilt, 0f, 0f);
            one.transform.localScale = Vector3.one;
            Undress(one);
            foreach (Collider collider in one.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            MountedMissile missile = one.GetComponent<MountedMissile>();
            missile.info = Info;
            missile.priority = i;
            Set(missile, "railDirection", MountedMissile.RailDirection.Up);
            Set(missile, "railDelay", RailDelay);
            Set(missile, "railSpeed", RailSpeed);
            Set(missile, "railLength", RailLength);
        }

        Mount = UnityEngine.Object.Instantiate(donor);
        Mount.name = Mount.jsonKey = Key;
        Mount.prefab = prefab;
        Mount.info = Info;
        Mount.ammo = 2 * shapes.Cells.Length;
        Mount.emptyMass = FrameMass;
        Mount.emptyCost = 0f;
        Mount.drag = Mount.emptyDrag = Mount.RCS = Mount.emptyRCS = 0f;
        Mount.sortWeapons = false;
        Mount.missileBay = true;
        Mount.Initialize();
        // The game doesn't count parts of a switched-off template.
        Mount.ammo = 2 * shapes.Cells.Length;
        Mount.info = Info;
        Mount.mass = FrameMass + Mount.ammo * Mass;
        Mount.mountName = $"Micromissile x{Mount.ammo}";
        return Mount;
    }

    /// <summary>The game's smallest heat seeker, which soldiers fire from the shoulder. A micromissile does less than that.</summary>
    private static Missile Smallest() => Encyclopedia.Lookup.TryGetValue("SAM_IR1", out UnitDefinition found) && found.unitPrefab.TryGetComponent(out Missile missile)
        ? missile : throw new InvalidOperationException("the game has no IRM-S1 any more");

    private static GameObject MakeMissile(GameObject donor, Transform templates, Mesh shape, Material material)
    {
        GameObject made = UnityEngine.Object.Instantiate(donor, templates, false);
        made.name = MissileKey;
        made.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
        Missile missile = made.GetComponent<Missile>();
        Definition = UnityEngine.Object.Instantiate((MissileDefinition)((Unit)missile).definition);
        Definition.name = Definition.jsonKey = MissileKey;
        Definition.unitName = Definition.bogeyName = "Micromissile";
        Definition.code = "MICRO";
        Definition.description = Text;
        Definition.unitPrefab = made;
        Definition.mass = Mass;
        Definition.value = Price;
        Definition.length = 1.24f;
        Definition.width = Definition.height = .11f;
        ((Unit)missile).definition = Definition;

        Set(missile, "info", Info);
        Set(missile, "blastYield", Info.blastDamage);
        Set(missile, "pierceDamage", 0f);
        Scale(missile, "maxTurnRate", Turn);
        // Its flight is worked out with the IRM-S2's weight, so only a weaker motor makes it reach less far.
        foreach (object motor in (Array)AccessTools.Field(typeof(Missile), "motors").GetValue(missile)) Scale(motor, "thrust", Thrust);

        Undress(made);
        var body = new GameObject("body") { layer = made.layer };
        body.transform.SetParent(made.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = shape;
        body.AddComponent<MeshRenderer>().sharedMaterial = material;
        made.SetActive(true);
        return made;
    }

    /// <summary>
    /// Takes the IRM-S2's own shape away for good. Merely switched off, it was drawn again in the game, on top of the closed doors.
    /// Its smoke and light stay.
    /// </summary>
    private static void Undress(GameObject missile)
    {
        foreach (LODGroup levels in missile.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(levels);
        foreach (Renderer renderer in missile.GetComponentsInChildren<Renderer>(true))
            if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) UnityEngine.Object.DestroyImmediate(renderer);
        foreach (MeshFilter filter in missile.GetComponentsInChildren<MeshFilter>(true)) UnityEngine.Object.DestroyImmediate(filter);
    }

    private static void Set(object on, string field, object value) => AccessTools.Field(on.GetType(), field).SetValue(on, value);

    private static void Scale(object on, string field, float by)
    {
        var found = AccessTools.Field(on.GetType(), field);
        found.SetValue(on, (float)found.GetValue(on) * by);
    }
}
