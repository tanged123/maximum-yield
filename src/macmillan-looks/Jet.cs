namespace MacmillanLooks;

/// <summary>One aircraft: how its mod names the things that we follow, and our files for it.</summary>
internal sealed class Jet
{
    /// <summary>The aircraft's name, which is also its switch in the settings.</summary>
    internal string Name;

    /// <summary>The mod's id.</summary>
    internal string Mod;

    /// <summary>The mod's classes that read the model and mix the liveries.</summary>
    internal string Model, Paint;

    /// <summary>How our files for it begin.</summary>
    internal string Files;

    /// <summary>The mod's liveries in its own order: how the name of each one's material begins, and our picture.</summary>
    internal (string material, string picture)[] Liveries;

    internal string Shapes => Files + "_shapes.bin";
    internal string Relief => Files + "_relief.bin";
    internal string Gloss => Files + "_gloss.bin";

    internal static readonly Jet Adler = new Jet
    {
        Name = "ADA-01B Adler",
        Mod = "local.ada01b.adler",
        Model = "ADA01B.ADA01BModel",
        Paint = "ADA01B.ADA01BLiveries",
        Files = "adler",
        Liveries = new[]
        {
            ("ADA01B Airframe", "adler_gunmetal.bin"),
            ("ADA01B ACI Livery Arctic_Splinter ", "adler_arctic.bin"),
            ("ADA01B ACI Livery Woodland_Desert ", "adler_woodland.bin"),
            ("ADA01B ACI Livery Vanquish_ZOE ", "adler_vanquish.bin"),
        },
    };

    internal static readonly Jet[] All = { Adler };
}
