// Runs the plugin on the game's real UnitDefinition code outside the game. run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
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
        That(!Unit<VehicleDefinition>("JP_C75S").NotAllowed(false), "only aircraft are hidden");
        That(!Unit<AircraftDefinition>(null).NotAllowed(false), "an aircraft without a key does no harm");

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
        FieldInfo mask = AccessTools.Field(mod.GetType("Japensou.NuclearOption.VortexConventional.Fs20VariantAvailability"), "localMask");
        MethodInfo build = AccessTools.Method(mod.GetType("Fs20EPlugin"), "RegisterEx");
        Func<bool> Builds = () =>
        {
            try { return build.Invoke(null, new object[] { null }) != null; }
            catch (TargetInvocationException) { return true; } // it started to, which takes the game's list
        };
        That(Builds(), "a shown variant is built");
        mask.SetValue(null, (ushort)0);
        That(!Builds() && log.Contains("JP_FS20_EX"), "a hidden variant is not built, and the log says so");

        Type multiplayer = typeof(HiddenAircraft.VortexVariants).Assembly.GetType("HiddenAircraft.VortexMultiplayer");
        Func<string, object[], object> Call = (name, values) => AccessTools.Method(multiplayer, name).Invoke(null, values);
        var units = new Dictionary<string, UnitDefinition> { ["JP_FS20_A"] = null };
        That((bool)Call("ThereOrSkipped", new object[] { units, "JP_FS20_A" }) && (bool)Call("ThereOrSkipped", new object[] { units, "JP_FS20_EX" }),
            "multiplayer starts with a variant that is there or skipped");
        That(!(bool)Call("ThereOrSkipped", new object[] { units, "JP_FS20_T" }), "a variant that is missing for another reason still stops it");
        var print = new object[] { new byte[] { 1, 2 } };
        Call("AddSkipped", print);
        That(((byte[])print[0]).Length == 32, "the skipped variants change the fingerprint");
        MethodInfo include = AccessTools.Method(mod.GetType("Fs20ENetwork"), "IncludeAircraftContract", new[] { typeof(byte[]), typeof(string), typeof(int) });
        var before = new byte[] { 3 };
        That(include.Invoke(null, new object[] { before, "JP_FS20_EX", 0 }) == before, "a skipped FS-20EX is left out of the fingerprint");
        string said = "";
        try { AccessTools.Method(mod.GetType("Japensou.NuclearOption.VortexConventional.Fs20NetworkSignature"), "Create").Invoke(null, null); }
        catch (TargetInvocationException e) { said = e.InnerException.Message; }
        That(said.Contains("Skip Hidden Variants") && said.Contains("restart"), "a refusal says what to change: " + said.Replace("\n", " "));
    }

    private static T Unit<T>(string key) where T : UnitDefinition
    {
        var unit = (T)FormatterServices.GetUninitializedObject(typeof(T));
        unit.jsonKey = key;
        return unit;
    }
}
