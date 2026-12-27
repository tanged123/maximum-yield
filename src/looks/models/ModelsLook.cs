using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;

namespace Looks.Models;

/// <summary>
/// Finer shapes and paint for the weakest models of several mods that Blueprinter loads.
///
/// Blueprinter loads the mods, then hands them the game's own materials and shaders, and then enters them in the game's lists.
/// Our paint is a copy of what a model wears, so it can only be made after the second step. Until then ships have no material at
/// all, and weapons in the game's aircraft skin have one without its shader.
/// </summary>
internal sealed class ModelsLook : Look
{
    internal const string Before = "tanged123.modellooks";

    /// <summary>Each mod: the name of its file, and its switch.</summary>
    private readonly (string file, Switch wanted)[] mods =
    {
        ("gunmageddon", Wanted(Switch.Vehicles, "Gunmageddon", "Round barrels, posts and lamps for Gunmageddon's guns, and real wheels for those on trailers.")),
        ("mig29", Wanted(Switch.Weapons, "MiG-29 weapons", "New missiles, launch rails, drop tanks and decoy pod for the MiG-29.")),
        ("mig29smt", Wanted(Switch.Weapons, "MiG-29SMT weapons", "New R-77, Kh-29L, Kh-31P, KAB-500L, racks and decoy pods for the MiG-29SMT.")),
        ("b52j", Wanted(Switch.Weapons, "B-52J weapons", "New bombs and missiles for the B-52J.")),
        ("ships1509", Wanted(Switch.Vehicles, "Destrier turrets", "New gun turrets for the Destrier battleship and the coastal batteries with the same guns.")),
        ("aryx", Wanted(Switch.Vehicles, "MC-260 ground vehicles", "Round wheels, barrels and posts for the Serval and the other ground vehicles that come with the MC-260 Chimera.")),
    };

    private readonly List<(string name, Task<LooksFile> file)> waiting = new List<(string, Task<LooksFile>)>();

    private static Switch Wanted(string section, string name, string what) => new Switch(section, name, what, new Earlier(Before, "Models", name));

    internal override string Name => "Models";
    internal override string Folder => "models";
    internal override IReadOnlyList<Switch> Switches => Array.ConvertAll(mods, mod => mod.wanted);

    /// <summary>Reads and unpacks the files beside the game's own loading, so nobody waits for it.</summary>
    internal override void Start(Harmony harmony, Assembly mod)
    {
        foreach ((string file, Switch wanted) in mods.Where(one => one.wanted.On))
        {
            string path = At(file + ".looks");
            if (File.Exists(path)) waiting.Add((wanted.Name, Task.Run(() => LooksFile.Read(Reader.Open(path)))));
            else Warn($"of {wanted.Name} keep their old look, because {file}.looks is missing");
        }
    }

    internal override void ModsPainted()
    {
        foreach ((string name, Task<LooksFile> file) in waiting)
            new Part(this, "of " + name).Do(() =>
            {
                (string line, int unpainted) = Dresser.Dress(file.GetAwaiter().GetResult());
                Say("of " + line);
                if (unpainted > 0) Warn($"of {name}: {unpainted} more places keep their old look, because they have no paint yet");
            });
        waiting.Clear();
    }
}
