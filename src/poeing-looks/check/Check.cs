// Runs the plugin on the real Poeing Pack outside the game: its patches must fit, the mod's own loader must read our models, with
// every part, hinge and hull it needs, and the badges must land where the mod puts them. run.sh stubs Unity's native calls first,
// so the looks themselves can only be seen in the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using NuclearOption.SavedMission;
using PoeingLooks;
using Plane = PoeingLooks.Plane;
using UnityEngine;

internal static class Check
{
    private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int failures;

    private static int Main(string[] arguments)
    {
        string[] folders = arguments.Skip(1).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(arguments[0]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static object Get(object thing, string field) => thing.GetType().GetField(field, Hidden).GetValue(thing);

    private static bool FakeShader(ref Shader __result)
    {
        __result = (Shader)FormatterServices.GetUninitializedObject(typeof(Shader));
        return false;
    }

    // the graphics card's side of a picture is only there in the game
    private static bool FakeUpload(ref Texture2D __result)
    {
        __result = (Texture2D)FormatterServices.GetUninitializedObject(typeof(Texture2D));
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string files)
    {
        Assembly poeing = Assembly.Load("PoeingPack");
        Type model = poeing.GetType("PoeingPack.Model", true), badges = poeing.GetType("PoeingPack.BdfInsignia", true);
        new Harmony("check").Patch(AccessTools.Method(typeof(Shader), "Find"), prefix: new HarmonyMethod(typeof(Check), nameof(FakeShader)));
        new Harmony("check").Patch(AccessTools.Method(typeof(Picture), "Upload"), prefix: new HarmonyMethod(typeof(Check), nameof(FakeUpload)));
        ConstructorInfo make = model.GetConstructors(Hidden).Single(c => c.GetParameters().Length == 3);
        var geometry = Plane.All.SelectMany(p => p.Models.Select(m => (plane: p, model: m))).ToArray();
        // an existing picture keeps the mod from decoding its own large ones here
        object picture = FormatterServices.GetUninitializedObject(typeof(Texture2D));
        Func<string, string, IDictionary> read = (file, surface) => (IDictionary)Get(make.Invoke(new[] { file, surface, picture }), "sections");
        var old = geometry.ToDictionary(g => g.model, g => read(g.model, g.plane.Surface));

        foreach (Plane plane in Plane.All)
        {
            string[] missing = plane.Files.Where(f => !File.Exists(Path.Combine(files, f))).ToArray();
            That(missing.Length == 0, plane.Name + ": all its files are there" + (missing.Length > 0 ? ", but not " + string.Join(", ", missing) : ""));
            foreach (string file in plane.Files.Where(f => f.EndsWith(".tex") && !missing.Contains(f)))
            {
                Picture p = Picture.Read(Path.Combine(files, file));
                bool map = file.Contains(".relief.") || file.Contains(".gloss.");
                That(p.Linear == map && p.Width % 4 == 0 && p.Height % 4 == 0, $"{file}: {p.Format}, {p.Width} x {p.Height}, {p.Data.Length >> 20} MB");
            }
        }
        Swap.Install(new Harmony(Plugin.Guid), poeing, files, Plane.All);
        That(true, "every patch fits this version of the mod");
        var worn = (IDictionary)poeing.GetType("PoeingPack.DamageSkin", true).GetField("damagedPaint", Hidden).GetValue(null);
        int steps = Swap.Steps().Count();
        That(steps == 4 && new HashSet<string>(worn.Keys.Cast<string>()).SetEquals(new[] { "wear-eagle.jpg", "wear-neptune-naval.jpg", "wear-neptune.jpg", "wear-paint.jpg" }) && !Swap.Steps().Any(),
            "the four pictures of damaged aircraft are on the mod's list before the first hit");

        foreach (var g in geometry)
        {
            Plane plane = g.plane;
            string file = g.model;
            IDictionary a = old[file], b = read(file, plane.Surface);
            That(a.Count > 0 && a.Keys.Cast<string>().SequenceEqual(b.Keys.Cast<string>()), $"{file}: the same {a.Count} parts in the same order");
            float far = 0f;
            string where = "";
            bool sound = true, hulls = true;
            long before = 0, after = 0;
            foreach (string name in a.Keys)
            {
                object s = a[name], n = b[name];
                var p = (Vector3[])Get(s, "points");
                var q = (Vector3[])Get(n, "points");
                var tris = (int[])Get(n, "indices");
                before += ((int[])Get(s, "indices")).Length / 3;
                after += tris.Length / 3;
                sound &= tris.Length % 3 == 0 && tris.All(i => i >= 0 && i < q.Length) && ((Vector3[])Get(n, "normals")).All(v => Math.Abs(v.sqrMagnitude - 1f) < .01f || v.sqrMagnitude == 0f)
                    && ((Vector2[])Get(n, "uv")).All(u => !float.IsNaN(u.x + u.y));
                hulls &= ((Vector3[])Get(s, "hull")).SequenceEqual((Vector3[])Get(n, "hull")) && ((int[])Get(s, "hullIndices")).SequenceEqual((int[])Get(n, "hullIndices"));
                if (p.Length == 0 || q.Length == 0 || file == "eagle.bin" && (name == "radomeBearing" || name.EndsWith("fuselage_R"))) continue;   // the legs moved
                for (int axis = 0; axis < 3; axis++)
                {
                    float d = Math.Max(Math.Abs(p.Max(v => v[axis]) - q.Max(v => v[axis])), Math.Abs(p.Min(v => v[axis]) - q.Min(v => v[axis])));
                    if (d <= far) continue;
                    far = d;
                    where = name;
                }
            }
            That(sound, $"{file}: faces, normals and paint places are sound, {before} faces before and {after} now");
            That(hulls, file + ": what missiles and the ground hit is unchanged");
            That(far < .15f, $"{file}: no part's outline moved more than {far:0.000} m ({where})");
        }
        // the radome's legs come off with the radome
        IDictionary eagle = read("eagle.bin", "eagle.jpg");
        Func<IDictionary, string, float> top = (m, name) => ((Vector3[])Get(m[name], "points")).Max(v => v.y);
        Func<IDictionary, string, float> bottom = (m, name) => ((Vector3[])Get(m[name], "points")).Min(v => v.y);
        string[] rear = eagle.Keys.Cast<string>().Where(k => k.EndsWith("fuselage_R")).ToArray();
        float hull = rear.Max(k => top(eagle, k)), legs = top(old["eagle.bin"], "fuselage_R");
        That(rear.Length == 7 && hull < 3f && legs > 5f, $"E-9: the hull and its {rear.Length - 1} damaged versions end at {hull:0.00} m, without the legs up to {legs:0.00} m");
        float foot = bottom(eagle, "radomeBearing");
        That(foot < hull && top(eagle, "radomeBearing") > 5f, $"E-9: the radome's hub stands on the legs, from {foot:0.00} m up");
        CheckLoadouts(poeing);
        // every face of the P-5's wells has a twin that faces the other way
        IDictionary fittings = read("neptune-fittings.bin", "neptune-fittings.png");
        foreach (string name in new[] { "well L", "well R", "well N" })
        {
            var points = (Vector3[])Get(fittings[name], "points");
            var normals = (Vector3[])Get(fittings[name], "normals");
            var faces = (int[])Get(fittings[name], "indices");
            int half = faces.Length / 2;
            That(half > 0 && Enumerable.Range(0, half).All(i => points[faces[i]] == points[faces[faces.Length - 1 - i]] && normals[faces[i]] == -normals[faces[faces.Length - 1 - i]]),
                $"P-5: {name} can be seen from both sides, {half / 3} faces each");
        }
        // Model.Hinge looks for points on these lines
        IDictionary yal = read("shape.bin", "paint.png");
        foreach (string name in yal.Keys.Cast<string>().Where(k => k.StartsWith("$spoiler") || k.StartsWith("aileron_") || k.StartsWith("elevator_")).ToArray())
        {
            var hinge = name[0] == '$' ? (at: 2.4f, slope: -.54f) : name[0] == 'a' ? (at: -.025f, slope: -.623f) : (at: -34.19f, slope: -.49f);
            Func<IDictionary, Vector3[]> line = m => ((Vector3[])Get(m[name], "points")).Where(v => Math.Abs(v.z - (hinge.at + 5.33f) * .9847095f - hinge.slope * Math.Abs(v.x)) < .035f).ToArray();
            Vector3[] was = line(old["shape.bin"]), now = line(yal);
            bool same = now.Length > 1 && Math.Abs(was.Min(v => v.x) - now.Min(v => v.x)) < .08f && Math.Abs(was.Max(v => v.x) - now.Max(v => v.x)) < .08f;
            foreach (Func<IEnumerable<Vector3>, float> end in new Func<IEnumerable<Vector3>, float>[] { l => l.Min(v => v.x), l => l.Max(v => v.x) })
                if (same) same = Math.Abs(was.Where(v => Math.Abs(v.x - end(was)) < .06f).Average(v => v.y) - now.Where(v => Math.Abs(v.x - end(now)) < .06f).Average(v => v.y)) < .03f;
            That(same, "YAL-1: " + name + " still turns about its hinge line");
        }
        // where the badges land
        Type areas = badges.GetNestedType("YalArea", Hidden);
        MethodInfo project = badges.GetMethod("YalProjection", Hidden);
        foreach (var badge in new[]
        {
            (area: "Forward", parts: new[] { "cockpit", "fuselage_FF" }, x: 0f, y: .84f, z: 26.63f), ("Aft", new[] { "tail", "fuselage_R" }, 0f, .17f, -18.36f), ("Fin", new[] { "finTip" }, 0f, 10.98f, -30.2f),
            ("LeftWing", new[] { "wing2_L", "aileron_L" }, -24f, 0f, -7.65f), ("RightWing", new[] { "wing2_R", "aileron_R" }, 24f, 0f, -7.65f),
        })
        {
            object value = Enum.Parse(areas, badge.area);
            var centres = new List<Vector3>();
            foreach (string part in badge.parts)
            {
                var points = (Vector3[])Get(yal[part], "points");
                var uv = (Vector2[])Get(yal[part], "uv");
                var tris = (int[])Get(yal[part], "indices");
                Func<int, Vector2> place = i => (Vector2)project.Invoke(null, new[] { value, (object)uv[i] });
                for (int i = 0; i < tris.Length; i += 3)
                {
                    // the middle of the badge, inside this face: weights by areas
                    Vector2 a = place(tris[i]), b = place(tris[i + 1]), c = place(tris[i + 2]), m = new Vector2(.5f, .5f);
                    float whole = Cross(b - a, c - a);
                    if (Math.Abs(whole) < 1e-9f) continue;
                    float v = Cross(m - a, c - a) / whole, w = Cross(b - a, m - a) / whole;
                    if (v < 0f || w < 0f || v + w > 1f) continue;
                    centres.Add(points[tris[i]] * (1f - v - w) + points[tris[i + 1]] * v + points[tris[i + 2]] * w);
                }
            }
            Func<Vector3, bool> right = c => Math.Abs(c.z - badge.z) < .15f && (badge.x == 0f ? Math.Abs(c.y - badge.y) < .25f : Math.Abs(c.x - badge.x) < .15f);
            int needed = badge.x == 0f ? 2 : 1;                                       // both sides of the hull and the fin, one wing
            That(centres.Count >= needed && centres.All(right) && (badge.x != 0f || centres.Any(c => c.x > 0f) && centres.Any(c => c.x < 0f)),
                $"YAL-1: the {badge.area} badge is in its place ({string.Join("; ", centres.Take(3).Select(c => $"{c.x:0.0} {c.y:0.0} {c.z:0.0}"))})");
        }
    }

    /// <summary>Lets the mod's own code fit an E-9 with a loadout, as the game does before it hangs the weapons on.</summary>
    private static void CheckLoadouts(Assembly poeing)
    {
        Type eagle = poeing.GetType("PoeingPack.Eagle", true);
        MethodInfo fit = AccessTools.Method(eagle, "FitStandardRadar");
        Func<Type, object> blank = FormatterServices.GetUninitializedObject;
        Func<int, Loadout.Mount[]> hung = items => Enumerable.Range(0, items).Select(_ => new Loadout.Mount((WeaponMount)blank(typeof(WeaponMount)))).ToArray();
        Func<Loadout.Mount[], Loadout> load = mounts => { var l = new Loadout(); l.mounts.AddRange(mounts); return l; };
        Loadout.Mount[] standard = hung(2);
        var definition = (AircraftDefinition)blank(typeof(AircraftDefinition));
        definition.aircraftParameters = (AircraftParameters)blank(typeof(AircraftParameters));
        var ready = (StandardLoadout)blank(typeof(StandardLoadout));
        ready.loadout = load(standard);
        AccessTools.Field(typeof(AircraftParameters), "StandardLoadouts").SetValue(definition.aircraftParameters, new[] { ready });
        AccessTools.Field(eagle, "Plane").SetValue(null, definition);
        Func<Loadout, Loadout.Mount[]> after = chosen =>
        {
            var aircraft = (Aircraft)blank(typeof(Aircraft));
            ((Unit)aircraft).definition = definition;
            aircraft.weaponManager = (WeaponManager)blank(typeof(WeaponManager));
            aircraft.weaponManager.hardpointSets = new HardpointSet[2];
            aircraft.loadout = chosen;
            fit.Invoke(null, new object[] { aircraft });
            return aircraft.loadout.mounts.ToArray();
        };
        Loadout.Mount[] bare = { Loadout.Mount.Empty, standard[1] };
        That(after(load(bare)).SequenceEqual(standard), "E-9: the mod alone puts a radome back that was taken off");
        Loadouts.Install(new Harmony("loadouts"), poeing);
        That(after(load(bare)).SequenceEqual(bare), "E-9: with the plugin it stays off");
        That(after(load(standard)).SequenceEqual(standard), "E-9: a radome that was chosen stays on");
        That(after(null).SequenceEqual(standard) && after(new Loadout()).SequenceEqual(standard), "E-9: without a loadout it still gets the standard one");
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
}
