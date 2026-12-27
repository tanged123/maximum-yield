using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Looks.Undertow;

/// <summary>Better looking weapons, aircraft and submarines for Undertow (checked with 0.11.1), and its cockpits without a stall.</summary>
internal sealed class UndertowLook : Look
{
    internal const string ModId = "com.undertow.core", Before = "tanged123.undertowmodels";

    private readonly HashSet<string> said = new HashSet<string>();
    private readonly Switch weapons = new Switch(Switch.Weapons, "Undertow weapons",
        "Round shading and finer paint for torpedoes, depth charges, missiles and decoys, and a new parachute and sonobuoy.", new Earlier(Before, "Models", "Weapons"));
    private readonly Switch aircraft = new Switch(Switch.Aircraft, "SH-52 and MR-7",
        "New hulls and paint.", new Earlier(Before, "Models", "Aircraft"));
    private readonly Switch boats = new Switch(Switch.Vehicles, "Undertow submarines",
        "New hulls and paint for the Murmur, Scylla, Warden and Maelstrom, whole and broken.", new Earlier(Before, "Models", "Submarines"));
    private readonly Switch cockpits = new Switch(Switch.Fixes, "Undertow cockpits without a stall",
        "Reads the cockpits of the SH-52 and the MR-7 while the mission loads, not when the first one takes off, and fits them only in aircraft you look out of.", new Earlier(Before, "Speed", "Prepare cockpits"));
    private bool prepares;

    internal override string Name => "Undertow";
    internal override string Folder => "undertow";
    internal override string Mod => ModId;
    internal override IReadOnlyList<Switch> Switches => new[] { weapons, aircraft, boats, cockpits };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        Try(weapons, "weapons keep their old look", own => Stores.Install(own, mod, this));
        Try(weapons, "parachutes and sonobuoys keep their old look", own => Small.Install(own, mod, this));
        Try(aircraft, "aircraft keep their old look", own => Airframes.Install(own, mod, this));
        Try(boats, "submarines keep their old look", own => Boats.Install(own, mod, this));
        prepares = Try(cockpits, "cockpits are still read in flight", own => Cockpits.Install(own, mod, this));
    }

    /// <summary>A later version of Undertow may lack what a part needs. That part is then left out and the rest still works.</summary>
    private bool Try(Switch wanted, string otherwise, Action<Harmony> install)
    {
        if (!wanted.On) return false;
        var harmony = new Harmony($"{Plugin.Guid}.{Folder}.{otherwise.Split(' ')[0]}");
        try
        {
            install(harmony);
            return true;
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            Warn($"{otherwise}, because this version is different: {problem.Message}");
            return false;
        }
    }

    internal override IEnumerable<bool> Steps() => prepares ? Cockpits.Steps() : base.Steps();

    /// <summary>Warns, once for each message.</summary>
    internal void Once(string message)
    {
        if (said.Add(message)) Warn(message);
    }
}
