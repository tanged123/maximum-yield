namespace DroneOrders;

/// <summary>One line of the drone list. Warn: the pilot should look at it.</summary>
internal readonly struct Row
{
    internal readonly string Text;
    internal readonly bool Warn;

    internal Row(string text, bool warn = false)
    {
        Text = text;
        Warn = warn;
    }

    /// <summary>Below this much fuel a drone is short of it.</summary>
    private const float LowFuel = 0.25f;

    /// <summary>"2 Strike, attacking T9K41, 2+0, fuel 64%". Arms: rounds left per weapon, joined with "+", as the mod counts them.</summary>
    internal static Row Flying(int number, string kind, string doing, string target, string arms, float fuel)
    {
        bool empty = arms.Length > 0 && arms.Trim('0', '+').Length == 0;
        string rounds = arms.Length == 0 ? "" : empty ? ", empty" : ", " + arms;
        return new Row($"{number} {Named(kind)}, {Doing(doing, target)}{rounds}, fuel {fuel * 100f:0}%", empty || fuel < LowFuel);
    }

    internal static Row Rearming(int number, string kind, float seconds) =>
        new Row($"{number} {Named(kind)}, " + (seconds > 0f && !float.IsInfinity(seconds) ? $"rearming, {System.Math.Ceiling(seconds):0} s" : "aboard"));

    internal static Row Lost(int number, string kind) => new Row($"{number} {Named(kind)}, lost", true);

    internal static Row Reloads(int left) => new Row($"Reloads: {left}", left == 0);

    /// <summary>What a drone does, in the words of the orders. The names are the mod's own (Flight.cs, enum Doing).</summary>
    internal static string Doing(string name, string target)
    {
        switch (name)
        {
            case "Attacking": return target.Length > 0 ? "attacking " + Cut(target) : "attacking";
            case "Hunting":
            case "Patrolling": return "hunting";
            case "Escorting": return "escorting";
            case "Holding": return "holding";
            case "Returning": return "returning";
            case "Approach": return "on approach";
            case "Waiting": return "waiting to land";
            case "StandingBy": return "ready";
            case "Landing": return "landing at base";
            default: return name.ToLowerInvariant();
        }
    }

    /// <summary>The mod writes its short names in capitals: "STRIKE" becomes "Strike". Designations such as "FQ-102" stay.</summary>
    private static string Named(string kind) =>
        kind.Length < 2 || kind == "EWAR" || kind.IndexOfAny("0123456789".ToCharArray()) >= 0
            ? kind
            : kind.Substring(0, 1) + kind.Substring(1).ToLowerInvariant();

    private const int LongestTarget = 16;

    private static string Cut(string name) => name.Length <= LongestTarget ? name : name.Substring(0, LongestTarget).TrimEnd();
}
