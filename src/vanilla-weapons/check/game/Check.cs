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

        foreach (Assembly mig in migs) Mig(ours, mig);
        Eroge(ours, eroge);
        Flanker(ours, flanker);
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
