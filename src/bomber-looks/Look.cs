using System;
using System.Collections.Generic;
using System.Linq;

namespace BomberLooks;

/// <summary>What the plugin knows about one aircraft: its names in the mod and our files for it.</summary>
internal sealed class Look
{
    /// <summary>The aircraft's key in the game's encyclopedia.</summary>
    internal string Key;

    /// <summary>The start of our file names, as in <c>centurion_green.bin</c>.</summary>
    internal string Files;

    /// <summary>The material that wears the livery.</summary>
    internal string Skin;

    /// <summary>
    /// Livery assets, and the picture that replaces each. Besides the mod's own there are two from Livery Pack. Their assets hold only
    /// a small copy of the picture, for when this plugin is off.
    /// </summary>
    internal Dictionary<string, string> Liveries;

    internal string Relief => Files + "_relief.bin";
    internal string Gloss => Files + "_gloss.bin";

    /// <summary>The file with our fittings, or null for an aircraft that only gets new paint.</summary>
    internal string Shapes;

    /// <summary>Off leaves the aircraft as its mod made it.</summary>
    internal bool On = true;

    internal static readonly Look Centurion = new Look
    {
        Key = "baanish_centurion", Files = "centurion", Shapes = "centurion_shapes.bin", Skin = "Centurion_skin",
        Liveries = Named("centurion_", "MY_Centurion_", "centurion_"),
    };

    internal static readonly Look Praetor = new Look
    {
        Key = "baanish_praetor", Files = "praetor", Shapes = "praetor_shapes.bin", Skin = "Praetor_skin",
        Liveries = Named("Praetor_", "MY_Praetor_", "praetor_"),
    };

    internal static readonly Look Trident = new Look
    {
        Key = "PB22Trident", Files = "trident", Skin = "PB22_skin",
        Liveries = new[] { "grey", "maritime", "lowlevel" }.SelectMany(paint => new[] { "", "_bdf", "_pala" }, (paint, owner) => paint + owner)
            .ToDictionary(name => "PB22_livery_" + name, name => "trident_" + name + ".bin"),
    };

    internal static readonly Look[] All = { Centurion, Praetor, Trident };

    internal static IEnumerable<Look> WithShapes => All.Where(look => look.On && look.Shapes != null);

    /// <summary>The Centurion and the Praetor have the same liveries.</summary>
    private static Dictionary<string, string> Named(string asset, string pack, string file) => new Dictionary<string, string>
    {
        [asset + "bdf_matte_gray"] = file + "gray.bin", [asset + "bdf_forest_green"] = file + "green.bin",
        [asset + "pala_matte_black"] = file + "black.bin", [asset + "pala_desert_camo"] = file + "desert.bin",
        [pack + "Sea"] = file + "navy.bin", [pack + "Arctic"] = file + "arctic.bin",
    };

    internal static Look Wearing(string livery) => All.FirstOrDefault(look => look.On && look.Liveries.ContainsKey(livery));

    internal static Look Of(Aircraft aircraft)
    {
        string key = aircraft == null || aircraft.definition == null ? null : aircraft.definition.jsonKey;
        return All.FirstOrDefault(look => string.Equals(look.Key, key, StringComparison.Ordinal));
    }
}
