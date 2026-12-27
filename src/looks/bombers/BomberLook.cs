using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Looks.Bombers;

/// <summary>New liveries for a big bomber that comes as a file for the game's own bombers' code, and finer fittings for two of them.</summary>
internal sealed class BomberLook : Look
{
    internal const string Before = "tanged123.bomberlooks";

    /// <summary>The settings of the earlier plugin that held for all of its aircraft.</summary>
    internal static readonly Earlier AllPaint = new Earlier(Before, "Looks", "New paint"), AllShapes = new Earlier(Before, "Looks", "New shapes");

    /// <summary>The aircraft's key in the game's encyclopedia, and the material that wears the livery.</summary>
    private readonly string key, skin;

    /// <summary>
    /// Livery assets, and the picture that replaces each. Besides the mods' own there are two from Livery Pack. Their assets hold only
    /// a small copy of the picture, for when this look is off.
    /// </summary>
    private readonly Dictionary<string, string> liveries;

    /// <summary>The aircraft whose parts and paint this one borrows, by its folder. Null for the others.</summary>
    private readonly string lender;

    private readonly bool hasFittings;

    private BomberLook(string name, string folder, string key, string skin, Dictionary<string, string> liveries, Switch wanted, bool hasFittings, string lender = null)
    {
        Name = name;
        Folder = folder;
        this.key = key;
        this.skin = skin;
        this.liveries = liveries;
        this.hasFittings = hasFittings;
        this.lender = lender;
        Switches = new[] { wanted };
    }

    internal static BomberLook Centurion() => new BomberLook("Centurion", "centurion", "baanish_centurion", "Centurion_skin", Named("centurion_", "MY_Centurion_", "centurion_"),
        new Switch(Switch.Aircraft, "MRB-100 Centurion", "Repainted liveries, sensors, aerials, flare dispensers and engine edges.", AllPaint, AllShapes), hasFittings: true);

    internal static BomberLook Praetor() => new BomberLook("Praetor", "praetor", "baanish_praetor", "Praetor_skin", Named("Praetor_", "MY_Praetor_", "praetor_"),
        new Switch(Switch.Aircraft, "SB-150 Praetor", "Repainted liveries, sensors, aerials, flare dispensers and wing vanes.", AllPaint, AllShapes), hasFittings: true, lender: "centurion");

    internal static BomberLook Trident() => new BomberLook("PB-22", "trident", "PB22Trident", "PB22_skin",
        new[] { "grey", "maritime", "lowlevel" }.SelectMany(paint => new[] { "", "_bdf", "_pala" }, (paint, owner) => paint + owner)
            .ToDictionary(name => "PB22_livery_" + name, name => "trident_" + name + ".bin"),
        new Switch(Switch.Aircraft, "PB-22 Trident", "Sharper paint.", AllPaint, new Earlier(Before, "Looks", "PB-22 Trident")), hasFittings: false);

    /// <summary>The Centurion and the Praetor have the same liveries.</summary>
    private static Dictionary<string, string> Named(string asset, string pack, string file) => new Dictionary<string, string>
    {
        [asset + "bdf_matte_gray"] = file + "gray.bin", [asset + "bdf_forest_green"] = file + "green.bin",
        [asset + "pala_matte_black"] = file + "black.bin", [asset + "pala_desert_camo"] = file + "desert.bin",
        [pack + "Sea"] = file + "navy.bin", [pack + "Arctic"] = file + "arctic.bin",
    };

    internal override string Name { get; }
    internal override string Folder { get; }
    internal override IReadOnlyList<Switch> Switches { get; }

    private string Relief => Folder + "_relief.bin";
    private string Gloss => Folder + "_gloss.bin";
    private string Shapes => Folder + "_shapes.bin";

    internal override IEnumerable<string> Files
    {
        get
        {
            foreach (string picture in liveries.Values.Append(Relief).Append(Gloss)) yield return picture;
            if (hasFittings) yield return Shapes;
            if (lender != null) foreach (string picture in liveries.Values) yield return Lent(picture);
        }
    }

    /// <summary>The lender's picture that goes with one of ours, seen from our folder.</summary>
    private string Lent(string picture) => $"../{lender}/{picture.Replace(Folder, lender)}";

    internal override void Start(Harmony harmony, Assembly mod)
    {
        if (hasFittings) Fittings.Install(this, key, Shapes, lender == null ? null : (Action<UnityEngine.Transform>)Borrowed.NoseLeg);
        LiveryPaint paint = lender == null
            ? new LiveryPaint(this, IsSkin, liveries, Relief, Gloss)
            : new Borrowed(this, IsSkin, liveries, Relief, Gloss, livery => At(Lent(liveries[livery])));
        paint.Install();
    }

    private bool IsSkin(string material) => material.StartsWith(skin, StringComparison.Ordinal);

    internal override IEnumerable<bool> Steps() => hasFittings ? Fittings.Steps(key) : base.Steps();
}
