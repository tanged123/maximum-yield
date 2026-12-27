// Runs the plugin on the real Undertow outside the game: its patches must fit, and every weapon must have paint that Unity can
// load and round shading. run.sh stubs Unity's native calls first, so the looks themselves can only be seen in the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UndertowModels;
using UnityEngine;

internal static class Check
{
    private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int failures;

    private static int Main(string[] arguments)
    {
        string[] folders = arguments.Skip(2).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(arguments[0], arguments[1]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string models, string theirs)
    {
        Assembly undertow = Assembly.Load("Undertow.Core");
        Fits("weapons", harmony => Stores.Install(harmony, undertow, models));
        Fits("parachutes and sonobuoys", harmony => Small.Install(harmony, undertow));
        Fits("aircraft", harmony => Airframes.Install(harmony, undertow, models));
        Fits("submarines", harmony => Boats.Install(harmony, undertow, models));

        Fits("cockpits", harmony => Cockpits.Install(harmony, undertow));
        PreparedCockpits(undertow);

        ModelFile small = ModelFile.Read(typeof(Plugin).Assembly.GetManifestResourceStream("small.bin"));
        foreach (string shape in new[] { "Canopy", "Lines", "Drogue", "Buoy Canister", "Buoy Collar", "Buoy Cap", "Buoy Aerial", "Buoy Transducer" })
            That(small.Shapes.ContainsKey(shape) && Sound(small.Shapes[shape]), "small.bin has a sound " + shape);
        foreach (string paint in new[] { "chute", "drogue", "buoy" }) That(HasSheets(small, paint + " "), "and all sheets of the " + paint);

        That(Red(small.Sheets["chute colour"]) > 60, "the parachute is orange, so red and blue are in their places");

        That(Stores.Split("Undertow.StoreArt.st_lt324_albedo.png", out string id, out string sheet) && id == "st_lt324" && sheet == "colour", "the mod's picture names are understood");
        That(!Stores.Split("Undertow.StoreArt.st_lt324_icon.png", out _, out _), "and other pictures are left alone");
        Weapons(undertow, models);
        foreach (string file in Directory.GetFiles(Path.Combine(models, "aircraft"), "*.utrefit")) Hull(undertow, file, Path.Combine(theirs, Path.GetFileName(file)), false);
        string[] boats = Directory.GetFiles(Path.Combine(models, "boats"), "*.utrefit");
        That(boats.Length == 4, "there are four submarines");
        foreach (string file in boats)
        {
            string boat = Path.GetFileNameWithoutExtension(file);
            ModelFile paint = Hull(undertow, file, Path.Combine(theirs, Path.GetFileName(file)), true);
            That(paint.Shapes.TryGetValue(Boats.BadgePlaces, out ModelFile.Shape badge) && badge.Points.Length == Boats.BadgeParts.Length, boat + ": the badges have their places");
            string[] lids = Lids(undertow, boat);
            That(lids.Length > 0 && lids.All(l => paint.Shapes.TryGetValue(Boats.Lid + l, out ModelFile.Shape way) && way.Points.Length == 3), $"{boat}: all {lids.Length} torpedo tubes know how to open");
            BrokenBoat(undertow, boat, Path.Combine(models, "boats"), theirs);
        }
    }

    /// <summary>Undertow must read our file through its own loader, and find the same parts, pivots and materials as in its own.</summary>
    private static ModelFile Hull(Assembly undertow, string ours, string theirs, bool boat)
    {
        string name = Path.GetFileNameWithoutExtension(ours);
        Type refit = undertow.GetType("Undertow.Content.RuntimeMeshRefit", true);
        MethodInfo load = refit.GetMethod("Load", Hidden), parse = refit.GetMethod("Parse", Hidden);
        object made = load.Invoke(null, new object[] { theirs }), old;               // the prefix hands over ours
        using (FileStream stream = File.OpenRead(theirs)) old = parse.Invoke(null, new object[] { stream });
        Func<object, string, object> get = (thing, field) => thing.GetType().GetField(field, Hidden).GetValue(thing);
        var a = ((IEnumerable)get(made, "Entries")).Cast<object>().ToArray();
        var b = ((IEnumerable)get(old, "Entries")).Cast<object>().ToArray();
        Func<object, string> label = e => get(e, "Part") + " " + get(e, "Lod");
        That(get(made, "UnitKey").Equals(get(old, "UnitKey")) && !a.Select(e => ((Vector3[])get(e, "Positions")).Length).SequenceEqual(b.Select(e => ((Vector3[])get(e, "Positions")).Length)),
            name + ": Undertow loads our model in place of its own");
        That(a.Select(label).SequenceEqual(b.Select(label)), name + ": it has the same " + a.Length + " parts");
        Func<Vector3, Vector3, float> apart = (p, q) => Math.Max(Math.Abs(p.x - q.x), Math.Max(Math.Abs(p.y - q.y), Math.Abs(p.z - q.z)));
        That(a.Zip(b, (p, q) => apart((Vector3)get(p, "Pivot"), (Vector3)get(q, "Pivot"))).All(d => d < 1e-6f), name + ": they turn about the same points");
        float grown = 0f;
        string where = "";
        for (int i = 0; i < a.Length && get(a[i], "Lod").Equals((byte)0); i++)
        {
            if (((Vector3[])get(a[i], "Positions")).Length == 3) continue;       // painted now, so only a speck is left
            for (int side = -1; side <= 1; side += 2)
                for (int axis = 0; axis < (boat ? 2 : 3); axis++)        // a sail's round foot is much longer
                {
                    string part = (string)get(a[i], "Part");                    // a wing's root may reach further into the hull
                    if (axis == 0 && (part.EndsWith("_L") && side > 0 || part.EndsWith("_R") && side < 0)) continue;
                    float d = Math.Abs(Reach((Vector3[])get(a[i], "Positions"), axis, side) - Reach((Vector3[])get(b[i], "Positions"), axis, side));
                    if (d <= grown) continue;
                    grown = d;
                    where = label(a[i]);
                }
        }
        That(grown < (boat ? 1.5f : .3f), $"{name}: no part's outline moved more than {grown:0.00} m ({where})");
        That(a.All(e => ((Vector3[])get(e, "Normals")).All(n => Math.Abs(n.x * n.x + n.y * n.y + n.z * n.z - 1f) < .02f)), name + ": all normals have length 1");
        Func<object, IEnumerable<Vector2>> onSheet = e =>
        {
            var uv = (Vector2[])get(e, "Uv");
            var names = (string[])get(e, "Materials");
            var triangles = (int[][])get(e, "Triangles");
            return boat ? names.Zip(triangles, (n, t) => n.EndsWith("_Skin") ? t.Select(i => uv[i]) : new Vector2[0]).SelectMany(u => u) : uv;
        };
        That(a.All(e => onSheet(e).All(u => u.x >= -.001f && u.x <= 1.001f && u.y >= -.001f && u.y <= 1.001f)), name + ": all paint lies on the sheet");
        ModelFile file;
        using (FileStream paint = File.OpenRead(Path.ChangeExtension(ours, ".bin"))) file = ModelFile.Read(paint);
        That(HasSheets(file, "") && file.Shapes.Count > 0 && file.Shapes.Values.All(Sound), name + ": its paint and other shapes are complete");
        return file;
    }

    /// <summary>What was read while the mission loads must reach Undertow whole when it asks for a cockpit, and only once.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void PreparedCockpits(Assembly undertow)
    {
        Type skin = undertow.GetType("Undertow.Content.CockpitInteriorSkin", true), model = skin.GetNestedType("CockpitModel", Hidden);
        MethodInfo load = skin.GetMethod("LoadModel", Hidden);
        FieldInfo[] fields = model.GetFields(Hidden);
        var prepared = (IDictionary)typeof(Cockpits).GetField("prepared", Hidden).GetValue(null);
        foreach (string id in new[] { "ut_angler_cockpit", "ut_skua_cockpit" })
        {
            That((bool)skin.GetMethod("ReadCockpitSpec", Hidden).Invoke(null, new object[] { Text(undertow, skin, id), 0, 0, 0 }), id + ": Undertow has this cockpit");
            object ready = Activator.CreateInstance(model, true), asked = Activator.CreateInstance(model, true);
            model.GetField("Id").SetValue(ready, id);
            model.GetField("Id").SetValue(asked, id);
            model.GetField("Triangles").SetValue(ready, 7);
            prepared[id] = ready;
            load.Invoke(null, new[] { asked });
            That(fields.Length >= 8 && fields.All(f => Equals(f.GetValue(asked), f.GetValue(ready))) && !prepared.Contains(id), id + ": Undertow gets everything that was prepared, once");
        }
        That(skin.GetMethod("Update", Hidden) != null && typeof(Aircraft).GetMethod("SetCockpitRenderers").GetParameters().Single().Name == "enabled", "the game still says when the view enters a cockpit");
    }

    private static string Text(Assembly undertow, Type skin, string id) =>
        (string)skin.GetMethod("ReadText", Hidden).Invoke(null, new object[] { (string)skin.GetField("MeshPrefix", Hidden).GetValue(null) + id + ".json" });

    /// <summary>The names of the lids that slide, from Undertow's own list.</summary>
    private static string[] Lids(Assembly undertow, string boat)
    {
        object all = undertow.GetType("Undertow.Content.BoatFittings", true).GetMethod("ReadCatalogue", Hidden).Invoke(null, null);
        Func<object, string, object> item = (thing, key) => thing.GetType().GetProperty("Item", new[] { typeof(object) }).GetValue(thing, new object[] { key });
        return ((IEnumerable)item(item(all, boat), "doors")).Cast<object>().Where(d => item(d, "inset") != null).Select(d => item(d, "name").ToString()).Distinct().ToArray();
    }

    /// <summary>Undertow must read the pieces of a broken boat through its own loader, and find each piece by its name.</summary>
    private static void BrokenBoat(Assembly undertow, string boat, string ours, string theirs)
    {
        Type loader = undertow.GetType("Undertow.Boss.K99BGlbLoader", true);
        MethodInfo decode = loader.GetMethod("Decode", Hidden);
        ConstructorInfo open = loader.GetConstructor(Hidden, null, new[] { typeof(string), typeof(bool), typeof(string) }, null);
        Func<object, string, object> get = (thing, field) => thing.GetType().GetField(field, Hidden).GetValue(thing);
        string file = boat + "_BattleDamage_v058.glb";
        object made = open.Invoke(new object[] { ours, true, file }), old = open.Invoke(new object[] { theirs, true, file });
        var names = (string[])get(made, "Names");
        That(names.OrderBy(n => n).SequenceEqual(((string[])get(old, "Names")).OrderBy(n => n)), boat + ": it breaks into the same " + names.Length + " pieces");
        Func<object, string, IEnumerable> list = (thing, key) => (IEnumerable)thing.GetType().GetProperty("Item", new[] { typeof(string) }).GetValue(thing, new object[] { key });
        bool sound = true;
        foreach (object mesh in list(get(made, "G"), "meshes"))
        {
            object piece = decode.Invoke(made, new[] { mesh });
            var normals = (List<Vector3>)get(piece, "Normals");
            sound &= normals.Count > 0 && normals.All(n => Math.Abs(n.x * n.x + n.y * n.y + n.z * n.z - 1f) < .02f);
        }
        That(sound, boat + ": Undertow reads every piece");
        That(list(get(made, "G"), "materials").Cast<object>().Count(m => m.ToString().Contains("\"" + boat + "_Skin\"")) == 1, boat + ": the pieces have the painted material");
    }

    private static float Reach(Vector3[] points, int axis, int side) => points.Max(p => side * (axis == 0 ? p.x : axis == 1 ? p.y : p.z));

    private static void Weapons(Assembly undertow, string models)
    {
        Type builder = undertow.GetType("Undertow.Content.StrategicRuntimeMeshBuilder", true);
        MethodInfo text = builder.GetMethod("ReadText", Hidden), parts = builder.GetMethod("ReadParts", Hidden);
        foreach (string id in (string[])builder.GetField("Ids", Hidden).GetValue(null))
        {
            string file = Path.Combine(models, "stores", id + ".bin");
            bool painted = File.Exists(file);
            if (painted)
                using (FileStream stream = File.OpenRead(file)) painted = HasSheets(ModelFile.Read(stream), "");
            That(painted, id + " has all its sheets");
            string json = (string)text.Invoke(null, new object[] { "Undertow.StoreMesh." + id + ".json" });
            for (int level = 0; level < 2; level++)
                foreach (object part in (IEnumerable)parts.Invoke(null, new object[] { json, level })) RoundShading(id + " level " + level, part);
        }
    }

    /// <summary>Every new normal has length 1 and stays within the angle of its own face.</summary>
    private static void RoundShading(string name, object part)
    {
        Func<string, object> get = field => part.GetType().GetField(field, Hidden).GetValue(part);
        var points = (Vector3[])get("Verts");
        var triangles = (int[])get("Tris");
        var old = (Vector3[])get("CornerNormals");
        Vector3[] made = SmoothNormals.Of(points, triangles, old);
        bool sound = made.Length == triangles.Length;
        int changed = 0;
        for (int i = 0; i < made.Length && sound; i++)
        {
            float length = made[i].x * made[i].x + made[i].y * made[i].y + made[i].z * made[i].z;
            float along = made[i].x * old[i].x + made[i].y * old[i].y + made[i].z * old[i].z;
            sound = Math.Abs(length - 1f) < .01f && along > .5f;
            if (along < .9999f) changed++;
        }
        That(sound && changed > 0, $"{name}: {changed} of {made.Length} corners rounded");
    }

    private static bool Sound(ModelFile.Shape shape) => shape.Points.Length > 0 && shape.Parts.All(p => p.Length > 0 && p.Length % 3 == 0 && p.All(i => i < shape.Points.Length));

    private static bool HasSheets(ModelFile file, string start) =>
        new[] { "colour", "mask", "relief" }.All(s => file.Sheets.TryGetValue(start + s, out ModelFile.Sheet sheet) && sheet.Data.Length == Size(sheet));

    /// <summary>How much more red than blue the strongest colours of a DXT1 picture have, on average over its reddest tenth.</summary>
    private static double Red(ModelFile.Sheet sheet)
    {
        var blocks = Enumerable.Range(0, sheet.Width * sheet.Height / 16).Select(i => BitConverter.ToUInt16(sheet.Data, 8 * i));
        return blocks.Select(c => (c >> 11) * 8 - (c & 31) * 8).OrderByDescending(d => d).Take(sheet.Width * sheet.Height / 160).Average();
    }

    /// <summary>What Unity wants for a compressed picture with all its smaller copies.</summary>
    private static int Size(ModelFile.Sheet sheet)
    {
        int total = 0, block = sheet.Use == ModelFile.Colour ? 8 : 16;
        for (int w = sheet.Width, h = sheet.Height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            total += (w + 3) / 4 * ((h + 3) / 4) * block;
            if (w == 1 && h == 1) return total;
        }
    }

    private static void Fits(string what, Action<Harmony> install)
    {
        string problem = null;
        try { install(new Harmony("check")); }
        catch (Exception e) { problem = e.ToString(); }
        That(problem == null, "the changes to " + what + " fit" + (problem == null ? "" : ": " + problem));
    }
}
