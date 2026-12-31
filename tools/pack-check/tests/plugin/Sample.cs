using BepInEx;
using HarmonyLib;

namespace Sample;

[BepInPlugin("tanged123.sample", "Sample", "1.0.0")]
[BepInDependency("not.there")]
[BepInDependency("only.if.there", 2)]
internal sealed class Plugin
{
    private const string Font = "Arial Bold";

    private void Awake()
    {
        Patches.Prepare();
        MissionLoading.Prepare(() => Console.WriteLine(Encyclopedia.Lookup["ModdedPlane"] + Font));
    }

    private void Update() => UnityEngine.Object.FindObjectsOfType();

    private void OnGUI() { }
}

/// <summary>Harmony runs Prepare by itself, and Awake does too.</summary>
[HarmonyPatch(typeof(Gun), "Fire")]
internal static class Patches
{
    internal static void Prepare() { }

    private static IEnumerable<object> Transpiler(IEnumerable<object> steps) => steps;
}

/// <summary>Harmony may patch the first with what is kept here. About the second it is only asked.</summary>
internal static class Lookups
{
    internal static readonly object Kept = AccessTools.Method("Radar:Ping");

    internal static object Asked()
    {
        object scan = AccessTools.Method("Radar:Scan");
        return Harmony.GetPatchInfo(scan);
    }
}

[BepInPlugin("somebody.else", "Other", "2.0.0")]
internal sealed class OtherPlugin;
