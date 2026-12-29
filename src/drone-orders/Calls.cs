using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DroneOrders;

/// <summary>
/// What the drones would say on the radio, read from the mod's own reports. Radio Director speaks it in one voice for all
/// drones. The mod only reports to the pilot of the carrier, so nobody hears another player's or an enemy's drones.
/// </summary>
public static class Calls
{
    /// <summary>The number that stands for several drones at once.</summary>
    public const int Several = 0;

    /// <summary>Set by whoever speaks: what the drone reports, one of the names below, and its number or <see cref="Several"/>.</summary>
    public static Action<string, int> Heard;

    // The first that fits a line counts, so the more exact ones come first.
    private static readonly (string Name, Regex Text)[] Reports =
    {
        ("lost", new Regex(@"^Hammerhead \d+ \([^)]*\) lost")),
        ("last", new Regex(@"^Hammerhead \d+ rearmed and ready .*that was the last reload$")),
        ("ready", new Regex(@"^Hammerhead \d+ rearmed and ready ")),
        ("aboard", new Regex(@"^Hammerhead \d+ (recovered|back in its pod)")),
        ("away", new Regex(@"^Hammerhead \d+ (launched|goes out again) ")),
        ("fuel", new Regex(@"^Hammerhead \d+ is out of fuel")),
        ("empty.target", new Regex(@"^Hammerhead \d+: out of weapons, target still there$")),
        ("empty", new Regex(@"^Hammerhead \d+: out of weapons")),
        ("unable", new Regex(@"^Hammerhead [\d, ]+: (nothing against that target|target not found|link jammed)")),
        ("missile", new Regex(@"^Hammerhead \d+: .* shot down$")),
        ("returning", new Regex(@"^Hammerheads? [\d, ]+ returning$")),
        ("attack", new Regex(@"^(Hammerhead \d+|\d+ Hammerheads): attack ")),
        ("escort", new Regex(@"^(Hammerhead \d+|\d+ Hammerheads): escort me")),
        ("hold", new Regex(@"^(Hammerhead \d+|\d+ Hammerheads): hold ")),
        ("hunt", new Regex(@"^(Hammerhead \d+|\d+ Hammerheads): hunt"))
    };

    private static readonly Regex One = new Regex(@"^Hammerhead (\d+)(?![\d, ]*,)");

    /// <summary>The calls in a report of the mod, which can have several lines.</summary>
    internal static IEnumerable<(string What, int Number)> In(string report)
    {
        foreach (string line in report.Split('\n'))
            foreach ((string name, Regex text) in Reports)
            {
                if (!text.IsMatch(line)) continue;
                Match one = One.Match(line);
                yield return (name, one.Success ? int.Parse(one.Groups[1].Value) : Several);
                break;
            }
    }

    internal static void Tell(string report)
    {
        if (Heard == null) return;
        foreach ((string what, int number) in In(report)) Heard(what, number);
    }
}
