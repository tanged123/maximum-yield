using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Blueprinter;
using HarmonyLib;
using MaximumYield.Shared;

namespace Looks;

/// <summary>
/// Runs the looks. Each gets its own patches and its own safety net, so a changed mod costs one look and never the game's start.
///
/// 1. At the plugin's start: <see cref="Look.Start"/>.
/// 2. When Blueprinter has painted the mods: <see cref="Look.ModsPainted"/>.
/// 3. While the first mission after that loads: <see cref="Look.Steps"/>. The battle behind the main menu counts as a mission and
///    often loads before Blueprinter is done, so waiting for just any mission would look for aircraft that don't exist yet.
/// </summary>
internal static class Starter
{
    /// <summary>Starts a look if it is wanted, its mod is there and its files are complete.</summary>
    /// <param name="plugins">Finds a loaded plugin's code by the plugin's id, or null.</param>
    internal static bool Begin(Look look, string data, Func<string, Assembly> plugins)
    {
        look.Data = Path.Combine(data, look.Folder);
        if (!look.Switches.Any(one => one.On)) return false;
        Assembly mod = look.Mod == null ? null : plugins(look.Mod);
        if (look.Mod != null && mod == null) return false;

        string earlier = look.Switches.SelectMany(one => one.Before).Select(one => one.Plugin).FirstOrDefault(id => plugins(id) != null);
        if (earlier != null)
        {
            look.Warn($"is still done by the earlier plugin {earlier}. Delete that plugin's folder to use this one");
            return false;
        }
        string[] missing = look.Files.Where(file => !File.Exists(look.At(file))).ToArray();
        if (missing.Length > 0)
        {
            look.Warn($"keeps the mod's own look, because {missing.Length} files are missing: {string.Join(", ", missing.Take(5))}");
            return false;
        }

        var harmony = new Harmony(Plugin.Guid + "." + look.Folder);
        try
        {
            look.Start(harmony, mod);
            return true;
        }
        catch (Exception problem)
        {
            harmony.UnpatchSelf();
            look.Warn($"keeps the mod's own look, because this version is different: {problem}");
            return false;
        }
    }

    /// <summary>Calls the looks when Blueprinter gets there, or at once if it has. An error here would stop the loading of all mods, so none gets out.</summary>
    internal static void Follow(IReadOnlyList<Look> looks, Action modsAreIn)
    {
        bool painted = false, ready = false;
        void Reached(Api.State state)
        {
            if (!painted && state >= Api.State.ApplyingOps && state != Api.State.Failed)
            {
                painted = true;
                foreach (Look look in looks) Safely(look, look.ModsPainted);
            }
            // Not every look needs Blueprinter, so they go on after its failure too.
            if (ready || state < Api.State.Ready) return;
            ready = true;
            try
            {
                modsAreIn();
            }
            catch (Exception problem)
            {
                Plugin.Log.LogWarning($"Nothing can be prepared, so the first aircraft take longer: {problem}");
            }
        }
        Api.StateChanged += Reached;
        Reached(Api.CurrentState);
    }

    private static void Safely(Look look, Action work)
    {
        try
        {
            work();
        }
        catch (Exception problem)
        {
            look.Warn($"keeps some of the mod's own look: {problem}");
        }
    }

    /// <summary>The steps of all looks. A problem ends one look's steps and the next goes on.</summary>
    internal static IEnumerable<bool> Steps(IReadOnlyList<Look> looks)
    {
        foreach (Look look in looks)
        {
            using IEnumerator<bool> steps = look.Steps().GetEnumerator();
            while (Next(look, steps)) yield return steps.Current;
        }
        // The runtime compiles a method at its first call, which would hold up the first aircraft.
        foreach (bool worked in MissionLoading.Compile(typeof(Starter).Assembly)) yield return worked;
    }

    private static bool Next(Look look, IEnumerator<bool> steps)
    {
        try
        {
            return steps.MoveNext();
        }
        catch (Exception problem)
        {
            look.Warn($"couldn't be prepared: {problem}");
            return false;
        }
    }
}
