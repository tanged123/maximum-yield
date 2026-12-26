using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace CourierFixes;

/// <summary>
/// Fixes for the JFD-28 Courier and BG-280 Bastion that leave their mod's files untouched: landing gear that survives a
/// taxi turn at full load and looks the part, the game's own cargo loading and weapon stations in place of the mod's organizers, and engines that are heard and seen.
/// </summary>
[BepInPlugin(Guid, "Courier Fixes", "1.6.0")]
[BepInDependency("br.japensou.nuclearoption.superheavy.groundphysics", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("br.japensou.nuclearoption.currentdamage", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.courierfixes";
    internal const string CourierKey = "jp_superheavy_ground_test", BastionKey = "jp_bg280_bomber";

    internal static ConfigEntry<bool> StrongerGear;
    internal static ConfigEntry<bool> GentlerSteering;
    internal static ConfigEntry<bool> Haze;

    private void Awake()
    {
        StrongerGear = Config.Bind("Landing gear", "Stiffer when pressed", true,
            "Makes the landing gear of the Courier and Bastion stiffer the further it is pressed in, so that a heavy load leaning into a turn no longer breaks it. A hard crash still does.");
        GentlerSteering = Config.Bind("Landing gear", "Gentler steering at speed", true,
            "Turns the nose wheel less the faster the aircraft rolls, so that full rudder is a brisk turn and not a skid. Walking-pace turns stay as tight as before.");
        ConfigEntry<bool> newGear = Config.Bind("Landing gear", "New landing gear model", true,
            "Shows two six-wheel bogies a side, a new nose gear and folding doors in place of the mod's thin single legs. Only the looks change. Needs a restart.");
        ConfigEntry<bool> skinDetail = Config.Bind("Looks", "Skin detail", true,
            "Shows panels, seams, rivets and wear on the painted skin of the Courier and Bastion, under every livery. Needs a restart.");
        ConfigEntry<bool> newEngines = Config.Bind("Looks", "New engine model", true,
            "Shows round cowls with metal lips, curved fan blades and exhaust cones in place of the mod's coarser engines. Only the looks change. Needs a restart.");
        ConfigEntry<bool> fittings = Config.Bind("Looks", "Nose and fittings", true,
            "Adds a radome, window frames and wipers, probes, antennas, sensors and lights to the hull. Needs a restart.");
        ConfigEntry<bool> normalCargo = Config.Bind("Cargo", "Normal cargo loading", true,
            "Loads the Courier with the same cargo screen and rules as every other transport, instead of its own organizer with deck plans and rocket kits. Needs a restart.");
        ConfigEntry<bool> normalBay = Config.Bind("Cargo", "Normal bomb bay", true,
            "Shows the Bastion's three bomb magazines as ordinary weapon stations in the hangar, instead of the mod's own armament organizer. Needs a restart.");
        ConfigEntry<bool> engines = Config.Bind("Engines", "Engine sounds of the C-75", true,
            "Gives the Courier and Bastion the jet sounds of the game's C-75. Needs a restart.");
        Haze = Config.Bind("Engines", "Exhaust haze", true,
            "Shows a short heat haze behind the engines that grows with the throttle. Comes with the engine sounds. Applies to aircraft that appear after the change.");

        var harmony = new Harmony(Guid);
        string problem = Gear.Install(harmony);
        if (problem != null) Logger.LogWarning($"The landing gear is unchanged: {problem}.");
        problem = newGear.Value ? NewGear.Install(harmony, Logger) : null;
        if (problem != null) Logger.LogWarning($"The landing gear keeps the mod's looks: {problem}.");
        problem = newEngines.Value ? NewEngines.Install(harmony, Logger) : null;
        if (problem != null) Logger.LogWarning($"The engines keep the mod's looks: {problem}.");
        problem = fittings.Value ? Fittings.Install(harmony, Logger) : null;
        if (problem != null) Logger.LogWarning($"The hull stays without new fittings: {problem}.");
        problem = skinDetail.Value ? SkinDetail.Install(harmony, Logger) : null;
        if (problem != null) Logger.LogWarning($"The paint stays plain: {problem}.");
        problem = engines.Value ? Engines.Install(harmony, Logger) : null;
        if (problem != null) Logger.LogWarning($"The engines keep their own sounds: {problem}.");
        if (normalCargo.Value) Report(Cargo.Install(harmony));
        problem = normalBay.Value ? BombBay.Install(harmony) : null;
        if (problem != null) Logger.LogWarning($"The Bastion's bomb bay is unchanged: {problem}.");
    }

    private void Report(string problem)
    {
        if (problem == null) Logger.LogInfo("The Courier loads cargo like every other transport.");
        else Logger.LogWarning($"The Courier's cargo loading is not fully normal: {problem}.");
    }
}
