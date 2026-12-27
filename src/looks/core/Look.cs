using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Looks;

/// <summary>
/// The new look of one aircraft, or of the things of one mod. A class that derives from it says what to change; when that happens,
/// and what happens after a problem, is the same for all (<see cref="Starter"/>).
/// </summary>
internal abstract class Look
{
    /// <summary>How its lines in the log begin.</summary>
    internal abstract string Name { get; }

    /// <summary>Its folder below data/.</summary>
    internal abstract string Folder { get; }

    /// <summary>The id of the plugin whose things it changes. Null: they come as files, so there is no code to look for.</summary>
    internal virtual string Mod => null;

    /// <summary>What the player can switch off. With all of them off, the look isn't started.</summary>
    internal abstract IReadOnlyList<Switch> Switches { get; }

    /// <summary>The files it can't do without. If one is missing, the mod's own look stays.</summary>
    internal virtual IEnumerable<string> Files => Enumerable.Empty<string>();

    /// <summary>Where its files are.</summary>
    internal string Data { get; set; }

    /// <summary>Prepares everything while the game starts. If it throws, its patches are taken back and the mod's own look stays.</summary>
    /// <param name="mod">The code of <see cref="Mod"/>, or null without one.</param>
    internal abstract void Start(Harmony harmony, Assembly mod);

    /// <summary>Blueprinter has loaded the mods and given them the game's own paint, but the game doesn't know them yet.</summary>
    internal virtual void ModsPainted() { }

    /// <summary>What would otherwise hold up the game later on, in small steps, while the first mission after all mods are in loads.
    /// Yields false when it has to wait for something.</summary>
    internal virtual IEnumerable<bool> Steps() => Enumerable.Empty<bool>();

    internal string At(string file) => Path.GetFullPath(Path.Combine(Data, file));

    internal void Say(string line) => Plugin.Log.LogInfo($"{Name} {line}");

    internal void Warn(string line) => Plugin.Log.LogWarning($"{Name} {line}");
}

/// <summary>
/// One of the things that a look changes. The game calls our code at moments when an error would break more than a look, so all of it
/// runs in here. After the first problem the part stops for good, and everything else goes on.
/// </summary>
internal sealed class Part
{
    private readonly Look look;
    private readonly string name;

    internal Part(Look look, string name)
    {
        this.look = look;
        this.name = name;
    }

    internal bool Stopped { get; private set; }

    internal void Do(Action work)
    {
        if (Stopped) return;
        try
        {
            work();
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    internal void Stop(Exception problem)
    {
        if (Stopped) return;
        Stopped = true;
        look.Warn($"{name} stopped, the mod's own stays: {problem}");
    }
}
