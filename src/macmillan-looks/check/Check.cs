// Runs the plugin on the mods' real code outside the game, with stand-ins for Unity's objects. run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using MacmillanLooks;
using MaximumYield.Shared;
using UnityEngine;
using Plugin = MacmillanLooks.Plugin;

internal static class Check
{
    private static int failures;

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Run(args);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string[] args)
    {
        AccessTools.Field(typeof(Plugin), "Folder").SetValue(null, args[0]);
        AccessTools.Field(typeof(Plugin), "Log").SetValue(null, new ManualLogSource("check"));
        Fakes.Install();
        foreach (Jet jet in Jet.All)
        {
            Console.WriteLine(jet.Name);
            Aircraft(jet, args[1]);
        }
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static void Aircraft(Jet jet, string mods)
    {
        Assembly mod = Mod(jet, mods);
        That(mod != null, "its mod is there, under the id we ask for");
        if (mod == null) return;
        foreach (string picture in jet.Liveries.Select(l => l.picture).Distinct().Concat(new[] { jet.Relief, jet.Gloss })) Whole(picture);
        if (jet.Model == null)
        {
            Look.Patch(new Harmony("looks"), mod, jet);
            That(true, "the mod has the method we follow");
            Liveries(jet, mod);
            return;
        }
        var theirs = ReadModel(mod);
        Data.Part[] all = Data.ReadParts(jet.Shapes);
        Shapes(jet, all, theirs);
        BreakFaces(mod, all, theirs);          // before our own patches, because it calls the mod's method with an empty aircraft
        Look.Patch(new Harmony("looks"), mod, jet);
        That(true, "the mod has the methods we follow");
        Swap(jet, mod, all, theirs);
        Liveries(jet, mod);
    }

    private static Assembly Mod(Jet jet, string mods)
    {
        foreach (string file in Directory.GetFiles(mods, "*.dll"))
        {
            using (var read = Mono.Cecil.AssemblyDefinition.ReadAssembly(file))
                if (!read.MainModule.Types.SelectMany(t => t.CustomAttributes).Any(a => a.AttributeType.Name == nameof(BepInPlugin) && (string)a.ConstructorArguments[0].Value == jet.Mod)) continue;
            return Assembly.LoadFrom(file);
        }
        return null;
    }

    private static void Whole(string file)
    {
        using (var reader = new BinaryReader(new GZipStream(File.OpenRead(Path.Combine(Plugin.Folder, file)), CompressionMode.Decompress)))
        {
            int format = reader.ReadByte(), size = reader.ReadUInt16(), length = reader.ReadInt32(), expected = 0;
            for (int s = size; s >= 1; s /= 2) expected += Math.Max(1, s / 4) * Math.Max(1, s / 4) * 16;
            That(size == 4096 && length == expected && reader.ReadBytes(length + 1).Length == length, $"{file}: {(format == 7 ? "BC7" : "DXT5")}, {size} pixels, every smaller size is there");
        }
    }

    /// <summary>A part as the mod has it.</summary>
    private sealed class Theirs
    {
        internal Vector3[] Points;
        internal int Bends, Backward;
    }

    private static void Shapes(Jet jet, Data.Part[] all, Dictionary<(string, string), Theirs> theirs)
    {
        That(all.Length > 40 && all.Select(a => (a.Group, a.Name)).Distinct().Count() == all.Length, $"{jet.Shapes}: {all.Length} parts, each once, {all.Sum(a => a.Faces.Length) / 3} faces");
        int bad = 0;
        foreach (Data.Part one in all)
        {
            bool fits = theirs.TryGetValue((one.Group, one.Name), out Theirs old) && old.Points.Length == one.Before && old.Bends == 0;
            bool whole = one.Faces.Length > 0 && one.Faces.Length % 3 == 0 && one.Faces.All(i => i < one.Points.Length);
            bool numbers = one.Points.All(p => p.magnitude < 60f) && one.Normals.All(n => Math.Abs(n.magnitude - 1f) < 0.01f);
            int wrong = Backward(one.Points, one.Normals, one.Faces.Select(i => (int)i).ToArray());
            float grown = fits ? Math.Abs(Size(one.Points) - Size(old.Points)) : 0f;
            if (fits && whole && numbers && wrong <= old.Backward && grown < 0.1f) continue;
            bad++;
            That(false, $"{one.Group}/{one.Name}: fits {fits}, whole {whole}, numbers {numbers}, {wrong} faces lit from behind ({old?.Backward} in the mod), {grown:0.00} m larger or smaller");
        }
        That(bad == 0, "every part fits the mod's own, is whole, about as large, and has no more faces lit from behind");
    }

    private static float Size(Vector3[] points)
    {
        Vector3 low = points[0], high = points[0];
        foreach (Vector3 p in points) { low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
        return (high - low).magnitude;
    }

    /// <summary>How many faces are lit from behind.</summary>
    private static int Backward(Vector3[] points, Vector3[] normals, int[] faces)
    {
        int wrong = 0;
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = points[faces[i]], face = Vector3.Cross(points[faces[i + 1]] - a, points[faces[i + 2]] - a);
            if (Vector3.Dot(face, normals[faces[i]] + normals[faces[i + 1]] + normals[faces[i + 2]]) < -1e-9f) wrong++;
        }
        return wrong;
    }

    private static readonly Dictionary<int, (string part, int points)> skins = new Dictionary<int, (string, int)>();
    private static readonly HashSet<int> used = new HashSet<int>();

    private static bool NoteSkin(int id, string name, int expected) { skins[id] = (name, expected); return false; }

    private static bool NotePanel(int[] refs) { used.UnionWith(refs); return false; }

    /// <summary>The faces that close a break name their corners by number in the mod's own parts. Our parts must still have a point at each.</summary>
    private static void BreakFaces(Assembly mod, Data.Part[] all, Dictionary<(string, string), Theirs> theirs)
    {
        skins.Clear();
        used.Clear();
        Type seams = mod.GetType("FleetBalance.FleetSeams", true), builder = mod.GetType("FleetBalance.FleetSeams+Builder", true);
        var notes = new Harmony("notes");
        MethodInfo skin = AccessTools.Method(builder, "Skin"), panel = AccessTools.Method(builder, "Panel");
        notes.Patch(skin, prefix: new HarmonyMethod(typeof(Check), nameof(NoteSkin)));
        notes.Patch(panel, prefix: new HarmonyMethod(typeof(Check), nameof(NotePanel)));
        MethodInfo[] lists = seams.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.ReturnType == typeof(void) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == builder).ToArray();
        foreach (MethodInfo list in lists) list.Invoke(null, new[] { FormatterServices.GetUninitializedObject(builder) });
        notes.UnpatchSelf();
        That(lists.Length == 1 && skins.Count > 0 && used.Count > 0, $"breaks: the mod names {used.Count} corners on {skins.Count} parts");
        float most = 0f;
        int changed = 0;
        foreach (KeyValuePair<int, (string part, int points)> one in skins)
        {
            Data.Part ours = all.SingleOrDefault(a => a.Name == one.Value.part);
            if (ours == null) continue;
            changed++;
            Vector3[] old = theirs[(ours.Group, ours.Name)].Points;
            if (ours.Before != one.Value.points) That(false, $"breaks: {ours.Name} has {ours.Before} points, the mod expects {one.Value.points}");
            foreach (int corner in used.Where(u => u >> 20 == one.Key).Select(u => u & 0xFFFFF)) most = Math.Max(most, ours.Points.Min(p => (p - old[corner]).magnitude));
        }
        That(changed > 0 && most < 0.001f, $"breaks: our {changed} of these parts still have a point at every corner, at most {most * 1000f:0.00} mm away");
    }

    /// <summary>Lets the plugin change stand-ins for the mod's meshes, through the mod's own list of groups.</summary>
    private static void Swap(Jet jet, Assembly mod, Data.Part[] all, Dictionary<(string, string), Theirs> theirs)
    {
        Type type = mod.GetType(jet.Model, true);
        object model = AccessTools.CreateInstance(type);
        That(AccessTools.Field(type, "Actors").GetValue(model) is System.Collections.IDictionary, "the model lists its groups the way we read them");
        That(AccessTools.Method(AccessTools.Inner(type, "Actor"), "MeshesByName")?.ReturnType == typeof(Dictionary<string, Mesh>), "a group hands out its meshes by name");
        MethodInfo after = AccessTools.Method(typeof(Look), "AfterLoad");
        foreach (bool same in new[] { false, true })
        {
            Fakes.Meshes = theirs.ToDictionary(t => t.Key, t => Fakes.Mesh(t.Value.Points.Length));
            if (!same) Fakes.Meshes[(all.Last().Group, all.Last().Name)] = Fakes.Mesh(3);
            after.Invoke(null, new[] { model, (object)AccessTools.Method(type, "Load") });
            int changed = Fakes.Meshes.Values.Count(m => Fakes.Changed.Contains(m));
            if (same) That(changed == all.Length, $"the plugin changes {changed} meshes");
            else That(changed == 0, "a mod with one other part keeps all of its own shapes");
        }
    }

    /// <summary>Compares the names of the materials with the mod's own list of liveries, or with the texts in its code if it has none.</summary>
    private static void Names(Jet jet, Assembly mod)
    {
        Type paint = mod.GetType(jet.Paint, true);
        if (AccessTools.DeclaredMethod(paint, "EnsureCatalogLoaded") is MethodInfo load)
        {
            load.Invoke(null, null);
            string[] ids = ((Array)AccessTools.Field(paint, "catalog").GetValue(null)).Cast<object>().Select(l => (string)AccessTools.Field(l.GetType(), "Id").GetValue(l)).ToArray();
            That(ids.Length == jet.Liveries.Length && ids.Skip(1).Zip(jet.Liveries.Skip(1), (id, l) => l.material.EndsWith(" Livery " + id + " ", StringComparison.Ordinal)).All(ok => ok),
                $"the mod's list has the same {ids.Length} liveries in the same order");
            return;
        }
        string code = string.Join("\n", Strings(mod.Location));
        That(jet.Liveries.All(l => l.material.TrimEnd().Split(new[] { " Livery " }, StringSplitOptions.None).All(part => code.Contains(part))), "the mod uses the material names that we look for");
    }

    private static void Liveries(Jet jet, Assembly mod)
    {
        MethodInfo palette = AccessTools.Method(mod.GetType(jet.Paint), "CreatePalette");
        Names(jet, mod);
        for (int index = 0; index < jet.Liveries.Length; index++)
        {
            Material skin = Fakes.Paint(jet.Liveries[index].material + "(check)", "_Basecolor", "_Livery", "_Normal", "_Metallic");
            Look.AfterPalette(index, skin, palette);
            for (int i = 0; i < 4000 && Pictures.Continue(); i++) Thread.Sleep(5);
            Dictionary<string, Texture> worn = Fakes.Of(skin);
            That(worn.Count == 4 && worn.Values.All(t => t != null) && worn["_Livery"] == Pictures.Get(jet.Liveries[index].picture) && worn["_Basecolor"] == worn["_Livery"]
                && worn["_Normal"] == Pictures.Get(jet.Relief) && worn["_Metallic"] == Pictures.Get(jet.Gloss), $"livery {index + 1}: its material gets our picture, relief and gloss");
        }
        Material fallback = Fakes.Paint(jet.Liveries[0].material, "_Basecolor");
        Look.AfterPalette(2, fallback, palette);
        That(Fakes.Of(fallback)["_Basecolor"] == null, "the first livery's material is left alone when it stands in for another");
    }

    /// <summary>Every text in the mod's code.</summary>
    private static IEnumerable<string> Strings(string file)
    {
        using (var read = Mono.Cecil.AssemblyDefinition.ReadAssembly(file))
            foreach (Mono.Cecil.TypeDefinition type in read.MainModule.GetTypes())
                foreach (Mono.Cecil.MethodDefinition method in type.Methods.Where(m => m.HasBody))
                    foreach (var step in method.Body.Instructions)
                        if (step.Operand is string text) yield return text;
    }

    /// <summary>Reads the model inside the mod the way its own code does, but keeps only what the check needs.</summary>
    private static Dictionary<(string, string), Theirs> ReadModel(Assembly mod)
    {
        var found = new Dictionary<(string, string), Theirs>();
        string resource = mod.GetManifestResourceNames().Single(n => n.EndsWith(".airframe.gz", StringComparison.Ordinal));
        using (var reader = new BinaryReader(new GZipStream(mod.GetManifestResourceStream(resource), CompressionMode.Decompress)))
        {
            Func<string> Text = () => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            Func<int, Vector3[]> Vectors = n => Enumerable.Range(0, n).Select(_ => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle())).ToArray();
            reader.ReadBytes(4);
            for (int groups = reader.ReadInt32(); groups > 0; groups--)
            {
                string group = Text();
                for (int pivots = reader.ReadInt32(); pivots > 0; pivots--) { Text(); reader.ReadBytes(44); }
                for (int parts = reader.ReadInt32(); parts > 0; parts--)
                {
                    string name = Text();
                    Text();
                    reader.ReadInt32();
                    int points = reader.ReadInt32();
                    Vector3[] places = Vectors(points), normals = Vectors(points);
                    reader.ReadBytes(8 * points);
                    int[] faces = Enumerable.Range(0, reader.ReadInt32()).Select(_ => reader.ReadInt32()).ToArray();
                    int bends = reader.ReadInt32();
                    for (int i = 0; i < bends; i++) { Text(); Vectors(points); if (reader.ReadBoolean()) Vectors(points); }
                    found[(group, name)] = new Theirs { Points = places, Bends = bends, Backward = Backward(places, normals, faces) };
                }
                for (int clips = reader.ReadInt32(); clips > 0; clips--)
                {
                    Text();
                    for (int tracks = reader.ReadInt32(); tracks > 0; tracks--)
                    {
                        reader.ReadInt32();
                        bool turns = reader.ReadInt32() == 1;
                        reader.ReadBytes((turns ? 16 : 12) * reader.ReadInt32());
                    }
                }
            }
        }
        return found;
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    /// <summary>Keeps what Unity would hold natively.</summary>
    private static class Fakes
    {
        private static readonly Dictionary<object, Dictionary<string, Texture>> materials = new Dictionary<object, Dictionary<string, Texture>>(new ByReference());
        private static readonly Dictionary<object, string> names = new Dictionary<object, string>(new ByReference());
        private static readonly Dictionary<object, int> points = new Dictionary<object, int>(new ByReference());

        internal static Dictionary<(string, string), Mesh> Meshes;
        internal static readonly HashSet<object> Changed = new HashSet<object>(new ByReference());

        internal static Dictionary<string, Texture> Of(Material material) => materials[material];

        internal static Material Paint(string name, params string[] pictures)
        {
            Material material = New<Material>();
            names[material] = name;
            materials[material] = pictures.ToDictionary(p => p, p => (Texture)null);
            return material;
        }

        internal static Mesh Mesh(int count)
        {
            Mesh mesh = New<Mesh>();
            points[mesh] = count;
            return mesh;
        }

        internal static void Install()
        {
            var harmony = new Harmony("fakes");
            Action<MethodBase, string> fake = (method, with) => harmony.Patch(method, new HarmonyMethod(typeof(Fakes), with));
            fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(Name));
            fake(AccessTools.Method(typeof(Material), "SetTexture", new[] { typeof(string), typeof(Texture) }), nameof(SetTexture));
            fake(AccessTools.Method(typeof(Material), "HasTexture", new[] { typeof(string) }), nameof(HasTexture));
            fake(AccessTools.Method(typeof(PackedPicture), "Create"), nameof(NewPicture));
            fake(AccessTools.Method(typeof(PackedPicture), "Write"), nameof(Skip));
            fake(AccessTools.Method(typeof(PackedPicture), "HandOver"), nameof(Skip));
            fake(AccessTools.Method(AccessTools.Inner(typeof(Pictures), "Loader"), "Create"), nameof(Skip));
            fake(AccessTools.Method(typeof(Look), "Meshes"), nameof(Listed));
            fake(AccessTools.Method(typeof(Look), "Fits"), nameof(Fits));
            fake(AccessTools.Method(typeof(Look), "Change"), nameof(Change));
        }

        private static bool Name(object __instance, ref string __result) { names.TryGetValue(__instance, out __result); return false; }
        private static bool SetTexture(Material __instance, string name, Texture value) { materials[__instance][name] = value; return false; }
        private static bool HasTexture(Material __instance, string name, ref bool __result) { __result = materials[__instance].ContainsKey(name); return false; }
        private static bool NewPicture(ref Texture2D ___texture) { ___texture = New<Texture2D>(); return false; }
        private static bool Listed(ref Dictionary<(string, string), Mesh> __result) { __result = Meshes; return false; }
        private static bool Fits(Mesh mesh, Data.Part ours, ref bool __result) { __result = points[mesh] == ours.Before; return false; }
        private static bool Change(Mesh mesh) { Changed.Add(mesh); return false; }
        private static bool Skip() => false;

        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
