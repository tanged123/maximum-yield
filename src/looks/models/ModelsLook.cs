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
        ("gunmageddon", Wanted(Switch.Vehicles, "Gunmageddon", "Round barrels, posts and lamps for Gunmageddon's guns, and real wheels for those on trailers, and a finished concrete pad under the R-230.")),
        ("sl300", Wanted(Switch.Vehicles, "SL-300 laser", "Ladders, stairs, railings, walkways and service gear for the SL-300 laser, to show its size.")),
        ("mig29", Wanted(Switch.Weapons, "MiG-29 weapons", "New missiles, launch rails, drop tanks and decoy pod for the MiG-29.")),
        ("mig29smt", Wanted(Switch.Weapons, "MiG-29SMT weapons", "New R-77, Kh-29L, Kh-31P, KAB-500L, racks and decoy pods for the MiG-29SMT.")),
        ("b52j", Wanted(Switch.Weapons, "B-52J weapons", "New bombs and missiles for the B-52J.")),
        ("ships1509", Wanted(Switch.Vehicles, "Destrier turrets", "New gun turrets for the Destrier battleship and the coastal batteries with the same guns.")),
        ("aryx", Wanted(Switch.Vehicles, "MC-260 ground vehicles", "Round wheels, barrels and posts for the Serval and the other ground vehicles that come with the MC-260 Chimera.")),
        ("ibis", Wanted(Switch.Weapons, "Super Ibis guns", "A new nose turret and side gun for the AH-90 Super Ibis.")),
        ("multimissile", Wanted(Switch.Weapons, "Multi-Missile weapons", "A round R-27ER, and light models of the Brimstone, the CUDA and the BRU-57 rack for Multi-Missile.")),
    };

    /// <summary>These weapons don't come through Blueprinter, so they go in at another time (see LateWeapons).</summary>
    private readonly Switch superplanes = Wanted(Switch.Weapons, "Superplane weapons", "New paint for the Starfire, a round ADMM, and the Morgan's MPBM for the Adler.");
    private readonly Switch ships = Wanted(Switch.Weapons, "Eroge ship missiles", "New models for the HHQ-9C, HHQ-26, 48N6, 9M96E2 and Dark Eagle, and new paint for the Zircon.");

    private readonly List<(string name, Task<LooksFile> file)> waiting = new List<(string, Task<LooksFile>)>();

    private static Switch Wanted(string section, string name, string what) => new Switch(section, name, what, new Earlier(Before, "Models", name));

    internal override string Name => "Models";
    internal override string Folder => "models";
    internal override IReadOnlyList<Switch> Switches => mods.Select(mod => mod.wanted).Append(superplanes).Append(ships).ToArray();

    /// <summary>Reads and unpacks the files beside the game's own loading, so nobody waits for it.</summary>
    internal override void Start(Harmony harmony, Assembly mod)
    {
        foreach ((string file, Switch wanted) in mods.Where(one => one.wanted.On))
        {
            string path = At(file + ".looks");
            if (File.Exists(path)) waiting.Add((wanted.Name, Task.Run(() => LooksFile.Read(Reader.Open(path)))));
            else Warn($"of {wanted.Name} keep their old look, because {file}.looks is missing");
        }
        if (superplanes.On) new Part(this, "of " + superplanes.Name).Do(() => StartSuperplanes(harmony));
        if (ships.On && Plugin.CodeOf(LateWeapons.ErogeNavalId) != null) new Part(this, "of " + ships.Name).Do(() => DressLate(harmony, "naval.looks", ships.Name));
    }

    private void StartSuperplanes(Harmony harmony)
    {
        if (Plugin.CodeOf(Superplanes.WyvernId) != null || Plugin.CodeOf(Superplanes.NosferatuId) != null) DressLate(harmony, "macmillan.looks", superplanes.Name);
        if (Plugin.CodeOf(Superplanes.AdlerId) is Assembly adler && Plugin.CodeOf(Superplanes.MorganId) is Assembly morgan)
            Superplanes.ShareMissile(harmony, adler, morgan, Say, problem => Warn("of the Adler: its own MPBM stays: " + problem));
    }

    /// <summary>For weapons that a mod builds in code. The game fills its lists more than once, and a search through all objects takes time, so it ends with the first find.</summary>
    private void DressLate(Harmony harmony, string name, string what)
    {
        string path = At(name);
        Task<LooksFile> file = Task.Run(() => LooksFile.Read(Reader.Open(path)));
        var weapons = new Part(this, "of " + what);
        int tries = 3;
        LateWeapons.Follow(harmony, () => weapons.Do(() =>
        {
            if (tries > 0) tries = Dress(what, file) ? 0 : tries - 1;
            if (tries == 0) file = null;     // its pictures would stay in memory
        }));
    }

    internal override void ModsPainted()
    {
        foreach ((string name, Task<LooksFile> file) in waiting)
            new Part(this, "of " + name).Do(() => Dress(name, file));
        waiting.Clear();
    }

    /// <summary>False if none of the old models was there.</summary>
    private bool Dress(string name, Task<LooksFile> file)
    {
        (string line, int places, int unpainted) = Dresser.Dress(file.GetAwaiter().GetResult());
        Say("of " + line);
        if (unpainted > 0) Warn($"of {name}: {unpainted} more places keep their old look, because they have no paint yet");
        return places > 0;
    }
}
