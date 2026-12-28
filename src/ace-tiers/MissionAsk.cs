using System;

namespace AceTiers
{
    internal enum MissionAskKind
    {
        /// <summary>Bring this squadron against the objective's side. Done when the fight is over, however it ends.</summary>
        Enemy,
        /// <summary>Bring this squadron to help against the one that is up. Done as soon as it is on its way.</summary>
        Ally,
        /// <summary>Done when this pilot is shot down.</summary>
        PilotDown,
        /// <summary>Done when so few of this squadron are left, counting only those that were shot down.</summary>
        Left
    }

    /// <summary>What a mission asks of the ace squadrons, read from the name of one of its objectives. See README.md, "For missions".</summary>
    internal sealed class MissionAsk
    {
        private static readonly (string Start, MissionAskKind Kind)[] kinds =
        {
            ("Aces: ", MissionAskKind.Enemy), ("Allied aces: ", MissionAskKind.Ally), ("Ace down: ", MissionAskKind.PilotDown), ("Aces left: ", MissionAskKind.Left)
        };

        internal readonly MissionAskKind Kind;
        /// <summary>The squadron, or the pilot's callsign for <see cref="MissionAskKind.PilotDown"/>.</summary>
        internal readonly string Who;
        internal readonly int Left;

        private MissionAsk(MissionAskKind kind, string who, int left)
        {
            Kind = kind;
            Who = who;
            Left = left;
        }

        /// <returns>Null for an ordinary objective.</returns>
        internal static MissionAsk Read(string objective)
        {
            foreach ((string start, MissionAskKind kind) in kinds)
            {
                if (objective == null || !objective.StartsWith(start, StringComparison.Ordinal)) continue;
                string who = objective.Substring(start.Length).Trim();
                if (who.Length == 0) return null;
                if (kind != MissionAskKind.Left) return new MissionAsk(kind, who, 0);
                int space = who.LastIndexOf(' ');
                return space > 0 && int.TryParse(who.Substring(space + 1), out int left) && left >= 0
                    ? new MissionAsk(kind, who.Substring(0, space).Trim(), left) : null;
            }
            return null;
        }
    }
}
