using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace InfantryCompat;

/// <summary>
/// Makes the mod NO Infantry fit beside the rest of the pack, without touching its files.
/// <see cref="NearMisses"/> keeps it from stopping two other mods at the start, <see cref="OwnScreens"/> leaves out its own
/// menus and messages, <see cref="Roster"/> offers eight kinds of squad, <see cref="Cargo"/> lets them ride in the game's cargo
/// bays and <see cref="Riders"/> shows them there, <see cref="Crashes"/> makes a crash hurt soldiers, <see cref="TroopChoice"/> leaves them as the only soldiers on offer there, <see cref="SquadStock"/> keeps one kind in stock,
/// <see cref="TroopLoad"/> lets the game's own troops get out, <see cref="Aircraft"/> leaves out the mod's own way of doing that, and <see cref="Orders"/> makes every squad follow
/// the computer's orders. The crews that the mod puts on ships' decks and at airfields (<see cref="AirfieldCrews"/>) are left out too.
/// </summary>
/// <remarks>
/// The GUID matters. BepInEx starts plugins in the order of their GUIDs and pulls a plugin's dependencies ahead of it. So
/// this one runs right after NO Infantry and before the mods that <see cref="NearMisses"/> is about, whose GUIDs start with
/// "local.". A GUID like those of our other plugins would run too late.
/// </remarks>
[BepInPlugin("compat.infantry", "Infantry Compat", "0.3.5")]
[BepInDependency(InfantryGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string InfantryGuid = "leo.no.infantry";

    internal static ManualLogSource Log { get; private set; }

    private Harmony harmony;
    private Assembly infantry;

    private void Awake()
    {
        Log = Logger;
        if (!Chainloader.PluginInfos.TryGetValue(InfantryGuid, out PluginInfo mod) || mod.Instance == null)
        {
            Logger.LogInfo("NO Infantry is not installed; nothing to do");
            return;
        }
        infantry = mod.Instance.GetType().Assembly;
        harmony = new Harmony(Info.Metadata.GUID);
        Try("the Aigaion and the Little Owl may not start", () => NearMisses.TakeOut(harmony, infantry));
        Try("its own menus or messages may show", () => OwnScreens.LeaveOut(harmony, infantry));
        Try("ships with a flight deck have a crew on it", () => Patching.Remove(harmony, Patching.Type(infantry, "DeckCrewAttach")));
        Try("airfields have ground crews", () => AirfieldCrews.LeaveOut(harmony, infantry));
        Try("aircraft may offer squads and gliders as weapons", () => Aircraft.LeaveOut(harmony, infantry));
        bool cargo = Config.Bind("Infantry", "Squads In Cargo Bays", true,
            "Transports can carry squads in their cargo bays, land them and drop them. Takes effect at the next start.").Value;
        Try("all of its units are on offer", () => Roster.Choose(harmony, infantry, cargo));
        Try("its recon drone is listed as an aircraft", () => Roster.HideDrone(harmony, infantry));
        if (cargo) Try("squads can't leave aircraft", () => Cargo.Allow(harmony, infantry));
        if (cargo) Try("nobody is seen in the cargo bays", () => Riders.Show(harmony, infantry));
        Try("crashes don't hurt soldiers", () => Crashes.Hurt(harmony));
        Try("some squads ignore the computer's orders", () =>
        {
            Orders.Follow(harmony, infantry);
            if (!cargo) return;
            Try("the game's own troops stay in their seats", () => TroopLoad.LetOut(harmony));
            Try("the game's own troops are still on the weapon list", () =>
            {
                SquadStock.Fill(harmony);
                TroopChoice.Hide(harmony);
            });
        });
    }

    /// <summary>Every plugin has started by now.</summary>
    private void Start()
    {
        if (infantry != null) Try("soldiers don't react to near misses", () => NearMisses.PutBack(harmony, infantry));
    }

    /// <summary>A later version of the mod may lack what a part needs. That part is then left out and the rest still works.</summary>
    private void Try(string effect, Action install)
    {
        try
        {
            install();
        }
        catch (Exception e)
        {
            Logger.LogWarning($"This version of NO Infantry is different, so {effect}: {e.Message}");
        }
    }
}
