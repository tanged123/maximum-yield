using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Every turret without a radar goes through all contacts of its side every two seconds. For each one the game asks Unity
    /// where the unit is, which is most of the cost, and turns two vectors for each firing cone. Here the first search of a
    /// frame asks for the positions, with the game's own method, and the others of that side use them again.
    /// A search that is alone in its frame does no more than the game's.
    /// The answers are the game's: its own search still runs as well for the first searches and now and then after that, and
    /// if the two differ three times in a row, the game's own search is used from then on.
    /// </summary>
    internal static class ContactSearch
    {
        private const int FirstChecks = 40, CheckEvery = 256, WrongAllowed = 3;
        private const double ReportEvery = 600;

        private static readonly AccessTools.FieldRef<FiringCone, Transform> ConeOf = AccessTools.FieldRefAccess<FiringCone, Transform>("transform");
        private static readonly AccessTools.FieldRef<FiringCone, bool> Exclusion = AccessTools.FieldRefAccess<FiringCone, bool>("exclusion");

        /// <summary>One side's contacts, in the game's order, and when their positions were last asked for.</summary>
        private sealed class SideContacts
        {
            public int Frame = -1;
            public float Time;
            public readonly List<TrackingInfo> Infos = new List<TrackingInfo>();
        }

        private static readonly ConditionalWeakTable<FactionHQ, SideContacts> Sides = new ConditionalWeakTable<FactionHQ, SideContacts>();
        private static readonly List<Unit> Found = new List<Unit>();
        private static ConeTest[] cones = new ConeTest[8];
        private static bool off;
        private static int runs, checks, wrong;

        // Both ways are timed in searches where only one of them runs, all through the match. Timing them one after the other
        // would favour the second, and the first searches of a match are cheaper than the later ones.
        private static int oursTimed, gameTimed;
        private static long ours, game;
        private static double nextReport;

        internal enum Mode { Ours, Compare, TimeTheGame }

        internal struct State
        {
            public Mode Mode;
            public long Started;
        }

        public static void Install(Harmony harmony) => harmony.Patch(AccessTools.Method(typeof(FactionHQ), nameof(FactionHQ.GetTargetsWithinCone)),
            prefix: new HarmonyMethod(typeof(ContactSearch), nameof(Before)), postfix: new HarmonyMethod(typeof(ContactSearch), nameof(After)));

        /// <summary>The contacts of a side. Each one's <c>lastKnownPosition</c> is then what the game's <c>GetPosition</c> gives.</summary>
        private static List<TrackingInfo> Of(FactionHQ hq)
        {
            SideContacts contacts = Sides.GetOrCreateValue(hq);
            List<TrackingInfo> infos = contacts.Infos;
            // Units move in the physics steps too, which have another time than the rest of their frame.
            if (contacts.Frame == Time.frameCount && contacts.Time == Time.time && infos.Count == hq.trackingDatabase.Count) return infos;
            contacts.Frame = -1; // in case this fails half way
            infos.Clear();
            foreach (KeyValuePair<PersistentID, TrackingInfo> contact in hq.trackingDatabase)
            {
                // Not worked out here: NO Infantry changes it for squads inside buildings.
                contact.Value.GetPosition();
                infos.Add(contact.Value);
            }
            contacts.Time = Time.time;
            contacts.Frame = Time.frameCount;
            return infos;
        }

        private static void Find(FactionHQ hq, List<Unit> found, Transform from, FiringCone[] firingCones, bool lineOfSight)
        {
            found.Clear();
            List<TrackingInfo> infos = Of(hq);
            GlobalPosition at = from.GlobalPosition();
            if (cones.Length < firingCones.Length) cones = new ConeTest[firingCones.Length];
            for (int i = 0; i < firingCones.Length; i++) cones[i] = new ConeTest(ConeOf(firingCones[i]).forward, firingCones[i].GetAngle(), Exclusion(firingCones[i]));
            for (int i = 0; i < infos.Count; i++)
            {
                TrackingInfo info = infos[i];
                Vector3 to = info.lastKnownPosition - at;
                ConeTest.Answer answer = firingCones.Length == 0 ? ConeTest.Answer.Yes : ConeTest.Within(cones, firingCones.Length, to);
                if (answer == ConeTest.Answer.No) continue;
                if (answer == ConeTest.Answer.AskTheGame && !FiringConeChecker.VectorWithinFiringCones(firingCones, to, out _)) continue;
                if (!info.TryGetUnit(out Unit unit)) continue;
                // The position of a contact seen in the last seconds always counts as accurate.
                if (!info.Observed() && !hq.IsTargetPositionAccurate(unit, 10f)) continue;
                if (lineOfSight && !unit.LineOfSight(from.position, 1000f)) continue;
                found.Add(unit);
            }
        }

        private static Mode Next()
        {
            int turn = runs++ % CheckEvery;
            if (checks < FirstChecks || turn == 0) return Mode.Compare;
            return turn == CheckEvery / 2 ? Mode.TimeTheGame : Mode.Ours;
        }

        private static bool Before(FactionHQ __instance, List<Unit> targetList, Transform fromTransform, FiringCone[] firingCones, bool requireLineOfSight, ref List<Unit> __result, out State __state)
        {
            __state = default;
            if (off) return true;
            __state.Mode = Next();
            __state.Started = Stopwatch.GetTimestamp();
            if (__state.Mode == Mode.TimeTheGame) return true;
            try { Find(__instance, __state.Mode == Mode.Compare ? Found : targetList, fromTransform, firingCones, requireLineOfSight); }
            catch (Exception e)
            {
                off = true;
                Plugin.Log.LogWarning($"Search for targets in a turret's cone: back to the game's own. {e}");
                return true;
            }
            if (__state.Mode == Mode.Compare) return true;
            ours += Stopwatch.GetTimestamp() - __state.Started;
            oursTimed++;
            __result = targetList;
            return false;
        }

        private static void After(List<Unit> __result, State __state)
        {
            if (off || __state.Mode == Mode.Ours) return;
            if (__state.Mode == Mode.TimeTheGame)
            {
                game += Stopwatch.GetTimestamp() - __state.Started;
                gameTimed++;
                Report();
                return;
            }
            checks++;
            if (__result.SequenceEqual(Found)) wrong = 0;
            else if (++wrong >= WrongAllowed)
            {
                off = true;
                Plugin.Log.LogWarning("Search for targets in a turret's cone: back to the game's own, the results differ.");
            }
            Found.Clear();
        }

        private static void Report()
        {
            double now = Time.unscaledTimeAsDouble;
            if (nextReport == 0) nextReport = now + ReportEvery;
            if (now < nextReport || oursTimed == 0) return;
            nextReport = now + ReportEvery;
            double us = 1e6 / Stopwatch.Frequency;
            Plugin.Log.LogInfo($"Searches for targets in a turret's cone: {oursTimed} took {ours * us / oursTimed:F0} microseconds each, {gameTimed} of the game's own in between {game * us / gameTimed:F0}.");
            oursTimed = gameTimed = 0;
            ours = game = 0;
        }
    }
}
