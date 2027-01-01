using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LiveryPack;

/// <summary>What the land around an airbase looks like.</summary>
internal enum Land { Woodland, Desert, Islands, Sea, Highlands, Snow }

/// <summary>What a livery is made for.</summary>
internal enum Theme
{
    /// <summary>Nothing in its name says. Usually a mod's own standard paint.</summary>
    Plain,
    Woodland, Desert, Sea, Snow, Grey, Night,

    /// <summary>Airshow, airline, rescue and joke paints.</summary>
    Show,
}

/// <summary>Which liveries suit the computer's aircraft. Knows nothing of the game, so that it can be tested without it.</summary>
internal static class AiPaint
{
    /// <summary>The first rule that fits counts, so "Navy Grey" is for the sea and "Black Desert Camo" for the desert.</summary>
    private static readonly (Theme Theme, Regex Name)[] Rules =
    {
        Rule(Theme.Show, "pride|pink|rescue|patrol|royal|link service|demonstrator|prototype|victory|half new|unpainted|demon|red reaper|yellow flight|red edge|factory teal|antiflash|parade|airline|archer"),
        Rule(Theme.Desert, "desert|sand|arid|steppe|estepe|tan|mesa|sage"),
        Rule(Theme.Snow, "arctic|alpine|snow|winter|glacier"),
        Rule(Theme.Woodland, "woodland|forest|temperate|jungle|green|drab|olive|euro|southeast asia|low-level|tiger stripe"),
        Rule(Theme.Night, "night|midnight|black|charcoal|graphite|dark|shadow|nocturne"),
        Rule(Theme.Sea, "navy|naval|marines?|maritime|coastal|ocean|sea|sky|blue|palan|bdfn|bmdf"),
        Rule(Theme.Grey, "gr[ae]y|steel|ash|urban|air superiority|low-?vis|have glass|serdyukov"),
    };

    private static readonly Regex Boscali = new Regex(@"\b(BDFN?|BMDF|Boscali)\b"), Primeva = new Regex(@"\b(PALAN?|PALAAF|Primevan?)\b");

    /// <summary>How likely each theme is over each land. Zero is never, unless the aircraft has nothing better.</summary>
    private static readonly Dictionary<Land, Dictionary<Theme, int>> Weights = new Dictionary<Land, Dictionary<Theme, int>>
    {
        [Land.Woodland] = Weigh(woodland: 12, grey: 4),
        [Land.Desert] = Weigh(desert: 12, grey: 3),
        [Land.Islands] = Weigh(woodland: 6, sea: 8, grey: 3),
        [Land.Sea] = Weigh(sea: 12, grey: 5),
        [Land.Highlands] = Weigh(desert: 10, grey: 4, snow: 4, woodland: 2),
        [Land.Snow] = Weigh(snow: 12, grey: 5),
    };

    private static (Theme, Regex) Rule(Theme theme, string words) => (theme, new Regex($@"\b({words})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));

    private static Dictionary<Theme, int> Weigh(int woodland = 0, int desert = 0, int sea = 0, int snow = 0, int grey = 0) => new Dictionary<Theme, int>
    {
        [Theme.Woodland] = woodland, [Theme.Desert] = desert, [Theme.Sea] = sea, [Theme.Snow] = snow, [Theme.Grey] = grey, [Theme.Night] = 1, [Theme.Plain] = 1, [Theme.Show] = 0,
    };

    internal static Theme ThemeOf(string name)
    {
        foreach ((Theme theme, Regex words) in Rules)
            if (words.IsMatch(name)) return theme;
        return Theme.Plain;
    }

    /// <summary>Folders of our own liveries that have Boscali's name painted on, though their title doesn't say so.</summary>
    private static readonly HashSet<string> BoscaliFolders = new HashSet<string> { "MY_E9_Desert", "MY_E9_Sentry", "MY_P5_Coast", "MY_P5_Storm", "MY_YAL1_Night", "MY_YAL1_Storm" };

    /// <summary>Some liveries show whose they are in their title or paint, but the game offers them to both sides.</summary>
    /// <param name="folder">The livery's folder, or null if it isn't a file.</param>
    internal static bool OtherSide(string title, string folder, string side) =>
        (side == "Primeva" && (Boscali.IsMatch(title) || (folder != null && BoscaliFolders.Contains(folder)))) || (side == "Boscali" && Primeva.IsMatch(title));

    /// <summary>
    /// Picks one of an aircraft's liveries. Without any that suits the land, a military one for elsewhere is still better than a
    /// show paint.
    /// </summary>
    /// <param name="roll">A random number from 0 up to 1.</param>
    /// <returns>Its place in the list, or -1 if there are only show paints.</returns>
    internal static int Pick(IReadOnlyList<Theme> themes, Land land, double roll)
    {
        int[] weights = themes.Select(theme => Weights[land][theme]).ToArray();
        if (weights.Sum() == 0) weights = themes.Select(theme => theme == Theme.Show ? 0 : 1).ToArray();
        double left = roll * weights.Sum();
        for (int i = 0; i < weights.Length; i++)
        {
            left -= weights[i];
            if (left < 0) return i;
        }
        return -1;
    }

    /// <summary>
    /// Terrain_naval and Terrain_inland1 are how missions name Ignus and Inverno. On Ignus the ground colours are blank at sea, and on
    /// Inverno they leave out the grey rock and the snow. Other maps go by their colours.
    /// </summary>
    internal static Land? LandOf(string map) => map == "Terrain_naval" ? Land.Islands : map == "Terrain_inland1" ? Land.Highlands : (Land?)null;

    /// <summary>Heartland's green north has as much red as green or less, its desert in the south-east a fifth more.</summary>
    internal static Land LandOf(float red, float green, float blue) =>
        Math.Min(red, Math.Min(green, blue)) > 0.7f ? Land.Snow : red > green * 1.13f ? Land.Desert : Land.Woodland;

    /// <summary>ai-liveries.txt: a Workshop number or a folder name, its theme, then anything. Lines that start with # are notes.</summary>
    internal static Dictionary<string, Theme> Read(string list)
    {
        var found = new Dictionary<string, Theme>();
        foreach (string line in list.Split('\n'))
        {
            string[] words = line.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 1 && words[0][0] != '#') found.Add(words[0], (Theme)Enum.Parse(typeof(Theme), words[1], true));
        }
        return found;
    }
}
