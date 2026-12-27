using System.Collections.Generic;

namespace RadioDirector.Battlefield
{
    /// <summary>What Theater Command reports, in the RTS pack's words. Without the game, so that check/battle can try it.</summary>
    internal static class RtsWords
    {
        // The unit that got the order answers it.
        private static readonly Dictionary<string, string> answers = new Dictionary<string, string>
        {
            { "order.move", "order.move" }, { "order.patrol", "order.move" }, { "order.attack", "order.attack" }, { "order.shell", "order.attack" },
            { "order.capture", "order.capture" }, { "order.hold", "order.hold" }, { "order.guard", "order.hold" },
            { "order.retreat", "order.retreat" }, { "order.done", "order.done" }
        };

        // The operations room tells the commander. A purchase is announced when it arrives, not when it is paid.
        private static readonly Dictionary<string, string> reports = new Dictionary<string, string>
        {
            { "order.failed", "order.fail" }, { "build.started", "built.start" }, { "build.finished", "built.done" }, { "build.lost", "built.lost" },
            { "unit.ready", "bought" }, { "money.short", "nofunds" }, { "base.attacked", "base.attack" }
        };

        // The enemy commander comments on the battle as well.
        private static readonly Dictionary<string, string> taunts = new Dictionary<string, string>
        {
            { "turn.lose", "taunt.win" }, { "turn.win", "taunt.lose" }, { "super.theirs", "taunt.super" }, { "win", "taunt.end" }
        };

        internal const string Start = "taunt.start";

        /// <summary>The event the unit itself speaks about, or null.</summary>
        public static string Answer(string what) => answers.TryGetValue(what, out string name) ? name : null;

        /// <summary>The event the operations room speaks about, or null. Only research is reported from both sides.</summary>
        public static string Report(string what, bool ours)
        {
            if (what == "research.done") return ours ? "research.ours" : "research.theirs";
            return ours && reports.TryGetValue(what, out string name) ? name : null;
        }

        /// <summary>What the enemy commander says to one of the battle's events, or null.</summary>
        public static string Taunt(string name) => taunts.TryGetValue(name, out string taunt) ? taunt : null;
    }
}
