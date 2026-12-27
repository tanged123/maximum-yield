using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace UndertowModels;

/// <summary>Better looking models for Undertow (com.undertow.core, checked with 0.11.1). The mod's files aren't touched.</summary>
[BepInPlugin(Guid, "Undertow Models", "1.4.0")]
[BepInDependency(UndertowGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.undertowmodels", UndertowGuid = "com.undertow.core";

    private static readonly HashSet<string> said = new HashSet<string>();
    internal static ManualLogSource Log;

    /// <summary>Warns, once for each message.</summary>
    internal static void Once(string message)
    {
        if (said.Add(message)) Log?.LogWarning(message);
    }

    private void Awake()
    {
        Log = Logger;
        bool weapons = Config.Bind("Models", "Weapons", true, "Round shading and finer paint for torpedoes, depth charges, missiles and decoys, and a new parachute and sonobuoy.").Value;
        bool aircraft = Config.Bind("Models", "Aircraft", true, "New hulls and paint for the SH-52 and the MR-7.").Value;
        bool boats = Config.Bind("Models", "Submarines", true, "New hulls and paint for the Murmur, Scylla, Warden and Maelstrom, whole and broken.").Value;
        bool cockpits = Config.Bind("Speed", "Prepare cockpits", true, "Read the cockpits of the SH-52 and the MR-7 while the mission loads, not when the first one takes off, and fit them only in aircraft you look out of.").Value;
        Assembly undertow = Chainloader.PluginInfos[UndertowGuid].Instance.GetType().Assembly;
        string folder = Path.GetDirectoryName(Info.Location);
        var harmony = new Harmony(Guid);
        if (weapons)
        {
            Try("weapons keep their old look", () => Stores.Install(harmony, undertow, folder));
            Try("parachutes and sonobuoys keep their old look", () => Small.Install(harmony, undertow));
        }
        if (aircraft) Try("aircraft keep their old look", () => Airframes.Install(harmony, undertow, folder));
        if (boats) Try("submarines keep their old look", () => Boats.Install(harmony, undertow, folder));
        if (cockpits) Try("its cockpits are still read in flight", () => Cockpits.Install(harmony, undertow));
    }

    /// <summary>A later version of Undertow may lack what a part needs. That part is then left out and the rest still works.</summary>
    private void Try(string effect, Action install)
    {
        try
        {
            install();
        }
        catch (Exception e)
        {
            Logger.LogWarning($"This version of Undertow is different, so {effect}: {e.Message}");
        }
    }
}
