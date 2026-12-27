namespace MacmillanLooks;

/// <summary>One aircraft: how its mod names the things that we follow, and our files for it.</summary>
internal sealed class Jet
{
    /// <summary>The aircraft's name, which is also its switch in the settings.</summary>
    internal string Name;

    /// <summary>The mod's id.</summary>
    internal string Mod;

    /// <summary>The mod's class that reads the model. None: the aircraft keeps the mod's shapes.</summary>
    internal string Model;

    /// <summary>The mod's class that mixes the liveries.</summary>
    internal string Paint;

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

    internal static readonly Jet Scarface = new Jet
    {
        Name = "XFA-27 Scarface",
        Mod = "local.xfa27.scarface",
        Paint = "XFA27.XFA27Liveries",
        Files = "scarface",
        Liveries = new[]
        {
            ("XFA27 Airframe", "scarface_osea.bin"),
            ("XFA27 Livery 01 ", "scarface_erusea.bin"),
            ("XFA27 Livery 02 ", "scarface_prototype.bin"),
            ("XFA27 Livery 03 ", "scarface_mage.bin"),
            ("XFA27 Livery 04 ", "scarface_spare.bin"),
            ("XFA27 Livery 05 ", "scarface_strider.bin"),
            ("XFA27 Livery 06 ", "scarface_scarface.bin"),
            ("XFA27 Livery 07 ", "scarface_osea.bin"),          // the first one, which the mod makes glow green
            ("XFA27 Livery 08 ", "scarface_wardog.bin"),
            ("XFA27 Livery 09 ", "scarface_razgriz.bin"),
        },
    };

    internal static readonly Jet[] All = { Adler, Scarface };
}
