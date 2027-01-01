using System;
using System.Collections.Generic;

namespace RadioDirector.Battlefield
{
    /// <summary>What a squad looks like at one moment.</summary>
    internal struct SquadLook
    {
        /// <summary>It stands on its own feet: not on board, under a parachute or on a rope.</summary>
        public bool OnFoot;

        public bool UnderFire;
        public int Alive;
    }

    /// <summary>
    /// Decides when one squad of soldiers has something to report. Without the game, so that check/battle can try it.
    /// </summary>
    internal sealed class SquadTalk
    {
        private const float SettleSeconds = 4f;  // on the ground this long before it counts as landed
        private const float QuietSeconds = 20f;  // without a shot this long before the fight counts as over

        private SquadLook last;
        private int strength;
        private float footSince, shotAt;
        private bool seen, travelled, fighting, few;

        /// <summary>The event this look brings, or null. Call it about once a second.</summary>
        public string Look(SquadLook now, float time)
        {
            if (!seen)
            {
                seen = true;
                last = now;
                strength = now.Alive;
                footSince = time;
                travelled = !now.OnFoot;
                return null;
            }
            SquadLook before = last;
            last = now;
            strength = Math.Max(strength, now.Alive);
            if (now.Alive <= 0) return null;
            if (!now.OnFoot)
            {
                travelled = true;
                fighting = false;
                return null;
            }
            if (!before.OnFoot) footSince = time;
            if (now.UnderFire)
            {
                shotAt = time;
                travelled = false; // whoever is shot at on landing says that, and nothing about the flight
                if (!fighting)
                {
                    fighting = true;
                    return SquadWords.Contact;
                }
            }
            if (now.Alive < before.Alive)
            {
                shotAt = time;
                if (!few && now.Alive * 5 <= strength * 2)
                {
                    few = true;
                    return SquadWords.Few;
                }
                return SquadWords.Hurt;
            }
            if (fighting && !now.UnderFire && time - shotAt >= QuietSeconds)
            {
                fighting = false;
                return SquadWords.Clear;
            }
            if (travelled && time - footSince >= SettleSeconds)
            {
                travelled = false;
                return SquadWords.Landed;
            }
            return null;
        }
    }

    /// <summary>The words of packs/squads, where a squad speaks for itself.</summary>
    internal static class SquadWords
    {
        internal const string Contact = "squad.contact", Hurt = "squad.hurt", Few = "squad.few", Clear = "squad.clear",
            Landed = "squad.landed", Taken = "squad.taken", Lost = "squad.lost";

        private const string KeyStart = "LEO_INF_";

        private static readonly Dictionary<string, string> kinds = new Dictionary<string, string>
        {
            { "GROUND_MORTAR", "mortar" }, { "MANPADS", "aa" }, { "AT_SQUAD", "at" }, { "RECON", "recon" }
        };

        /// <summary>Whether a unit with this key is a squad of NO Infantry.</summary>
        public static bool IsSquad(string key) => key != null && key.StartsWith(KeyStart, StringComparison.Ordinal);

        /// <summary>What a squad's own lines may call it, or null for ordinary soldiers.</summary>
        public static string Kind(string key) => IsSquad(key) && kinds.TryGetValue(key.Substring(KeyStart.Length), out string kind) ? kind : null;

        /// <summary>The squads' own event for an order or a purchase that the RTS pack knows, or null.</summary>
        public static string Instead(string name)
        {
            if (name == "bought") return "squad.ready";
            return name.StartsWith("order.", StringComparison.Ordinal) && name != "order.fail" && !name.StartsWith("order.drones.", StringComparison.Ordinal) ? "squad." + name.Substring("order.".Length) : null;
        }
    }
}
