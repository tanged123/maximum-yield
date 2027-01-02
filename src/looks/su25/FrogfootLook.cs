using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Looks.Su25;

/// <summary>
/// A new skin, a rounder hull, a landing gear that folds properly, an aircraft that breaks apart where it is hit and a whole cockpit, for the Su-25 Frogfoot
/// and the Su-39 that our plugin Plane Variants makes from it, which also gets the shapes that set it apart (<see cref="Hunter"/>).
/// Each of them gets them when the game sets it up, in the hangar, the encyclopedia and in flight alike.
/// </summary>
internal sealed class FrogfootLook : Look
{
    internal const string ModId = "vladzgrid.su25.flightfix", Before = "tanged123.su25fixes";
    private const string Key = "Su25_Frogfoot";

    private static FrogfootLook look;

    private readonly HashSet<string> said = new HashSet<string>();
    private readonly Part shapes, gear, breakup, hunter, skin, cabin;

    internal FrogfootLook()
    {
        shapes = new Part(this, "shapes");
        gear = new Part(this, "landing gear");
        breakup = new Part(this, "breakup");
        hunter = new Part(this, "Su-39's shapes");
        skin = new Part(this, "skin");
        cabin = new Part(this, "cockpit");
    }

    internal override string Name => "Su-25";
    internal override string Folder => "su25";
    internal override IEnumerable<string> Files => Shapes.Files.Concat(GearView.Files).Concat(Breakup.Files).Concat(Hunter.Files).Concat(Skin.Files).Concat(Cabin.Files);

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "Su-25 Frogfoot", "A skin with panels, rivets and wear on which liveries and damage show, a rounder hull that breaks apart where it is hit, landing gear that folds smoothly into its bays, and a cockpit with floor, walls and full consoles.",
            new Earlier(Before, "Looks", "New skin"), new Earlier(Before, "Looks", "New shapes"), new Earlier(Before, "Looks", "New landing gear")),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        // After the mod's own plugin, which looks for its parts at the same moment.
        HarmonyMethod awake = Find.Own(typeof(FrogfootLook), nameof(AfterAwake));
        awake.priority = Priority.Last;
        harmony.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: awake);
        Skin.Install(harmony, this, skin);
        Shapes.Install(this);
        GearView.Install(this);
        Breakup.Install(this);
        Hunter.Install(this);
        Cabin.Install(this, cabin);
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : All();

    private static IEnumerable<bool> All()
    {
        Skin.Fetch();
        foreach (bool worked in Shapes.Steps()) yield return worked;
        Breakup.Torn();
        yield return true;
        foreach (bool worked in GearView.Steps()) yield return worked;
        if (Find.Aircraft(Hunter.Key) != null) foreach (bool worked in Hunter.Steps()) yield return worked;
        foreach (bool worked in Cabin.Steps()) yield return worked;
        Cabin.Fetch();
    }

    private static void AfterAwake(Aircraft __instance)
    {
        if (__instance.definition == null || __instance.definition.jsonKey != Key && !Hunter.Is(__instance)) return;
        look.Change(look.shapes, "shapes", () => Shapes.Change(__instance));
        look.Change(look.gear, "landing gear", () => GearView.Attach(__instance));
        look.Change(look.breakup, "breakup", () => Breakup.Attach(__instance));
        // Before the skin, which then also dresses these.
        if (Hunter.Is(__instance)) look.Change(look.hunter, "Su-39's shapes", () => Hunter.Attach(__instance));
        look.Change(look.skin, "skin", () => Skin.Connect(__instance));
        look.Change(look.cabin, "cockpit", () => Cabin.Attach(__instance));
    }

    /// <summary>Says what was done, once if it is the same for every aircraft.</summary>
    private void Change(Part part, string what, Func<string> work) => part.Do(() =>
    {
        string line = $"{what}: {work()}";
        if (said.Add(line)) Say(line);
    });
}
