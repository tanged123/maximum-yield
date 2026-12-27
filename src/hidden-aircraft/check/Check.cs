// Runs the plugin on the game's real UnitDefinition code outside the game. run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using HarmonyLib;
using Plugin = HiddenAircraft.Plugin;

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
        Run();
        if (File.Exists("SuperheavyGroundPhysics.dll")) Bastion();
        else Console.WriteLine("skip  the Bastion's armament organizer: the Courier's DLLs were not given");
        if (File.Exists("VortexConventional.dll")) Vortex();
        else Console.WriteLine("skip  the Vortex variants: the mod's DLL was not given");
        if (File.Exists("Kr67Ngad.dll")) Ifrit();
        else Console.WriteLine("skip  the Ifrit variants: the mod's DLLs were not given");
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        UnitDefinition cut = Unit<AircraftDefinition>("JP_C75S"), kept = Unit<AircraftDefinition>("JP_KC75");
        That(!cut.NotAllowed(false), "without the plugin, the hangar offers a cut variant");

        Plugin.Install(new Harmony("check"));
        Plugin.Hide(" JP_C75S,, JP_KC75T ,");
        That(cut.NotAllowed(false) && cut.NotAllowed(true), "the hangar no longer offers it");
        That(cut.IsAllowed(false), "a mission can still place it");
        That(!kept.NotAllowed(false), "the kept variant is still offered");
        That(!Unit<VehicleDefinition>("JP_C75S").NotAllowed(false), "the list of aircraft hides no vehicle");
        That(!Unit<AircraftDefinition>(null).NotAllowed(false), "an aircraft without a key does no harm");

        UnitDefinition copy = Unit<VehicleDefinition>("MC260_SAMTurret1");
        Plugin.HideVehicles("MC260_SAMTurret1");
        That(copy.NotAllowed(false), "a copy of a vehicle is not listed");
        That(copy.IsAllowed(false), "a mission can still place it");
        That(!Unit<VehicleDefinition>("SAMTurret1").NotAllowed(false), "the game's own vehicle is still listed");
        That(!Unit<AircraftDefinition>("MC260_SAMTurret1").NotAllowed(false), "the list of vehicles hides no aircraft");
        That(!Unit<VehicleDefinition>(null).NotAllowed(false), "a vehicle without a key does no harm");

        Plugin.Hide("");
        That(!cut.NotAllowed(false), "emptying the setting shows it again");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Bastion()
    {
        var harmony = new Harmony("check.bastion");
        That(HiddenAircraft.BastionBay.Install(harmony) == null, "without the Courier mod, nothing is reported");
        MethodInfo isItem = AccessTools.Method(Assembly.LoadFrom(Path.GetFullPath("SuperheavyGroundPhysics.dll"))
            .GetType("Japensou.NuclearOption.Superheavy.SuperheavyArmamentCatalog"), "IsItem");
        Func<string, bool> Offers = key => (bool)isItem.Invoke(null, new object[] { key });
        That(Offers("jp_bg280g_155n"), "without the plugin, the Bastion offers its nuclear shell");

        That(HiddenAircraft.BastionBay.Install(harmony) == null, "the plugin finds the Bastion's catalog");
        HiddenAircraft.BastionBay.Hide(new[] { "jp_bg280g_155n" });
        That(!Offers("jp_bg280g_155n"), "the Bastion no longer offers its nuclear shell");
        That(Offers("jp_bg280g_155") && Offers("jp_bg280_spatial_gbm1"), "it still offers the other weapons");
        That(!Offers(null) && !Offers("no_such_weapon"), "unknown weapons stay out");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Vortex()
    {
        var harmony = new Harmony("check.vortex");
        string log = "";
        That(HiddenAircraft.VortexVariants.Install(harmony, _ => { }) == null, "without the Vortex mod, nothing is reported");
        Assembly mod = Assembly.LoadFrom(Path.GetFullPath("VortexConventional.dll"));
        string problem = HiddenAircraft.VortexVariants.Install(harmony, line => log += line);
        That(problem == null, "the plugin finds how the Vortex builds its variants " + problem);
        FieldInfo mask = AccessTools.Field(mod.GetType("JpT.NuclearOption.VortexConventional.Fs20VariantAvailability"), "localMask");
        MethodInfo build = AccessTools.Method(mod.GetType("Fs20EPlugin"), "RegisterEx");
        Func<bool> Builds = () =>
        {
            try { return build.Invoke(null, new object[] { null }) != null; }
            catch (TargetInvocationException) { return true; } // it started to, which takes the game's list
        };
        That(Builds(), "a shown variant is built");
        mask.SetValue(null, (ushort)0);
        That(!Builds() && log.Contains("JP_FS20_EX"), "a hidden variant is not built, and the log says so");

        MethodInfo drones = AccessTools.GetDeclaredMethods(mod.GetType("JpT.NuclearOption.VortexConventional.Fq20Airframe")).Single(m => m.Name == "Register");
        Func<bool, bool> BuildsDrone = nuclear =>
        {
            try { return drones.Invoke(null, new object[] { null, null, nuclear }) != null; }
            catch (TargetInvocationException) { return true; }
        };
        string[] variants = (string[])AccessTools.Field(mod.GetType("JpT.NuclearOption.VortexConventional.Fs20VariantPolicy"), "Keys").GetValue(null);
        Action<string> ShowOnly = key => mask.SetValue(null, (ushort)(1 << Array.IndexOf(variants, key)));
        ShowOnly("JP_FQ20_A");
        That(BuildsDrone(false) && !BuildsDrone(true), "with only the FQ-20A shown, the FQ-20AN is not built");
        ShowOnly("JP_FQ20_AN");
        That(BuildsDrone(false) && BuildsDrone(true), "with only the FQ-20AN shown, both are built, as it needs the FQ-20A");
        mask.SetValue(null, (ushort)0);
        That(!BuildsDrone(false) && !BuildsDrone(true), "with both hidden, neither is built");

        Type multiplayer = typeof(HiddenAircraft.VortexVariants).Assembly.GetType("HiddenAircraft.VortexMultiplayer");
        Func<string, object[], object> Call = (name, values) => AccessTools.Method(multiplayer, name).Invoke(null, values);
        var units = new Dictionary<string, UnitDefinition> { ["JP_FS20_A"] = null };
        That((bool)Call("ThereOrSkipped", new object[] { units, "JP_FS20_A" }) && (bool)Call("ThereOrSkipped", new object[] { units, "JP_FS20_EX" }),
            "multiplayer starts with a variant that is there or skipped");
        That(!(bool)Call("ThereOrSkipped", new object[] { units, "JP_FS20_T" }), "a variant that is missing for another reason still stops it");
        var weapons = new Dictionary<string, WeaponMount>();
        That((bool)Call("WeaponThereOrSkipped", new object[] { weapons, "JP_FQ20_AN_GPO10N" }) && !(bool)Call("WeaponThereOrSkipped", new object[] { weapons, "JP_FS20_BUDDY_PAIR" }),
            "nor do the bombs of a skipped FQ-20AN, but other missing weapons do");
        var print = new object[] { new byte[] { 1, 2 } };
        Call("AddSkipped", print);
        That(((byte[])print[0]).Length == 32, "the skipped variants change the fingerprint");
        MethodInfo include = AccessTools.Method(mod.GetType("Fs20ENetwork"), "IncludeAircraftContract", new[] { typeof(byte[]), typeof(string), typeof(int) });
        var before = new byte[] { 3 };
        That(include.Invoke(null, new object[] { before, "JP_FS20_EX", 0 }) == before, "a skipped FS-20EX is left out of the fingerprint");
        string said = "";
        try { AccessTools.Method(mod.GetType("JpT.NuclearOption.VortexConventional.Fs20NetworkSignature"), "Create").Invoke(null, null); }
        catch (TargetInvocationException e) { said = e.InnerException.Message; }
        That(said.Contains("Skip Hidden Variants") && said.Contains("restart"), "a refusal says what to change: " + said.Replace("\n", " "));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Ifrit()
    {
        var harmony = new Harmony("check.ifrit");
        string log = "";
        That(HiddenAircraft.IfritVariants.Install(harmony, _ => { }) == null, "without the Ifrit mod, nothing is reported");
        Assembly[] mods = new[] { "Kr67Ngad", "Krb67a", "Kr67U" }.Select(name => Assembly.LoadFrom(Path.GetFullPath(name + ".dll"))).ToArray();
        string problem = HiddenAircraft.IfritVariants.Install(harmony, line => log += line);
        That(problem == null, "the plugin finds how the Ifrit family builds its variants " + problem);

        const string space = "JpT.NuclearOption.Kr67Family.";
        Type settings = mods[0].GetType(space + "IfritVariants");
        var keys = (string[])AccessTools.Field(settings, "Keys").GetValue(null);
        var options = (ConfigEntry<bool>[])AccessTools.Field(settings, "Options").GetValue(null);
        // BepInEx fills these in when it starts the game.
        foreach (string path in new[] { "BepInExConfigPath", "ConfigPath" }) AccessTools.PropertySetter(typeof(BepInEx.Paths), path).Invoke(null, new object[] { Path.GetFullPath(path) });
        var file = new ConfigFile(Path.GetFullPath("ifrit.cfg"), false);
        for (int i = 0; i < keys.Length; i++) options[i] = file.Bind("Variants", keys[i], true);
        Action<string, bool> Show = (key, on) => options[Array.IndexOf(keys, key)].Value = on;

        // A build that starts fails at once, as there is no game around it. One that is skipped returns without an error.
        Func<Assembly, string, string, object[], bool> Builds = (mod, type, method, values) =>
        {
            Type owner = mod.GetType(space + type);
            MethodInfo build = AccessTools.GetDeclaredMethods(owner).Single(m => m.Name == method && m.GetParameters().Length == values.Length);
            object plugin = build.IsStatic ? null : FormatterServices.GetUninitializedObject(owner);
            try { return build.Invoke(plugin, values) != null; }
            catch (TargetInvocationException) { return true; }
        };
        Func<bool> Tailless = () => Builds(mods[0], "Kr67NgadPlugin", "Register", new object[] { null });
        Func<bool> Scramjet = () => Builds(mods[0], "Kr67Z", "Register", new object[] { null, null });
        Func<bool> Unmanned = () => Builds(mods[2], "Kr67UPlugin", "Register", new object[] { null });
        Func<bool, bool, bool, bool> Delta = (two, x2, ekt) => Builds(mods[1], "Krb67aPlugin", "RegisterVariant", new object[] { null, two, x2, ekt });

        That(Tailless() && Scramjet() && Unmanned() && Delta(true, false, false) && Delta(false, false, true) && log == "", "shown variants are built");
        Show("JP_KR67_NGAD", false);
        That(Tailless(), "the KR-67NG is still built while the KR-67Z is shown");
        foreach (string key in new[] { "JP_KR67_Z", "JP_KR67_U", "JP_KR67_EKT", "JP_KRB67_B" }) Show(key, false);
        That(!Tailless() && !Scramjet() && !Unmanned(), "the hidden KR-67NG, KR-67Z and KR-67U are not built");
        That(!Delta(true, false, false) && !Delta(false, false, true), "nor are the KRB-67B and KR-67EKT");
        That(Delta(false, false, false) && Delta(true, true, false), "the KRB-67A and KR-67-X2 are built");
        That(new[] { "NGAD", "67_Z", "67_U", "EKT", "KRB67_B" }.All(log.Contains), "the log names each one");
    }

    private static T Unit<T>(string key) where T : UnitDefinition
    {
        var unit = (T)FormatterServices.GetUninitializedObject(typeof(T));
        unit.jsonKey = key;
        return unit;
    }
}
