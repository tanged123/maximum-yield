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
[BepInPlugin(Guid, "Model Looks", "1.6.1")]
[BepInDependency(BlueprinterGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.modellooks", BlueprinterGuid = "com.nikkorap.blueprinter";

    /// <summary>The name of Blueprinter's step that follows on the painting of the mods.</summary>
    internal const string ModsPainted = "ApplyingOps";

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

    /// <summary>
    /// Blueprinter loads the mods, then hands them the game's own materials and shaders, and then enters them in the game's lists.
    /// Our paint is a copy of what a model wears, so it can only be made after the second step. Until then ships have no material at
    /// all, and weapons in the game's aircraft skin have one without its shader.
    /// </summary>
    internal static void Hook(Harmony harmony, Assembly blueprinter)
    {
        Type api = blueprinter.GetType("Blueprinter.Api", true);
        if (!Enum.IsDefined(api.GetNestedType("State") ?? throw new MissingMemberException("Api.State"), ModsPainted)) throw new MissingMemberException("Api.State." + ModsPainted);
        MethodInfo step = AccessTools.Method(api, "SetState") ?? throw new MissingMethodException("Api.SetState");
        harmony.Patch(step, postfix: new HarmonyMethod(typeof(Plugin), nameof(StepReached)));
    }

    private static void StepReached(object __0)
    {
        if (__0.ToString() == ModsPainted) DressAll();
    }

    /// <summary>An error that got out of here would stop the game's loading, so none does.</summary>
    private static void DressAll()
    {
        foreach (Task<LooksFile> file in waiting)
        {
            try
            {
                (string line, int unpainted) = Dresser.Dress(file.GetAwaiter().GetResult());
                log.LogInfo(line);
                if (unpainted > 0) log.LogWarning($"{unpainted} more places keep their old look, because they have no paint yet");
            }
            catch (Exception e)
            {
                log.LogWarning("Some models keep their old look: " + e);
            }
        }
        waiting.Clear();
    }
}
