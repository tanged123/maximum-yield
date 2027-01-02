using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace VanillaMarkers;

/// <summary>
/// Gives modded units the game's own markers on the HUD and the map. The rules are in <see cref="MarkerRules"/>. The
/// other mods' files stay as their authors made them. Also repairs their weapon screens, see <see cref="WeaponScreen"/>.
/// </summary>
[BepInPlugin("tanged123.vanillamarkers", "Vanilla Markers", "1.7.12")]
public sealed class Plugin : BaseUnityPlugin
{
    private static ManualLogSource log;
    private static Encyclopedia book;
    private static string alike = "";

    private void Awake()
    {
        log = Logger;
        Markers.Warn = line => log.LogWarning(line);
        var harmony = new Harmony(Info.Metadata.GUID);
        if (Config.Bind("Weapon Screen", "Enabled", true,
            "The cockpit's weapon screen also works in modded aircraft that have more pylons than it shows. Needs a restart.").Value)
            WeaponScreen.Install(harmony, Hook(nameof(BeforeWeaponScreen), int.MaxValue));
        if (!Config.Bind("Vanilla Markers", "Enabled", true,
            "Modded units use the game's own markers on the HUD and the map instead of pictures from their mod. Needs a restart.").Value) return;
        if (Config.Bind("Map Symbols", "Enabled", true,
            "Vehicles and ships show one symbol per type, such as tank or radar, in lists. Aircraft keep their outline, all drawn alike. The maps show the game's own pictures. Needs a restart.").Value)
            Guard(MapPictures.Load);
        Install(harmony);
        SceneManager.sceneLoaded += (_, _) => Sweep();
    }

    internal static void Install(Harmony harmony)
    {
        // Mods add their units while the game loads this list, before and after. The game's own are read first of all.
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes),
            prefix: Hook(nameof(BeforeLoad), int.MaxValue), postfix: Hook(nameof(AfterLoad), int.MinValue));
        // Catches units that a mod adds or changes later. The 3D HUD reads the definition itself, every frame.
        harmony.Patch(AccessTools.DeclaredMethod(typeof(UnitMapIcon), nameof(UnitMapIcon.SetIcon)), prefix: Hook(nameof(BeforeMarker), int.MaxValue),
            postfix: Hook(nameof(OnMap), int.MaxValue));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(UnitMapIcon), nameof(UnitMapIcon.ClearMissileWarning)), postfix: Hook(nameof(OnMap), int.MaxValue));
        harmony.Patch(AccessTools.DeclaredConstructor(typeof(HUDUnitMarker), new[] { typeof(Unit), typeof(Image) }), prefix: Hook(nameof(BeforeMarker), int.MaxValue));
    }

    private static HarmonyMethod Hook(string name, int priority) => new HarmonyMethod(typeof(Plugin), name) { priority = priority };

    private static void BeforeLoad(Encyclopedia __instance) => Guard(() => Markers.Learn(__instance));

    private static void AfterLoad(Encyclopedia __instance)
    {
        book = __instance;
        Sweep();
    }

    private static void Sweep()
    {
        if (book == null) return;
        Guard(() => Report(Markers.ApplyAll(book)));
        Guard(ReportAlike);
        Guard(() =>
        {
            GameAssets game = GameAssets.i; // still missing when the game has just started
            if (game == null) return;
            int cleaned = DarkGround.Clean(Markers.OnHud.Concat(new[] { game.aircraftSprite, game.closestAircraftSprite }), Markers.Warn);
            if (cleaned > 0) log?.LogInfo($"HUD markers whose ground is now truly black: {cleaned}");
        });
    }

    private static void BeforeMarker(Unit unit)
    {
        if (unit is null) return;
        UnitDefinition definition = unit.definition;
        Guard(() => { if (Markers.Apply(definition)) Report(new List<string> { definition.unitName }); });
    }

    /// <summary>The game takes a map mark's picture from the definition, where the lists' picture is.</summary>
    private static void OnMap(UnitMapIcon __instance) => Guard(() => Markers.ShowOnMap(__instance.iconImage, __instance.unit));

    private static void BeforeWeaponScreen(PylonIndicator __instance) => Guard(() =>
    {
        if (!GameManager.GetLocalAircraft(out Aircraft aircraft)) return;
        int added = WeaponScreen.Fit(__instance, aircraft.weaponManager);
        if (added > 0) log?.LogInfo($"Weapon screen of {aircraft.definition.unitName}: {added} pylons have no picture on it.");
    });

    private static void ReportAlike()
    {
        string now = string.Join("; ", Markers.Alike(book));
        if (now == alike) return;
        alike = now;
        if (now != "") log?.LogInfo($"Same map picture: {now}");
    }

    private static void Report(List<string> changed)
    {
        if (changed.Count > 0) log?.LogInfo($"New markers or map pictures for {changed.Count}: {string.Join(", ", changed)}");
    }

    /// <summary>A marker or a screen is never worth stopping the game's loading or a spawn for.</summary>
    private static void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) { log?.LogError($"Left as it is: {e}"); }
    }
}
