// Runs the plugin on the real mods' real patches outside the game. run.sh stubs Unity's native calls first.
// Arguments: two folders with libraries, then the mods' files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
using VanillaWeapons;

internal static class Check
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int failures;

    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? args.Take(2).Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(args.Skip(2).Select(f => Assembly.LoadFrom(Path.GetFullPath(f))).ToArray());
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Assembly[] mods)
    {
        // BepInEx sets this before it loads any plugin, and the MiGs look for a file there.
        typeof(BepInEx.Paths).GetProperty("BepInExRootPath", Any).GetSetMethod(true).Invoke(null, new object[] { Path.GetFullPath(".") });
        var ours = new Harmony("check");
        Assembly[] migs = mods.Where(m => m.GetName().Name.StartsWith("MiG29")).ToArray();
        Assembly eroge = mods.FirstOrDefault(m => m.GetName().Name.StartsWith("ErogeWeaponPack"));
        Assembly flanker = mods.FirstOrDefault(m => m.GetName().Name == "Su35S");
        That(migs.Length == 2 && eroge != null && flanker != null, "both MiG-29s, the Eroge pack and the Su-35S are there");

        Warheads(ours);
        foreach (Assembly mig in migs) Mig(ours, mig);
        Eroge(ours, eroge);
        Flanker(ours, flanker);
    }

    /// <summary>The game's own warheads: name, yield, kind, then the explosions in air, on armour, ground and sea, and under water.</summary>
    private static readonly string[] GameWarheads =
    {
        "bomb_cluster_400 0 bomb fragments_small explosion_1kg explosion_1kg_dusty waterSplashMed WaterSurfaceExplosion_1kg",
        "bomb_500_glide 0 bomb fragments_small explosion_1kg explosion_1kg_dusty bulletHit_water WaterSurfaceExplosion_1kg",
        "AGM_scanner1 0 missile explosion_1kg explosion_1kg explosion_1kg_dusty WaterSurfaceExplosion_1kg WaterSurfaceExplosion_1kg",
        "missile_ufo 2 missile explosion_ufo explosion_ufo explosion_ufo WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "Rocket1 2.5 missile explosion_1kg explosion_1kg_armor explosion_1kg_dusty WaterSurfaceExplosion_1kg WaterSurfaceExplosion_1kg",
        "Shell_76mm_guided 3 missile explosion_1kg explosion_1kg_armor explosion_1kg_dusty WaterSurfaceExplosion_1kg WaterSurfaceExplosion_1kg",
        "SAM_IR1 3 missile explosion_1kg explosion_1kg_armor explosion_1kg_dusty WaterSurfaceExplosion_1kg WaterSurfaceExplosion_1kg",
        "AAM3 6.5 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "Missile_G2G 8 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "AGM2 8 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "AGM1 9 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "Shell_127mm_guided 10 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "Rocket2 10 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "AAM1 11 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "Shell_155mm_guided 12 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "Submunition1 15 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "AAM2 19 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "SAM_Radar1 20 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "ARH1 25 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "AAM4 25 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "ARM2 32 missile explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg",
        "SAM_Radar2 45 missile explosion_100kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "ARM1 70 missile explosion_100kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "bomb_glide1 80 bomb explosion_10kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "bomb_125_1 100 bomb explosion_10kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "bomb_125_HD 100 bomb explosion_10kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "Rocket_MLRS1 100 missile explosion_100kg_thermobaric explosion_100kg_thermobaric explosion_100kg_dusty_thermobaric WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "AGM_heavy 130 missile explosion_100kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "bomb_250_1 200 bomb explosion_10kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "bomb_250_glide 200 bomb explosion_10kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg",
        "AShM2 250 missile explosion_1000kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "AShM1 300 missile explosion_1000kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "AShM3 300 missile explosion_1000kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "bomb500 400 bomb explosion_100kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "CruiseMissile1 450 missile explosion_1000kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "bomb_penetrator1 800 bomb explosion_100kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "ballisticMissile1 1000 missile explosion_1000kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "bomb_demolition 11000 bomb explosion_10000kg explosion_10000kg explosion_10000kg WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "bomb_ufo 11000 bomb explosion_10000kg_ufo explosion_10000kg_ufo explosion_10000kg_ufo WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg",
        "nuclearBomb1 1.5e+06 bomb explosion_1kt explosion_1kt explosion_1kt - explosion_1kt",
        "AIR-2_Genie 1.5e+06 missile explosion_1kt - - - -",
        "CruiseMissile20kt 2e+07 missile explosion_20kt explosion_20kt explosion_20kt - explosion_20kt",
        "ballisticMissile1_tacNuke 2e+07 missile explosion_20kt explosion_20kt explosion_20kt - explosion_20kt",
        "nuclearBomb1_strategic 2.5e+08 bomb explosion_250kt explosion_250kt explosion_250kt - explosion_250kt",
    };

    private static void Warheads(Harmony ours)
    {
        var game = GameWarheads.Select(line => line.Split(' ')).ToDictionary(row => row[0]);
        Func<string, float, bool, string[], string[]> fit = (name, yield, bomb, effects) =>
        {
            string[] model = game[Explosions.Model(yield, bomb)].Skip(3).ToArray();
            return effects.Select((effect, i) => Explosions.Replace(effect == "-" ? null : effect, model[i] == "-" ? null : model[i], yield) ? model[i] : effect).ToArray();
        };
        // The Genie only ever bursts in the air, so the game leaves the others out.
        foreach (string[] row in game.Values.Where(row => row[0] != "AIR-2_Genie"))
        {
            string[] own = row.Skip(3).ToArray();
            That(fit(row[0], float.Parse(row[1], System.Globalization.CultureInfo.InvariantCulture), row[2] == "bomb", own).SequenceEqual(own), "the game's own " + row[0] + " stays as it is");
        }

        Action<string, float, bool, string, string> becomes = (what, yield, bomb, before, after) =>
        {
            string now = string.Join(" ", fit(what, yield, bomb, before.Split(' ')));
            That(now == after, what + (now == after ? "" : ": " + now));
        };
        const string big = "explosion_1000kg explosion_1000kg explosion_1000kg_dusty WaterSurfaceExplosion_1000kg UnderwaterExplosion_1000kg";
        const string ten = "explosion_10kg explosion_10kg_armor explosion_10kg_dusty WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg";
        const string twenty = "explosion_20kt explosion_20kt explosion_20kt - explosion_20kt", huge = "explosion_250kt explosion_250kt explosion_250kt - explosion_250kt";
        becomes("a Kalibr with the micro-missile's explosions gets those of its size", 860f, false,
            "CFA44_ADMM_airEffect CFA44_ADMM_armorEffect CFA44_ADMM_terrainEffect WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg", big);
        becomes("the micro-missile gets the game's small ones", 10f, false,
            "CFA44_ADMM_airEffect CFA44_ADMM_armorEffect CFA44_ADMM_terrainEffect WaterSurfaceExplosion_10kg WaterSurfaceExplosion_10kg", ten);
        becomes("missing explosions are filled in", 25f, false, "- - - - -", ten);
        becomes("a glide bomb that is too weak gets the 500 kg bomb's", 1200f, true,
            "explosion_10kg explosion_100kg explosion_100kg_dusty WaterSurfaceExplosion_100kg WaterSurfaceExplosion_100kg", "explosion_100kg" + big.Substring(big.IndexOf(' ')));
        becomes("one air burst that is too large shrinks", 700f, false, "explosion_10000kg" + big.Substring(big.IndexOf(' ')), big);
        becomes("a large explosion that does the damage of a small warhead stays", 35f, false, big, big);
        becomes("a 150 kt missile gets the 250 kt cloud", 1.5e8f, false, twenty, huge);
        becomes("a mod's own nuclear explosion stays", 3e9f, true, "Own Own Own - Own", "Own Own Own - Own");
        becomes("a cluster bomb still opens like one", 45f, true, "fragments_small - - waterSplashMed -", "fragments_small explosion_100kg explosion_100kg_dusty waterSplashMed WaterSurfaceExplosion_100kg");
        becomes("an empty drop tank doesn't explode", 1f, false, "cannonHit_50mm_dirt - - - -", "cannonHit_50mm_dirt - - - -");
        That(Explosions.IsSpecial(new[] { null, "P1112_NimbusNativeBlast" }) && !Explosions.IsSpecial(new[] { null, "explosion_10kg" }), "superweapons are left alone");

        Explosions.Install(ours);
        That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(Missile.Warhead), "Detonate"))?.Prefixes.Count == 1, "it is asked when a warhead goes off");
        AccessTools.Method(typeof(Explosions), "UseGameExplosions").Invoke(null, new object[] { null, true, 1.5e6f, null, null, null, null, null });
        That(((HashSet<string>)AccessTools.Field(typeof(Explosions), "reported").GetValue(null)).Count == 0, "a warhead that goes off without a missile is left alone");
        string[] fields = { "airEffect", "armorEffect", "terrainEffect", "waterSurfaceEffect", "underwaterEffect" };
        That(AccessTools.Field(typeof(Missile), "warhead")?.FieldType == typeof(Missile.Warhead) && fields.All(f => AccessTools.Field(typeof(Missile.Warhead), f)?.FieldType == typeof(GameObject)),
            "the game's warheads still have these explosions");
    }

    private static void Flanker(Harmony ours, Assembly mod)
    {
        Type plugin = mod.GetType("Su35SMod.Su35SPlugin", true);
        var theirs = new Harmony("flanker");
        plugin.GetField("Log", Any).SetValue(null, new BepInEx.Logging.ManualLogSource("Su-35S"));
        foreach (string setup in new[] { "PatchR27ErHoj", "PatchLargeFlaresAndLaunchAudio" })
            plugin.GetMethod(setup, Any).Invoke(null, new object[] { theirs });
        string[] jamming = { "OnR27ErSarhJamPostfix", "OnR27ErGetTrackStrengthPostfix" }, flares = { "OnSu35IrFlareLaunchPostfix", "OnSu35IrSeekerFlarePrefix" };
        Func<string, bool> patched = name => Harmony.GetAllPatchedMethods().Select(Harmony.GetPatchInfo)
            .Any(p => p.Prefixes.Concat(p.Postfixes).Any(x => x.PatchMethod.DeclaringType == plugin && x.PatchMethod.Name == name));
        That(jamming.Concat(flares).All(patched), "Su-35S: its patches are in place at first");
        FlankerWeapons.UseGameJamming(ours, mod);
        That(!jamming.Any(patched) && flares.All(patched), "Su-35S: its R-27ER can be jammed, its flares are left");
        FlankerWeapons.UseGameFlares(ours, mod);
        That(!flares.Any(patched), "Su-35S: its flares are like any other");
        That(patched("OnSu35MissileMotorActivatePrefix"), "Su-35S: the rest stays");
        That(Throws(() => FlankerWeapons.UseGameJamming(ours, mod)), "Su-35S: patches that are not there are reported");
    }

    private static void Mig(Harmony ours, Assembly mod)
    {
        string name = mod.GetName().Name;
        var theirs = new Harmony(name);
        string[] removed = { "ChaffProgrammePatch", "ChaffSarhPatch", "ChaffArhPatch", "ChaffDatalinkPatch", "ChaffTerminalPatch", "R27RNoTarget" };
        string[] kept = { "FxTankFire", "FxTankLeak", "CmPodAttach" };
        foreach (string patch in removed.Concat(kept)) theirs.PatchAll(mod.GetType(name + "." + patch, true));
        That(removed.Concat(kept).All(p => Patched(mod, p)), name + ": its patches are in place at first");

        MigWeapons.UseGameChaff(ours, mod);
        That(removed.All(p => !Patched(mod, p)), name + ": its chaff and R-27R patches are gone");
        That(kept.All(p => Patched(mod, p)), name + ": its other patches stay");
        That(Throws(() => MigWeapons.UseGameChaff(ours, mod)), name + ": patches that are not there are reported");

        MigWeapons.UseGameSights(ours, mod);
        foreach (string cue in new[] { "AimCues.LateUpdate", "HelmetSight.Update", "R27RCue.Update", "R77Cue.Update" })
        {
            string[] part = cue.Split('.');
            Type type = mod.GetType(name + "." + part[0]);
            if (type == null) { That(part[0] == "R77Cue" && !name.Contains("SMT"), name + ": only the SMT has " + part[0]); continue; }
            MethodInfo update = type.GetMethod(part[1], Any);
            That(Harmony.GetPatchInfo(update).Prefixes.Single().PatchMethod.Name == "Skip", name + ": " + cue + " is skipped");
            update.Invoke(FormatterServices.GetUninitializedObject(type), null);
        }

        Type threats = mod.GetType(name + ".Threats", true);
        FieldInfo next = threats.GetField("nextCheck", Any);
        object warner = FormatterServices.GetUninitializedObject(threats);
        MethodInfo run = threats.GetMethod("Run", Any);
        // The tones need the running game, so this may stop there. The time is set before that.
        try { run.Invoke(warner, new object[run.GetParameters().Length]); } catch (TargetInvocationException) { }
        That((float)next.GetValue(warner) == float.PositiveInfinity, name + ": the BEAM check never comes up");
    }

    private static void Eroge(Harmony ours, Assembly mod)
    {
        const string space = "ErogeWeaponPack.Wt42.";
        var theirs = new Harmony("eroge");
        foreach (string patch in new[] { "WtRadarTrack", "WtRadarRelease" }) theirs.PatchAll(mod.GetType(space + patch, true));
        That(Patched(mod, "WtRadarTrack") && Patched(mod, "WtRadarRelease"), "Eroge: its patches are in place at first");

        MethodBase track = AccessTools.DeclaredMethod(typeof(SARHSeeker), "GetTrackingStrength"), launch = AccessTools.DeclaredMethod(typeof(WeaponStation), "LaunchMount");
        That(Throws(() => ModPatches.Remove(ours, mod, (track, space + "WtRadarTrack"), (launch, space + "Renamed"))) && Patched(mod, "WtRadarTrack"),
            "Eroge: when one part is missing, nothing is removed");

        SemiActive.UseGameRules(ours, mod);
        That(!Patched(mod, "WtRadarTrack") && !Patched(mod, "WtRadarRelease"), "Eroge: its radar rules are gone");

        var seeker = New<SARHSeeker>();
        typeof(SARHSeeker).GetField("trackingStrength", Any).SetValue(seeker, 5f);
        That((float)track.Invoke(seeker, new object[track.GetParameters().Length]) == 0f, "a missile whose radar is gone has no signal");

        var station = New<WeaponStation>();
        var plane = New<Aircraft>();
        MethodInfo rule = typeof(SemiActive).GetMethod("LaunchOnlyWithRadar", Any);
        Func<Unit, bool> launches = owner => (bool)rule.Invoke(null, new object[] { station, owner });
        SemiActive.IsSemiActive = _ => false;
        That(launches(plane), "a plane without a radar still fires its other weapons");
        SemiActive.IsSemiActive = _ => true;
        That(!launches(plane), "but no semi-active missile");
        That(launches(New<Ship>()), "ships are not asked");
        foreach (string method in new[] { "LaunchMount", "Fire" })
            That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(WeaponStation), method)).Prefixes.Any(p => p.PatchMethod == rule), "the rule is on " + method);
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static bool Patched(Assembly mod, string patchClass) =>
        Harmony.GetAllPatchedMethods().Select(Harmony.GetPatchInfo).Any(p => p.Prefixes.Concat(p.Postfixes).Concat(p.Transpilers).Concat(p.Finalizers)
            .Any(x => x.PatchMethod.DeclaringType.Assembly == mod && x.PatchMethod.DeclaringType.Name == patchClass));

    private static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (MissingMemberException) { return true; }
    }
}
