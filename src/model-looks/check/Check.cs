// Runs the plugin outside the game: its hook must fit the real Blueprinter, and every file of models must be whole. run.sh stubs
// Unity's native calls first, so the looks themselves can only be seen in the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BepInEx.Logging;
using HarmonyLib;
using ModelLooks;
using UnityEngine;

internal static class Check
{
    private static int failures;

    private static int Main(string[] arguments)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Run(arguments[0], arguments[1]);
        Superplanes(arguments[2]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string blueprinterPath, string folder)
    {
        Assembly blueprinter = Assembly.LoadFrom(blueprinterPath);
        Plugin.Hook(new Harmony(Plugin.Guid), blueprinter);
        Steps(blueprinter, Directory.GetFiles(folder, "*.looks").First());
        That(blueprinter.GetTypes().SelectMany(t => t.GetCustomAttributesData()).Any(a => a.AttributeType.Name == "BepInPlugin" && Plugin.BlueprinterGuid.Equals(a.ConstructorArguments[0].Value)), "Blueprinter has the name we wait for");

        string[] files = Directory.GetFiles(folder, "*.looks");
        That(files.Length > 0, "there are files of models");
        foreach (string path in files) Whole(Path.GetFileName(path), LooksFile.Read(path));

        byte[] cut = File.ReadAllBytes(files[0]).Take(100000).ToArray();
        That(Throws(() => LooksFile.Read(new MemoryStream(cut))), "a file that is cut off is refused");
    }

    /// <summary>The hooks must fit the game and the superplanes' own code.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Superplanes(string folder)
    {
        Assembly game = Assembly.LoadFrom(Path.GetFullPath("lib/Assembly-CSharp.dll"));
        MethodInfo filled = AccessTools.Method(game.GetType("Encyclopedia"), "AfterLoad", Type.EmptyTypes);
        LateWeapons.Follow(new Harmony(Plugin.Guid), () => { });
        LateWeapons.Follow(new Harmony(Plugin.Guid), () => { });
        That(Harmony.GetPatchInfo(filled)?.Postfixes.Count == 1, "one hook on the game's list of units serves all");
        Assembly adler = Assembly.LoadFrom(Path.Combine(folder, "ADA01B.Adler.dll")), morgan = Assembly.LoadFrom(Path.Combine(folder, "ADFX02.dll"));
        int problems = 0;
        ModelLooks.Superplanes.ShareMissile(new Harmony(Plugin.Guid), adler, morgan, _ => { }, _ => problems++);
        MethodInfo load = AccessTools.Method(adler.GetType("ADA01B.ADA01BWeaponAssets"), "Load");
        That(Harmony.GetPatchInfo(load)?.Postfixes.Count == 1, "the Adler can be handed the Morgan's missile");
        var names = new Dictionary<string, string>
        {
            ["X02S.StrikeWyvern"] = ModelLooks.Superplanes.WyvernId, ["CFA44.Nosferatu"] = ModelLooks.Superplanes.NosferatuId,
            ["ADA01B.Adler"] = ModelLooks.Superplanes.AdlerId, ["ADFX02"] = ModelLooks.Superplanes.MorganId,
        };
        foreach (KeyValuePair<string, string> plane in names)
        {
            bool named = Assembly.LoadFrom(Path.Combine(folder, plane.Key + ".dll")).GetTypes().SelectMany(t => t.GetCustomAttributesData())
                .Any(a => a.AttributeType.Name == "BepInPlugin" && plane.Value.Equals(a.ConstructorArguments[0].Value));
            That(named, $"{plane.Key} has the name {plane.Value}");
        }
    }

    /// <summary>The models must wait until Blueprinter has given the mods the game's materials, and then go in once.</summary>
    private static void Steps(Assembly blueprinter, string file)
    {
        MethodInfo step = AccessTools.Method(blueprinter.GetType("Blueprinter.Api"), "SetState");
        That(Harmony.GetPatchInfo(step)?.Postfixes.Count == 1, "the hook fits Blueprinter");
        var log = new ManualLogSource("check");
        int warnings = 0;
        log.LogEvent += (_, line) => { if (line.Level != LogLevel.Info) warnings++; };
        AccessTools.Field(typeof(Plugin), "log").SetValue(null, log);
        var waiting = (List<Task<LooksFile>>)AccessTools.Field(typeof(Plugin), "waiting").GetValue(null);
        waiting.Add(Task.FromResult(LooksFile.Read(file)));
        foreach (object state in Enum.GetValues(step.GetParameters()[0].ParameterType))
        {
            if (state.ToString() == Plugin.ModsPainted) That(waiting.Count == 1, "nothing goes in before the mods have their paint");
            step.Invoke(null, new[] { state });
            if (state.ToString() == Plugin.ModsPainted) That(waiting.Count == 0 && warnings == 0, "the models go in right after it, without a warning");
        }
    }

    private static bool Throws(Action action)
    {
        try { action(); }
        catch (Exception) { return true; }
        return false;
    }

    private static void Whole(string file, LooksFile looks)
    {
        bool gathered = looks.Models.Any(m => m.Hidden);      // one model for several pieces is larger than the one it stands for
        foreach (LooksFile.Model m in looks.Models)
        {
            string name = $"{file} {m.Name} ({m.OldPoints})";
            bool sound = m.OldPoints > 0 && m.Sheet < looks.Sheets.Length && m.Corners.Length > 0
                && m.Corners.All(list => list.Length % 3 == 0 && list.All(c => c < m.Points.Length))
                && m.Points.All(p => Finite(p.x) && Finite(p.y) && Finite(p.z)) && m.Places.All(p => Finite(p.x) && Finite(p.y))
                && m.Normals.All(n => Math.Abs(n.x * n.x + n.y * n.y + n.z * n.z - 1f) < .01f)
                && (m.Sheet < 0 || m.Corners.Length == 1);
            That(sound, $"{name}: {m.Points.Length} points, {m.Corners.Sum(list => list.Length) / 3} triangles");
            if (!sound || m.Hidden) continue;
            // The new model must fill the old one's place. Rounding pushes a flat side out a little, but never past the corners' circle.
            That(Fits(m, p => p.x, m.OldSize.x, gathered) && Fits(m, p => p.y, m.OldSize.y, gathered) && Fits(m, p => p.z, m.OldSize.z, gathered), $"{name}: as large as the old one");
            // A round edge can fold a sliver of the flat face beside it, which nobody sees; whole faces must not be turned.
            double inward = m.Corners.Sum(list => Inward(m, list));
            That(inward < .01, $"{name}: {inward:P2} of its surface looks inward");
        }
        That(looks.Models.Any(m => !m.Hidden), $"{file}: not everything is hidden");
        That(looks.Models.GroupBy(m => (m.Name, m.OldPoints, m.OldSize.x, m.OldSize.y, m.OldSize.z)).All(g => g.Count() == 1), $"{file}: no two models stand for the same old one");
        That(looks.Sheets.All(s => Math.Max(s.Colour, Math.Max(s.Mask, s.Relief)) < looks.Pictures.Length), $"{file}: every sheet has its pictures");
        foreach (LooksFile.Picture p in looks.Pictures)
        {
            int bytes = 0;
            for (int w = p.Width, h = p.Height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                bytes += (w + 3) / 4 * ((h + 3) / 4) * (p.Opaque ? 8 : 16);
                if (w == 1 && h == 1) break;
            }
            That(bytes == p.Pixels.Length, $"{file}: a picture of {p.Width} x {p.Height} has {p.Pixels.Length} bytes");
        }
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static bool Fits(LooksFile.Model m, Func<Vector3, float> axis, float old, bool gathered)
    {
        float now = m.Points.Max(axis) - m.Points.Min(axis);
        // Shapes for a distance may lose the bulge of a tyre.
        return now > old * (m.Name.Contains("_LOD") ? .9f : .97f) && now < old * (gathered ? 2f : 1.09f);
    }

    /// <summary>The share of these triangles' surface that faces against its shading.</summary>
    private static double Inward(LooksFile.Model m, ushort[] corners)
    {
        double inward = 0, all = 0;
        for (int i = 0; i < corners.Length; i += 3)
        {
            Vector3 a = m.Points[corners[i]], b = m.Points[corners[i + 1]], c = m.Points[corners[i + 2]];
            Vector3 p = m.Normals[corners[i]], q = m.Normals[corners[i + 1]], r = m.Normals[corners[i + 2]];
            double ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z, vx = c.x - a.x, vy = c.y - a.y, vz = c.z - a.z;
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx, area = Math.Sqrt(x * x + y * y + z * z);
            all += area;
            if (x * (p.x + q.x + r.x) + y * (p.y + q.y + r.y) + z * (p.z + q.z + r.z) < 0) inward += area;
        }
        return all > 0 ? inward / all : 0;
    }
}
