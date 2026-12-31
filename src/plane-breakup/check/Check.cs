// Runs what the plugin can do outside the game: reading the pieces, whether they fit together and close, whether the patch
// still fits the mod, and which parts get debris. run.sh stubs Unity's native calls first.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using MaximumYield.Shared;
using PlaneBreakup;
using UnityEngine;

internal static class Check
{
    /// <summary>The game's parts of the Su-35S 0.5.5, the middle of the aircraft first.</summary>
    private static readonly string[] Parts = ("|nose|cockpit|fuselage_F|fuselage_R|tail|wingRoot_L|wingRoot_R|intake_L|intake_R|gearbay_L|gearbay_R|engine_L|engine_R|tail_L|tail_R|nozzle_L|nozzle_R|elevator_L|elevator_R"
        + "|wing1_L|wing1_R|wing2_L|wing2_R|wingtip_L|wingtip_R|flap_L|flap_R|aileron_L|aileron_R|wing1_FL|wing1_FR|wing2_FL|wing2_FR").Split('|');

    /// <summary>The mod's shapes that are cut.</summary>
    private static readonly string[] Shapes = "fuse tail wing_l wing_r slat_l slat_r flaperon_l flaperon_r flaperon1_l flaperon1_r".Split(' ');

    private static int failures;

    private static int Main(string[] arguments)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        PiecesFit();
        Openings();
        TheMod(arguments[0]);
        Fragments();
        Ahead();
        Falling(arguments[1]);
        foreach (string mod in arguments.Skip(2)) Holes(mod);
        Waiting();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static Pieces.Piece[] Read() => Pieces.Read(Pieces.Unpack("su35s.bin"));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void PiecesFit()
    {
        Pieces.Piece[] pieces = Read(), skins = pieces.Where(p => p.Skin).ToArray();
        That(new HashSet<string>(skins.Select(p => p.Source)).SetEquals(Shapes), "every shape is cut that the mod moves as a whole");
        That(pieces.All(p => Parts.Contains(p.Part)), "every piece comes off with one of the game's parts");
        That(pieces.Select(p => (p.Source, p.Part, p.Skin)).Distinct().Count() == pieces.Length, $"{skins.Length} pieces and {pieces.Length - skins.Length} insides, one for each shape and part");
        That(pieces.All(p => p.Faces.All(f => f.Length % 3 == 0 && f.All(i => i >= 0 && i < p.Points.Length)) && p.Faces.Sum(f => f.Length) > 0), "faces only name points that are there");
        That(pieces.All(p => p.Points.All(v => Mathf.Abs(v.x) < 20 && Mathf.Abs(v.y) < 20 && Mathf.Abs(v.z) < 20) && p.Normals.All(n => Mathf.Abs(n.magnitude - 1) < .01f) && p.Tangents.All(t => Mathf.Abs(t.w) == 1)), "points, normals and tangents are sound");
        That(pieces.All(FacesOut), "faces are drawn from the side their normals are on");
        That(skins.Where(p => p.Source == "fuse").Max(p => p.Faces.Length) == 3 && pieces.Where(p => !p.Skin).All(p => p.Faces.Length == 1), "a piece has the mod's materials, an inside has one");
        int faces = skins.Sum(p => p.Faces.Sum(f => f.Length / 3));
        That(faces < 230000, $"{faces} faces for the 160,000 of the mod's own shapes");
        foreach (var cut in new[] { ("fuse", "nose", "cockpit"), ("fuse", "cockpit", "fuselage_F"), ("fuse", "fuselage_F", ""), ("fuse", "", "gearbay_L"), ("fuse", "", "gearbay_R"), ("fuse", "gearbay_L", "fuselage_R"), ("fuse", "gearbay_L", "intake_L"),
            ("tail", "tail", "engine_L"), ("tail", "tail", "engine_R"), ("tail", "engine_L", "tail_L"), ("wing_l", "wing1_L", "wing2_L"), ("wing_r", "wing2_R", "wingtip_R"), ("slat_l", "wing1_L", "wing2_L"), ("flaperon_r", "flap_R", "aileron_R") })
        {
            Pieces.Piece one = skins.Single(p => p.Source == cut.Item1 && p.Part == cut.Item2), other = skins.Single(p => p.Source == cut.Item1 && p.Part == cut.Item3);
            var points = new HashSet<Vector3>(one.Points);
            int shared = other.Points.Distinct().Count(points.Contains);
            That(shared > 10, $"{cut.Item1}: {Name(cut.Item2)} and {Name(cut.Item3)} meet without a gap, at {shared} points");
        }
    }

    private static string Name(string part) => part == "" ? "the middle" : part;

    /// <summary>Whether nearly all of the area faces the way its normals point. The mod's own shapes have a few faces that don't.</summary>
    private static bool FacesOut(Pieces.Piece piece)
    {
        double right = 0, wrong = 0;
        foreach (int[] faces in piece.Faces)
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = piece.Points[faces[i]], across = Vector3.Cross(piece.Points[faces[i + 1]] - a, piece.Points[faces[i + 2]] - a);
                if (Vector3.Dot(across, piece.Normals[faces[i]]) >= 0) right += across.magnitude; else wrong += across.magnitude;
            }
        return right > 20 * wrong;
    }

    /// <summary>The work that is done while a mission loads, so that the first Su-35S doesn't hold up the game.</summary>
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
        That(MissionLoading.Compile(typeof(Wreck).Assembly).Count() > 20, "every method of the plugin can be compiled ahead");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Openings()
    {
        Pieces.Piece[] insides = Read().Where(p => !p.Skin).ToArray();
        That(insides.All(p => p.HiddenBy.Length > 0 && p.HiddenBy.All(n => Parts.Contains(n) && n != p.Part)), "every inside is hidden by other parts");
        foreach (string pair in new[] { "nose cockpit", "cockpit fuselage_F", "tail engine_L", "tail engine_R", "engine_L tail_L", "engine_R tail_R", "wing1_L wing2_L", "wing2_L wingtip_L", "wing1_R wing2_R", "wing2_R wingtip_R", "gearbay_L fuselage_R", "gearbay_R intake_R", "flap_L aileron_L" })
        {
            string[] ends = pair.Split(' ');
            That(insides.Any(p => p.Part == ends[0] && Wreck.Opens(p, ends[1])) && insides.Any(p => p.Part == ends[1] && Wreck.Opens(p, ends[0])), $"{ends[0]} and {ends[1]}: both open ends show when they part");
        }
        That(!insides.Any(p => p.Part == "nose" && Wreck.Opens(p, "wingtip_L")) && !Read().Where(p => p.Skin).Any(p => Wreck.Opens(p, p.Part)), "and nothing opens for a part far away");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TheMod(string file)
    {
        Assembly mod = Assembly.LoadFrom(file);
        var harmony = new Harmony("check");
        That(Flanker.Patch(harmony, mod) == "found", "the patch fits the mod");
        MethodInfo binding = AccessTools.DeclaredMethod(mod.GetType(Flanker.Controller), Flanker.Binding);
        That(Harmony.GetPatchInfo(binding)?.Postfixes.Count == 1, "and runs after it has looked up its shapes");
        That(typeof(Dictionary<string, List<Transform>>).IsAssignableFrom(AccessTools.DeclaredField(mod.GetType(Flanker.Controller), Flanker.Moves).FieldType), "the mod keeps what it moves in the same kind of list");
        Pieces.Piece[] pieces = Read();
        That(Flanker.Missing(pieces, Parts, Shapes) == null, "nothing is missing on version 0.5.5");
        That(Flanker.Missing(pieces, Parts.Skip(1).ToArray(), Shapes) == "" && Flanker.Missing(pieces, Parts, Shapes.Skip(1).ToArray()) == "fuse", "a missing part or shape is noticed");
    }

    /// <summary>The JF-17's own code for a falling piece, run with the world moved as the game does it for a camera 1,000 m up.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Falling(string file)
    {
        Assembly mod = Assembly.LoadFrom(file);
        World.Install();
        AccessTools.PropertySetter(typeof(Datum), nameof(Datum.originPosition)).Invoke(null, new object[] { new Vector3(0, -1000, 0) });
        float hanging = World.Drop(mod, 20);
        That(hanging > 995 && hanging < 999, $"the mod alone lets a piece of the JF-17 fall a little and hang there ({hanging:F1} m up)");
        That(World.Landed(mod, 1000), "and takes a JF-17 1,000 m up for one on the ground");
        That(Thunder.Patch(new Harmony("check thunder"), mod) != null, "the patch fits the JF-17");
        That(!World.Landed(mod, 1000) && World.Landed(mod, 3), "now only one that is down counts as down");
        float early = World.Drop(mod, 5), late = World.Drop(mod, 25);
        That(early < 910 && early > 850, $"now it is at {early:F0} m after 5 seconds");
        That(late < 0 && late > -60, $"and sinks slowly once it is in the sea ({late:F0} m after 25 seconds)");
        World.GroundAt = 300;
        float down = World.Drop(mod, 25);
        That(Math.Abs(down - 300) < 1, $"on land 300 m high it comes to rest on the ground ({down:F1} m)");
        World.GroundAt = null;
    }

    /// <summary>The MiG-29s' own code for bullet holes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Holes(string file)
    {
        Assembly mod = Assembly.LoadFrom(file);
        string name = mod.GetName().Name;
        Type plugin = mod.GetTypes().Single(t => t.Namespace != null && t.GetCustomAttributes<BepInEx.BepInPlugin>().Any());
        string guid = plugin.GetCustomAttribute<BepInEx.BepInPlugin>().GUID;
        That(guid == Skins.Mig29 || guid == Skins.Mig29Smt, $"{name} is still called {guid}");
        Skins.Patch(new Harmony("check " + name), plugin);
        MethodInfo start = AccessTools.DeclaredMethod(mod.GetType(plugin.Namespace + "." + Skins.Canvas), Skins.Start);
        That(Harmony.GetPatchInfo(start)?.Prefixes.Count == 1, "the patch fits, and its two lists are of the kind the mod keeps");
        That(Skins.IsHinge("MiG29_stab_R_pivot") && !Skins.IsHinge("MiG29_skin_wing1_R") && !Skins.IsHinge("wing1_R_pivot"), "a hinge is told from a skin");
    }

    /// <summary>Parts that are shot off while their aircraft's physics are simplified.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Waiting()
    {
        Bodies.Install();
        That(Merging.Patch(new Harmony("check merging")) != null, "the game still has its order to break a part off");
        Aircraft aircraft = Bodies.NewAircraft();
        Bodies.Order(aircraft, 1);
        That(Bodies.Broken.SequenceEqual(new[] { 1 }) && Bodies.Later == null, "a part breaks off at once when no old body is left");
        Bodies.Broken.Clear();
        Bodies.Old = true;
        foreach (int part in new[] { 2, 3, 2 }) Bodies.Order(aircraft, part);
        That(Bodies.Broken.Count == 0 && Bodies.Started == 1, "with old bodies left it waits");
        That(Bodies.Later.MoveNext() && Bodies.Later.MoveNext() && Bodies.Broken.Count == 0, "for as long as they are there");
        Bodies.Old = false;
        That(!Bodies.Later.MoveNext() && Bodies.Broken.SequenceEqual(new[] { 2, 3 }), "then the parts break off in order, each once");
        Bodies.Broken.Clear();
        Bodies.Old = true;
        Bodies.Order(aircraft, 4);
        int frames = 0;
        while (Bodies.Later.MoveNext()) frames++;
        That(Bodies.Started == 2 && frames == Merging.MostFrames && Bodies.Broken.SequenceEqual(new[] { 4 }), $"a body that never goes holds a part back for {frames} frames at most");
    }

    /// <summary>Stands in for Unity's bodies and coroutines, and notes which parts the game breaks off.</summary>
    private static class Bodies
    {
        internal static readonly List<int> Broken = new List<int>();
        internal static bool Old;
        internal static IEnumerator Later;
        internal static int Started;

        internal static void Install()
        {
            var harmony = new Harmony("check bodies");
            harmony.Patch(Merging.Original(), prefix: new HarmonyMethod(typeof(Bodies), nameof(Note)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Merging), "HasOldBodies"), prefix: new HarmonyMethod(typeof(Bodies), nameof(Left)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(Behaviour), nameof(Behaviour.isActiveAndEnabled)), prefix: new HarmonyMethod(typeof(Bodies), nameof(Yes)));
            harmony.Patch(AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.StartCoroutine), new[] { typeof(IEnumerator) }), prefix: new HarmonyMethod(typeof(Bodies), nameof(Start)));
        }

        internal static Aircraft NewAircraft() => (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));

        internal static void Order(Aircraft aircraft, int part) => Merging.Original().Invoke(aircraft, new object[] { new DamageableIndex(part), default(Vector3Compressed), default(Vector3Compressed) });

        // Harmony runs this even when the plugin holds the order back, and then says so.
        private static bool Note(DamageableIndex __0, bool __runOriginal)
        {
            if (__runOriginal) Broken.Add(__0.Index);
            return false;
        }

        private static bool Left(ref bool __result) { __result = Old; return false; }
        private static bool Yes(ref bool __result) { __result = true; return false; }

        private static bool Start(IEnumerator routine)
        {
            Later = routine;
            Started++;
            return false;
        }
    }

    /// <summary>Stands in for what Unity does: time, one object's place, and level ground.</summary>
    private static class World
    {
        internal static float? GroundAt;
        private static Vector3 place;

        internal static void Install()
        {
            var harmony = new Harmony("check world");
            Action<MethodBase, string> Fake = (method, with) => harmony.Patch(method, prefix: new HarmonyMethod(typeof(World), with));
            Fake(AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime)), nameof(Delta));
            Fake(AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position)), nameof(Where));
            Fake(AccessTools.PropertySetter(typeof(Transform), nameof(Transform.position)), nameof(Put));
            Fake(AccessTools.PropertyGetter(typeof(Physics), nameof(Physics.gravity)), nameof(Pull));
            Fake(AccessTools.Method(typeof(Physics), nameof(Physics.RaycastAll), new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(int), typeof(QueryTriggerInteraction) }), nameof(Nothing));
            Fake(AccessTools.Method(typeof(Physics), nameof(Physics.Raycast), new[] { typeof(Vector3), typeof(Vector3), typeof(RaycastHit).MakeByRefType(), typeof(float), typeof(int), typeof(QueryTriggerInteraction) }), nameof(Touches));
        }

        /// <summary>Lets a piece fall from 1,000 m, 50 frames a second, and gives its height over the sea after some seconds.</summary>
        internal static float Drop(Assembly mod, int seconds)
        {
            Type kind = mod.GetType(Thunder.Wreckage);
            object piece = FormatterServices.GetUninitializedObject(kind);
            AccessTools.Field(kind, "RestHeight").SetValue(piece, .12f);
            AccessTools.Field(kind, "Lifetime").SetValue(piece, 45f);
            AccessTools.Field(kind, "Velocity").SetValue(piece, new Vector3(60, 0, 0));
            MethodInfo fall = AccessTools.DeclaredMethod(kind, Thunder.Fall);
            place = Vector3.zero;
            for (int i = 0; i < seconds * 50; i++) fall.Invoke(piece, null);
            return place.y - Datum.LocalSeaY;
        }

        /// <summary>Whether the mod takes a JF-17 at this height over the sea for one on the ground.</summary>
        internal static bool Landed(Assembly mod, float height)
        {
            var aircraft = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
            ((Unit)aircraft).definition = (AircraftDefinition)FormatterServices.GetUninitializedObject(typeof(AircraftDefinition));
            aircraft.speed = 200;
            aircraft.radarAlt = height;
            Type kind = mod.GetType(Thunder.Damage);
            object damage = FormatterServices.GetUninitializedObject(kind);
            AccessTools.Field(kind, "_aircraft").SetValue(damage, aircraft);
            place = new Vector3(0, height + Datum.LocalSeaY, 0);
            return (bool)AccessTools.DeclaredMethod(kind, Thunder.Landed).Invoke(damage, null);
        }

        private static bool Delta(ref float __result) { __result = .02f; return false; }
        private static bool Where(ref Vector3 __result) { __result = place; return false; }
        private static bool Put(Vector3 value) { place = value; return false; }

        private static bool Pull(ref Vector3 __result) { __result = new Vector3(0, -9.81f, 0); return false; }

        private static bool Nothing(ref RaycastHit[] __result) { __result = new RaycastHit[0]; return false; }

        private static bool Touches(Vector3 origin, Vector3 direction, ref RaycastHit hitInfo, float maxDistance, ref bool __result)
        {
            Vector3 way = direction.normalized;
            float distance = way.y < 0 && GroundAt.HasValue ? (GroundAt.Value + Datum.LocalSeaY - origin.y) / way.y : -1;
            __result = distance >= 0 && distance <= maxDistance;
            if (__result) hitInfo = new RaycastHit { distance = distance, normal = Vector3.up, point = origin + way * distance };
            return false;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Fragments()
    {
        RuntimeHelpers.RunClassConstructor(typeof(Debris).TypeHandle);
        That(AccessTools.DeclaredMethod(typeof(AeroPart), nameof(AeroPart.SpawnFragments)) != null || AccessTools.DeclaredMethod(typeof(UnitPart), nameof(UnitPart.SpawnFragments)) != null, "the game still throws fragments from the same list");
        That(Debris.SizeOf(5780) == "fragments_large" && Debris.SizeOf(1200) == "fragments_med" && Debris.SizeOf(300) == "fragments_small", "heavier parts throw bigger clouds");
        // The B-52J's parts in kilograms. The first is its middle, which can't come off.
        float[] weights = { 9000, 7500, 7000, 5000, 5000, 4600, 4600, 4600, 4600, 4000, 4000, 4000, 2500, 2500, 1800, 1200, 1200, 900, 900, 900, 900, 800, 800, 700, 700, 600, 500, 500 };
        float[] chosen = Debris.Choose(weights, weight => weight, weight => weight == 9000);
        That(chosen.Length == 20 && chosen.Min() == 900, $"{chosen.Length} of the B-52J's {weights.Length} parts throw debris, none of them light");
        That(Debris.Choose(Enumerable.Repeat(100f, 60).ToArray(), weight => weight, _ => false).Length == 24, "never more than 24 on one aircraft");
    }
}
