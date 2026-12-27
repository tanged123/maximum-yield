using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;

namespace Looks;

/// <summary>One line in the settings: on or off.</summary>
internal sealed class Switch
{
    internal const string Aircraft = "Aircraft", Weapons = "Weapons", Vehicles = "Ships and vehicles", Fixes = "Fixes";

    private readonly string section, what;

    /// <param name="what">What it does, as a sentence for the settings file.</param>
    /// <param name="before">The switches of our earlier plugins that did the same.</param>
    internal Switch(string section, string name, string what, params Earlier[] before)
    {
        this.section = section;
        Name = name;
        this.what = what;
        Before = before;
    }

    internal string Name { get; }

    internal IReadOnlyList<Earlier> Before { get; }

    internal bool On { get; private set; }

    /// <summary>
    /// Reads all switches. At the first start there is no settings file yet: then what somebody had switched off in one of the
    /// earlier plugins stays off. Their files are only read, so that going back to those plugins loses nothing.
    /// </summary>
    internal static void Read(ConfigFile settings, IEnumerable<Switch> switches)
    {
        bool first = !File.Exists(settings.ConfigFilePath);
        string folder = Path.GetDirectoryName(settings.ConfigFilePath);
        foreach (Switch one in switches)
        {
            ConfigEntry<bool> entry = settings.Bind(one.section, one.Name, true, one.what + " Off: the mod's own. Takes effect at the next start.");
            if (first && one.Before.Any(earlier => earlier.IsOff(folder))) entry.Value = false;
            one.On = entry.Value;
        }
    }
}

/// <summary>A switch of one of the plugins that this one replaces.</summary>
internal sealed class Earlier
{
    private readonly string section, name;

    /// <param name="plugin">The plugin's id, which is also the name of its settings file.</param>
    internal Earlier(string plugin, string section, string name)
    {
        Plugin = plugin;
        this.section = section;
        this.name = name;
    }

    internal string Plugin { get; }

    internal bool IsOff(string folder)
    {
        string file = Path.Combine(folder, Plugin + ".cfg");
        return File.Exists(file) && !new ConfigFile(file, false) { SaveOnConfigSet = false }.Bind(section, name, true).Value;
    }
}
