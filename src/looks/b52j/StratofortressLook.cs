using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Looks.B52j;

/// <summary>New paint, rounder shapes and weapons that fly nose first for the B-52J Stratofortress.</summary>
internal sealed class StratofortressLook : Look
{
    internal const string ModId = "com.ironman1213.b52systems", Before = "tanged123.b52looks";
    private const string Relief = "relief.bin", Gloss = "gloss.bin";

    /// <summary>The version of the mod whose weapons were looked at. Another one may have them right.</summary>
    internal static readonly Version WeaponsChecked = new Version(0, 9, 2);

    /// <summary>The mod's livery assets and the picture that replaces each.</summary>
    private static readonly Dictionary<string, string> Liveries = new Dictionary<string, string>
    {
        ["B52_USAF_livery"] = "std.bin", ["B52_USAF_clean_livery"] = "clean.bin", ["B52_Boscali_livery"] = "boscali.bin",
        ["B52_SIOP_livery"] = "siop.bin", ["B52_SEA_livery"] = "sea.bin", ["B52_Primeva_livery"] = "primeva.bin",
    };

    private readonly Switch looks = new Switch(Switch.Aircraft, "B-52J Stratofortress", "Six repainted liveries, and a rounder nose, hull and engines.",
        new Earlier(Before, "Looks", "New paint"), new Earlier(Before, "Looks", "New shapes"));
    private readonly Switch weapons = new Switch(Switch.Fixes, "B-52J weapons nose first", "Turns the mod's bombs and missiles, which it draws tail first.",
        new Earlier(Before, "Looks", "Weapons nose first"));

    internal override string Name => "B-52J";
    internal override string Folder => "b52j";
    internal override string Mod => ModId;
    internal override IReadOnlyList<Switch> Switches => new[] { looks, weapons };
    internal override IEnumerable<string> Files => Liveries.Values.Concat(new[] { Relief, Gloss, Shapes.File });

    internal override void Start(Harmony harmony, Assembly mod)
    {
        if (looks.On)
        {
            // The names of its two skin materials are B52_Skin and B52_B52_Skin.
            Shapes.Install(harmony, mod, this);
            new LiveryPaint(this, material => material.Contains("B52_Skin"), Liveries, Relief, Gloss).Install();
        }
        if (!weapons.On) return;
        Version version = VersionOf(mod);
        if (version == WeaponsChecked) Weapons.Install(harmony, this);
        else Say($"weapons are not turned: made for {WeaponsChecked}, and this is {version}");
    }

    /// <summary>The one that the mod gives BepInEx. That of its file can be another.</summary>
    private static Version VersionOf(Assembly mod) =>
        AccessTools.GetTypesFromAssembly(mod).Select(type => type.GetCustomAttribute<BepInEx.BepInPlugin>()).First(plugin => plugin?.GUID == ModId).Version;

    internal override IEnumerable<bool> Steps() => looks.On ? Shapes.Steps() : base.Steps();
}
