// Runs the plugin outside the game: its hooks on the real Eroge Weapon Pack, the shape of the boxes, how they stand in the bays, and
// the numbers of the racks. run.sh stubs Unity's native calls first, so nothing here can show how a box looks or falls in the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;
using RapidDragon;
using UnityEngine;

internal static class Check
{
    private static int failures;

    private static int Main(string[] args)
    {
        Boxes();
        Bays();
        Numbers();
        Pack(args[0]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static void Boxes()
    {
        foreach (int rows in new[] { 2, 3 })
        {
            var crate = new Crate(3, rows);
            foreach (var part in new[] { ("box", crate.Box()), ("straps", crate.Straps()), ("yoke", Crate.Yoke()) })
            {
                Shape shape = part.Item2;
                int wrong = 0;
                for (int i = 0; i < shape.Faces.Count; i += 3)
                {
                    Vector3 a = shape.Points[shape.Faces[i]], face = Vector3.Cross(shape.Points[shape.Faces[i + 1]] - a, shape.Points[shape.Faces[i + 2]] - a);
                    if (!(Vector3.Dot(face, shape.Normals[shape.Faces[i]]) > 0f)) wrong++;
                }
                // A closed block's faces, taken from any point, enclose a positive volume when they look outwards.
                double volume = 0;
                for (int i = 0; i < shape.Faces.Count; i += 3) volume += Vector3.Dot(shape.Points[shape.Faces[i]], Vector3.Cross(shape.Points[shape.Faces[i + 1]], shape.Points[shape.Faces[i + 2]])) / 6.0;
                That(wrong == 0 && volume > 0 && shape.Points.All(p => !float.IsNaN(p.x + p.y + p.z)), $"{crate.Missiles} missiles, {part.Item1}: {shape.Faces.Count / 3} faces look outwards");
            }
            Vector3[] points = crate.Box().Points.ToArray();
            That(points.Min(p => p.z) >= Crate.Rear - .001f && points.Max(p => p.z) <= Crate.Front + .001f, "it is as long as the bays reckon with");
            That(points.Min(p => p.y) >= -crate.Height * .5f - .001f, "nothing sticks out below the platform");

            // The folded JASSM: .31 m to each side, .26 below and .55 above the middle of its body, where the tail fin ends.
            Vector3[] seats = Enumerable.Range(0, crate.Missiles).Select(crate.Seat).ToArray();
            That(seats.Distinct().Count() == crate.Missiles, crate.Missiles + " seats");
            That(seats.All(s => Mathf.Abs(s.x) + .31f < crate.Width * .5f - .04f), "missiles clear the side walls");
            That(seats.Min(s => s.y) - .26f > -crate.Height * .5f + .1f && seats.Max(s => s.y) + .55f < crate.Height * .5f, "missiles clear the platform and the lid");
            That(seats.All(a => seats.All(b => a == b || Mathf.Abs(a.x - b.x) > .62f || Mathf.Abs(a.y - b.y) > .51f)), "missiles clear each other");
        }
    }

    private static void Bays()
    {
        // The room that Eroge's pallets take up in the same bays: width, height, from the ramp to the front.
        var room = new Dictionary<string, (float width, float height, float back, float front)> { ["CargoJet1"] = (6.14f, 2.38f, -9.1f, 8.7f), ["Aryx_CargoPlane1"] = (3.8f, 1.82f, -10.8f, 2.5f) };
        foreach (Bay bay in Bay.All)
        {
            var crate = new Crate(Bay.Columns, bay.Rows);
            Vector3[] places = Enumerable.Range(0, bay.Boxes).Select(bay.Place).ToArray();
            var free = room[bay.Key];
            float wide = crate.Width + .22f;
            That(places.All(p => Mathf.Abs(p.x) + wide * .5f <= free.width * .5f + .001f) && crate.Height <= free.height, $"{bay.Key}: {bay.Boxes} boxes of {crate.Missiles} fit its width and height");
            That(places.All(p => p.z + Crate.Rear >= free.back && p.z + Crate.Front <= free.front), $"{bay.Key}: they fit its length");
            That(places.All(a => places.All(b => a == b || Mathf.Abs(a.x - b.x) >= wide || Mathf.Abs(a.z - b.z) >= Crate.Front - Crate.Rear)), $"{bay.Key}: they don't touch each other");
            That(places.Zip(places.Skip(1), (a, b) => b.z >= a.z).All(x => x), $"{bay.Key}: the box at the ramp leaves first");
        }
        That(Load.All.SelectMany(load => Bay.All.Select(bay => bay.RackKey(load))).Distinct().Count() == 4, "every rack has its own key");
    }

    private static T Make<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static void Numbers()
    {
        var definition = Make<MissileDefinition>();
        definition.mass = 1021f;
        definition.value = 1.5f;
        var missile = Make<Missile>();
        missile.definition = definition;
        typeof(GameObject).GetField("Fake").SetValue(null, new Func<object, Type, object>((_, type) => type == typeof(Missile) ? (object)missile : type.IsArray ? Array.CreateInstance(type.GetElementType(), 0) : null));

        var single = Make<WeaponInfo>();
        single.weaponPrefab = Make<GameObject>();
        single.costPerRound = 1.5f;
        var rack = Make<WeaponMount>();
        rack.info = Make<WeaponInfo>();
        rack.info.weaponPrefab = single.weaponPrefab;
        rack.info.weaponName = "Rapid Dragon JASSM-ER";
        rack.prefab = Make<GameObject>();

        Type kind = typeof(Racks).GetNestedType("Rack", BindingFlags.NonPublic);
        object entry = Activator.CreateInstance(kind, true);
        foreach (var field in new (string, object)[] { ("Missile", single), ("Load", Load.All[0]), ("Boxes", 5), ("Missiles", 9) })
            kind.GetField(field.Item1, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(entry, field.Item2);
        ((System.Collections.IDictionary)AccessTools.Field(typeof(Racks), "Ours").GetValue(null)).Add(rack, entry);

        new Harmony("check").Patch(AccessTools.Method(typeof(WeaponMount), "Initialize"), postfix: new HarmonyMethod(typeof(Hooks), "AfterInitialize"));
        rack.Initialize();
        That(rack.ammo == 5 && Mathf.Abs(rack.info.costPerRound - 13.5f) < .001f && Mathf.Abs(rack.mass - 5f * (9f * 1021f + 900f)) < 1f, $"after the game's own set-up a rack still counts whole boxes: {rack.ammo} x {rack.info.costPerRound}M, {rack.mass} kg");
        That(rack.mountName == "Rapid Dragon \u00b7 5 x 9 AGM-158B JASSM-ER", "its name: " + rack.mountName);
    }

    /// <summary>The names that the pack's own code looks for on a pallet. A new version that wants others would drop our boxes wrongly.</summary>
    private static void Pack(string file)
    {
        Assembly.LoadFrom(file);
        That(DropSystem.Find() == null, "Eroge Weapon Pack has all parts of the drop: " + (DropSystem.Find() ?? "none missing"));
        Hooks.Patch(new Harmony("check.pack"));
        That(Harmony.GetPatchInfo(DropSystem.Registered)?.Postfixes.Count == 1 && Harmony.GetPatchInfo(DropSystem.Named)?.Postfixes.Count == 1, "its two steps are followed");

        using (ModuleDefinition pack = ModuleDefinition.ReadModule(file))
        {
            Func<string, string, HashSet<string>> words = (type, method) => new HashSet<string>(pack.GetType("ErogeWeaponPack.Wt42." + type).Methods.Where(m => m.Name == method && m.HasBody)
                .SelectMany(m => m.Body.Instructions).Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand));
            That(words("LoongRound", "Fire").Contains("Cassette") && words("LoongRound", "get_Capacity").Contains("Cassette/Cells"), "a round is still a Cassette with Cells");
            That(words("LoongDrop", "Begin").SetEquals(new[] { "Cells", "Bridle" }), "the drop still looks for Cells and Bridle");
            That(words("LoongDrop", "Deploy").Contains("Yoke"), "and for the Yoke");
        }
    }
}
