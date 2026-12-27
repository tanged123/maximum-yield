using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace ModelLooks;

/// <summary>Finer shapes and paint for the weakest models of several mods. The mods' own files aren't touched.</summary>
[BepInPlugin(Guid, "Model Looks", "1.6.0")]
[BepInDependency(BlueprinterGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.modellooks", BlueprinterGuid = "com.nikkorap.blueprinter";

    /// <summary>Each mod: the name of its file in the plugin's folder, and its setting.</summary>
    private static readonly (string File, string Setting, string What)[] Mods =
    {
        ("gunmageddon", "Gunmageddon", "Round barrels, posts and lamps for Gunmageddon's guns, and real wheels for those on trailers."),
        ("mig29", "MiG-29 weapons", "New missiles, launch rails, drop tanks and decoy pod for the MiG-29."),
        ("mig29smt", "MiG-29SMT weapons", "New R-77, Kh-29L, Kh-31P, KAB-500L, racks and decoy pods for the MiG-29SMT."),
        ("b52j", "B-52J weapons", "New bombs and missiles for the B-52J."),
        ("ships1509", "Destrier turrets", "New gun turrets for the Destrier battleship and the coastal batteries with the same guns."),
        ("aryx", "MC-260 ground vehicles", "Round wheels, barrels and posts for the Serval and the other ground vehicles that come with the MC-260 Chimera."),
    };

    private static readonly List<Task<LooksFile>> waiting = new List<Task<LooksFile>>();
    private static ManualLogSource log;

    private void Awake()
    {
        log = Logger;
        string folder = Path.GetDirectoryName(Info.Location);
        foreach ((string file, string setting, string what) in Mods)
        {
            string path = Path.Combine(folder, file + ".looks");
            // Read and unpacked beside the game's own loading, so nobody waits for it.
            if (Config.Bind("Models", setting, true, what + " Off: the mod's own. Takes effect at the next start.").Value) waiting.Add(Task.Run(() => LooksFile.Read(path)));
        }
        if (waiting.Count == 0) return;
        try
        {
            Hook(new Harmony(Guid), Chainloader.PluginInfos[BlueprinterGuid].Instance.GetType().Assembly);
        }
        catch (Exception e)
        {
            log.LogWarning("The models keep their old look: " + e.Message);
        }
    }

    /// <summary>Blueprinter calls this once, when it has loaded the mods and before the game uses them.</summary>
    internal static void Hook(Harmony harmony, Assembly blueprinter)
    {
        MethodInfo loaded = AccessTools.Method(blueprinter.GetType("Blueprinter.PrefabHashAssigner", true), "AssignFromBundles") ?? throw new MissingMethodException("AssignFromBundles");
        harmony.Patch(loaded, postfix: new HarmonyMethod(typeof(Plugin), nameof(ModsLoaded)));
    }

    /// <summary>An error that got out of here would stop the game's loading, so none does.</summary>
    private static void ModsLoaded()
    {
        foreach (Task<LooksFile> file in waiting)
        {
            try
            {
                log.LogInfo(Dresser.Dress(file.GetAwaiter().GetResult()));
            }
            catch (Exception e)
            {
                log.LogWarning("Some models keep their old look: " + e);
            }
        }
        waiting.Clear();
    }
}
