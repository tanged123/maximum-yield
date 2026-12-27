using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace HiddenAircraft;

/// <summary>
/// Leaves aircraft variants that this modpack cuts out of the hangar and the mission editor's supply lists, for mods that
/// have no setting for it. The mods' files stay as their authors made them.
/// </summary>
[BepInPlugin("tanged123.hiddenaircraft", "Hidden Aircraft", "1.3.0")]
[BepInDependency("fs20vortexfamily", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("jp.kr67ifritfamily.ngad", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("jp.kr67ifritfamily.krb67a", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("jp.kr67ifritfamily.unmanned", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("br.japensou.nuclearoption.superheavy.groundphysics", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    // Mercator: vertical take-off C-75V, fast C-75S, propeller tanker KC-75T.
    private const string Default = "JP_C75V, JP_C75S, JP_KC75T";

    // The Bastion's howitzer with 0.5 kt shells.
    private const string DefaultBastionWeapons = "jp_bg280g_155n";

    private static ConfigEntry<string> setting;
    private static HashSet<string> hidden = new HashSet<string>();

    private void Awake()
    {
        setting = Config.Bind("Hidden Aircraft", "Keys", Default,
            "Aircraft left out of the hangar, by key, separated by commas. The Vortex and Ifrit variants have their own \"Variants\" settings instead. Applies the next time the hangar opens.");
        setting.SettingChanged += (_, _) => hidden = Parse(setting.Value);
        hidden = Parse(setting.Value);
        var bastion = Config.Bind("BG-280 Bastion", "Hidden Weapons", DefaultBastionWeapons,
            "Weapons left out of the Bastion's armament organizer, by key, separated by commas. Needs a restart.");
        BastionBay.Hide(Parse(bastion.Value));

        var harmony = new Harmony(Info.Metadata.GUID);
        Install(harmony);
        string problem = BastionBay.Install(harmony);
        if (problem != null) Logger.LogWarning($"The Bastion's nuclear shell is not hidden: {problem}.");
        if (Config.Bind("Vortex Family", "Skip Hidden Variants", true,
                "Don't build the Vortex variants that the mod's own \"Variants\" settings hide. Saves startup time and memory. In multiplayer, the host and every player need the same setting and the same variants hidden. Turn off if a mission of yours places one of them. Needs a restart.").Value)
        {
            problem = VortexVariants.Install(harmony, Logger.LogInfo);
            if (problem != null) Logger.LogWarning($"Vortex Family: {problem}.");
        }
        if (Config.Bind("Ifrit Family", "Skip Hidden Variants", true,
                "Don't build the Ifrit variants that the mod's own \"Variants\" settings hide. Saves startup time and memory. In multiplayer, the host and every player need the same setting and the same variants hidden. Turn off if a mission of yours places one of them. Needs a restart.").Value)
        {
            problem = IfritVariants.Install(harmony, Logger.LogInfo);
            if (problem != null) Logger.LogWarning($"Ifrit Family: {problem}.");
        }
        Logger.LogInfo($"Hiding {hidden.Count} aircraft: {string.Join(", ", hidden)}");
    }

    internal static HashSet<string> Parse(string keys) =>
        new HashSet<string>(keys.Split(',').Select(key => key.Trim()).Where(key => key.Length > 0));

    internal static void Hide(string keys) => hidden = Parse(keys);

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(UnitDefinition), nameof(UnitDefinition.NotAllowed)),
            postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterNotAllowed)));

    /// <summary>
    /// The hangar and the editor's supply lists ask NotAllowed. Placing a mission's aircraft asks IsAllowed, which is
    /// left alone, so missions that already use a hidden aircraft still work.
    /// </summary>
    private static void AfterNotAllowed(UnitDefinition __instance, ref bool __result)
    {
        if (!__result && __instance is AircraftDefinition && hidden.Contains(__instance.jsonKey)) __result = true;
    }
}
