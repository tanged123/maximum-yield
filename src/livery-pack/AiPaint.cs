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
    /// <summary>For one of the game's sides or a mod's standard paint, but its name doesn't say for which land.</summary>
    Plain,
    Woodland, Desert, Sea, Snow, Grey, Night,

    /// <summary>Nothing in its name says what it is. Often an ace's or a display team's.</summary>
    Unknown,

    /// <summary>Airshow, ace, airline, rescue and joke paints.</summary>
    Show,
}

/// <summary>Which liveries suit the computer's aircraft. Knows nothing of the game, so that it can be tested without it.</summary>
internal static class AiPaint
{
    /// <summary>The first rule that fits counts, so "Navy Grey" is for the sea and "Black Desert Camo" for the desert.</summary>
    private static readonly (Theme Theme, Regex Name)[] Rules =
    {
// Airshow teams, airlines, rescue, jokes and test aircraft.
        Rule(Theme.Show, "thunderbirds|blue angels|demo team|display team|patrouille|pride|pink|rescue|patrol|royal|link service|demonstrator|prototype|test|victory|half new|unpainted|factory teal|antiflash|anti-flash|parade|airline|passenger|c-31un"),
        // Ace paint: one pilot's or squadron's, and bright colours on a tail, a wing or an edge. "Charcoal Trim" is two greys.
        Rule(Theme.Show, @"archer|demon|red reaper|yellow|squadron|emblem|chevron|tail|(?<!charcoal )trim|red edge|gold|gold-tip|solar|amber|crimson|cobalt|ember|azur|azure|emerald|flame|tropical|metallic|glowing|tiger(?! stripe)|blue shark|white hawk|moonlight|green knight|wing commander|black spine"),
        // These sound military, but the paint is salmon pink, bright blue or bright green.
        Rule(Theme.Show, "desert mirage|desert foxhound|aegean sea blue|arctic sea blue|baltic maritime blue|taiga forest|swedish forest green"),
        Rule(Theme.Desert, "desert|dust|oblako|sand|arid|steppe|estepe|tan|mesa|sage"),
        Rule(Theme.Snow, "arctic|alpine|snow|winter|glacier"),
        Rule(Theme.Woodland, "woodland|forest|temperate|jungle|green|drab|olive|euro|southeast asia|sea camo|lizard|m90|low-level|tiger stripe"),
        Rule(Theme.Night, "night|midnight|black|charcoal|graphite|dark|shadow|nocturne"),
        Rule(Theme.Sea, "navy|naval|marines?|maritime|coastal|ocean|sea|sky|blue|palan|bdfn|bmdf"),
        Rule(Theme.Grey, "gr[ae]y|steel|ash|urban|air superiority|low-?vis|have glass|serdyukov"),
        Rule(Theme.Plain, "BDFN?|Boscali|PALA|Primevan?|standard|service|transport|tanker|carrier|gunship|awacs"),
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
        [Theme.Woodland] = woodland, [Theme.Desert] = desert, [Theme.Sea] = sea, [Theme.Snow] = snow, [Theme.Grey] = grey, [Theme.Night] = 1, [Theme.Plain] = 1, [Theme.Unknown] = 0, [Theme.Show] = 0,
    };

    internal static Theme ThemeOf(string name)
    {
        foreach ((Theme theme, Regex words) in Rules)
            if (words.IsMatch(name)) return theme;
        return Theme.Unknown;
    }

    /// <summary>Folders of our own liveries that have Boscali's name painted on, though their title doesn't say so.</summary>
    private static readonly HashSet<string> BoscaliFolders = new HashSet<string> { "MY_E9_Desert", "MY_E9_Sentry", "MY_P5_Coast", "MY_P5_Storm", "MY_YAL1_Night", "MY_YAL1_Storm" };

    /// <summary>Some liveries show whose they are in their title or paint, but the game offers them to both sides.</summary>
    /// <param name="folder">The livery's folder, or null if it isn't a file.</param>
    internal static bool OtherSide(string title, string folder, string side) =>
        (side == "Primeva" && (Boscali.IsMatch(title) || (folder != null && BoscaliFolders.Contains(folder)))) || (side == "Boscali" && Primeva.IsMatch(title));

    /// <summary>
    /// Picks one of an aircraft's liveries. Without any that suits the land, a military one for elsewhere comes next, and then one
    /// whose name says nothing. Never a show paint.
    /// </summary>
    /// <param name="roll">A random number from 0 up to 1.</param>
    /// <returns>Its place in the list, or -1 if there are only show paints.</returns>
    internal static int Pick(IReadOnlyList<Theme> themes, Land land, double roll)
    {
        int[] weights = themes.Select(theme => Weights[land][theme]).ToArray();
        if (weights.Sum() == 0) weights = themes.Select(theme => theme == Theme.Show || theme == Theme.Unknown ? 0 : 1).ToArray();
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
