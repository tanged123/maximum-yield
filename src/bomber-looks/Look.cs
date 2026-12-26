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

    /// <summary>The mod's livery assets, and the picture that replaces each.</summary>
    internal Dictionary<string, string> Liveries;

    internal string Relief => Files + "_relief.bin";
    internal string Gloss => Files + "_gloss.bin";
    internal string Shapes => Files + "_shapes.bin";

    internal static readonly Look Centurion = new Look
    {
        Key = "baanish_centurion", Files = "centurion", Skin = "Centurion_skin",
        Liveries = Named("centurion_", "centurion_"),
    };

    internal static readonly Look Praetor = new Look
    {
        Key = "baanish_praetor", Files = "praetor", Skin = "Praetor_skin",
        Liveries = Named("Praetor_", "praetor_"),
    };

    internal static readonly Look[] All = { Centurion, Praetor };

    /// <summary>Both aircraft have the same four liveries.</summary>
    private static Dictionary<string, string> Named(string asset, string file) => new Dictionary<string, string>
    {
        [asset + "bdf_matte_gray"] = file + "gray.bin", [asset + "bdf_forest_green"] = file + "green.bin",
        [asset + "pala_matte_black"] = file + "black.bin", [asset + "pala_desert_camo"] = file + "desert.bin",
    };

    internal static Look Wearing(string livery) => All.FirstOrDefault(look => look.Liveries.ContainsKey(livery));

    internal static Look Of(Aircraft aircraft)
    {
        string key = aircraft == null || aircraft.definition == null ? null : aircraft.definition.jsonKey;
        return All.FirstOrDefault(look => string.Equals(look.Key, key, StringComparison.Ordinal));
    }
}
