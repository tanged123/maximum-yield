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

        // These are said by somebody who saw it: how far a speaker may be from the unit or the place, in metres, by kind.
        private static readonly Dictionary<string, (float pilot, float ground, float ship)> witnesses = new Dictionary<string, (float, float, float)>
        {
            { "ally.down", (6000f, 0f, 0f) }, { "aces.kill", (8000f, 0f, 0f) }, { "enemy.down", (6000f, 0f, 0f) },
            { "player.down", (20000f, 10000f, 0f) }, { "enemy.playerdown", (20000f, 0f, 0f) }, { "player.ship", (30000f, 0f, 60000f) },
            { "base.taken", (20000f, 6000f, 0f) }, { "base.lost", (20000f, 6000f, 0f) }, { "ship.lost", (20000f, 0f, 40000f) },
            { "ship.sunk", (0f, 0f, 60000f) }, { "enemy.ship", (30000f, 0f, 0f) }, { "super.ours", (60000f, 0f, 0f) },
            { "super.hit", (60000f, 0f, 0f) }, { "super.down", (60000f, 0f, 0f) }
        };

        /// <summary>Other people's losses farther away than this are none of the listener's business, in metres.</summary>
        private const float Earshot = 50000f;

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
            bool enemy = name.StartsWith("enemy.", StringComparison.Ordinal), seen = witnesses.TryGetValue(name, out var reach);
            Vector3? at = place ?? (unit != null ? unit.transform.position : (Vector3?)null);
            if (seen && at == null) return;
            if ((name == "ally.down" || name == "enemy.down") && (at.Value - ears).sqrMagnitude > Earshot * Earshot) return;
            if (enemy)
            {
                Raise(name, Speakers.Near(seen ? at.Value : ears, Pool.Pilot, listener, true, seen ? reach.pilot : Speakers.Range(Pool.Pilot), unit));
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
                float range = !seen ? Speakers.Range(pool) : pool == Pool.Ground ? reach.ground : pool == Pool.Ship ? reach.ship : reach.pilot;
                List<Unit> near = Speakers.Near(seen ? at.Value : ears, pool, listener, false, range, unit);
                if (name.StartsWith("quiet", StringComparison.Ordinal)) near.RemoveAll(u => !Speakers.AtPeace(u));
                if (near.Count == 0) continue;
                Raise(name, near);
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
            if (Radio.Listens(name) && speaker != null && !Uncrewed.Is(speaker.definition)) Raise(name, new List<Unit> { speaker }, subject);
        }

        /// <summary>The units could all speak about it. Which of them does, and who answers, is the director's choice.</summary>
        private static void Raise(string name, List<Unit> near, string subject = null)
        {
            if (near.Count == 0) return;
            Happening h = Radio.About(name, near[0]);
            h.Text = subject;
            h.Near = near.ConvertAll(unit => unit.persistentID.Id).ToArray();
            Radio.Raise(h);
        }

        /// <summary>
        /// Who a unit is at this moment, null if it is gone. Friends go by their callsign, enemies and whoever has none by
        /// what they fly or drive. Nobody is ever just "a pilot".
        /// </summary>
        public static Person? Who(uint id)
        {
            if (!UnitRegistry.TryGetUnit(new PersistentID { Id = id }, out Unit unit) || unit == null || unit.disabled || unit.definition == null) return null;
            string type = unit.definition.unitName;
            if (!Listener.Side(out FactionHQ ours) || unit.NetworkHQ != ours) return new Person(type);
            string shown = Callsign(unit), name = callsign?.Invoke(id);
            string voice = unit is Aircraft ? PilotVoices.VoiceOf(name) : unit is GroundVehicle ? CrewVoices.VoiceOf(name) : null;
            return new Person(shown ?? (unit is Ship ? unit.unitName : type), voice, voice == null && name != null);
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
            if (string.IsNullOrEmpty(seen)) seen = callsign?.Invoke(unit.persistentID.Id);
            return string.IsNullOrEmpty(seen) ? null : seen;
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
