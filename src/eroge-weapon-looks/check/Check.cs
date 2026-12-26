// Runs the plugin outside the game: its hook must fit the real pack, and every weapon file must be whole. run.sh stubs Unity's
// native calls first, so the looks themselves can only be seen in the game.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using ErogeWeaponLooks;
using HarmonyLib;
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
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string packPath, string folder)
    {
        Assembly pack = Assembly.LoadFrom(packPath);
        var harmony = new Harmony(Plugin.Guid);
        Plugin.Hook(harmony, pack);
        MethodInfo repair = pack.GetType(Plugin.Repairs).GetMethod(Plugin.Repair, BindingFlags.Static | BindingFlags.NonPublic);
        That(Harmony.GetPatchInfo(repair)?.Postfixes.Count == 1, "the hook fits the pack");
        That(pack.GetTypes().SelectMany(t => t.GetCustomAttributesData()).Any(a => a.AttributeType.Name == "BepInPlugin" && Plugin.PackGuid.Equals(a.ConstructorArguments[0].Value)), "the pack has the plugin we wait for");

        string[] files = Directory.GetFiles(folder, "*.bin");
        That(files.Length == 15, "there are fifteen weapons");
        foreach (string path in files) Whole(Path.GetFileNameWithoutExtension(path), WeaponFile.Read(path));
        That(Weapons.Open(folder).Count == files.Length, "the plugin opens them all");

        byte[] cut = File.ReadAllBytes(files[0]).Take(100000).ToArray();
        That(Throws(() => WeaponFile.Read(new MemoryStream(cut))), "a file that is cut off is refused");
        That(Throws(() => Weapons.Open("lib")), "a folder without weapons is refused");
    }

    private static bool Throws(Action action)
    {
        try { action(); }
        catch (Exception) { return true; }
        return false;
    }

    private static void Whole(string name, WeaponFile weapon)
    {
        That(weapon.Shapes.Length > 0 && weapon.Shapes.Select(s => s.Path).Distinct().Count() == weapon.Shapes.Length, $"{name}: {weapon.Shapes.Length} parts, each with its own place");
        foreach (WeaponFile.Shape s in weapon.Shapes)
        {
            bool sound = s.Corners.Length > 0 && s.Corners.Length % 3 == 0 && s.Corners.All(c => c < s.Points.Length)
                && s.Normals.All(n => Math.Abs(n.x * n.x + n.y * n.y + n.z * n.z - 1f) < .01f)
                && s.Places.All(p => p.x >= 0f && p.x <= 1f && p.y >= 0f && p.y <= 1f);
            int along = 0, against = 0;
            for (int i = 0; sound && i < s.Corners.Length; i += 3)
            {
                Vector3 a = s.Points[s.Corners[i]], b = s.Points[s.Corners[i + 1]], c = s.Points[s.Corners[i + 2]];
                Vector3 u = new Vector3(b.x - a.x, b.y - a.y, b.z - a.z), v = new Vector3(c.x - a.x, c.y - a.y, c.z - a.z), n = s.Normals[s.Corners[i]];
                double side = (u.y * v.z - u.z * v.y) * (double)n.x + (u.z * v.x - u.x * v.z) * (double)n.y + (u.x * v.y - u.y * v.x) * (double)n.z;
                if (side >= 0) along++;
                else against++;
            }
            if (!sound || against > along / 100) That(false, $"{name} {s.Path}: sound {sound}, {against} of {along + against} faces look inward");
        }
        foreach (WeaponFile.Picture p in new[] { weapon.Colour, weapon.Mask, weapon.Relief })
        {
            int bytes = 0;
            for (int w = p.Width, h = p.Height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                bytes += (w + 3) / 4 * ((h + 3) / 4) * (p.Opaque ? 8 : 16);
                if (w == 1 && h == 1) break;
            }
            if (bytes != p.Pixels.Length) That(false, $"{name}: a picture has {p.Pixels.Length} bytes in place of {bytes}");
        }
    }
}
