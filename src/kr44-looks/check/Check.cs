// Lets the mod build its real model outside the game with the plugin in place, then cuts it up with the mod's own damage code.
// run.sh prepares the stand-in for Unity. Arguments: the mod's DLL, the folder with the plugin's .bin files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using Kr44Looks;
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
            foreach (string kind in Paint.Liveries.Concat(new[] { "relief", "gloss" }))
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
            Console.WriteLine("      " + e.Level + ": " + e.Data);
            if (e.Level == LogLevel.Warning) warnings.Add(e.Data.ToString());
        };
        var harmony = new Harmony("check");
        Paint.Install(harmony, folder);
        Shapes.Install(harmony, folder);
        object model = Activator.CreateInstance(type);
        Transform after = Prototype(model);
        Shapes.Change(after);
        Paint.Change(model);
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

        MethodInfo load = AccessTools.Method(mod.GetType("Pala144.Paint"), "Load");
        foreach (int index in new[] { 1, 2 })
            That(Enumerable.Range(1001, 5).All(sheet => ((Texture2D)load.Invoke(null, new object[] { index, sheet })).name == $"KR-44 Looks {Paint.Liveries[index]}_{sheet}"), "our colours for " + Paint.Liveries[index]);
        That(!((Texture2D)load.Invoke(null, new object[] { 1, 1007 })).name.StartsWith("KR-44 Looks"), "the doors keep the mod's");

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
