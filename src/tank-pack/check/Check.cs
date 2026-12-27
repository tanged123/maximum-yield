// Runs the plugin outside the game: every private field it touches, its hooks on the real game code, and the vehicles' files.
// run.sh stubs Unity's native calls first, so nothing here can show how a vehicle looks or drives.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TankPack;
using UnityEngine;

internal static class Check
{
    /// <summary>How far each launcher tilts up before it fires, as in Vehicle.cs. Guns are tried level.</summary>
    private static readonly Dictionary<string, float> Tilt = new Dictionary<string, float> { ["tos1a"] = 6, ["pereh"] = 12, ["hive"] = 24, ["shahed"] = 20, ["brahmos"] = 40 };

    private static int failures;

    private static int Main(string[] args)
    {
        Fields();
        Hooks();
        Loading();
        Table();
        foreach (TankPack.Vehicle vehicle in TankPack.Vehicle.All)
            foreach (string name in vehicle.Files) Fits(vehicle, name, Path.Combine(args[0], name + ".tank"));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static void Fields()
    {
        foreach (Type owner in typeof(Of).GetNestedTypes(BindingFlags.NonPublic))
        {
            string wrong = null;
            try { RuntimeHelpers.RunClassConstructor(owner.TypeHandle); }
            catch (TypeInitializationException ex) { wrong = ex.InnerException.Message; }
            That(wrong == null, $"the game still has the fields of its {owner.Name}{(wrong == null ? "" : ": " + wrong)}");
        }
        Type part = Of.Vehicle.Folding.Kind.GetElementType();
        foreach (string name in new[] { "transform", "deployRate", "angleDeployed", "positionStowed", "positionDeployed", "turret" })
            That(AccessTools.Field(part, name) != null, $"a folding part has a {name}");
        That(Enum.GetName(Of.Turret.Search.Kind, Of.Datalink) == "datalink", "a turret can fire at what its side knows of");
        That(AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache") != null, "the game's list of vehicles can be made anew");
    }

    private static void Hooks()
    {
        Plugin.Hook(new Harmony("check"));
        foreach (MethodInfo hooked in new[] { AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), AccessTools.DeclaredMethod(typeof(Turret), "AssessTargetPriority") })
            That(Harmony.GetPatchInfo(hooked)?.Owners.Contains("check") == true, $"{hooked.DeclaringType.Name}.{hooked.Name} is hooked");
    }

    /// <summary>The game calls the plugin while its list is still loading: Encyclopedia.i gives nothing then, as it does here.</summary>
    private static void Loading()
    {
        var book = (Encyclopedia)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Encyclopedia));
        book.missiles = new List<MissileDefinition>();
        AccessTools.Field(typeof(Encyclopedia), "Lookup").SetValue(null, new Dictionary<string, UnitDefinition>());
        Plugin.Book = book;
        string wrong = null;
        try { AccessTools.Method(typeof(Build), "FindMissile").Invoke(null, new object[] { "none" }); }
        catch (TargetInvocationException ex) { wrong = ex.InnerException.Message; }
        That(wrong == null, "a missile is looked for while the game's list still loads" + (wrong == null ? "" : ": " + wrong));

        // Nothing in this list is filled, so entering vehicles in it goes wrong. That may not reach the game.
        Plugin.Log = new BepInEx.Logging.ManualLogSource("check");
        int errors = 0;
        Plugin.Log.LogEvent += (sender, line) => errors++;
        try { AccessTools.Method(typeof(Plugin), "ListLoaded").Invoke(null, new object[] { book }); }
        catch (TargetInvocationException ex) { wrong = ex.InnerException.Message; }
        That(wrong == null && errors == 1, "an error in the plugin goes in the log and doesn't stop the game from loading");
    }

    private static void Table()
    {
        TankPack.Vehicle[] all = TankPack.Vehicle.All;
        That(all.Select(v => v.Key).Distinct().Count() == all.Length && all.Select(v => v.NetworkId).Distinct().Count() == all.Length, $"{all.Length} vehicles, each with its own key and network number");
        Func<string, float> price = name => all.Single(v => v.Name == name).Price;
        const float type12 = 11.2f;
        That(new[] { "M1A2 Abrams", "T-90M" }.All(n => price(n) < type12 && price(n) > price("T-72B3") && price(n) > price("Leopard 1A5")), "the game's tanks cost more than the real ones, and those of the Cold War least");
    }

    private static void Fits(TankPack.Vehicle vehicle, string name, string path)
    {
        TankFile file = TankFile.Read(path);
        string[] parts = vehicle.HullMass == 0 ? new[] { "gun" } : new[] { "chassis", "turret", "gun", "belt left", "belt right" };
        if (vehicle.Base == "MBT") parts = parts.Concat(new[] { "mg", "mggun" }).ToArray();
        string[] missing = parts.Where(p => !file.Near.ContainsKey(p)).Concat(parts.Where(p => !p.StartsWith("belt") && !file.Pivots.ContainsKey(p))).ToArray();
        That(missing.Length == 0, $"{name}: {file.Near.Values.Sum(s => s.Corners.Length) / 3} triangles, far {file.Far.Values.Sum(s => s.Corners.Length) / 3}, all parts there {string.Join(", ", missing)}");
        That(file.Near.Values.Concat(file.Far.Values).Concat(file.Solid.Values).All(s => s.Corners.All(c => c < s.Points.Length) && s.Points.All(p => !float.IsNaN(p.x + p.y + p.z) && Math.Abs(p.x) + Math.Abs(p.y) + Math.Abs(p.z) < 20)), name + ": sound shapes");
        That(file.Solid.Values.All(s => s.Corners.Length / 3 <= 255 && Volume(s) > 0), name + ": shapes for hits are closed and small enough");
        That(new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }.SequenceEqual(file.Paint.Select(p => p.Use)), name + ": four pictures");
        if (vehicle.HullMass > 0)
        {
            float low = file.Near["belt left"].Points.Min(p => p.y) + vehicle.Ride;
            That(Math.Abs(low) < .06f, $"{name}: its tracks touch the ground ({low * 100:0} cm)");
            Grounded(file, name);
        }

        // The game holds fire while something close is in the gun's way, and a missile must not meet its own vehicle.
        float up;
        Tilt.TryGetValue(name, out up);
        int turn = vehicle.HullMass == 0 ? 0 : vehicle.NoTurret ? 25 : 180;
        var blocked = new List<int>();
        for (int side = -turn; side <= turn; side += 5)
        {
            if (Hits(file, Vector3Zero, side, up, name) || file.Shots.Any(s => Hits(file, s, side, up, name))) blocked.Add(side);
        }
        That(file.Shots.Length > 0 && blocked.Count == 0, $"{name}: {file.Shots.Length} muzzles, clear to all sides {(blocked.Count > 0 ? "but " + string.Join(" ", blocked) : "")}");
    }

    /// <summary>
    /// The game looks for the ground straight down from the vehicle's zero. The line passes our own shapes only if it starts inside
    /// them. If it starts above one, the vehicle takes itself for the ground and climbs into the sky, as the T-90M did.
    /// </summary>
    private static void Grounded(TankFile file, string name)
    {
        Vector3 down = new Vector3(0, -1, 0), above = new Vector3(0, .05f, 0);
        That(!Enters(file.Solid["chassis"], above, down) && Enters(file.Solid["chassis"], new Vector3(0, 20, 0), down), name + ": the hull's shape reaches over its zero");
        var bad = new List<int>();
        for (int side = -180; side < 180; side += 5)
        {
            foreach (string part in new[] { "turret", "gun" })
            {
                TankFile.Shape shape;
                if (!file.Solid.TryGetValue(part, out shape)) continue;
                Vector3 fromTurret = Turned(Vector3Zero - file.Pivots["turret"], -side);
                if (Enters(shape, part == "gun" ? fromTurret - (file.Pivots["gun"] - file.Pivots["turret"]) : fromTurret, down)) bad.Add(side);
            }
        }
        That(bad.Count == 0, $"{name}: no turned turret or gun lies under its zero {string.Join(" ", bad)}");
    }

    private static readonly Vector3 Vector3Zero = new Vector3(0, 0, 0);

    /// <summary>Whether a line from a point on the gun, turned and tilted, enters the hull or the turret from outside.</summary>
    private static bool Hits(TankFile file, Vector3 from, float side, float up, string name)
    {
        Vector3 toGun = file.Pivots["gun"] - file.Pivots["turret"];
        Vector3 start = Tilted(from, up) + toGun, way = Tilted(new Vector3(0, 0, 1), up);
        TankFile.Shape turret, hull;
        if (file.Solid.TryGetValue("turret", out turret) && Enters(turret, start, way)) return true;
        return file.Solid.TryGetValue("chassis", out hull) && Enters(hull, Turned(start, side) + file.Pivots["turret"], Turned(way, side));
    }

    private static Vector3 Tilted(Vector3 p, float degrees)
    {
        double a = degrees * Math.PI / 180;
        return new Vector3(p.x, (float)(p.y * Math.Cos(a) + p.z * Math.Sin(a)), (float)(p.z * Math.Cos(a) - p.y * Math.Sin(a)));
    }

    private static Vector3 Turned(Vector3 p, float degrees)
    {
        double a = degrees * Math.PI / 180;
        return new Vector3((float)(p.x * Math.Cos(a) + p.z * Math.Sin(a)), p.y, (float)(p.z * Math.Cos(a) - p.x * Math.Sin(a)));
    }

    private static bool Enters(TankFile.Shape shape, Vector3 from, Vector3 way)
    {
        // A convex shape: the line is inside between the last plane it enters and the first it leaves.
        float enter = float.NegativeInfinity, leave = float.PositiveInfinity;
        for (int i = 0; i < shape.Corners.Length; i += 3)
        {
            Vector3 a = shape.Points[shape.Corners[i]], n = Vector3.Cross(shape.Points[shape.Corners[i + 1]] - a, shape.Points[shape.Corners[i + 2]] - a);
            float along = Vector3.Dot(way, n), off = Vector3.Dot(a - from, n);
            if (Math.Abs(along) < 1e-9f)
            {
                if (off < 0) return false;
                continue;
            }
            if (along < 0) enter = Math.Max(enter, off / along);
            else leave = Math.Min(leave, off / along);
        }
        return enter > 0 && enter < leave;
    }

    private static double Volume(TankFile.Shape s)
    {
        double sum = 0;
        for (int i = 0; i < s.Corners.Length; i += 3) sum += Vector3.Dot(s.Points[s.Corners[i]], Vector3.Cross(s.Points[s.Corners[i + 1]], s.Points[s.Corners[i + 2]])) / 6;
        return sum;
    }
}
