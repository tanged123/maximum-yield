// The rules that hold for every look, tried with looks that go wrong: check.exe <empty folder> <mods folder> <Looks.dll> core
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using BepInEx.Configuration;
using BepInEx.Logging;
using Blueprinter;
using HarmonyLib;
using Looks;
using MaximumYield.Shared;
using UnityEngine;

internal static class Core
{
    private static int failures;
    private static readonly List<string> log = new List<string>();
    private static string folder;

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    internal static void core()
    {
        folder = Path.Combine(Path.GetTempPath(), "looks-core-" + Guid.NewGuid());
        Directory.CreateDirectory(folder);
        Looks.Plugin.Log = new ManualLogSource("core");
        Looks.Plugin.Log.LogEvent += (_, e) => log.Add(e.Level + " " + e.Data);
        try
        {
            Settings();
            Beginning();
            Stages();
            FilesAndNumbers();
            Pictures();
            NosePaint();
            OpenBack();
            List();
            Superplanes();
        }
        finally { Directory.Delete(folder, true); }
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        Environment.Exit(failures == 0 ? 0 : 1);
    }

    private static string At(string name, string text = null)
    {
        string path = Path.Combine(folder, name);
        if (text != null) File.WriteAllText(path, text);
        return path;
    }

    private static void Settings()
    {
        string old = At("old.plugin.cfg", "[Looks]\n\n# a comment\nNew paint = false\nNew shapes = true\n");
        Func<Switch[]> read = () =>
        {
            var both = new Switch(Switch.Aircraft, "Both", "x.", new Earlier("old.plugin", "Looks", "New paint"), new Earlier("old.plugin", "Looks", "New shapes"));
            var on = new Switch(Switch.Aircraft, "On", "x.", new Earlier("old.plugin", "Looks", "New shapes"));
            var unknown = new Switch(Switch.Fixes, "Unknown", "x.", new Earlier("never.installed", "Looks", "New shapes"), new Earlier("old.plugin", "Looks", "Not in the file"));
            var all = new[] { both, on, unknown };
            Switch.Read(new ConfigFile(At("new.cfg"), false), all);
            return all;
        };
        string before = File.ReadAllText(old);
        That(read().Select(s => s.On).SequenceEqual(new[] { false, true, true }), "what was off in an earlier plugin is off at the first start, everything else is on");
        That(File.ReadAllText(old) == before && !File.Exists(At("never.installed.cfg")), "the earlier plugins' settings are only read");
        That(File.ReadAllText(At("new.cfg")).Contains("Both = false"), "the new settings file says so");
        File.WriteAllText(old, before.Replace("New shapes = true", "New shapes = false"));
        That(read()[1].On, "at the next start only the new settings count");
        File.WriteAllText(At("new.cfg"), File.ReadAllText(At("new.cfg")).Replace("On = true", "On = false"));
        That(!read()[1].On, "and a switch can be turned off in them");
    }

    private sealed class Example : Look
    {
        internal static readonly List<string> Did = new List<string>();
        internal string Label = "example", Needs, WhenPainted, InSteps;
        internal bool Breaks;
        internal string[] Wants = new string[0];
        internal Switch[] Own = { Known("Example") };

        internal override string Name { get { return Label; } }
        internal override string Folder { get { return Label; } }
        internal override string Mod { get { return Needs; } }
        internal override IReadOnlyList<Switch> Switches { get { return Own; } }
        internal override IEnumerable<string> Files { get { return Wants; } }

        internal override void Start(Harmony harmony, Assembly mod)
        {
            Did.Add(Label + " start " + (mod == null ? "alone" : "with its mod"));
            harmony.Patch(AccessTools.Method(typeof(Example), "Patched"), new HarmonyMethod(AccessTools.Method(typeof(Example), "Patch")));
            if (Breaks) throw new MissingMethodException("the mod changed");
        }
        internal override void ModsPainted()
        {
            Did.Add(Label + " painted");
            if (WhenPainted != null) throw new InvalidOperationException(WhenPainted);
        }
        internal override IEnumerable<bool> Steps()
        {
            Did.Add(Label + " step");
            yield return true;
            if (InSteps != null) throw new InvalidOperationException(InSteps);
            Did.Add(Label + " done");
        }
        internal static int Patches;
        internal static void Patched() { }
        private static void Patch() { Patches++; }
    }

    private static Switch Known(string name, bool on = true, params Earlier[] before)
    {
        var one = new Switch(Switch.Aircraft, name, "x.", before);
        string file = At(Guid.NewGuid() + ".cfg", "[Aircraft]\n\n" + name + " = " + (on ? "true" : "false") + "\n");
        Switch.Read(new ConfigFile(file, true), new[] { one });
        return one;
    }

    private static bool Begin(Example look, params string[] plugins)
    {
        Example.Did.Clear();
        log.Clear();
        return Starter.Begin(look, folder, id => plugins.Contains(id) ? typeof(Core).Assembly : null);
    }

    private static void Beginning()
    {
        That(Begin(new Example { Label = "one" }) && Example.Did.Single() == "one start alone", "a look without a mod starts");
        That(!Begin(new Example { Needs = "a.mod" }) && Example.Did.Count == 0 && log.Count == 0, "without its mod it doesn't, and says nothing");
        That(Begin(new Example { Label = "two", Needs = "a.mod" }, "a.mod") && Example.Did.Single() == "two start with its mod", "with it, it does");
        That(!Begin(new Example { Own = new[] { Known("Off", false) } }) && Example.Did.Count == 0, "switched off, it doesn't");
        That(Begin(new Example { Label = "three", Own = new[] { Known("Off", false), Known("On") } }), "one switch that is on is enough");
        That(!Begin(new Example { Wants = new[] { "gone.bin" } }) && Example.Did.Count == 0 && log.Single().Contains("gone.bin"), "a missing file is named, and the look isn't started");
        That(!Begin(new Example { Own = new[] { Known("Example", true, new Earlier("old.one", "Looks", "x")) } }, "old.one") && Example.Did.Count == 0 && log.Single().Contains("old.one"), "beside an earlier plugin it stays out");

        Example.Patches = 0;
        Example.Patched();
        int good = Example.Patches;
        bool began = Begin(new Example { Label = "broken", Breaks = true });
        Example.Patches = 0;
        Example.Patched();
        That(!began && Example.Patches == good && log.Single().StartsWith("Warning broken keeps the mod's own look"), "one that can't start takes its patches back, and only its own");
    }

    private static void Stages()
    {
        var looks = new[] { new Example { Label = "a", WhenPainted = "bad paint" }, new Example { Label = "b", InSteps = "bad step" }, new Example { Label = "c" } };
        int ready = 0;
        Example.Did.Clear();
        log.Clear();
        Starter.Follow(looks, () => { ready++; throw new InvalidOperationException("bad end"); });
        foreach (Api.State state in new[] { Api.State.LoadingBundles, Api.State.ApplyingPatches }) Stage.Blueprinter(state);
        That(Example.Did.Count == 0 && ready == 0, "nothing happens before the mods have their paint");
        Stage.Blueprinter(Api.State.ApplyingOps);
        That(Example.Did.SequenceEqual(new[] { "a painted", "b painted", "c painted" }) && ready == 0 && log.Count == 1, "then every look hears of it once, whatever another one does");
        Stage.Blueprinter(Api.State.Ready);
        That(Example.Did.Count == 3 && ready == 1 && log.Count == 2, "and the rest follows when all mods are in; an error there doesn't reach Blueprinter");
        Example.Did.Clear();
        Starter.Follow(new[] { looks[2] }, () => ready++);
        That(Example.Did.Single() == "c painted" && ready == 2, "if Blueprinter was faster, everything happens at once");
        AccessTools.Property(typeof(Api), "CurrentState").SetValue(null, Api.State.ApplyingPatches);
        Example.Did.Clear();
        Starter.Follow(new[] { looks[2] }, () => ready++);
        Stage.Blueprinter(Api.State.Failed);
        That(Example.Did.Count == 0 && ready == 3, "after a failure of Blueprinter the looks that don't need it go on");

        log.Clear();
        Example.Did.Clear();
        int steps = Starter.Steps(looks).Count(worked => worked);
        That(Example.Did.SequenceEqual(new[] { "a step", "a done", "b step", "c step", "c done" }) && log.Single().Contains("bad step"), "a bad step ends its own look's steps, and the others go on");
        That(steps > 200, "every method is compiled ahead (" + steps + " steps)");

        var part = new Part(looks[2], "part");
        int runs = 0;
        log.Clear();
        for (int i = 0; i < 3; i++) part.Do(() => { runs++; throw new InvalidOperationException("bad"); });
        That(runs == 1 && log.Count == 1 && part.Stopped, "a part stops after its first problem and says so once");
    }

    private static string Pack(string name, byte[] plain, int keep = int.MaxValue)
    {
        using (var memory = new MemoryStream())
        {
            using (var zip = new GZipStream(memory, CompressionMode.Compress, true)) zip.Write(plain, 0, plain.Length);
            byte[] all = memory.ToArray();
            File.WriteAllBytes(At(name), all.Take(keep).ToArray());
        }
        return At(name);
    }

    private static bool Throws<T>(Action work) where T : Exception
    {
        try { work(); }
        catch (T) { return true; }
        return false;
    }

    /// <summary>The openings in the F-35B's back, cut out of a bumpy sheet, and out of one that lies too low.</summary>
    private static void OpenBack()
    {
        var openings = (Looks.Variants.Opening[])AccessTools.Field(typeof(Looks.Variants.JumpJetLook), "openings").GetValue(null);
        const int wide = 9, far = 14;
        Func<float, Mesh> sheet = height => new Mesh
        {
            vertices = Enumerable.Range(0, wide * far).Select(i => new Vector3((i % wide) * .3f - 1.2f, height, (i / wide) * .37f)).ToArray(),
            normals = Enumerable.Repeat(Vector3.up, wide * far).ToArray(),
            uv = Enumerable.Range(0, wide * far).Select(i => new Vector2((i % wide) * .3f - 1.2f, (i / wide) * .37f)).ToArray(),
            triangles = Enumerable.Range(0, (wide - 1) * (far - 1)).Select(i => i / (wide - 1) * wide + i % (wide - 1)).SelectMany(i => new[] { i, i + wide, i + 1, i + 1, i + wide, i + wide + 1 }).ToArray(),
        };
        Mesh back = sheet(1f), belly = sheet(0f);
        int[] faces = back.triangles, low = belly.triangles;
        var cut = new Looks.Variants.CutMesh(back, back.vertices);
        That(cut.Open(ref faces, openings) && !new Looks.Variants.CutMesh(belly, belly.vertices).Open(ref low, openings), "the F-35B's back is opened, its belly isn't");
        IReadOnlyList<Vector3> at = cut.Points;
        Func<int[], Func<int, Vector3>, float> area = (some, place) => Enumerable.Range(0, some.Length / 3).Sum(i => Vector3.Cross(place(some[i * 3 + 1]) - place(some[i * 3]), place(some[i * 3 + 2]) - place(some[i * 3])).y / 2f);
        // 1.14 x 1.34 m with a point ahead and a narrower end, and .9 x .82 m with a point at both.
        float gone = area(back.triangles, i => back.vertices[i]) - area(faces, i => at[i]), wanted = 1.14f * 1.34f + 1.14f * .2f / 2f + (1.14f + .94f) / 2f * .13f + .9f * .82f + .9f * .11f;
        That(Math.Abs(gone - wanted) < .002f, $"what is missing is as large as the doors: {gone:F3} of {wanted:F3} square metres");
        That(Enumerable.Range(0, faces.Length / 3).All(i => { Vector3 middle = (at[faces[i * 3]] + at[faces[i * 3 + 1]] + at[faces[i * 3 + 2]]) / 3f; return openings.All(one => Enumerable.Range(0, one.Sides).Any(side => one.Outside(side, middle) > -.0001f)); }), "nothing is left in the openings");
        cut.Fill(back);
        That(back.vertexCount == at.Count && back.uv.Zip(back.vertices, (place, point) => Math.Abs(place.x - point.x) + Math.Abs(place.y - point.z)).Max() < .0001f, "the paint stays where it was");
    }

    /// <summary>A nose of 2 x 2 metres whose joint runs along the left and right edge of the sheet.</summary>
    private static void NosePaint()
    {
        const int size = Looks.Fq20an.NoseSheet.Size, grid = 128;
        Looks.Fq20an.NoseSheet sheet;
        using (var memory = new MemoryStream())
        using (var w = new BinaryWriter(memory))
        {
            w.Write(2f); w.Write(2f);
            w.Write(40);
            for (int i = 0; i < 40; i++)
            {
                // Up the left edge and down the right one. On the livery both are somewhere else.
                float x = i < 20 ? 0f : 1f, y = (i < 20 ? i : 39 - i) / 19f;
                w.Write(x); w.Write(y); w.Write(x * .5f + .25f); w.Write(y * .5f + .25f);
            }
            for (int i = 0; i < grid * grid; i++) { w.Write((i % grid + .5f) / grid * 2f); w.Write((i / grid + .5f) / grid * 2f); }
            for (int i = 0; i < size * size; i++) w.Write((byte)(i < size * size / 2 ? 128 : 64));
            var file = new Reader(NativeBytes.Of(memory.ToArray()), "nose");
            sheet = new Looks.Fq20an.NoseSheet(file);
            file.End();
        }
        Color32 sand = new Color32(200, 180, 150, 255), brown = new Color32(90, 80, 60, 255);
        Func<Func<int, int, Color32>, Color32[]> paint = livery => sheet.Paint(Enumerable.Range(0, size * size).Select(i => livery(i % size, i / size)).ToArray());
        Func<Color32, Color32, bool> same = (a, b) => Math.Abs(a.r - b.r) < 3 && Math.Abs(a.g - b.g) < 3 && Math.Abs(a.b - b.b) < 3 && a.a == 255;
        Func<int, int, int> at = (x, y) => y * size + x;

        Color32[] plain = paint((x, y) => sand);
        That(Enumerable.Range(0, size * size / 2).All(i => same(plain[i], sand)), "a livery of one colour gives a nose of that colour");
        That(same(plain[at(500, 900)], new Color32(100, 90, 75, 255)), "the seams' tone comes on top");
        Color32[] two = paint((x, y) => x < size / 2 ? sand : brown);
        That(same(two[at(5, 200)], sand) && same(two[at(450, 200)], sand) && same(two[at(570, 200)], brown) && same(two[at(1018, 200)], brown), "each side's colour runs on to the middle and ends there");
        // A number or a seam right at the joint.
        Color32[] marked = paint((x, y) => y == 300 || y > 500 && y < 512 ? new Color32(255, 0, 0, 255) : sand);
        That(marked.Take(size * size / 2).All(c => same(c, sand)), "marks at the joint don't spread");
        // Every place along the joint in another colour: nothing to call a field.
        var random = new System.Random(4);
        Color32[] wild = Enumerable.Range(0, size * size).Select(_ => new Color32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), 255)).ToArray();
        That(sheet.Paint(wild).All(c => c.a == 255), "even noise gives a picture");
    }

    private static void FilesAndNumbers()
    {
        var random = new System.Random(1);
        var plain = new byte[100000];
        random.NextBytes(plain);
        string whole = Pack("whole.bin", plain);
        That(NativeBytes.Unpack(whole).ToArray().SequenceEqual(plain), "a packed file comes out as it went in");
        Files.Ahead(whole);
        That(Files.Take(whole).ToArray().SequenceEqual(plain) && Files.Take(whole).ToArray().SequenceEqual(plain), "also when it is unpacked ahead, and a second time");
        That(Throws<Exception>(() => NativeBytes.Unpack(Pack("cut.bin", plain, 5000))), "a file that is cut off throws an error");
        Files.Ahead(At("missing.bin"));
        That(Throws<FileNotFoundException>(() => Files.Take(At("missing.bin"))), "a missing file is reported to who takes it");

        using (var memory = new MemoryStream())
        using (var w = new BinaryWriter(memory))
        {
            w.Write(new[] { 'K', 'I', 'N', 'D' });
            w.Write((byte)7);
            w.Write((ushort)65000);
            w.Write(-3);
            w.Write("Größe " + new string('x', 200));
            w.Write(1.5f); w.Write(2.5f); w.Write(3.5f);
            w.Write(3); w.Write((ushort)1); w.Write((ushort)2); w.Write((ushort)3);
            byte[] data = memory.ToArray();
            var r = new Reader(NativeBytes.Of(data), "numbers");
            r.Kind("KIND");
            That(r.Byte() == 7 && r.Short() == 65000 && r.Int() == -3 && r.Text() == "Größe " + new string('x', 200) && r.One<Vector3>() == new Vector3(1.5f, 2.5f, 3.5f) && r.Corners().SequenceEqual(new ushort[] { 1, 2, 3 }), "numbers, texts and points read as they were written");
            r.End();
            That(Throws<EndOfStreamException>(() => r.Byte()) && Throws<InvalidDataException>(() => new Reader(NativeBytes.Of(data), "x").End()) && Throws<InvalidDataException>(() => new Reader(NativeBytes.Of(data), "x").Kind("ELSE")) && Throws<EndOfStreamException>(() => new Reader(NativeBytes.Of(data), "x").Many<int>(1 << 20))
                && Throws<Exception>(() => new Reader(NativeBytes.Of(data), "x").Many<int>(-1)), "a file that ends early, late or is another one throws an error");
        }
    }

    private static string Picture(string name, byte seed, int keep = int.MaxValue)
    {
        var bytes = new byte[7 + 4096];
        bytes[0] = 7;
        BitConverter.GetBytes((ushort)64).CopyTo(bytes, 1);
        BitConverter.GetBytes(4096).CopyTo(bytes, 3);
        new System.Random(seed).NextBytes(bytes);
        bytes[0] = 7;
        BitConverter.GetBytes((ushort)64).CopyTo(bytes, 1);
        BitConverter.GetBytes(4096).CopyTo(bytes, 3);
        return Pack(name, bytes, keep);
    }

    private static void Pictures()
    {
        Stage.FakePictures(typeof(Look).Assembly);
        Looks.Pictures.Source a = new Looks.Pictures.Source(Picture("a.bin", 1), false), b = new Looks.Pictures.Source(Picture("b.bin", 2), true), bad = new Looks.Pictures.Source(Picture("bad.bin", 3, 2000), false);
        var did = new List<string>();
        object first = new object(), second = new object(), third = new object();
        Looks.Pictures.Want(first, new[] { a }, () => did.Add("first a"), e => did.Add("no first a"));
        Looks.Pictures.Want(first, new[] { a, b }, () => did.Add("first a b"), e => did.Add("no first a b"));
        Looks.Pictures.Want(second, new[] { a, bad }, () => did.Add("second"), e => did.Add("no second " + (e is EndOfStreamException || e is InvalidDataException || e is IOException)));
        Looks.Pictures.Want(third, new[] { b }, () => did.Add("third"), e => did.Add("no third"));
        Looks.Pictures.Forget(third);
        That(did.Count == 0 && Looks.Pictures.Get(a.Path) == null, "pictures that aren't there yet have to be waited for");
        Stage.Wait();
        That(did.OrderBy(d => d).SequenceEqual(new[] { "first a b", "no second True" }), "the last wish of each counts, a forgotten one doesn't, and a damaged picture is told only to who wanted it");
        did.Clear();
        Looks.Pictures.Want(third, new[] { a }, () => did.Add("third"), e => did.Add("no third"));
        That(did.Single() == "third" && !Engine.Busy, "a picture that is there is given at once, without another frame");
        Looks.Pictures.Want(third, new[] { bad }, () => did.Add("bad"), e => did.Add("no bad"));
        That(did.Last() == "no bad" && !Engine.Busy, "and one that is known to be damaged is refused at once");
        Looks.Pictures.Want(third, new[] { a }, () => { throw new InvalidOperationException("x"); }, e => did.Add("told " + e.Message));
        That(did.Last() == "told x", "whoever fails with its pictures is told");
        That(Engine.Get<bool>(Looks.Pictures.Get(b.Path), "linear") && !Engine.Get<bool>(Looks.Pictures.Get(a.Path), "linear"), "colours as colours, relief as numbers");

        Looks.Pictures.Remember();
        Looks.Pictures.Source seen = new Looks.Pictures.Source(Picture("seen.bin", 4), false), kept = new Looks.Pictures.Source(Picture("kept.bin", 5), false), coming = new Looks.Pictures.Source(Picture("coming.bin", 6), false);
        Looks.Pictures.AreLiveries(new[] { a.Path, seen.Path, coming.Path, bad.Path });
        Looks.Pictures.Want(first, new[] { seen, kept }, () => { }, e => did.Add("no seen"));
        Stage.Wait();
        did.Clear();
        Looks.Pictures.Want(second, new[] { coming }, () => did.Add("coming"), e => did.Add("no coming"));
        That(Looks.Pictures.LetGo() == 1 && Looks.Pictures.Get(seen.Path) == null, "a livery that came in with the encyclopedia is let go of");
        That(Looks.Pictures.Get(a.Path) != null && Looks.Pictures.Get(kept.Path) != null, "one from before stays, and so does what isn't a livery");
        Stage.Wait();
        That(did.Single() == "coming" && Looks.Pictures.Get(coming.Path) != null, "and one that is on its way still arrives");
        Looks.Pictures.Want(first, new[] { seen }, () => did.Add("again"), e => did.Add("not again"));
        Stage.Wait();
        That(did.Last() == "again" && Looks.Pictures.Get(seen.Path) != null, "one that was let go of comes back when it is wanted");
    }

    private static void List()
    {
        Look[] all = Looks.Plugin.All();
        That(all.Select(l => l.Folder).Distinct().Count() == all.Length && all.Select(l => l.Name).Distinct().Count() == all.Length, all.Length + " looks, each with its own name and folder");
        Switch[] switches = all.SelectMany(l => l.Switches).ToArray();
        That(switches.Select(s => s.Name).Distinct().Count() == switches.Length, switches.Length + " switches, each with its own name");
        var loaded = typeof(Looks.Plugin).GetCustomAttributes<BepInEx.BepInDependency>().Select(d => d.DependencyGUID).ToArray();
        That(all.Select(l => l.Mod).Where(m => m != null).Concat(switches.SelectMany(s => s.Before).Select(e => e.Plugin)).Distinct().All(loaded.Contains), "the plugin loads after every mod it changes and every plugin it replaces");
        string data = Path.Combine(Path.GetDirectoryName(typeof(Look).Assembly.Location), "data");
        foreach (Look look in all) look.Data = Path.Combine(data, look.Folder);
        That(all.All(l => l.Files.All(f => File.Exists(l.At(f)))), "all of their files are there");
    }

    /// <summary>Some mods build their weapons in code, not through Blueprinter, so the hooks have to fit the game and those mods.</summary>
    private static void Superplanes()
    {
        var harmony = new Harmony("superplanes");
        Func<MethodBase, int> ours = method => Harmony.GetPatchInfo(method)?.Postfixes.Count(p => p.owner == harmony.Id) ?? 0;
        Looks.Models.LateWeapons.Follow(harmony, () => { });
        That(ours(AccessTools.Method(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes)) == 1, "weapons that a mod builds in code can follow the game's list of units");
        var ids = new Dictionary<string, string>
        {
            ["X02S.StrikeWyvern"] = Looks.Models.Superplanes.WyvernId, ["CFA44.Nosferatu"] = Looks.Models.Superplanes.NosferatuId,
            ["ADA01B.Adler"] = Looks.Models.Superplanes.AdlerId, ["ADFX02"] = Looks.Models.Superplanes.MorganId,
        };
        foreach (KeyValuePair<string, string> plane in ids)
            That(AccessTools.GetTypesFromAssembly(Assembly.Load(plane.Key)).Any(t => t.GetCustomAttribute<BepInEx.BepInPlugin>()?.GUID == plane.Value), plane.Key + " is called " + plane.Value);

        Assembly adler = Assembly.Load("ADA01B.Adler"), morgan = Assembly.Load("ADFX02");
        var said = new List<string>();
        var wrong = new List<Exception>();
        Looks.Models.Superplanes.ShareMissile(harmony, adler, morgan, said.Add, wrong.Add);
        MethodInfo load = AccessTools.Method(adler.GetType("ADA01B.ADA01BWeaponAssets"), "Load");
        That(ours(load) == 1, "the Adler can be handed the Morgan's missile");
        object pack = load.Invoke(null, new object[] { folder });
        load.Invoke(null, new object[] { folder });
        foreach (Exception e in wrong) Console.WriteLine(e);
        That(said.Count == 1 && wrong.Count == 0, "and gets it once, from the two mods' own files");
        object good = AccessTools.Method(morgan.GetType("ADFX02.ADFX02Mpbm"), "LoadAssets").Invoke(null, new object[] { folder });
        var shapes = (System.Collections.IDictionary)AccessTools.Field(pack.GetType(), "Meshes").GetValue(pack);
        That(ReferenceEquals(shapes["MPBM_Stowed"], AccessTools.Field(good.GetType(), "StowedMesh").GetValue(good))
            && ReferenceEquals(shapes["MPBM_Deployed"], AccessTools.Field(good.GetType(), "DeployedMesh").GetValue(good))
            && ReferenceEquals(AccessTools.Field(pack.GetType(), "MpbmMaterial").GetValue(pack), AccessTools.Field(good.GetType(), "Material").GetValue(good)),
            "both shapes and the paint are the Morgan's");
    }
}
