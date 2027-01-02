using System;
using System.IO;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace LightCarrier;

/// <summary>
/// Adds the Vector, a light carrier with a ski-jump for Primeva. It is a copy of the game's Cursor, made in memory at every start, with
/// our shapes and paint on its hull. The game's own ship stays as it is.
/// </summary>
[BepInPlugin(Guid, "Light Carrier", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.lightcarrier";

    internal static ManualLogSource Log { get; private set; }

    private static Task<CarrierFile> file;
    private static ShipDefinition built;
    private static bool failed;

    private void Awake()
    {
        Log = Logger;
        if (!Config.Bind("Ships", "Vector", true, "Adds the Vector, a light carrier for Primeva made from the game's Cursor. Everyone in a game needs the same setting. Takes effect after a restart.").Value) return;
        string path = Path.Combine(Path.GetDirectoryName(Info.Location), "carrier.bin");
        // Read beside the game's own loading, so nobody waits for it.
        file = Task.Run(() => CarrierFile.Read(path));
        Apply(new Harmony(Guid));
    }

    /// <summary>Called before Modpack Balance, which is last in line at the list and reads what this writes.</summary>
    internal static void Apply(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes) ?? throw new MissingMethodException(nameof(Encyclopedia), "AfterLoad"),
            postfix: new HarmonyMethod(typeof(Plugin), nameof(ListLoaded)) { priority = Priority.VeryLow });
        // First, so that other mods' rules for hangars see the whole list.
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Airbase), nameof(Airbase.AddHangar)) ?? throw new MissingMethodException(nameof(Airbase), nameof(Airbase.AddHangar)),
            new HarmonyMethod(typeof(Build), nameof(Build.BeforeAddHangar)) { priority = Priority.First });
    }

    /// <summary>The game calls this in the middle of its start-up, which an error would stop for good, so none may leave here.</summary>
    private static void ListLoaded(Encyclopedia __instance)
    {
        if (failed) return;
        try
        {
            if (built == null)
            {
                built = Build.Make(__instance, file.GetAwaiter().GetResult());
                file = null;
                Log.LogInfo($"{built.unitName} made from the Cursor");
            }
            if (!Encyclopedia.Lookup.ContainsKey(built.jsonKey)) Build.Enter(__instance, built);
        }
        catch (Exception problem)
        {
            failed = true;
            Log.LogError($"No light carrier: {problem}");
        }
    }
}
