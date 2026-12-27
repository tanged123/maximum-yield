// Runs the plugin on the real Ka-50 mod and the game's real hangar code outside the game. run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using NuclearOption.Networking;
using Ka50Fixes;
using Plugin = Ka50Fixes.Plugin;

internal static class Check
{
    private static int failures;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(Assembly.LoadFrom(Path.GetFullPath(Path.Combine(folders[0], "Ka50.dll"))));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static readonly FieldInfo Roster = AccessTools.Field(typeof(Hangar), "availableAircraft");

    private static readonly MethodInfo Available = AccessTools.DeclaredMethod(typeof(Airbase), "GetAvailableAircraft"),
        CanSpawn = AccessTools.DeclaredMethod(typeof(Hangar), "CanSpawnAircraft");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Assembly mod)
    {
        const string owner = "local.blackshark.ka50";
        new Harmony(owner).PatchAll(mod);
        That(Patches(Available, owner) == 1 && Patches(CanSpawn, owner) == 1, "the mod changes stock and hangars");

        string problem = Plugin.Install(new Harmony("check"), mod);
        That(problem == null, "the plugin knows this version of the mod" + (problem == null ? "" : ": " + problem));
        That(Patches(Available, owner) == 0 && Patches(CanSpawn, owner) == 0, "it no longer does");
        That(Patches(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", new[] { typeof(Encyclopedia) }), owner) == 1,
            "its other patches stay");

        AircraftDefinition chicane = Plane("AttackHelo1"), jet = Plane("Multirole1"), vtol = Plane("VTOLTrainer1"), ka50 = Plane("ka50_blackshark");
        FieldInfo definition = AccessTools.Field(mod.GetType("BlackShark.Plugin"), "Def");
        Hangar early = Hangar(chicane);
        Wake(early);
        That(!early.CanSpawnAircraft(ka50), "a hangar from before the mod has built its aircraft is left alone");

        definition.SetValue(null, ka50);
        Hangar helipad = Hangar(jet, null, chicane), strip = Hangar(jet, vtol), empty = Hangar(), none = Hangar(null);
        foreach (Hangar hangar in new[] { helipad, strip, empty, none, helipad }) Wake(hangar);
        That(helipad.CanSpawnAircraft(ka50), "a hangar for attack helicopters takes it");
        That(helipad.CanSpawnAircraft(chicane) && helipad.CanSpawnAircraft(jet), "and still takes the others");
        That(((AircraftDefinition[])Roster.GetValue(helipad)).Count(a => ReferenceEquals(a, ka50)) == 1, "it is listed once");
        That(!strip.CanSpawnAircraft(ka50) && !empty.CanSpawnAircraft(ka50), "other hangars don't");

        That(Refused(null, ka50), "the computer can't launch it");
        That(!Refused(null, chicane), "it can launch others");
        That(!Refused((Player)FormatterServices.GetUninitializedObject(typeof(Player)), ka50), "a player can launch it");

        CheckHangarView(mod, ka50, chicane);
        CheckSounds(mod);
        That(HangarStance.Install(new Harmony("check5"), typeof(string).Assembly) != null, "a changed mod is left alone in the hangar view");
        That(Plugin.Install(new Harmony("check2"), typeof(string).Assembly) != null, "a mod that has changed is left alone");
        That(Pictures.Install(new Harmony("check3"), typeof(string).Assembly, null) != null, "so are its textures");
        That(Pictures.Install(new Harmony("check4"), mod, null) == null, "the plugin knows how this version reads its textures");
        That(Meshes.Install(new Harmony("check8"), typeof(string).Assembly) != null, "so are its models");
        That(Meshes.Install(new Harmony("check8"), mod) == null, "the plugin knows how this version builds its models");
        CheckModels(mod);
        CheckPictures();
    }

    private static int Calls(IEnumerable<CodeInstruction> codes, string name) => codes.Count(code => (code.operand as MethodInfo)?.Name == name);

    private static void CheckModels(Assembly mod)
    {
        MethodInfo load = AccessTools.DeclaredMethod(mod.GetType("BlackShark.Plugin"), "LoadGeometry");
        List<CodeInstruction> before = PatchProcessor.GetOriginalInstructions(load), after = PatchProcessor.GetCurrentInstructions(load);
        That(Calls(before, "RecalculateTangents") == 1 && Calls(after, "RecalculateTangents") == 0 && Calls(after, "Compact") == 1
            && before.Count == after.Count, "models are made compact in place of getting tangents, and nothing else changes");
        That(Meshes.FitsShort(65535) && !Meshes.FitsShort(65536), "only models with few enough points get short corners");
    }

    private static void CheckHangarView(Assembly mod, AircraftDefinition ka50, AircraftDefinition other)
    {
        That(HangarStance.Install(new Harmony("check6"), mod) == null, "the plugin knows the springs of this version");
        MethodInfo preview = AccessTools.DeclaredMethod(typeof(AircraftSelectionMenu), "SpawnPreview");
        That(Patches(preview, "check6") == 1, "the hangar view is patched");
        That(HangarStance.IsKa50(ka50) && !HangarStance.IsKa50(other) && !HangarStance.IsKa50(null), "only the Ka-50 is held up by them");

        // The mod's own PhysicsStep must be what runs: count its calls on the airframe it was tied to.
        Type structure = mod.GetType("BlackShark.Structure");
        new Harmony("check6").Patch(AccessTools.DeclaredMethod(structure, "PhysicsStep"), new HarmonyMethod(typeof(Check), nameof(CountStep)));
        var airframe = (UnityEngine.Component)FormatterServices.GetUninitializedObject(structure);
        var stance = New<HangarStance>();
        stance.Hold(airframe, New<UnityEngine.Rigidbody>());
        AccessTools.Method(typeof(HangarStance), "FixedUpdate").Invoke(stance, null);
        That(steps == 1 && ReferenceEquals(stepped, airframe) && stepGear == 1f && stepBrake == 1f, "its springs run with the gear down and the brakes on");
    }

    private static void CheckSounds(Assembly mod)
    {
        That(RotorSounds.Install(new Harmony("check7"), typeof(string).Assembly, null) != null, "a changed mod keeps its own sounds");
        That(RotorSounds.Install(new Harmony("check7"), mod, null) == null, "the plugin knows how this version updates its sounds");
        That(Patches(AccessTools.DeclaredMethod(mod.GetType("BlackShark.Annunciator"), "Run"), "check7") == 1, "the sound update is patched");
        object sim = FormatterServices.GetUninitializedObject(mod.GetType("BlackShark.Coaxial"));
        AccessTools.Field(sim.GetType(), "gasRPM").SetValue(sim, 0.72f);
        AccessTools.Field(sim.GetType(), "powerMW").SetValue(sim, 1.64f);
        That(Near(RotorSounds.TurbineSpeed(sim), 0.72f) && Near(RotorSounds.Power(sim), 0.5f), "it reads the turbines' speed and power");

        // What the plugin reads by name from the game's helicopter.
        That(Has<RotorShaft>("rotorSource", typeof(UnityEngine.AudioSource)) && Has<RotorShaft>("exteriorSound", typeof(UnityEngine.AudioClip))
            && Has<RotorShaft>("interiorSound", typeof(UnityEngine.AudioClip)) && Has<RotorShaft>("volume", typeof(float))
            && Has<RotorShaft>("pitch", typeof(float)), "the game's rotor has the sounds the plugin borrows");
        That(Has<TurbineEngine>("volume", typeof(float)) && Has<TurbineEngine>("pitch", typeof(float))
            && Has<Aircraft>("distantAudio", typeof(UnityEngine.AudioSource)), "so have its turbine and its distant sound");

        That(RotorSounds.RotorMix(0f, 1f, 0.95f).Equals((0f, 0f)) && RotorSounds.TurbineMix(0f, 0f, 0.3f, 0.4f).Equals((0f, 0f))
            && RotorSounds.DistantMix(0f).Equals((0f, 0f)), "it is silent with everything at rest");
        That(RotorSounds.RotorMix(1f, 1f, 0.95f).Equals((1f, 0.95f)), "the rotor is at full volume at full speed");
        (float volume, float pitch) idle = RotorSounds.TurbineMix(1f, 0f, 0.3f, 0.4f), full = RotorSounds.TurbineMix(1f, 2f, 0.3f, 0.4f);
        That(Near(idle.volume, 0.075f) && Near(idle.pitch, 1.4f) && Near(full.volume, 0.3f) && Near(full.pitch, 1f), "turbines sound as the game's do, idle and at full power");
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < 1e-4f;

    private static bool Has<T>(string field, Type type) => AccessTools.DeclaredField(typeof(T), field)?.FieldType == type;

    private static int steps;
    private static object stepped;
    private static float stepGear, stepBrake;

    private static bool CountStep(object __instance, float gear, float brake)
    {
        steps++;
        (stepped, stepGear, stepBrake) = (__instance, gear, brake);
        return false;
    }

    /// <summary>A .dds file with all its levels. Every byte of a level holds the number of that level.</summary>
    private static byte[] Picture(int width, int height, string code)
    {
        int block = code == "DXT1" ? 8 : 16, levels = 0;
        var body = new List<byte>();
        for (int w = width, h = height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            body.AddRange(Enumerable.Repeat((byte)levels++, (w + 3) / 4 * ((h + 3) / 4) * block));
            if (w == 1 && h == 1) break;
        }
        byte[] header = new byte[code == "DX10" ? 148 : 128];
        System.Text.Encoding.ASCII.GetBytes("DDS ").CopyTo(header, 0);
        BitConverter.GetBytes(height).CopyTo(header, 12);
        BitConverter.GetBytes(width).CopyTo(header, 16);
        BitConverter.GetBytes(levels).CopyTo(header, 28);
        System.Text.Encoding.ASCII.GetBytes(code).CopyTo(header, 84);
        return header.Concat(body).ToArray();
    }

    private static bool Is(byte[] file, int width, int height, int levels, string code) =>
        BitConverter.ToInt32(file, 16) == width && BitConverter.ToInt32(file, 12) == height && BitConverter.ToInt32(file, 28) == levels
        && System.Text.Encoding.ASCII.GetString(file, 84, 4) == code && file.Length == Picture(width, height, code).Length;

    private static bool Refuses(byte[] file)
    {
        try { Pictures.Shrink(file); return false; }
        catch (FormatException) { return true; }
    }

    private static byte[] AfterRead(string path, byte[] file)
    {
        object[] arguments = { path, file };
        AccessTools.Method(typeof(Pictures), "AfterRead").Invoke(null, arguments);
        return (byte[])arguments[1];
    }

    private static void CheckPictures()
    {
        byte[] small = Pictures.Shrink(Picture(4096, 4096, "DX10"));
        That(Is(small, 2048, 2048, 12, "DX10") && small[148] == 1 && small[small.Length - 1] == 12, "a cockpit picture keeps all but its largest level");
        small = Pictures.Shrink(Picture(4096, 2048, "DXT1"));
        That(Is(small, 2048, 1024, 12, "DXT1") && small[128] == 1, "so does one that isn't square");
        byte[] fits = Picture(2048, 1024, "DXT1");
        That(ReferenceEquals(Pictures.Shrink(fits), fits), "one that is small enough stays as it is");

        // One block for each of the levels 4 x 4, 2 x 2 and 1 x 1.
        byte[] opaque = Picture(4, 4, "DXT5");
        for (int at = 128; at < opaque.Length; at += 16)
            new byte[] { 255, 255, 0, 0, 0, 0, 0, 0, 1, 0, 2, 0, 0xE4, 0xE4, 0xE4, 0xE4 }.CopyTo(opaque, at);
        small = Pictures.Shrink(opaque);
        That(Is(small, 4, 4, 3, "DXT1"), "opaque alpha is dropped");
        That(small.Skip(128).Take(8).SequenceEqual(new byte[] { 2, 0, 1, 0, 0xB1, 0xB1, 0xB1, 0xB1 }), "colours that DXT1 would read in another way are swapped");
        opaque[136] = 2;
        That(Pictures.Shrink(opaque).Skip(128).Take(8).SequenceEqual(new byte[] { 2, 0, 2, 0, 0, 0, 0, 0 }), "a block with one colour can't turn black");
        opaque[130] = 6;
        That(ReferenceEquals(Pictures.Shrink(opaque), opaque), "alpha with a clear pixel is kept");
        That(Is(Pictures.Shrink(Picture(4096, 4096, "DXT5")), 2048, 2048, 12, "DXT5"), "alpha that varies is kept, at half size");

        That(Refuses(Picture(4096, 4096, "DXT5").Take(5000).ToArray()), "a file that is cut off is refused");
        That(Refuses(Picture(64, 64, "ATI2")) && Refuses(new byte[200]) && Refuses(new byte[3]), "an unknown format is refused");

        byte[] file = Picture(4096, 4096, "DXT1"), odd = new byte[200];
        That(AfterRead("data/skin1.dds", file).Length < file.Length, "the mod gets the smaller picture");
        That(Is(AfterRead("data/kh-25_diff.dds", file), 1024, 1024, 11, "DXT1") && Is(AfterRead("data/ka_50_nos_d.dds", file), 2048, 2048, 12, "DXT1"),
            "weapons get a smaller one than the helicopter");
        That(ReferenceEquals(AfterRead("data/ka50_cpt_01.dds", file), file), "but the instruments at full size");
        That(ReferenceEquals(AfterRead("data/letters.bin", file), file), "and other files as they are");
        That(ReferenceEquals(AfterRead("data/skin2.dds", odd), odd), "and its own file if the picture can't be read");
    }

    /// <summary>Asks the plugin's own patch, because a whole launch needs a running server.</summary>
    private static bool Refused(Player player, AircraftDefinition plane)
    {
        object[] arguments = { player, plane, default(Airbase.TrySpawnResult) };
        return !(bool)AccessTools.Method(typeof(Plugin), "BeforeTrySpawnAircraft").Invoke(null, arguments);
    }

    private static int Patches(MethodBase method, string owner)
    {
        Patches all = Harmony.GetPatchInfo(method);
        return all == null ? 0 : all.Prefixes.Concat(all.Postfixes).Count(patch => patch.owner == owner);
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static AircraftDefinition Plane(string key)
    {
        var plane = New<AircraftDefinition>();
        plane.jsonKey = plane.unitName = key;
        plane.aircraftParameters = New<AircraftParameters>();
        plane.aircraftParameters.verticalLanding = true;
        return plane;
    }

    private static Hangar Hangar(params AircraftDefinition[] roster)
    {
        var hangar = New<Hangar>();
        hangar.attachedUnit = New<Building>();
        AccessTools.Field(typeof(Hangar), "available").SetValue(hangar, true);
        Roster.SetValue(hangar, roster);
        return hangar;
    }

    private static void Wake(Hangar hangar) => AccessTools.Method(typeof(Plugin), "AfterHangarAwake").Invoke(null, new object[] { hangar });
}
