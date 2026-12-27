// Runs the plugin's own work outside the game: the packed files, the landing gear's movement against the one that model/hit.py
// proved to be free of collisions, and what happens to a livery. run.sh stubs Unity's native calls first.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;
using BepInEx.Logging;
using HarmonyLib;
using MaximumYield.Shared;
using Su25Fixes;
using UnityEngine;
using Plugin = Su25Fixes.Plugin;

internal static class Check
{
    /// <summary>The game's parts of the Su-25 0.1.0 that something visible hangs on, the middle of the aircraft first.</summary>
    private static readonly string[] Parts = { "", "nose", "cockpit", "fuselage_F", "fuselage_R", "tail", "vstab_R", "hstab_L", "hstab_R", "wing1_L", "wing1_R", "wing2_L", "wing2_R", "wing3_L", "wing3_R", "wingtip_L", "wingtip_R", "engine_L", "engine_R" };

    /// <summary>What the mod wears on its outside. A star stands for Left and Right.</summary>
    private static readonly string[] Outside = ("Fuselage Tail Cockpit CanopyArch CanopyArchInner CanopyGlass FrontArch FrontArchInner FrontGlass AntennasFuselage AntennasNose AntennasTail Chaffs Gun Optics Ladder LadderExtract Step "
        + "GearBoxNose LightRed LightGreen Wing* Engine* EngineIntakes* EngineNozzle* EngineExhaust* Flares* Intake* Turbine* GearBox* HorizontalStabilizer* Airbrake* AirbrakeUp1* AirbrakeUp2* AirbrakeDown1* AirbrakeDown2* "
        + "LightBoxLanding* LightLanding* Pylon1* Pylon2* Pylon3* Pylon4* Pylon5* Slat1* Slat2* Slat3* Slat4* Slat5*")
        .Split(' ').SelectMany(n => n.EndsWith("*") ? new[] { n.TrimEnd('*') + "Left", n.TrimEnd('*') + "Right" } : new[] { n }).ToArray();

    private static int failures;

    private static int Main()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Pictures();
        Shapes_();
        Pieces();
        Movement();
        Clock();
        Game();
        Liveries();
        Ahead();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Pictures()
    {
        foreach (var picture in new[] { ("skin.bin", 4096, TextureFormat.BC7), ("relief.bin", 4096, TextureFormat.DXT5), ("gloss.bin", 2048, TextureFormat.DXT5), ("gear_paint.bin", 2048, TextureFormat.BC7), ("gear_gloss.bin", 1024, TextureFormat.DXT5) })
        {
            string file = picture.Item1;
            int wanted = picture.Item2;
            TextureFormat kind = picture.Item3;
            (TextureFormat format, int size, byte[] pixels) = Data.ReadPicture(Data.Unpack(file));
            int expected = 0;
            for (int s = size; s >= 1; s /= 2) expected += Math.Max(1, s / 4) * Math.Max(1, s / 4) * 16;
            That(size == wanted && format == kind && pixels.Length == expected, $"{file}: {format}, {size} pixels, every smaller size is there");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Shapes_()
    {
        Data.Model[] hull = Data.ReadModels(Data.Unpack("hull.bin")), gear = Data.ReadModels(Data.Unpack("gear.bin"));
        That(hull.Count(m => m.Part == Breakup.Whole) == 8 && hull.Select(m => m.Name).Distinct().Count() == hull.Length - hull.Count(m => m.Name.StartsWith(Breakup.Inside)) + hull.Where(m => m.Name.StartsWith(Breakup.Inside)).Select(m => m.Name).Distinct().Count(), "eight whole shapes, and every piece has its own name");
        That(gear.All(m => "NLRB".IndexOf(m.Name[m.Name.Length - 1]) >= 0) && gear.Select(m => m.Name).Distinct().Count() == gear.Length, "every part of the gear has its side and its own name");
        That(gear.Count(m => m.Skin) == 8, "eight doors wear the aircraft's skin");
        foreach (Data.Model model in hull.Concat(gear))
        {
            bool whole = model.Faces.Length > 0 && model.Faces.Length % 3 == 0 && model.Faces.All(i => i < model.Points.Length);
            int wrong = 0, total = model.Faces.Length / 3;
            for (int i = 0; i < model.Faces.Length; i += 3)
            {
                Vector3 a = model.Points[model.Faces[i]], face = Vector3.Cross(model.Points[model.Faces[i + 1]] - a, model.Points[model.Faces[i + 2]] - a);
                if (face.magnitude > 1e-9f && Vector3.Dot(face / face.magnitude, model.Normals[model.Faces[i]] + model.Normals[model.Faces[i + 1]] + model.Normals[model.Faces[i + 2]]) < -.3f) wrong++;
            }
            bool numbers = model.Points.Concat(model.Normals).All(v => !float.IsNaN(v.x + v.y + v.z) && v.magnitude < 12f) && (model.Name.StartsWith(Breakup.Inside, StringComparison.Ordinal) || model.Places.All(p => p.x > -.01f && p.x < 1.01f && p.y > -.01f && p.y < 1.01f));
            // A wheel's faces also have to look away from the middle of the tyre's own ring. If both they and their normals were turned
            // round, the check above would not notice, and the game would draw the tyre inside out.
            if (model.Part.EndsWith("heel", StringComparison.Ordinal) && model.Name.StartsWith("Wheel", StringComparison.Ordinal)) That(Volume(model) > 0f, $"{model.Name}: the outside of the tyre faces out");
            // The mod has a few faces of its own that are turned the wrong way.
            That(whole && numbers && wrong <= total / 50, $"{model.Name}: {total} whole faces, {wrong} look away from their lit side");
        }
    }

    /// <summary>What comes off with which of the game's parts, and that both sides of a cut show their insides when it opens.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Pieces()
    {
        That(Outside.Length == 75, $"{Outside.Length} visible shapes in the mod");
        That(Outside.All(n => Parts.Contains(Skin.PlaceOf(n))), "every visible shape hangs on one of the game's parts");
        Data.Model[] pieces = Data.ReadModels(Data.Unpack("hull.bin")).Where(m => m.Part != Breakup.Whole).ToArray();
        Data.Model[] skins = pieces.Where(m => m.Skin).ToArray(), insides = pieces.Where(m => !m.Skin).ToArray();
        That(pieces.All(m => Parts.Contains(m.Part)), "every piece hangs on one of the game's parts");
        That(skins.All(m => Outside.Contains(Breakup.Source(m.Name)) && m.Name == Breakup.Source(m.Name) + Breakup.Cut + m.Part), "and was cut from a shape of the mod");
        That(insides.Select(m => m.Part).Distinct().Count() == insides.Length && skins.All(m => insides.Any(i => i.Part == m.Part)), $"all {insides.Length} parts that are cut are closed inside");
        That(insides.All(i => Breakup.Hiding(i.Name).All(n => Parts.Contains(n) && n != i.Part)), "every inside is hidden by other parts of the game");
        foreach (string pair in new[] { "nose cockpit", "cockpit fuselage_F", "fuselage_R tail", "tail vstab_R", "wing1_L wing2_L", "wing2_L wing3_L", "wing1_R wing2_R", "wing2_R wing3_R", "wing1_L engine_L", "wing1_R engine_R", "hstab_L tail", "fuselage_F wing1_L" })
        {
            string[] ends = pair.Split(' ');
            // The tail's sides are whole where a tailplane was, so only the tailplane has an open end there.
            bool one = Opens(insides, ends[0], ends[1]), other = ends[0].StartsWith("hstab") || Opens(insides, ends[1], ends[0]);
            That(one && other, $"{ends[0]} and {ends[1]}: open ends show when they part");
        }
        // Both sides of a cut follow the same line, so each skin's edge there lies on the other's.
        foreach (var cut in new[] { ("Fuselage|nose", "Fuselage|cockpit"), ("Fuselage|tail", "Fuselage|fuselage_R"), ("Tail|tail", "Tail|vstab_R"), ("WingLeft|wing2_L", "WingLeft|wing3_L"), ("WingRight|wing1_R", "WingRight|wing2_R"), ("EngineLeft|engine_L", "EngineLeft|wing1_L") })
        {
            var first = new HashSet<Vector3>(skins.Single(m => m.Name == cut.Item1).Points);
            int shared = skins.Single(m => m.Name == cut.Item2).Points.Distinct().Count(first.Contains);
            That(shared > 60, $"{cut.Item1} and {cut.Item2} meet without a gap, at {shared} points");
        }
    }

    private static bool Opens(Data.Model[] insides, string part, string lost) => insides.Any(i => i.Part == part && Breakup.Hiding(i.Name).Contains(lost));

    /// <summary>Above zero if a shape's faces, seen from outside, run the way that Unity draws (clockwise). A tyre is open only towards its hub.</summary>
    private static float Volume(Data.Model model)
    {
        Vector3 middle = model.Points.Aggregate(Vector3.zero, (sum, p) => sum + p) / model.Points.Length;
        float volume = 0f;
        for (int i = 0; i < model.Faces.Length; i += 3)
            volume += Vector3.Dot(model.Points[model.Faces[i]] - middle, Vector3.Cross(model.Points[model.Faces[i + 1]] - middle, model.Points[model.Faces[i + 2]] - middle));
        return volume;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Movement()
    {
        using (var keys = new BinaryReader(new MemoryStream(Data.Unpack("keys.bin"))))
            GearPose.Keys = Enumerable.Range(0, keys.ReadInt32()).Select(_ => new Quaternion(keys.ReadSingle(), keys.ReadSingle(), keys.ReadSingle(), keys.ReadSingle())).ToArray();
        Vector3[] points = { Vector3.zero, new Vector3(.7f, -.4f, .2f), new Vector3(-.3f, .5f, 1f) };
        var known = new HashSet<string>();
        using (var reader = new BinaryReader(File.OpenRead("poses.bin")))
        {
            int parts = reader.ReadByte(), moments = reader.ReadByte();
            for (int n = 0; n < parts; n++)
            {
                string part = reader.ReadString();
                known.Add(part);
                float worst = 0f;
                for (int m = 0; m < moments; m++)
                {
                    Place place = GearPose.Of(part, reader.ReadSingle(), reader.ReadSingle(), 0f);
                    foreach (Vector3 p in points) worst = Math.Max(worst, Vector3.Distance(place.Point(p), new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle())));
                }
                That(worst < .002f, $"{part}: within {worst * 1000f:0.0} mm of the checked movement at all {moments} moments");
            }
        }
        That(Data.ReadModels(Data.Unpack("gear.bin")).All(m => known.Contains(m.Part)), "every part of the gear has a checked movement");
        float jump = 0f;
        foreach (Data.Model model in Data.ReadModels(Data.Unpack("gear.bin")))
            for (int i = 0; i < 400; i++)
            {
                Place now = GearPose.Of(model.Part, i / 400f, 0f, 0f), next = GearPose.Of(model.Part, (i + 1) / 400f, 0f, 0f);
                for (int p = 0; p < model.Points.Length; p += 7) jump = Math.Max(jump, Vector3.Distance(now.Point(model.Points[p]), next.Point(model.Points[p])));
            }
        That(jump < .035f, $"no part jumps: the most in a 400th of the way is {jump * 1000f:0} mm");
        // The lowest point of a tyre on the ground, with nothing in the racks, full racks and a hard landing.
        foreach (Data.Model model in Data.ReadModels(Data.Unpack("gear.bin")).Where(m => m.Name.StartsWith("Wheel", StringComparison.Ordinal) && m.Part.EndsWith("heel", StringComparison.Ordinal)))
        {
            float ground = model.Part == "wheel" ? -1.0521f - .70f : -1.0072f - .75f, worst = 0f;       // where the game's spring ends without load
            foreach (float rise in new[] { 0f, .05f, .10f, .15f, .25f })
            {
                Place place = GearPose.Of(model.Part, 0f, rise, 0f);
                worst = Math.Max(worst, Math.Abs(model.Points.Min(p => place.Point(p).y) - ground - rise));
            }
            That(worst < .01f, $"{model.Name}: the tyre stands on the ground under any load, within {worst * 1000f:0} mm");
        }
        That(Vector3.Distance(GearPose.Of("noseWheel", 0f, 0f, 90f).Point(GearPose.NoseWheelCentre), GearPose.NoseWheelCentre) < 1e-4f, "a wheel turns about its middle");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Clock()
    {
        const LandingGear.GearState up = LandingGear.GearState.LockedRetracted, down = LandingGear.GearState.LockedExtended, rising = LandingGear.GearState.Retracting, falling = LandingGear.GearState.Extending;
        That(GearView.Next(up, 0f, .02f, 3.8f, true) == 1f && GearView.Next(down, 1f, .02f, 3.8f, true) == 0f, "an aircraft appears with its gear where the game has it");
        float at = 0f;
        int frames = 0;
        for (; at < 1f && frames < 1000; frames++) at = GearView.Next(rising, at, .02f, 3.8f, false);
        That(Math.Abs(frames * .02f - 3.8f) < .05f, $"it folds in the game's time, {frames * .02f:0.00} of 3.8 seconds");
        That(GearView.Next(up, .97f, .02f, 3.8f, false) < 1f && GearView.Next(up, .97f, .02f, 3.8f, false) > .97f, "a late frame is made up for without a jump");
        That(GearView.Next(falling, .5f, .02f, 3.8f, false) < .5f, "it can turn round on the way");
    }

    /// <summary>The game's private fields that the plugin reads, and the names of the mod's parts.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Game()
    {
        bool found = true;
        try
        {
            RuntimeHelpers.RunClassConstructor(typeof(GearView).TypeHandle);
            RuntimeHelpers.RunClassConstructor(typeof(Skin).TypeHandle);
            RuntimeHelpers.RunClassConstructor(typeof(Breakup).TypeHandle);
        }
        catch (Exception problem)
        {
            found = false;
            Console.WriteLine(problem);
        }
        That(found, "the game still has every field that the plugin reads");
        That(Skin.PlaceOf("WingRight") == "wing2_R" && Skin.PlaceOf("GearDoorNoseBackLeft") == "cockpit" && Skin.PlaceOf("AntennasTail") == "tail" && Skin.PlaceOf("GearDoorUpRight") == "wing1_R", "a part is on its own side");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Liveries()
    {
        Fakes.Install();
        AccessTools.Field(typeof(Plugin), "Log").SetValue(null, new ManualLogSource("check"));
        new Harmony("check").PatchAll(typeof(Skin));

        Texture2D theirs = New<Texture2D>(), workshop = New<Texture2D>();
        Material shared = Fakes.Paint(theirs), hull = Fakes.Paint(theirs), painted = Fakes.Paint(workshop);
        AccessTools.Field(typeof(Skin), "skin").SetValue(null, shared);
        ((IList)AccessTools.Field(typeof(Skin), "undressed").GetValue(null)).Add(Fakes.Wearer(hull));
        ((IList)AccessTools.Field(typeof(Skin), "undressed").GetValue(null)).Add(Fakes.Wearer(painted));
        LiveryData own = Fakes.Livery("Su25Camouflage"), other = Fakes.Livery("SomeWorkshopLivery");
        Texture2D before = own.Texture, picture = other.Texture;
        Before(own);
        Before(other);
        That(own.Texture == before, "the mod's livery shows until ours is unpacked");
        for (int i = 0; i < 2000 && Skin.Continue(); i++) Thread.Sleep(5);
        That(own.Texture != before && own.Glossiness == 0f, "then the camouflage is ours");
        That(Fakes.Of(hull)["_Livery"] == own.Texture && Fakes.Of(shared)["_Livery"] == own.Texture, "on parts that wear it and on new ones");
        That(Fakes.Of(painted)["_Livery"] == workshop && other.Texture == picture, "another livery stays");
        That(new[] { shared, hull, painted }.All(m => Fakes.Of(m)["_Normal"] != null && Fakes.Of(m)["_Metallic"] != null && Fakes.Of(m)["_Normal"] != Fakes.Of(m)["_Metallic"]), "with our relief and gloss under all of them");
        // The skin starts as a copy of another aircraft's. Whatever is drawn for that one's layout must not stay; its bullet holes fit anywhere.
        string[] pictures = { "_Basecolor", "_Livery", "_Normal", "_Metallic", "_AO", "_BasecolorDmg", "_NormalDmg" };
        Material another = Fakes.Paint(theirs), mods = Fakes.Paint(theirs);
        foreach (string name in pictures) Fakes.Of(another)[name] = workshop;
        Fakes.Of(mods)["_BaseMap"] = theirs;
        Material made = Skin.Make(another, mods);
        That(pictures.Where(name => Fakes.Of(made)[name] == workshop).SequenceEqual(new[] { "_BasecolorDmg", "_NormalDmg" }), "nothing of another aircraft's stays on the skin but its bullet holes");
        LiveryData reloaded = Fakes.Livery("Su25Camouflage");
        Before(reloaded);
        That(reloaded.Texture == own.Texture, "a livery the game loads again gets ours at once");
    }

    /// <summary>The work that is done while a mission loads, so that the first Su-25 doesn't hold up the game.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Ahead()
    {
        // Steps that count as 5 ms each, the third of which has to wait for something.
        double now = 0;
        var done = new List<int>();
        IEnumerator<bool> work = Enumerable.Range(0, 6).Select(i =>
        {
            now += 5;
            done.Add(i);
            return i != 2;
        }).GetEnumerator();
        var frames = new List<int>();
        while (MissionLoading.Run(work, () => now)) frames.Add(done.Count);
        That(frames.SequenceEqual(new[] { 3, 6 }) && done.Count == 6, "the loading screen's work stops after its share of a frame, waits when it has to, and is done once");
        MethodInfo state = AccessTools.Method(typeof(GameManager), nameof(GameManager.SetGameState));
        That(state != null && state.GetParameters().Single().Name == "gameState" && AccessTools.Method(typeof(MissionLoading), "AfterStateSet").GetParameters().Single().Name == "gameState", "the game still says when a mission starts to load");
        That(MissionLoading.Compile(typeof(Plugin).Assembly).Count() > 20, "every method of the plugin can be compiled ahead");
        // An aircraft can come before everything is built.
        var stock = new Data.Stock("gear.bin");
        string[] names = Data.ReadModels(Data.Unpack("gear.bin")).Select(m => m.Name).ToArray();
        foreach (bool ready in stock.Steps().Where(ready => ready).Take(3)) { }
        That(stock.All.Select(shape => shape.model.Name).SequenceEqual(names) && stock.All.Select(shape => shape.mesh).Distinct().Count() == names.Length, "shapes built halfway are finished for an aircraft that comes early, each once");
        That(stock.All.All(shape => shape.model.Points == null) && !stock.BuildNext(), "and their points don't stay in memory");
    }

    private static void Before(LiveryData livery) => AccessTools.Method(typeof(Skin), "BeforeLivery").Invoke(null, new object[] { livery });

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    /// <summary>Keeps what Unity would hold natively.</summary>
    private static class Fakes
    {
        private static readonly Dictionary<object, Dictionary<string, Texture>> materials = new Dictionary<object, Dictionary<string, Texture>>(new ByReference());
        private static readonly Dictionary<object, string> names = new Dictionary<object, string>(new ByReference());
        private static readonly Dictionary<object, Material> worn = new Dictionary<object, Material>(new ByReference());

        internal static Dictionary<string, Texture> Of(Material material) => materials[material];

        internal static Material Paint(Texture livery)
        {
            Material material = New<Material>();
            materials[material] = new Dictionary<string, Texture> { ["_Livery"] = livery, ["_Basecolor"] = livery };
            return material;
        }

        internal static Renderer Wearer(Material material)
        {
            Renderer renderer = New<MeshRenderer>();
            worn[renderer] = material;
            return renderer;
        }

        internal static LiveryData Livery(string name)
        {
            LiveryData livery = New<LiveryData>();
            names[livery] = name;
            livery.Texture = New<Texture2D>();
            livery.Glossiness = .25f;
            return livery;
        }

        internal static void Install()
        {
            var harmony = new Harmony("fakes");
            Action<MethodBase, string> fake = (method, with) => harmony.Patch(method, new HarmonyMethod(typeof(Fakes), with));
            fake(AccessTools.Constructor(typeof(Material), new[] { typeof(Material) }), nameof(Copy));
            fake(AccessTools.PropertySetter(typeof(UnityEngine.Object), "name"), nameof(Skip));
            fake(AccessTools.Method(typeof(Skin), "Single"), nameof(Upload));
            fake(AccessTools.PropertyGetter(typeof(Renderer), "sharedMaterial"), nameof(Worn));
            fake(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), nameof(Name));
            fake(AccessTools.Method(typeof(Material), "SetTexture", new[] { typeof(string), typeof(Texture) }), nameof(SetTexture));
            fake(AccessTools.Method(typeof(Material), "GetTexture", new[] { typeof(string) }), nameof(GetTexture));
            fake(AccessTools.Method(typeof(Material), "SetFloat", new[] { typeof(string), typeof(float) }), nameof(Skip));
            fake(AccessTools.Method(typeof(Data), "Texture"), nameof(Upload));
            fake(AccessTools.Method(AccessTools.TypeByName("Su25Fixes.Loader"), "Start"), nameof(Skip));
        }

        private static bool Worn(Renderer __instance, ref Material __result) { __result = worn[__instance]; return false; }
        private static bool Name(object __instance, ref string __result) { names.TryGetValue(__instance, out __result); return false; }
        private static bool SetTexture(Material __instance, string name, Texture value) { materials[__instance][name] = value; return false; }
        private static bool GetTexture(Material __instance, string name, ref Texture __result) { materials[__instance].TryGetValue(name, out __result); return false; }
        private static bool Upload(ref Texture2D __result) { __result = New<Texture2D>(); return false; }
        private static bool Copy(Material __instance, Material source) { materials[__instance] = new Dictionary<string, Texture>(materials[source]); return false; }
        private static bool Skip() => false;

        private sealed class ByReference : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
