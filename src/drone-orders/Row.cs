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

    /// <summary>"2 STRIKE  ATTACK T9K41  2+0  64%". Arms: rounds left per weapon, joined with "+", as the mod counts them.</summary>
    internal static Row Flying(int number, string kind, string doing, string target, string arms, float fuel)
    {
        bool empty = arms.Length > 0 && arms.Trim('0', '+').Length == 0;
        string rounds = arms.Length == 0 ? "" : empty ? "  EMPTY" : "  " + arms;
        return new Row($"{number} {kind}  {Doing(doing, target)}{rounds}  {fuel * 100f:0}%", empty || fuel < LowFuel);
    }

    internal static Row Rearming(int number, string kind, float seconds) =>
        new Row($"{number} {kind}  " + (seconds > 0f && !float.IsInfinity(seconds) ? $"REARMING {System.Math.Ceiling(seconds):0}S" : "ABOARD"));

    internal static Row Lost(int number, string kind) => new Row($"{number} {kind}  LOST", true);

    internal static Row Reloads(int left) => new Row($"RELOADS {left}", left == 0);

    /// <summary>What a drone does, in the words of the orders. The names are the mod's own (Flight.cs, enum Doing).</summary>
    internal static string Doing(string name, string target)
    {
        switch (name)
        {
            case "Attacking": return target.Length > 0 ? "ATTACK " + Cut(target.ToUpperInvariant()) : "ATTACK";
            case "Hunting":
            case "Patrolling": return "HUNT";
            case "Escorting": return "ESCORT";
            case "Holding": return "HOLD";
            case "Returning": return "RETURNING";
            case "Approach": return "ON APPROACH";
            case "Waiting": return "WAITING TO LAND";
            case "StandingBy": return "READY";
            case "Landing": return "LANDING AT BASE";
            default: return name.ToUpperInvariant();
        }
    }

    private const int LongestTarget = 16;

    private static string Cut(string name) => name.Length <= LongestTarget ? name : name.Substring(0, LongestTarget).TrimEnd();
}
