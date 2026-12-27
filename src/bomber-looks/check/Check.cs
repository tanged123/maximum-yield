// Runs the plugin on the game's real livery code outside the game, with stand-ins for Unity's objects.
// run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using BomberLooks;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;
using Plugin = BomberLooks.Plugin;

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
        Files();
        Liveries();
        BorrowedParts();
        TheLancer(args[1]);
        Ahead();
        Start(args[0]);
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static void Files()
    {
        foreach (Look look in Look.All)
        {
            foreach (string file in look.Liveries.Values.Concat(new[] { look.Relief, look.Gloss })) Whole(file);
            if (look.Shapes == null) continue;
            Data.Addition[] additions = Data.ReadAdditions(Data.Unpack(look.Shapes));
            That(additions.Length > 0 && additions.Select(a => a.Path).Distinct().Count() == additions.Length, $"{look.Shapes}: {additions.Length} parts, each once");
            foreach (Data.Addition one in additions)
            {
                bool whole = one.Faces.Length + one.Moves.Length > 0 && one.Faces.Length % 3 == 0 && one.Faces.All(i => i < one.Points.Length) && one.Before + one.Points.Length < 65535;
                bool numbers = one.Points.All(p => p.magnitude < 60f) && one.Normals.All(n => Math.Abs(n.magnitude - 1f) < 0.01f) && one.Places.All(p => p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f);
                int wrong = Backward(one.Points, one.Normals, one.Faces);
                bool across = one.Normals.All(n => Math.Abs(Vector3.Dot(n, Shapes.Across(n))) < 0.01f);
                That(whole && numbers && across && wrong == 0, $"{look.Files} {one.Path}: {one.Faces.Length / 3} whole faces that look to their lit side{(one.Moves.Length > 0 ? $", {one.Moves.Sum(m => m.faces.Length)} of the mod's move on the sheet" : "")}{(wrong > 0 ? $", but {wrong} do not" : "")}");
            }
            // The Centurion's file also holds the bare model, whose hull hangs one step lower than the aircraft's own.
            That(additions.All(a => !a.Path.Equals(look.Files, StringComparison.OrdinalIgnoreCase) && !a.Path.StartsWith("/")), $"{look.Shapes}: no part of a bare model");
            // Both sides of the Praetor's hull share their paint, so near and far away its right side needs a piece of its own for the name.
            string[] turned = look == Look.Praetor ? new[] { "fuselage_F", "fuselage_F/fuselage_F_lod1" } : new string[0];
            That(additions.Where(a => a.Moves.Length > 0).Select(a => a.Path).OrderBy(p => p).SequenceEqual(turned)
                && additions.SelectMany(a => a.Moves).All(m => m.faces.Length > 0 && m.faces.Distinct().Count() == m.faces.Length && m.by.magnitude < 1.5f), $"{look.Files}: {turned.Length} parts have faces that move on the sheet");
        }
    }

    private static void Whole(string file)
    {
        byte[] all = Data.Unpack(file);
        int size = BitConverter.ToUInt16(all, 1), expected = 0;
        for (int s = size; s >= 1; s /= 2) expected += Math.Max(1, s / 4) * Math.Max(1, s / 4) * 16;
        That((all[0] == 7 || all[0] == 3) && size == 4096 && BitConverter.ToInt32(all, 3) == expected && all.Length == 7 + expected, $"{file}: {(all[0] == 7 ? "BC7" : "DXT5")}, {size} pixels, every smaller size is there");
    }

    /// <summary>What is done early or in the background, so that an aircraft that appears doesn't hold up the game.</summary>
    private static void Ahead()
    {
        const string file = "b1b_dyess.bin";
        byte[] all = Data.Unpack(file);
        Fakes.Written = new byte[all.Length - 7];
        var picture = new PackedPicture(Path.Combine(Plugin.Folder, file), file, false);
        int steps = 0;
        for (int i = 0; i < 4000 && picture.Texture == null; i++, Thread.Sleep(5))
            if (picture.Waiting)
            {
                picture.Step();
                steps++;
            }
        That(picture.Texture != null && steps == 2 && !picture.Waiting, "a picture takes the game's thread two steps");
        That(Fakes.Written.SequenceEqual(all.Skip(7)), "and every byte of it arrives in its place");
        Fakes.Written = null;

        string cut = Path.Combine(Path.GetTempPath(), "bomber-looks-cut.bin");
        File.WriteAllBytes(cut, File.ReadAllBytes(Path.Combine(Plugin.Folder, file)).Take(1 << 20).ToArray());
        var broken = new PackedPicture(cut, "cut", false);
        bool said = false;
        for (int i = 0; i < 4000 && !said; i++, Thread.Sleep(5))
            try { if (broken.Waiting) broken.Step(); }
            catch (Exception problem) when (problem is EndOfStreamException || problem is IOException || problem is InvalidDataException) { said = true; }
        File.Delete(cut);
        That(said && broken.Texture == null, "a picture that is cut off is reported, and nothing wears it");

        That(MissionLoading.Compile(typeof(Plugin).Assembly).Count() > 20, "every method of the plugin can be compiled ahead");
        That(AccessTools.Method(typeof(GameManager), nameof(GameManager.SetGameState)).GetParameters().Single().Name == "gameState", "the game still says when a mission starts to load");
    }

    /// <summary>
    /// The plugin's own start, as the mod loader calls it, with the real Harmony and the B-1B's mod loaded. Harmony calls methods
    /// with some names by itself, so the parts have to be started here together and not one by one.
    /// </summary>
    private static void Start(string data)
    {
        AccessTools.Field(typeof(Paths), "<BepInExConfigPath>k__BackingField").SetValue(null, Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        PluginInfo lancer = Info(Path.Combine(data, "B1B.Lancer.dll"));
        Set(lancer, "Instance", Alive(AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "B1B.Lancer").GetTypes().Single(t => typeof(BaseUnityPlugin).IsAssignableFrom(t))));
        Chainloader.PluginInfos[Lancer.Mod] = lancer;
        var log = new ManualLogSource("start");
        var said = new List<string>();
        log.LogEvent += (_, line) => { if ((line.Level & (LogLevel.Error | LogLevel.Fatal | LogLevel.Warning)) != 0) said.Add(line.Data.ToString()); };
        var plugin = (Plugin)Alive(typeof(Plugin));
        Set(plugin, "Info", Info(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(data)), "BomberLooks.dll")));
        Set(plugin, "Logger", log);
        Set(plugin, "Config", new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false));
        MethodInfo awake = AccessTools.Method(typeof(Plugin), "Awake");
        Assembly mod = lancer.Instance.GetType().Assembly;
        var followed = new Dictionary<string, MethodBase>
        {
            ["the liveries"] = AccessTools.Method(typeof(LiveryBehaviour), "SetLivery"),
            ["the fittings"] = AccessTools.Method(typeof(Aircraft), nameof(Aircraft.Awake)),
            ["the B-1B's paint"] = AccessTools.Method(mod.GetType("B1B.B1BLiveries"), "CreatePalette"),
            ["the B-1B's shapes"] = AccessTools.Method(mod.GetType("B1B.B1BModel"), "Load"),
            ["the mission's loading"] = AccessTools.Method(typeof(GameManager), nameof(GameManager.SetGameState)),
        };
        Func<MethodBase, int> ours = method => Harmony.GetPatchInfo(method)?.Postfixes.Count(p => p.owner == Plugin.Guid) ?? 0;

        awake.Invoke(plugin, null);
        That(said.Count == 0, "the plugin starts without a warning" + string.Concat(said.Select(line => ": " + line)));
        foreach (KeyValuePair<string, MethodBase> one in followed) That(ours(one.Value) == 1, $"the start hooks up {one.Key}, once");

        // A second start fails at the shapes, which are there already. That must not cost the other parts.
        awake.Invoke(plugin, null);
        That(said.Count == 1 && said[0].StartsWith("The fittings stopped"), "a part that fails says so");
        That(ours(followed["the B-1B's paint"]) == 2 && ours(followed["the mission's loading"]) == 2, "and the parts after it still start");
    }

    private static PluginInfo Info(string location)
    {
        var info = (PluginInfo)FormatterServices.GetUninitializedObject(typeof(PluginInfo));
        Set(info, "Location", location);
        return info;
    }

    /// <summary>An object of Unity's that doesn't count as destroyed.</summary>
    private static object Alive(Type type)
    {
        object made = FormatterServices.GetUninitializedObject(type);
        AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(made, (IntPtr)1);
        return made;
    }

    private static void Set(object on, string property, object value) => AccessTools.Field(on.GetType(), $"<{property}>k__BackingField").SetValue(on, value);

    /// <summary>How many faces are lit from behind.</summary>
    private static int Backward(Vector3[] points, Vector3[] normals, ushort[] faces)
    {
        int wrong = 0;
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = points[faces[i]], face = Vector3.Cross(points[faces[i + 1]] - a, points[faces[i + 2]] - a);
            if (Vector3.Dot(face, normals[faces[i]] + normals[faces[i + 1]] + normals[faces[i + 2]]) < -1e-9f) wrong++;
        }
        return wrong;
    }

    /// <summary>The B-1B's mod is loaded for real, so its names are the ones in the version we have.</summary>
    private static void TheLancer(string file)
    {
        foreach (string picture in Lancer.Liveries.Concat(new[] { Lancer.Relief, Lancer.Gloss })) Whole(picture);
        Assembly mod = Assembly.LoadFrom(file);
        Lancer.Patch(new Harmony("lancer"), mod, true);
        That(true, "the B-1B's mod has the methods we follow");
        string[] shown = (string[])AccessTools.Field(mod.GetType("B1B.B1BLiveries"), "DisplayNames").GetValue(null);
        That(shown.Length == Lancer.Liveries.Length && shown[0].StartsWith("Dyess") && shown[1].StartsWith("Dark") && shown[2].Contains("Euro") && shown[3].Contains("White"), "its liveries are in our order");

        var theirs = new Dictionary<(string, string), (int points, int bends, int backward)>();
        var corners = new Dictionary<(string, string), Vector3[]>();
        ReadModel(mod, theirs, corners);
        Data.Replacement[] all = Data.ReadReplacements(Data.Unpack(Lancer.Shapes));
        That(all.Length > 40 && all.Select(a => (a.Group, a.Name)).Distinct().Count() == all.Length, $"{Lancer.Shapes}: {all.Length} parts, each once");
        foreach (Data.Replacement one in all)
        {
            bool fits = theirs.TryGetValue((one.Group, one.Name), out var old) && old.points == one.Before && old.bends == one.Bends.Length;
            bool whole = one.Faces.Length > 0 && one.Faces.Length % 3 == 0 && one.Faces.All(i => i < one.Points.Length) && one.Points.Length < 65535 && one.Bends.All(b => b.moves.Length == one.Points.Length && b.moves.All(m => m.magnitude < 1f));
            bool numbers = one.Points.All(p => p.magnitude < 60f) && one.Normals.All(n => Math.Abs(n.magnitude - 1f) < 0.01f);
            int wrong = Backward(one.Points, one.Normals, one.Faces);
            That(fits && whole && numbers && wrong <= old.backward, $"b1b {one.Group}/{one.Name}: fits the mod's part, {one.Before} points become {one.Points.Length}" + (wrong > 0 ? $", {wrong} faces lit from behind ({old.backward} in the mod)" : ""));
        }

        BreakFaces(mod, all, corners);

        for (int index = 0; index < Lancer.Liveries.Length; index++)
        {
            Material skin = Fakes.Paint($"B1B Airframe {index:00} (check)");
            foreach (string name in new[] { "_Basecolor", "_Livery", "_Normal", "_Metallic" }) Fakes.Of(skin)[name] = null;
            Lancer.AfterPalette(index, skin);
            Finish();
            That(Fakes.Of(skin).Values.All(t => t != null) && Fakes.Of(skin).Count == 4 && Fakes.Of(skin)["_Livery"] == Pictures.Get(Lancer.Liveries[index]), $"B-1B livery {index + 1}: its material gets our picture, relief and gloss");
        }
        Material fallback = Fakes.Paint("B1B Airframe 00 (check)");
        Lancer.AfterPalette(2, fallback);
        Finish();
        That(Fakes.Of(fallback).Count == 0, "the first livery's material is left alone when it stands in for another");
    }

    private static readonly Dictionary<int, (string part, int points)> skins = new Dictionary<int, (string, int)>();
    private static readonly HashSet<int> used = new HashSet<int>();

    private static bool NoteSkin(int id, string name, int expected) { skins[id] = (name, expected); return false; }

    private static bool NotePanel(int[] refs) { used.UnionWith(refs); return false; }

    /// <summary>The faces that close a break name their corners by number in the mod's own parts. Our parts must still have a point at each.</summary>
    private static void BreakFaces(Assembly mod, Data.Replacement[] all, Dictionary<(string, string), Vector3[]> corners)
    {
        Type seams = mod.GetType("FleetBalance.FleetSeams", true), builder = mod.GetType("FleetBalance.FleetSeams+Builder", true);
        MethodInfo skinning = AccessTools.Method(builder, "Skin");
        That(Harmony.GetPatchInfo(skinning)?.Prefixes.Count == 1, "breaks: the mod asks us for its own part's points");
        var notes = new Harmony("notes");
        // Without an aircraft there is nothing for our own step to find.
        notes.Unpatch(skinning, HarmonyPatchType.Prefix, "lancer");
        notes.Patch(skinning, prefix: new HarmonyMethod(typeof(Check), nameof(NoteSkin)));
        notes.Patch(AccessTools.Method(builder, "Panel"), prefix: new HarmonyMethod(typeof(Check), nameof(NotePanel)));
        AccessTools.Method(seams, "B1B_Lancer").Invoke(null, new[] { System.Runtime.Serialization.FormatterServices.GetUninitializedObject(builder) });
        That(skins.Count > 0 && used.Count > 0, $"breaks: the mod names {used.Count} corners on {skins.Count} parts");
        foreach (KeyValuePair<int, (string part, int points)> skin in skins)
        {
            Vector3[] old = corners[("B1B_Airframe", skin.Value.part)];
            Data.Replacement ours = all.Single(a => a.Group == "B1B_Airframe" && a.Name == skin.Value.part);
            float far = used.Where(u => u >> 20 == skin.Key).Select(u => old[u & 0xFFFFF]).Max(corner => ours.Points.Min(p => (p - corner).magnitude));
            That(ours.Before == skin.Value.points && old.Length == ours.Before && far < 0.001f, $"breaks: {skin.Value.part} still has a point at every corner, at most {far * 1000f:0.00} mm away");
        }
    }

    /// <summary>Reads the model inside the mod the way its own code does, but keeps only what the check needs.</summary>
    private static void ReadModel(Assembly mod, Dictionary<(string, string), (int, int, int)> found, Dictionary<(string, string), Vector3[]> corners)
    {
        string resource = mod.GetManifestResourceNames().Single(n => n.EndsWith("B1B.airframe.gz", StringComparison.Ordinal));
        BinaryReader reader = new BinaryReader(new System.IO.Compression.GZipStream(mod.GetManifestResourceStream(resource), System.IO.Compression.CompressionMode.Decompress));
        Func<string> Text = () => System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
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
                ushort[] faces = Enumerable.Range(0, reader.ReadInt32()).Select(_ => (ushort)reader.ReadInt32()).ToArray();
                int bends = reader.ReadInt32();
                for (int i = 0; i < bends; i++) { Text(); Vectors(points); if (reader.ReadBoolean()) Vectors(points); }
                corners[(group, name)] = places;
                found[(group, name)] = (points, bends, Backward(places, normals, faces));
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

    private static void Liveries()
    {
        Fakes.Install();
        new Harmony("check").PatchAll(typeof(Paint));

        foreach (bool flying in new[] { false, true })
        {
            string where = flying ? "in flight: " : "in the hangar: ";
            Material hull = Fakes.Paint("Centurion_skin (Instance)"), bay = Fakes.Paint("Centurion_gear (Instance)"), wing = Fakes.Paint("Centurion_skin (Instance)");
            // In flight the wing no longer hangs under the aircraft; only the game's own list of parts leads to it.
            LiveryBehaviour wearer = Fakes.Aircraft(flying, new[] { hull, bay }, new[] { wing });
            LiveryData livery = Fakes.Livery("centurion_pala_desert_camo");
            Texture2D old = livery.Texture;
            Wear(wearer, livery);
            if (!flying) That(Fakes.Of(hull)["_Livery"] == old, where + "the mod's livery shows until ours is unpacked");
            Finish();
            That(livery.Texture != old && Fakes.Of(hull)["_Livery"] == livery.Texture && Fakes.Of(wing)["_Livery"] == livery.Texture, where + "then every part wears ours");
            That(Fakes.Of(hull).ContainsKey("_Normal") && Fakes.Of(wing)["_Normal"] == Fakes.Of(hull)["_Normal"] && Fakes.Of(wing).ContainsKey("_Metallic"), where + "with our relief and gloss");
            That(!Fakes.Of(bay).ContainsKey("_Normal"), where + "the gear keeps its own");
        }

        foreach (string name in Look.Trident.Liveries.Keys)
        {
            Material skin = Fakes.Paint("PB22_skin (Instance)"), pit = Fakes.Paint("PB22_cockpit (Instance)");
            LiveryData livery = Fakes.Livery(name);
            Texture2D mods = livery.Texture;
            Look.Trident.On = false;
            Wear(Fakes.Aircraft(true, new[] { skin, pit }, new Material[0]), livery);
            Finish();
            bool off = livery.Texture == mods && !Fakes.Of(skin).ContainsKey("_Normal");
            Look.Trident.On = true;
            Wear(Fakes.Aircraft(true, new[] { skin, pit }, new Material[0]), livery);
            Finish();
            That(off && livery.Texture != mods && Fakes.Of(skin)["_Livery"] == livery.Texture && Fakes.Of(skin).ContainsKey("_Normal") && Fakes.Of(skin).ContainsKey("_Metallic") && !Fakes.Of(pit).ContainsKey("_Normal"),
                $"{name}: the hull wears ours, the cockpit keeps its own, and the switch leaves the mod's");
        }
        That(!Look.WithShapes.Contains(Look.Trident) && Look.WithShapes.Count() == 2, "the PB-22 keeps the mod's shapes");

        Material other = Fakes.Paint("Centurion_skin (Instance)");
        LiveryData theirs = Fakes.Livery("SomeWorkshopLivery");
        Texture2D picture = theirs.Texture;
        Wear(Fakes.Aircraft(false, new[] { other }, new Material[0]), theirs);
        Finish();
        That(theirs.Texture == picture && !Fakes.Of(other).ContainsKey("_Normal"), "a livery we don't know is left alone");

        Material again = Fakes.Paint("Centurion_skin (Instance)");
        LiveryData reloaded = Fakes.Livery("centurion_pala_desert_camo");
        Texture2D before = reloaded.Texture;
        Wear(Fakes.Aircraft(false, new[] { again }, new Material[0]), reloaded);
        That(reloaded.Texture != before && Fakes.Of(again)["_Livery"] == reloaded.Texture, "a livery the game loads again gets ours at once");
    }

    /// <summary>The Praetor's own patch looks for the livery's picture in its list of pairs, so ours must be in that list.</summary>
    private static void BorrowedParts()
    {
        foreach (string colour in new[] { "bdf_matte_gray", "bdf_forest_green", "pala_matte_black", "pala_desert_camo" })
        {
            LiveryData livery = Fakes.Livery("Praetor_" + colour);
            Material right = Fakes.Pair("Praetor_pair_" + colour, livery.Texture), wrong = Fakes.Pair("Praetor_pair_other", null);
            Fakes.Pairs = new[] { wrong, right };
            Wear(Fakes.Aircraft(false, new[] { Fakes.Paint("Praetor_skin (Instance)") }, new Material[0]), livery);
            Finish();
            That(Fakes.Of(right)["_Basecolor"] == livery.Texture && Fakes.Of(right).TryGetValue("_Livery", out Texture borrowed) && borrowed != null && borrowed != livery.Texture,
                $"Praetor {colour}: its borrowed Centurion parts find our Centurion picture");
            That(Fakes.Of(wrong)["_Basecolor"] == null, $"Praetor {colour}: the other pairs stay");
        }

        foreach (string name in new[] { "MY_Praetor_Sea", "MY_Praetor_Arctic" })
        {
            LiveryData livery = Fakes.Livery(name);
            Material theirs = Fakes.Pair("Praetor_pair_bdf_matte_gray", null);
            Fakes.Pairs = new[] { theirs };
            for (int wearer = 0; wearer < 2; wearer++)
            {
                Wear(Fakes.Aircraft(false, new[] { Fakes.Paint("Praetor_skin (Instance)") }, new Material[0]), livery);
                Finish();
            }
            Material[] list = Fakes.Pairs;
            That(list.Length == 2 && list[0] == theirs && Fakes.Of(theirs)["_Basecolor"] == null && Fakes.Of(list[1])["_Basecolor"] == livery.Texture
                && Fakes.Of(list[1])["_Livery"] is Texture picture && picture != livery.Texture, $"{name}: joins the list once, with its Centurion picture");
        }
        Fakes.Pairs = null;
    }

    private static void Wear(LiveryBehaviour wearer, LiveryData livery) => AccessTools.Method(typeof(LiveryBehaviour), "SetLivery").Invoke(wearer, new object[] { livery });

    private static void Finish()
    {
        for (int i = 0; i < 4000 && Pictures.Continue(); i++) Thread.Sleep(5);
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    /// <summary>Keeps what Unity would hold natively.</summary>
    private static class Fakes
    {
        private static readonly Dictionary<object, Dictionary<string, Texture>> materials = new Dictionary<object, Dictionary<string, Texture>>(new ByReference());
        private static readonly Dictionary<object, string> names = new Dictionary<object, string>(new ByReference());
        private static readonly Dictionary<object, Renderer[]> below = new Dictionary<object, Renderer[]>(new ByReference());
        private static readonly Dictionary<object, Material[]> worn = new Dictionary<object, Material[]>(new ByReference());

        /// <summary>The materials on the Praetor's list of pairs.</summary>
        internal static Material[] Pairs;

        /// <summary>Where a picture's bytes go, if anything wants to see them.</summary>
        internal static byte[] Written;

        internal static Dictionary<string, Texture> Of(Material material) => materials[material];

        internal static Material Paint(string name)
        {
            Material material = New<Material>();
            names[material] = name;
            materials[material] = new Dictionary<string, Texture>();
            return material;
        }

        internal static Material Pair(string name, Texture picture)
        {
            Material pair = Paint(name);
            materials[pair]["_Basecolor"] = picture;
            return pair;
        }

        internal static LiveryData Livery(string name)
        {
            LiveryData livery = New<LiveryData>();
            names[livery] = name;
            livery.Texture = New<Texture2D>();
            return livery;
        }

        internal static LiveryBehaviour Aircraft(bool flying, Material[] hull, Material[] wing)
        {
            Aircraft aircraft = New<Aircraft>();
            var parts = new List<UnitPart>();
            var renderers = new List<Renderer>();
            foreach (Material[] set in new[] { hull, wing })
            {
                if (set.Length == 0) continue;
                UnitPart part = New<AeroPart>();
                Renderer renderer = New<MeshRenderer>();
                worn[renderer] = set;
                below[part] = new[] { renderer };
                object damage = FormatterServices.GetUninitializedObject(AccessTools.Field(typeof(UnitPart), "damageMaterial").FieldType);
                AccessTools.Field(damage.GetType(), "renderers").SetValue(damage, new List<Renderer> { renderer });
                AccessTools.Field(typeof(UnitPart), "damageMaterial").SetValue(part, damage);
                parts.Add(part);
                if (!flying || set == hull) renderers.Add(renderer);
            }
            AccessTools.Field(typeof(Unit), "partLookup").SetValue(aircraft, parts);
            below[aircraft] = renderers.ToArray();
            LiveryBehaviour wearer = New<LiveryBehaviour>();
            wearer.Setup(aircraft);
            return wearer;
        }

        internal static void Install()
        {
            var harmony = new Harmony("fakes");
            Action<MethodBase, string> fake = (method, with) => harmony.Patch(method, new HarmonyMethod(typeof(Fakes), with));
            Type m = typeof(Material);
            fake(AccessTools.PropertyGetter(typeof(Renderer), "sharedMaterials"), nameof(Worn));
            fake(AccessTools.PropertyGetter(typeof(Renderer), "material"), nameof(First));
            fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(Name));
            fake(AccessTools.Method(m, "SetTexture", new[] { typeof(string), typeof(Texture) }), nameof(SetTexture));
            fake(AccessTools.Method(m, "HasTexture", new[] { typeof(string) }), nameof(HasTexture));
            fake(AccessTools.Method(m, "SetFloat", new[] { typeof(string), typeof(float) }), nameof(Skip));
            fake(AccessTools.Method(typeof(PackedPicture), "Create"), nameof(Create));
            fake(AccessTools.Method(typeof(PackedPicture), "Write"), nameof(Write));
            fake(AccessTools.Method(typeof(PackedPicture), "HandOver"), nameof(Skip));
            fake(AccessTools.Method(AccessTools.Inner(typeof(Pictures), "Loader"), "Create"), nameof(Skip));
            fake(AccessTools.Method(typeof(BomberLooks.Paint), "Renderers"), nameof(Below));
            fake(AccessTools.Method(typeof(BomberLooks.Pairs), "Entries"), nameof(Listed));
            fake(AccessTools.Method(typeof(BomberLooks.Pairs), "Add"), nameof(Join));
        }

        private static bool Worn(Renderer __instance, ref Material[] __result) { __result = worn[__instance]; return false; }
        private static bool First(Renderer __instance, ref Material __result) { __result = worn[__instance][0]; return false; }
        private static bool Name(object __instance, ref string __result) { names.TryGetValue(__instance, out __result); return false; }
        private static bool SetTexture(Material __instance, string name, Texture value) { materials[__instance][name] = value; return false; }
        private static bool HasTexture(Material __instance, string name, ref bool __result) { __result = materials[__instance].ContainsKey(name); return false; }
        private static bool Create(ref Texture2D ___texture) { ___texture = New<Texture2D>(); return false; }
        private static bool Write(byte[] block, int count, int at) { if (Written != null) Array.Copy(block, 0, Written, at, count); return false; }
        private static bool Listed(ref Material[] __result) { __result = Pairs; return false; }
        private static bool Join(string name, ref Material __result) { __result = Pair(name, null); Pairs = Pairs.Append(__result).ToArray(); return false; }
        private static bool Skip() => false;

        // Searching below an object is Unity's own; which objects are searched is what the plugin decides.
        private static bool Below(Aircraft aircraft, ref IEnumerable<Renderer> __result)
        {
            __result = below[aircraft].Concat(aircraft.partLookup.SelectMany(p => below[p])).Distinct().ToArray();
            return false;
        }

        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
