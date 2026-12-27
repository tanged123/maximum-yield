using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Looks.Poeing;

/// <summary>Rounder models and new paint for the E-9, P-5 and YAL-1 of Poeing Pack (checked with 1.0.5), whose code all three share.</summary>
internal sealed class PoeingLook : Look
{
    internal const string ModId = "nuclearoption.poeingpack", Before = "tanged123.poeinglooks";

    private readonly Plane[] planes = Plane.All();
    private readonly Switch loadouts = new Switch(Switch.Fixes, "E-9 without its radome", "Lets you take the E-9's radome and jammers off.");
    private bool swapped;

    internal override string Name => "Poeing Pack";
    internal override string Folder => "poeing";
    internal override string Mod => ModId;
    internal override IReadOnlyList<Switch> Switches => planes.Select(plane => plane.Switch).Append(loadouts).ToArray();

    internal override void Start(Harmony harmony, Assembly mod)
    {
        // Later versions of the mod may lack what one of the two needs, so they don't share their patches.
        if (loadouts.On) new Part(this, "choice of the E-9's radome").Do(() => Loadouts.Install(new Harmony(harmony.Id + ".loadouts"), mod));
        Plane[] chosen = planes.Where(plane => plane.Switch.On && Complete(plane)).ToArray();
        if (chosen.Length == 0) return;
        Swap.Install(harmony, mod, this, chosen);
        swapped = true;
        Say("has new looks for the " + string.Join(", ", chosen.Select(plane => plane.Name)));
    }

    /// <summary>A model and its paint only fit each other, so an aircraft changes completely or not at all.</summary>
    private bool Complete(Plane plane)
    {
        string[] missing = plane.Files.Where(file => !File.Exists(At(file))).ToArray();
        if (missing.Length > 0) Warn($"{plane.Name} keeps its own looks, because these files are missing: {string.Join(", ", missing)}");
        return missing.Length == 0;
    }

    internal override IEnumerable<bool> Steps() => swapped ? Swap.Steps() : base.Steps();
}
