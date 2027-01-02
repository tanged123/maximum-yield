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
        foreach (string name in new[] { "transform", "deployRate", "angleDeployed", "positionStowed", "positionDeployed", "turret", "radar", "angleStowed", "disableWhenStowed" })
            That(AccessTools.Field(part, name) != null, $"a folding part has a {name}");
        That(Enum.GetName(Of.Turret.Search.Kind, Of.Datalink) == "datalink", "a turret can fire at what its side knows of");
        That(Enum.GetName(Of.Turret.Search.Kind, Of.OwnEyes) == "assignedTargetDetectors", "a turret can fire at what its own detectors see");
        That(Of.Detector.SpinPart != null && Of.Detector.SpinSpeed != null, "a radar's dish can be made to turn");
        That(AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache") != null, "the game's list of vehicles can be made anew");
    }

    private static void Hooks()
    {
        Plugin.Hook(new Harmony("check"));
        foreach (MethodInfo hooked in new[] { AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), AccessTools.DeclaredMethod(typeof(Turret), "AssessTargetPriority"),
            AccessTools.DeclaredMethod(typeof(Airbase), "OnStartServer"), AccessTools.DeclaredMethod(typeof(Hangar), "CanSpawnAircraft"), AccessTools.DeclaredMethod(typeof(Hangar), "SpawnAircraft") })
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
        string[] parts = Parts(vehicle, name);
        string[] missing = parts.Where(p => !file.Near.ContainsKey(p)).Concat(parts.Where(p => !p.StartsWith("belt") && !file.Pivots.ContainsKey(p))).ToArray();
        That(missing.Length == 0, $"{name}: {file.Near.Values.Sum(s => s.Corners.Length) / 3} triangles, far {file.Far.Values.Sum(s => s.Corners.Length) / 3}, all parts there {string.Join(", ", missing)}");
        That(file.Near.Values.Concat(file.Far.Values).Concat(file.Solid.Values).All(s => s.Corners.All(c => c < s.Points.Length) && s.Points.All(p => !float.IsNaN(p.x + p.y + p.z) && Math.Abs(p.x) + Math.Abs(p.y) + Math.Abs(p.z) < 45)), name + ": sound shapes");
        That(file.Solid.Values.All(s => s.Corners.Length / 3 <= 255 && Volume(s) > 0), name + ": shapes for hits are closed and small enough");
        That(new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }.SequenceEqual(file.Paint.Select(p => p.Use)), name + ": four pictures");
        if (vehicle.HullMass > 0)
        {
            float low = (file.Near.ContainsKey("belt left") ? file.Near["belt left"].Points.Min(p => p.y) : file.Near["axle1"].Points.Min(p => p.y) + file.Pivots["axle1"].y) + vehicle.Ride;
            That(Math.Abs(low) < .06f, $"{name}: its tracks or wheels touch the ground ({low * 100:0} cm)");
            Grounded(file, name);
        }

        switch (name)
        {
            case "command": case "command_msv":
                That(Math.Abs(file.Pivots["radar"].y - file.Pivots["mast3"].y - file.Near["mast3"].Bounds().max.y) < .1f, name + ": the radar sits on the mast");
                return;
            case "kolos":
                Clear(file, name, "turret", "gun", 120, 0, false);
                Clear(file, name, "turret_aft", "gun_aft", 120, 0, true);
                Cells(file, name);
                return;
            case "linebreaker_spg":
                Clear(file, name, "turret", "gun", 180, 0, false);
                return;
            case "linebreaker_ew":
                Vector3 panels = file.Near["gun"].Bounds().size;
                That(Math.Abs(file.Near["gun"].Points.Min(p => p.x) + file.Near["gun"].Points.Max(p => p.x)) < .05f && panels.y > panels.z * 2, name + ": its panels stand upright, one on each side");
                return;
            case "drone_truck":
                Clear(file, name, "gun", "gun", 0, 20, false);
                return;
        }
        float up;
        Tilt.TryGetValue(name, out up);
        Clear(file, name, "turret", "gun", vehicle.HullMass == 0 ? 0 : vehicle.NoTurret ? 25 : 180, up, false);
    }

    private static string[] Parts(TankPack.Vehicle vehicle, string name)
    {
        switch (name)
        {
            case "command": case "command_msv": return new[] { "chassis", "turret", "mast1", "mast2", "mast3", "radar" };
            case "linebreaker_spg": return new[] { "turret", "gun", "barrel", "mg", "mggun" };
            case "linebreaker_ew": return new[] { "chassis", "turret", "gun" };
            case "drone_truck": return new[] { "chassis", "gun", "door_left", "door_right", "ram", "rod" }.Concat(Enumerable.Range(1, 6).Select(i => "axle" + i)).ToArray();
            case "kolos":
                return new[] { "chassis", "belt left", "belt right", "turret", "gun", "turret_aft", "gun_aft", "radar", "laser", "laser_gun" }
                    .Concat(new[] { "0L", "0R", "1L", "1R" }.SelectMany(c => new[] { "ciws" + c, "ciws" + c + "_gun" })).ToArray();
        }
        if (vehicle.HullMass == 0) return new[] { "gun" };
        string[] parts = { "chassis", "turret", "gun", "belt left", "belt right" };
        return vehicle.Base == "MBT" ? parts.Concat(new[] { "mg", "mggun" }).ToArray() : parts;
    }

    /// <summary>The game holds fire while something close is in the gun's way, and a missile must not meet its own vehicle.</summary>
    /// <param name="backward">The gun is drawn facing the back, and turns from there.</param>
    private static void Clear(TankFile file, string name, string top, string gun, int turn, float up, bool backward)
    {
        var blocked = new List<int>();
        for (int side = -turn; side <= turn; side += 5)
        {
            if (new[] { Vector3Zero }.Concat(file.Shots).Any(s => Hits(file, s, side, up, top, gun, backward))) blocked.Add(side);
        }
        That(file.Shots.Length > 0 && blocked.Count == 0, $"{name}: {file.Shots.Length} muzzles on the {gun}, clear to all sides {(blocked.Count > 0 ? "but " + string.Join(" ", blocked) : "")}");
    }

    /// <summary>The missiles leave from where the cells are drawn: on the roof, clear of everything over them.</summary>
    private static void Cells(TankFile file, string name)
    {
        Vector3[] cells = Enumerable.Range(0, 24).Select(Build.CellAt).ToArray();
        // The lids are the highest thing in their place, a few centimetres thick.
        bool lids = cells.All(c => Math.Abs(file.Near["chassis"].Points.Where(p => Math.Abs(p.x - c.x) < .3f && Math.Abs(p.z - c.z) < .28f).Max(p => p.y) - c.y) < .05f);
        That(lids && cells.Distinct().Count() == 24, name + ": 24 missiles leave from the 24 lids on its roof");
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
            foreach (string part in new[] { "turret", "gun" }.Where(p => file.Pivots.ContainsKey("turret")))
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
    private static bool Hits(TankFile file, Vector3 from, float side, float up, string top, string gun, bool backward)
    {
        Vector3 toGun = file.Pivots[gun] - file.Pivots[top];
        Vector3 start = Tilted(from, up) + toGun, way = Tilted(new Vector3(0, 0, 1), up);
        TankFile.Shape turret;
        if (top != gun && file.Solid.TryGetValue(top, out turret) && Enters(backward ? turret.Turned() : turret, start, way)) return true;
        float turn = side + (backward ? 180 : 0);
        // The hull's own blocks are those without a place to turn.
        return file.Solid.Where(s => s.Key == "chassis" || !file.Pivots.ContainsKey(s.Key)).Any(s => Enters(s.Value, Turned(start, turn) + file.Pivots[top], Turned(way, turn)));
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
