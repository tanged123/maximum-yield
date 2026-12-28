using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

/// <summary>Starts NO Infantry, this plugin and the Aigaion's bullet patch in the game's order, on the game's own code.</summary>
internal static class Check
{
    private static readonly string[] LeftOut =
        { "InstallPage", "InfantryCargoLoadoutUI", "ParachuteImpactHook", "InfantryNearImpacts", "DeckCrewAttach" };

    private static string lib;
    private static int failures;

    private static int Main(string[] args)
    {
        lib = Path.Combine(args[0], "lib");
        AppDomain.CurrentDomain.AssemblyResolve += (_, wanted) => Load(new AssemblyName(wanted.Name).Name + ".dll");
        return Run(Path.Combine(args[0], "game"), args[1] == "with");
    }

    private static Assembly Load(string file)
    {
        string path = Path.Combine(lib, file);
        return File.Exists(path) ? Assembly.LoadFrom(path) : null;
    }

    private static int Run(string game, bool withPlugin)
    {
        MethodInfo setPath = AccessTools.Method(typeof(Paths), "SetExecutablePath");
        setPath.Invoke(null, setPath.GetParameters().Select((_, i) => i == 0 ? (object)Path.Combine(game, "NuclearOption.exe") : null).ToArray());
        var warnings = new List<string>();
        BepInEx.Logging.Logger.Listeners.Add(new Listener(warnings));

        Assembly infantry = Load("NOInfantry.dll");
        // Its models come from an asset bundle, which only the game can open.
        new Harmony("check").Patch(AccessTools.Method(infantry.GetType("NOInfantry.Squads.OwnVisualPack"), "Load"),
            new HarmonyMethod(typeof(Check), nameof(Skip)));
        Start(infantry);
        BaseUnityPlugin plugin = withPlugin ? Start(Load("InfantryCompat.dll")) : null;

        MethodInfo fleet = AccessTools.Method(Load("Fleet.dll").GetType("P1112.CarrierOrdnanceCollision"), "Patch");
        bool fleetStarts = true;
        try
        {
            fleet.Invoke(null, new object[] { new Harmony("fleet") });
        }
        catch (TargetInvocationException)
        {
            fleetStarts = false;
        }
        Expect(fleetStarts == withPlugin, withPlugin ? "the Aigaion starts" : "without the plugin the Aigaion doesn't start");
        if (!withPlugin) return failures;

        AccessTools.Method(plugin.GetType(), "Start").Invoke(plugin, null);
        Expect(!warnings.Any(line => line.Contains("is different")), "every part of the plugin finds what it needs", warnings);

        MethodInfo trace = AccessTools.Method(AccessTools.Inner(AccessTools.TypeByName("BulletSim"), "Bullet"), "TrajectoryTrace");
        string[] calls = PatchProcessor.GetCurrentInstructions(trace).Select(line => line.operand).OfType<MethodInfo>()
            .Select(method => method.Name).Where(name => new[] { "Layers", "Linecast", "After" }.Contains(name)).ToArray();
        Expect(calls.SequenceEqual(new[] { "Layers", "Linecast", "After", "Layers", "Linecast", "After" }),
            "both line casts are watched", calls);

        string[] left = Harmony.GetAllPatchedMethods().ToList().SelectMany(method => Patches(Harmony.GetPatchInfo(method)))
            .Select(patch => patch.PatchMethod.DeclaringType.Name).Where(LeftOut.Contains).ToArray();
        Expect(left.Length == 0, "the mod's own screens and deck crews are out", left);

        Type settings = infantry.GetType("NOInfantry.Squads.Plugin");
        string[] keys = { "TransportKey", "CommandMapKey", "PickupShortcut", "MortarFireShortcut", "AutoDeployShortcut", "MarkLZShortcut" };
        Expect(keys.All(key => Setting(settings, key) == "None" || Setting(settings, key) == "Not set"), "it has no keys", keys.Select(key => Setting(settings, key)));
        Expect(Setting(settings, "BaseGuardEnabled") == "False", "bases get no guards by themselves");
        Expect(Setting(settings, "RecommendedBalance") == "True" && Setting(settings, "RifleMagazines") == "8", "it uses its present balance");
        return failures;
    }

    private static bool Skip() => false;

    private static IEnumerable<Patch> Patches(Patches of) => of.Prefixes.Concat(of.Postfixes).Concat(of.Transpilers).Concat(of.Finalizers);

    private static string Setting(Type settings, string field)
    {
        object entry = AccessTools.Field(settings, field).GetValue(null);
        return entry.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly).GetValue(entry).ToString();
    }

    private static BaseUnityPlugin Start(Assembly mod)
    {
        Type type = mod.GetTypes().Single(candidate => candidate.IsDefined(typeof(BepInPlugin), false));
        var about = type.GetCustomAttribute<BepInPlugin>();
        var info = (PluginInfo)Activator.CreateInstance(typeof(PluginInfo), true);
        AccessTools.Property(typeof(PluginInfo), "Metadata").SetValue(info, about);
        AccessTools.Property(typeof(PluginInfo), "Location").SetValue(info, mod.Location);
        Chainloader.PluginInfos[about.GUID] = info;
        var plugin = (BaseUnityPlugin)Activator.CreateInstance(type, true);
        AccessTools.Property(typeof(PluginInfo), "Instance").SetValue(info, plugin);
        AccessTools.Method(type, "Awake").Invoke(plugin, null);
        return plugin;
    }

    private static void Expect(bool fine, string what, IEnumerable<string> found = null)
    {
        Console.WriteLine((fine ? "ok    " : "WRONG ") + what + (fine || found == null ? "" : ": " + string.Join(", ", found)));
        if (!fine) failures++;
    }

    private sealed class Listener : BepInEx.Logging.ILogListener
    {
        private readonly List<string> warnings;

        internal Listener(List<string> warnings) => this.warnings = warnings;

        public void LogEvent(object sender, BepInEx.Logging.LogEventArgs line)
        {
            if ((line.Level & (BepInEx.Logging.LogLevel.Warning | BepInEx.Logging.LogLevel.Error)) != 0) warnings.Add(line.Data.ToString());
        }

        public void Dispose()
        {
        }
    }
}
