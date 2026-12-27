// Lets the mod build its real model outside the game with the plugin in place, then cuts it up with the mod's own damage code.
// run.sh prepares the stand-in for Unity. Arguments: the mod's DLL, the folder with the plugin's .bin files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;
using BepInEx.Logging;
using HarmonyLib;
using Kr44Looks;
using MaximumYield.Shared;
using UnityEngine;
using Plugin = Kr44Looks.Plugin;

internal static class Check
{
    private static int failures;
    private static readonly List<string> warnings = new List<string>();

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Files(args[1]);
        Model(Assembly.LoadFrom(args[0]), args[1]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Files(string folder)
    {
        for (int sheet = Paint.First; sheet <= Paint.Last; sheet++)
            foreach (string kind in Liveries.Names.Concat(new[] { "relief", "gloss" }))
            {
                (TextureFormat format, int size, byte[] pixels) = Paint.Read(PackedFile.Take(Path.Combine(folder, kind + "_" + sheet + ".bin")));
                int expected = 0;
                for (int s = size; s >= 1; s /= 2) expected += Math.Max(1, s / 4) * Math.Max(1, s / 4) * 16;
                bool right = pixels.Length == expected && format == (kind == "relief" ? TextureFormat.BC5 : TextureFormat.BC7);
                if (!right || kind == "gloss") That(right, $"{kind}_{sheet}: {format}, {size} pixels, every smaller size is there");
            }
        int faces = 0, wrong = 0;
        List<Shapes.Shape> shapes = Shapes.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        foreach (Shapes.Shape shape in shapes)
        {
            Vector3[] p = shape.Points, n = shape.Normals;
            if (shape.Triangles.Length % 3 != 0 || shape.Triangles.Any(i => i >= p.Length) || p.Concat(n).Any(v => !(v.magnitude < 30f))) That(false, shape.Part + "/" + shape.Name + " is whole");
            for (int i = 0; i < shape.Triangles.Length; i += 3, faces++)
            {
                int a = shape.Triangles[i], b = shape.Triangles[i + 1], c = shape.Triangles[i + 2];
                if (Vector3.Dot(Vector3.Cross(p[b] - p[a], p[c] - p[a]), n[a] + n[b] + n[c]) < 0f) wrong++;
            }
        }
        // The materials show both sides of a face, so a few that look the other way, as in the mod, do no harm.
        That(wrong < faces / 100, $"{shapes.Count} shapes, {faces} faces, {wrong} look away from their lit side");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Model(Assembly mod, string folder)
    {
        Type type = mod.GetType("Pala144.Model");
        Transform before = Prototype(Activator.CreateInstance(type));
        int parts = before.GetComponentsInChildren<MeshFilter>(true).Length;

        Plugin.Log = new ManualLogSource("check");
        Plugin.Log.LogEvent += (_, e) =>
        {
            Console.WriteLine("      " + e.Level + ": " + e.Data.ToString().Split('\n')[0]);
            if (e.Level == LogLevel.Warning) warnings.Add(e.Data.ToString());
        };
        var harmony = new Harmony("check");
        Liveries.Install(harmony, folder);
        Shapes.Install(harmony, folder);
        object model = Activator.CreateInstance(type);
        Transform after = Prototype(model);
        Shapes.Change(after);
        Paint.Change(model, folder);
        MeshFilter[] filters = after.GetComponentsInChildren<MeshFilter>(true);
        That(filters.Length == parts + 1, $"{parts} parts as before, and the floor under the windshield");
        That(filters.All(f => !Fake.Destroyed.Contains(f.sharedMesh)), "no part has lost its shape");
        That(filters.Where(f => f.sharedMesh.name.Contains("1001")).All(f => f.sharedMesh.isReadable && f.sharedMesh.tangents.Length == f.sharedMesh.vertexCount), "the hull can still be cut up");

        Material[] worn = filters.Select(f => f.GetComponent<MeshRenderer>().sharedMaterial).Distinct().ToArray();
        string[] slots = { "_BaseMap", "_BumpMap", "_MetallicGlossMap" };
        That(worn.All(m => slots.All(s => m.GetTexture(s) == null || !Fake.Destroyed.Contains(m.GetTexture(s)))), "no material shows a picture that is gone");
        Material[] ours = worn.Where(m => m.name.CompareTo("144 1001") >= 0 && m.name.CompareTo("144 1006") < 0).ToArray();
        That(ours.Length >= 5 && ours.All(m => slots.All(s => m.GetTexture(s).name.StartsWith("KR-44 Looks"))), $"our paint on {ours.Length} materials");
        That(ours.All(m => Fake.Get<bool>(m.GetTexture("_BumpMap"), "linear") && !Fake.Get<bool>(m.GetTexture("_BaseMap"), "linear")), "colours as colours, relief as numbers");

        Worn(mod, model, worn, folder);

        Damage(mod.GetType("Pala144.Fracture"), after);
        Muzzle(mod);

        // Another version of the mod: one shape has other corners.
        object changed = Activator.CreateInstance(type);
        Transform strange = Prototype(changed);
        MeshFilter[] theirs = strange.GetComponentsInChildren<MeshFilter>(true);
        MeshFilter other = theirs.Last(f => f.sharedMesh.name.Contains("1001"));
        other.sharedMesh.vertices = new Vector3[3];
        Mesh[] shapesBefore = theirs.Select(f => f.sharedMesh).ToArray();
        bool refused = false;
        try { Shapes.Change(strange); }
        catch (InvalidDataException) { refused = true; }
        That(refused && theirs.Select(f => f.sharedMesh).SequenceEqual(shapesBefore), "another version of the mod keeps all of its own shapes");
        That(warnings.Count == 0, "no warnings");
    }

    /// <summary>Has the mod make its other liveries, once with our files and once with a folder that lacks them.</summary>
    private static void Worn(Assembly mod, object model, Material[] worn, string folder)
    {
        var fakes = new Harmony("fakes");
        fakes.Patch(AccessTools.Method(typeof(PackedPicture), "Create"), new HarmonyMethod(typeof(Check), nameof(Create)));
        fakes.Patch(AccessTools.Method(typeof(PackedPicture), "Write"), new HarmonyMethod(typeof(Check), nameof(Write)));
        fakes.Patch(AccessTools.Method(typeof(PackedPicture), "HandOver"), new HarmonyMethod(typeof(Check), nameof(Skip)));
        fakes.Patch(AccessTools.Method(AccessTools.Inner(typeof(Liveries), "Loader"), "Create"), new HarmonyMethod(typeof(Check), nameof(Skip)));

        Type type = mod.GetType("Pala144.Paint");
        object paint = FormatterServices.GetUninitializedObject(type);
        FieldInfo made = AccessTools.Field(type, "cache");
        made.SetValue(paint, AccessTools.Field(model.GetType(), "paintCache").GetValue(model));
        MethodInfo resolve = AccessTools.Method(type, "Resolve");
        Material[] sheets = Enumerable.Range(Paint.First, 5).Select(s => worn.First(m => m.name.StartsWith("144 " + s))).ToArray();
        Func<int, Material[]> wear = index => sheets.Select(m => (Material)resolve.Invoke(paint, new object[] { m, index })).ToArray();
        Func<Material, string> picture = m => m.GetTexture("_BaseMap").name;

        foreach (int index in new[] { 1, 2 })
        {
            Material[] livery = wear(index);
            That(livery.Select(picture).SequenceEqual(sheets.Select(picture)), Liveries.Names[index] + " starts with the first livery's colours");
            That(wear(index).SequenceEqual(livery), "a second aircraft shares its materials");
            int steps = Finish();
            That(steps == 10, $"its five sheets take ten steps, one a frame ({steps})");
            That(Enumerable.Range(0, 5).All(i => picture(livery[i]) == $"KR-44 Looks {Liveries.Names[index]}_{Paint.First + i}"), "and then show our colours");
            wear(index);
            That(!Liveries.Continue(), "the next aircraft has nothing to wait for");
        }
        That(sheets.Select(picture).All(n => n.StartsWith("KR-44 Looks original")), "the first livery keeps its own");
        var doors = new Material(sheets[0]) { name = "144 1007 doors" };
        That(picture((Material)resolve.Invoke(paint, new object[] { doors, 1 })) == "KR44.Breakwater.Color.1007.png" && !Liveries.Continue(), "the doors get the mod's");

        AccessTools.Field(typeof(Liveries), "folder").SetValue(null, "nowhere");
        made.SetValue(paint, new[] { new Dictionary<Material, Material>(), new Dictionary<Material, Material>() });
        Material[] without = wear(1);
        Finish();
        That(without.Select(picture).All(n => n.StartsWith("KR44.Breakwater.Color.")) && warnings.Count == 5, "without our files the livery gets the mod's colours, and the log says so");
        warnings.Clear();
        AccessTools.Field(typeof(Liveries), "folder").SetValue(null, folder);
    }

    private static int Finish()
    {
        FieldInfo waiting = AccessTools.Field(typeof(Liveries), "waiting");
        int steps = 0;
        for (int i = 0; i < 6000; i++, Thread.Sleep(5))
        {
            if (((IEnumerable<object>)waiting.GetValue(null)).Any(w => ((PackedPicture)AccessTools.Field(w.GetType(), "Picture").GetValue(w)).Waiting)) steps++;
            if (!Liveries.Continue()) return steps;
        }
        return -1;
    }

    private static bool Create(ref Texture2D ___texture, string ___name)
    {
        ___texture = Fake.New<Texture2D>();
        ___texture.name = ___name;
        return false;
    }
    private static bool Write() { return false; }
    private static bool Skip() { return false; }

    private static Transform Prototype(object model) => ((GameObject)AccessTools.Field(model.GetType(), "Prototype").GetValue(model)).transform;

    /// <summary>The cuts of the mod's own test at the start of the game, and a few more.</summary>
    private static void Damage(Type type, Transform model)
    {
        Cut(type, model, "WingL", 0f, 5.6f, 0f, 0f, mesh => mesh.bounds.min.x > -6.15f);
        Cut(type, model, "RearCoverR", .68f, 0f, 0f, 0f, null);
        Cut(type, model, "Airframe", 0f, 0f, 0f, 1.12f, null);
        Cut(type, model, "Airframe", 0f, 0f, 7.6f, 0f, null);
        Cut(type, model, "Airframe", 0f, 0f, 3.55f, 0f, mesh => mesh.bounds.min.z > -4.1f);
        Cut(type, model, "HullNose", 1f, 0f, 0f, 0f, null);
        Cut(type, model, "HullFore", 1f, 0f, 0f, 0f, null);
        Cut(type, model, "InnerBody", 0f, 0f, 3.55f, 0f, null);
    }

    private static void Cut(Type type, Transform model, string part, float hole, float span, float length, float cockpit, Func<Mesh, bool> wanted)
    {
        Transform group = model.Find(part);
        object fracture = AccessTools.Constructor(type, new[] { typeof(Transform), typeof(int), typeof(Action<Transform, Vector3, Mesh>) }).Invoke(new object[] { group, 7, null });
        MethodInfo apply = AccessTools.Method(type, "Apply");
        bool cut = (bool)apply.Invoke(fracture, new object[] { hole, span, length, false, cockpit, Vector3.zero });
        Mesh[] left = group.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).Where(m => m.vertexCount > 0).ToArray();
        That(cut && left.Length > 0 && (wanted == null || left.All(wanted)), $"the mod cuts {part} as it should (hole {hole}, span {span}, length {length}, cockpit {cockpit})");
        apply.Invoke(fracture, new object[] { 0f, 0f, 0f, false, 0f, Vector3.zero });
    }

    /// <summary>The muzzle's place in the plugin is the one the mod uses.</summary>
    private static void Muzzle(Assembly mod)
    {
        var place = (Vector3)AccessTools.Method(mod.GetType("Pala144.Stations"), "Deck").Invoke(null, new object[] { 0.9375f, 3.254f, -6.62f });
        That((place - (Vector3)AccessTools.Field(typeof(Shapes), "Muzzle").GetValue(null)).magnitude < 1e-4f, "the gun's muzzle is where the plugin looks for it");
    }
}
