using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace B52Looks;

/// <summary>New paint, rounder shapes and weapons that fly nose first for the B-52J Stratofortress. The mod's files are not touched.</summary>
[BepInPlugin(Guid, "B-52 Looks", "1.1.0")]
[BepInDependency(ModGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.b52looks", ModGuid = "com.ironman1213.b52systems";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        bool paint = Config.Bind("Looks", "New paint", true, "Six repainted liveries with panels, rivets and wear. Off: the mod's own. Takes effect at the next start.").Value;
        bool shapes = Config.Bind("Looks", "New shapes", true, "A rounder nose, hull and engines. Off: the mod's own. Takes effect at the next start.").Value;
        bool weapons = Config.Bind("Looks", "Weapons nose first", true, "Turns the mod's bombs and missiles, which it draws tail first. Off: as the mod has them. Takes effect at the next start.").Value;
        var harmony = new Harmony(Guid);
        if (paint) harmony.PatchAll(typeof(Paint));
        if (shapes) Shapes.Start(harmony);
        if (!weapons) return;
        Version version = Chainloader.PluginInfos[ModGuid].Metadata.Version;
        if (version == Weapons.Checked) harmony.PatchAll(typeof(Weapons));
        else Log.LogInfo($"B-52J weapons are not turned: made for {Weapons.Checked}, and this is {version}");
    }

    /// <summary>Stops one part after a problem, so that a changed mod or game costs the looks and nothing else.</summary>
    internal static void Report(string part, Exception problem) => Log.LogWarning($"B-52J {part} stopped, the mod's own stays: {problem}");
}
