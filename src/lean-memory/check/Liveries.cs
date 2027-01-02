// Tries ViewedLiveries.cs and VortexPaint.cs on the mods' real code, outside the game: liveries.exe <folder with the mods' DLLs>
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using LeanMemory;
using UnityEngine;

internal static unsafe class Liveries
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static bool failed;

    private static void That(bool right, string what)
    {
        Console.WriteLine((right ? "ok    " : "FAIL  ") + what);
        failed |= !right;
    }

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            string file = new[] { "lib", ".", args[0] }.Select(folder => Path.GetFullPath(Path.Combine(folder, name))).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        Run(args[0]);
        return failed ? 1 : 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string folder)
    {
        MethodInfo paths = AccessTools.Method(typeof(Paths), "SetExecutablePath");
        paths.Invoke(null, paths.GetParameters().Select((_, i) => i == 0 ? (object)Path.Combine(Path.GetTempPath(), "lean-memory-check", "NuclearOption.exe") : null).ToArray());
        foreach (string jet in (string[])AccessTools.Field(typeof(ViewedLiveries), "Jets").GetValue(null))
        {
            Type liveries = Directory.GetFiles(folder, "*.dll").Select(file => Load(file).GetType(jet)).FirstOrDefault(type => type != null);
            if (liveries == null) That(false, jet + " isn't in any of these DLLs");
            else Visit(liveries);
        }
        Vortex(Load(Path.Combine(folder, "VortexConventional.dll")));
    }

    private static Assembly Load(string file) =>
        AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(one => one.GetName().Name == Path.GetFileNameWithoutExtension(file)) ?? Assembly.LoadFrom(Path.GetFullPath(file));

    private static Texture2D Picture(string name) => new Texture2D(4, 4) { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };

    private static Material Paint(string name, params Texture2D[] worn)
    {
        var paint = (Material)Engine.New<Material>();
        paint.name = name;
        paint.hideFlags = HideFlags.DontUnloadUnusedAsset;
        for (int i = 0; i < worn.Length; i++) Engine.Set(paint, "_Worn" + i, worn[i]);
        return paint;
    }

    /// <summary>A mission has shown the first two liveries. The encyclopedia shows the third, and finds no pictures for the fourth.</summary>
    private static void Visit(Type liveries)
    {
        FieldInfo palettes = liveries.GetFields(Static).Single(field => field.Name.ToLowerInvariant() == "palettes");
        bool tiles = palettes.FieldType == typeof(Material[,]);
        if (palettes.GetValue(null) == null) palettes.SetValue(null, new Material[4]);
        var list = (Array)palettes.GetValue(null);
        Texture2D relief = Picture("relief"), old = Picture("old"), seen = Picture("seen"), damage = Picture("damage");
        Material basic = Paint("base", relief), first = Paint("first", relief, old), viewed = Paint("viewed", relief, seen, damage);
        FieldInfo bases = liveries.GetFields(Static).FirstOrDefault(field => field.Name == "baseAirframe" || field.Name == "BaseAirframeTiles");
        if (bases != null && tiles) ((Material[])bases.GetValue(null))[0] = basic;
        else bases?.SetValue(null, basic);
        Action<int, Material> put = (livery, paint) => { if (tiles) list.SetValue(paint, livery, 0); else list.SetValue(paint, livery); };
        Func<int, object> at = livery => tiles ? list.GetValue(livery, 0) : list.GetValue(livery);

        Type[] all = AccessTools.GetTypesFromAssembly(liveries.Assembly);
        var shelves = new List<Dictionary<string, Texture2D>>();
        foreach (FieldInfo field in new[] { liveries.GetField("Textures", Static), all.FirstOrDefault(type => type.Name == "EmbeddedTextures")?.GetField("Cache", Static) })
            if (field != null) shelves.Add((Dictionary<string, Texture2D>)field.GetValue(null));
        var repaired = (Dictionary<Texture, Texture>)all.Where(type => type.Name == "Paint").Select(type => type.GetField("Maps", Static)).FirstOrDefault(field => field != null)?.GetValue(null);

        var shelf = new ViewedLiveries.Shelf(liveries);
        put(0, basic);
        put(1, first);
        foreach (Dictionary<string, Texture2D> pictures in shelves) { pictures["relief"] = relief; pictures["old"] = old; }
        shelf.Remember();
        put(2, viewed);
        put(3, basic);
        foreach (Dictionary<string, Texture2D> pictures in shelves) { pictures["seen"] = seen; pictures["damage"] = damage; }
        if (repaired != null) repaired[damage] = null;
        (int materials, int textures) = shelf.LetGo();

        Func<UnityEngine.Object, bool> held = one => (one.hideFlags & HideFlags.DontUnloadUnusedAsset) != 0;
        bool right = at(0) == (object)basic && at(1) == (object)first && at(2) == null && at(3) == (object)basic && materials == 1;
        right &= held(basic) && held(first) && !held(viewed) && held(relief) && held(old);
        right &= shelves.Count > 0 && shelves.All(pictures => pictures["relief"] == relief && pictures["old"] == old && !pictures.ContainsKey("seen") && pictures.ContainsKey("damage") == (repaired != null));
        right &= !held(seen) && held(damage) == (repaired != null) && textures == (repaired != null ? 1 : 2);
        That(right, liveries.FullName + ": what the encyclopedia showed is let go of, the rest stays" + (repaired == null ? "" : ", and so do repaired damage pictures"));
    }

    private static void Vortex(Assembly mod)
    {
        Type pixels = AccessTools.GetTypesFromAssembly(mod).Single(type => type.Name == "Fs20PaintPixels");
        var regions = (int[][])AccessTools.Field(pixels, "Regions").GetValue(null);
        var clean = AccessTools.MethodDelegate<Func<byte[], int, int, byte[]>>(AccessTools.DeclaredMethod(pixels, "Clean"));
        foreach (int[] size in new[] { new[] { 64, 64 }, new[] { 1024, 1024 }, new[] { 2048, 2048 }, new[] { 2048, 1024 }, new[] { 4096, 4096 } })
        {
            int width = size[0], height = size[1];
            var picture = new byte[width * height * 4];
            new System.Random(width + height).NextBytes(picture);
            byte[] theirs = clean(picture, width, height), before = (byte[])picture.Clone();
            int changed;
            fixed (byte* first = picture) changed = VortexPaint.Clean(first, width, height, regions);
            int counted = 0;
            for (int i = 0; i < before.Length; i += 4)
                if (before[i] != theirs[i] || before[i + 1] != theirs[i + 1] || before[i + 2] != theirs[i + 2]) counted++;
            That(picture.SequenceEqual(theirs) && changed == counted && changed > 0, "FS-20, " + width + " x " + height + ": the same picture as the mod's own, " + changed + " pixels changed");
        }

        Type plugin = AccessTools.GetTypesFromAssembly(mod).Single(type => type.GetCustomAttributes<BepInPlugin>().Any(about => about.GUID == "fs20vortexfamily"));
        var info = (PluginInfo)Activator.CreateInstance(typeof(PluginInfo), true);
        AccessTools.Property(typeof(PluginInfo), "Instance").SetValue(info, System.Runtime.Serialization.FormatterServices.GetUninitializedObject(plugin));
        Chainloader.PluginInfos["fs20vortexfamily"] = info;
        var harmony = new Harmony("check");
        VortexPaint.Install(harmony);
        That(harmony.GetPatchedMethods().Single().Name == "Clean", "FS-20: everything this needs of the mod is there");
    }
}
