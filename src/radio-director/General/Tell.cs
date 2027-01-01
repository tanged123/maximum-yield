using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Passes the battlefield's events to the scripts, each with somebody who can speak about it: a living unit nearby,
    /// or a command post. The event's Kind and Side say who that is, and the general pack has lines for each.
    /// </summary>
    internal static class Tell
    {
        /// <summary>Kind of a happening that a command post speaks about.</summary>
        internal const string Command = "command";

        // Who may speak about an event: p a pilot, g a ground crew, s a ship, c a command post; e an enemy pilot, overheard.
        private static readonly Dictionary<string, string> speakers = new Dictionary<string, string>
        {
            { "aces.arrive", "ppgs" }, { "aces.kill", "p" }, { "aces.down", "ppg" }, { "aces.defeated", "ppg" }, { "aces.left", "p" },
            { "player.streak3", "p" }, { "player.streak6", "p" }, { "player.streak10", "ppgsc" }, { "player.ace", "pc" }, { "player.ship", "ps" },
            { "player.down", "ppg" }, { "player.back", "p" }, { "player.fuel", "p" }, { "ally.down", "p" }, { "first.kill", "p" },
            { "turn.win", "pgcc" }, { "turn.lose", "pgcc" }, { "turn.back", "pc" }, { "base.taken", "pg" }, { "base.lost", "pg" },
            { "super.theirs", "pgscc" }, { "super.ours", "pc" }, { "super.hit", "p" }, { "super.down", "p" },
            { "ship.lost", "pss" }, { "ship.sunk", "s" }, { "quiet", "pppgs" }, { "quiet.night", "p" }, { "win", "pgcc" }, { "lose", "pcc" }
        };

        private static bool looked;
        private static Func<uint, string> callsign;
        private static Func<Unit, string> shown;

        /// <summary>
        /// An event about a unit or a place, or about the whole battle. The unit itself never speaks. Enemy pilots talk
        /// about everything whose name begins with "enemy.".
        /// </summary>
        public static void About(string name, Unit unit = null, Vector3? place = null)
        {
            RtsWatch.Also(name);
            if (!Radio.Listens(name) || !Listener.Side(out FactionHQ listener)) return;
            Camera camera = Camera.main;
            Vector3 ears = camera != null ? camera.transform.position : Vector3.zero;
            if (name.StartsWith("enemy.", StringComparison.Ordinal))
            {
                Raise(name, Speakers.Near(ears, Pool.Pilot, listener, true, unit));
                return;
            }
            if (!speakers.TryGetValue(name, out string who)) return;
            // Any of them, at random; if nobody of that kind is around, another kind.
            int first = UnityEngine.Random.Range(0, who.Length);
            for (int i = 0; i < who.Length; i++)
            {
                char kind = who[(first + i) % who.Length];
                if (kind == 'c')
                {
                    ByCommand(name);
                    return;
                }
                Pool pool = kind == 'g' ? Pool.Ground : kind == 's' ? Pool.Ship : Pool.Pilot;
                Unit speaker = Speakers.Near(place ?? ears, pool, listener, false, unit);
                if (speaker == null) continue;
                Raise(name, speaker);
                return;
            }
        }

        /// <summary>An event that deserves an alert and a mark on the map as well: for plugins that show them, then for the voices.</summary>
        public static void Report(string name, string about, Unit unit, Vector3? place = null)
        {
            Radio.Report(name, about, unit, place ?? (unit != null ? unit.transform.position : Vector3.zero));
            About(name, unit, place);
        }

        /// <summary>An event that a command post speaks about, wherever it is. The subject picks lines that name it.</summary>
        public static void ByCommand(string name, string subject = null)
        {
            if (Radio.Listens(name)) Radio.Raise(new Happening(name) { Kind = Command, Side = "own", Text = subject });
        }

        /// <summary>An event that this unit itself speaks about. The subject picks lines that name it.</summary>
        public static void From(string name, Unit speaker, string subject = null)
        {
            if (Radio.Listens(name)) Raise(name, speaker, subject);
        }

        private static void Raise(string name, Unit speaker, string subject = null)
        {
            if (speaker == null || Uncrewed.Is(speaker.definition)) return;
            Happening h = Radio.About(name, speaker);
            h.Text = subject;
            if (h.Side == "own") h.Caller = Callsign(speaker) ?? (speaker is Ship ? speaker.unitName : null);
            Radio.Raise(h);
        }

        /// <summary>
        /// The name that the RTS mode shows for a unit, or the one Overwatch gave it, so that it has one name everywhere;
        /// null without either.
        /// </summary>
        private static string Callsign(Unit unit)
        {
            if (!looked)
            {
                looked = true;
                MethodInfo nameOf = AccessTools.Method(AccessTools.TypeByName("GroundControlRts.CommandFeed"), "NameOf", new[] { typeof(Unit) });
                if (nameOf?.ReturnType == typeof(string)) shown = (Func<Unit, string>)Delegate.CreateDelegate(typeof(Func<Unit, string>), nameOf);
                Type registry = AccessTools.TypeByName("Overwatch.Game.FriendlyTacticalRegistry");
                MethodInfo name = registry == null ? null : AccessTools.Method(registry, "UnitCallsign", new[] { typeof(uint) });
                object current = registry == null ? null : AccessTools.Field(registry, "Current")?.GetValue(null) ?? AccessTools.Property(registry, "Current")?.GetValue(null);
                if (name != null && current != null) callsign = (Func<uint, string>)Delegate.CreateDelegate(typeof(Func<uint, string>), current, name);
            }
            string seen = shown?.Invoke(unit);
            return string.IsNullOrEmpty(seen) ? callsign?.Invoke(unit.persistentID.Id) : seen;
        }

        /// <summary>Runs inside the game's own calls, so a mistake here must never reach the game. The first one is logged.</summary>
        public static void Guard(Action work)
        {
            try
            {
                work();
            }
            catch (Exception e)
            {
                if (!failed) Plugin.Log.LogError($"A reaction to the battle failed: {e}");
                failed = true;
            }
        }

        private static bool failed;
    }
}
