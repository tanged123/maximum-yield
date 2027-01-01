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
    /// Every ground vehicle, turret and missile battery goes through all contacts of its side every few seconds, and asks
    /// Unity the same things about each: whether the unit still exists, where it is and whose it is. Late in a large battle
    /// that is hundreds of searchers and hundreds of contacts. Here those things are asked once for all searches of a frame.
    /// The answers are the game's: its own search still runs first and now and then after that, and if the two differ
    /// three times in a row, the game's own search is used from then on.
    /// </summary>
    internal static class ContactSearch
    {
        private const int FirstChecks = 40, CheckEvery = 256, WrongAllowed = 3;
        private const double ReportEvery = 600;

        /// <summary>A turret passes over contacts further away than this share of the distance below (Turret.AssessTargetPriority).</summary>
        private const float ShareOfRange = 0.7f;

        /// <summary>Between the turret's barrel and its base, and between where a contact is and where it is thought to be.</summary>
        private const float Room = 100f;

        private static readonly AccessTools.FieldRef<FiringCone, Transform> ConeOf = AccessTools.FieldRefAccess<FiringCone, Transform>("transform");
        private static readonly AccessTools.FieldRef<FiringCone, bool> Exclusion = AccessTools.FieldRefAccess<FiringCone, bool>("exclusion");
        private static readonly AccessTools.FieldRef<Turret, bool> OnlyDefensive = AccessTools.FieldRefAccess<Turret, bool>("onlyDefensive");

        /// <summary>One side's contacts as they are in this frame, in the game's order.</summary>
        private sealed class SideContacts
        {
            public int Frame = -1, Known, Count;
            public float Time;
            public bool Refreshed;
            public TrackingInfo[] Info = new TrackingInfo[256];
            public Unit[] Unit = new Unit[256];
            public GlobalPosition[] At = new GlobalPosition[256];
            public bool[] Ground = new bool[256];
        }

        /// <summary>One of the three searches: how often it ran, how often it was compared, and how long both ways took.</summary>
        internal sealed class Search
        {
            public string Name;
            public int Runs, Checks, Wrong, Compared;
            public long Ours, Game;
            public bool Off;

            public bool CheckNow => Checks < FirstChecks || Runs % CheckEvery == 0;
        }

        private static readonly Search Nearest = new Search { Name = "nearest enemy on the ground" }, InRange = new Search { Name = "targets in range" }, InCone = new Search { Name = "targets in a turret's cone" };
        private static readonly Search[] All = { Nearest, InRange, InCone };

        private static readonly ConditionalWeakTable<FactionHQ, SideContacts> Sides = new ConditionalWeakTable<FactionHQ, SideContacts>();
        private static readonly List<Unit> Units = new List<Unit>();
        private static readonly List<TrackingInfo> Infos = new List<TrackingInfo>();
        private static ConeTest[] cones = new ConeTest[8];
        private static double nextReport;

        // The turret that is searching now, and how far its weapons matter to it.
        private static float reach = float.PositiveInfinity;
        private static Unit defended;
        private static bool? reachCounts;

        /// <summary>What a search found, while the game's own search runs to be compared with it.</summary>
        internal struct Check
        {
            public bool On;
            public long Started;
            public TrackingInfo Nearest;
        }

        public static void Install(Harmony harmony)
        {
            Patch(typeof(FactionHQ), nameof(FactionHQ.TryGetNearestGroundEnemy), nameof(BeforeNearest), nameof(AfterNearest));
            Patch(typeof(FactionHQ), nameof(FactionHQ.GetTargetsWithinRange), nameof(BeforeRange), nameof(AfterRange));
            Patch(typeof(FactionHQ), nameof(FactionHQ.GetTargetsWithinCone), nameof(BeforeCone), nameof(AfterCone));
            foreach (string search in new[] { "DatalinkTargetSearch", "FireSupportTargetSearch" })
                harmony.Patch(AccessTools.Method(typeof(Turret), search),
                    prefix: new HarmonyMethod(typeof(ContactSearch), nameof(BeforeTurret)), finalizer: new HarmonyMethod(typeof(ContactSearch), nameof(AfterTurret)));

            void Patch(Type type, string method, string before, string after) => harmony.Patch(AccessTools.Method(type, method),
                prefix: new HarmonyMethod(typeof(ContactSearch), before), postfix: new HarmonyMethod(typeof(ContactSearch), after));
        }

        // ---- the contacts of a frame

        private static SideContacts Of(FactionHQ hq)
        {
            SideContacts contacts = Sides.GetOrCreateValue(hq);
            // Units move in the physics steps too, which have another time than the rest of their frame.
            if (contacts.Frame == Time.frameCount && contacts.Time == Time.time && contacts.Known == hq.trackingDatabase.Count) return contacts;
            contacts.Frame = -1; // in case this fails half way
            int known = hq.trackingDatabase.Count, count = 0, before = contacts.Count;
            if (contacts.Info.Length < known)
            {
                int size = Mathf.NextPowerOfTwo(known);
                contacts.Info = new TrackingInfo[size];
                contacts.Unit = new Unit[size];
                contacts.At = new GlobalPosition[size];
                contacts.Ground = new bool[size];
                before = 0;
            }
            foreach (KeyValuePair<PersistentID, TrackingInfo> contact in hq.trackingDatabase)
            {
                if (!contact.Value.TryGetUnit(out Unit unit)) continue;
                contacts.Info[count] = contact.Value;
                contacts.Unit[count] = unit;
                contacts.At[count] = unit.GlobalPosition();
                contacts.Ground[count] = unit is GroundVehicle || unit is Building;
                count++;
            }
            for (int i = count; i < before; i++) // don't keep units of the past
            {
                contacts.Info[i] = null;
                contacts.Unit[i] = null;
            }
            contacts.Count = count;
            contacts.Known = known;
            contacts.Time = Time.time;
            contacts.Refreshed = false;
            contacts.Frame = Time.frameCount;
            return contacts;
        }

        /// <summary>The game's search of a turret's cone also notes where each contact is that was seen in the last seconds.</summary>
        private static void Refresh(SideContacts contacts)
        {
            if (contacts.Refreshed) return;
            contacts.Refreshed = true;
            for (int i = 0; i < contacts.Count; i++)
                if (contacts.Info[i].Observed()) contacts.Info[i].lastKnownPosition = contacts.At[i];
        }

        // ---- the searches

        private static TrackingInfo FindNearest(FactionHQ hq, GlobalPosition from)
        {
            SideContacts contacts = Of(hq);
            TrackingInfo nearest = null;
            float least = float.MaxValue;
            for (int i = 0; i < contacts.Count; i++)
            {
                if (!contacts.Ground[i]) continue;
                float distance = FastMath.SquareDistance(contacts.Info[i].lastKnownPosition, from);
                if (!(distance < least) || contacts.Unit[i].NetworkHQ == null) continue;
                nearest = contacts.Info[i];
                least = distance;
            }
            return nearest;
        }

        private static void FindInRange(FactionHQ hq, List<TrackingInfo> found, Transform from, float range, bool lineOfSight)
        {
            found.Clear();
            SideContacts contacts = Of(hq);
            GlobalPosition at = from.GlobalPosition();
            for (int i = 0; i < contacts.Count; i++)
            {
                if (!FastMath.InRange(at, contacts.At[i], range)) continue;
                Unit unit = contacts.Unit[i];
                FactionHQ side = unit.NetworkHQ;
                if (side == null || side == hq || !hq.IsTargetPositionAccurate(unit, 100f) || lineOfSight && !unit.LineOfSight(from.position, 1000f)) continue;
                found.Add(contacts.Info[i]);
            }
        }

        private static void FindInCone(FactionHQ hq, List<Unit> found, Transform from, FiringCone[] firingCones, bool lineOfSight, float within, Unit onlyFor)
        {
            found.Clear();
            SideContacts contacts = Of(hq);
            Refresh(contacts);
            GlobalPosition at = from.GlobalPosition();
            if (cones.Length < firingCones.Length) cones = new ConeTest[firingCones.Length];
            for (int i = 0; i < firingCones.Length; i++) cones[i] = new ConeTest(ConeOf(firingCones[i]).forward, firingCones[i].GetAngle(), Exclusion(firingCones[i]));
            for (int i = 0; i < contacts.Count; i++)
            {
                Vector3 to = contacts.Info[i].lastKnownPosition - at;
                ConeTest.Answer answer = firingCones.Length == 0 ? ConeTest.Answer.Yes : ConeTest.Within(cones, firingCones.Length, to);
                if (answer == ConeTest.Answer.No) continue;
                Unit unit = contacts.Unit[i];
                if (!FastMath.InRange(contacts.At[i], at, within)) continue;
                if (onlyFor is object && !(unit is Missile missile && missile.targetID == onlyFor.persistentID)) continue;
                if (answer == ConeTest.Answer.AskTheGame && !FiringConeChecker.VectorWithinFiringCones(firingCones, to, out _)) continue;
                if (!hq.IsTargetPositionAccurate(unit, 10f) || lineOfSight && !unit.LineOfSight(from.position, 1000f)) continue;
                found.Add(unit);
            }
        }

        // ---- in place of the game's

        private static bool BeforeNearest(FactionHQ __instance, GlobalPosition from, ref TrackingInfo nearestUnit, ref bool __result, out Check __state)
        {
            __state = default;
            if (Nearest.Off) return true;
            long started = Stopwatch.GetTimestamp();
            try { __state.Nearest = FindNearest(__instance, from); }
            catch (Exception e) { return Failed(Nearest, e); }
            if (LetTheGame(Nearest, started, ref __state)) return true;
            nearestUnit = __state.Nearest;
            __result = nearestUnit != null;
            return false;
        }

        private static void AfterNearest(TrackingInfo nearestUnit, Check __state)
        {
            if (__state.On) Compare(Nearest, __state, ReferenceEquals(nearestUnit, __state.Nearest));
        }

        private static bool BeforeRange(FactionHQ __instance, List<TrackingInfo> targetList, Transform fromTransform, float range, bool requireLineOfSight, ref List<TrackingInfo> __result, out Check __state)
        {
            __state = default;
            if (InRange.Off) return true;
            long started = Stopwatch.GetTimestamp();
            List<TrackingInfo> found = InRange.CheckNow ? Infos : targetList;
            try { FindInRange(__instance, found, fromTransform, range, requireLineOfSight); }
            catch (Exception e) { return Failed(InRange, e); }
            if (LetTheGame(InRange, started, ref __state)) return true;
            __result = targetList;
            return false;
        }

        private static void AfterRange(List<TrackingInfo> __result, Check __state)
        {
            if (__state.On) Compare(InRange, __state, __result.SequenceEqual(Infos));
            if (__state.On) Infos.Clear();
        }

        private static bool BeforeCone(FactionHQ __instance, List<Unit> targetList, Transform fromTransform, FiringCone[] firingCones, bool requireLineOfSight, ref List<Unit> __result, out Check __state)
        {
            __state = default;
            if (InCone.Off) return true;
            long started = Stopwatch.GetTimestamp();
            bool check = InCone.CheckNow;
            try
            {
                // The game's search doesn't know the turret's reach, so a comparison is made without it.
                if (check) FindInCone(__instance, Units, fromTransform, firingCones, requireLineOfSight, float.PositiveInfinity, null);
                else FindInCone(__instance, targetList, fromTransform, firingCones, requireLineOfSight, reach, defended);
            }
            catch (Exception e) { return Failed(InCone, e); }
            if (LetTheGame(InCone, started, ref __state)) return true;
            __result = targetList;
            return false;
        }

        private static void AfterCone(List<Unit> __result, Check __state)
        {
            if (__state.On) Compare(InCone, __state, __result.SequenceEqual(Units));
            if (__state.On) Units.Clear();
        }

        // ---- a turret's reach

        /// <summary>
        /// The game looks along a line to every contact in the cone, also those far out of the weapons' range, which the
        /// turret then passes over. Those are left out before the look.
        /// </summary>
        private static void BeforeTurret(Turret __instance)
        {
            reach = float.PositiveInfinity;
            defended = null;
            if (InCone.Off) return;
            // Another mod that changes how a turret rates its contacts may want those further away.
            reachCounts ??= Untouched("AssessTargetPriority") && Untouched("ChooseTarget");
            if (reachCounts != true) return;
            float furthest = 0f;
            foreach (WeaponStation station in __instance.GetWeaponStations())
            {
                if (station?.WeaponInfo == null) return;
                furthest = Mathf.Max(furthest, station.WeaponInfo.targetRequirements.maxRange);
            }
            reach = furthest / ShareOfRange + Room;
            if (OnlyDefensive(__instance)) defended = __instance.GetAttachedUnit();
        }

        private static void AfterTurret()
        {
            reach = float.PositiveInfinity;
            defended = null;
        }

        private static bool Untouched(string method)
        {
            HarmonyLib.Patches patches = Harmony.GetPatchInfo(AccessTools.Method(typeof(Turret), method));
            if (patches == null || patches.Owners.Count == 0) return true;
            Plugin.Log.LogInfo($"Turrets look at contacts out of their range too, because {string.Join(", ", patches.Owners)} changes Turret.{method}.");
            return false;
        }

        // ---- comparing

        /// <summary>Counts a search, and says whether the game's own should run as well.</summary>
        private static bool LetTheGame(Search search, long started, ref Check state)
        {
            bool check = search.CheckNow;
            long now = Stopwatch.GetTimestamp();
            search.Runs++;
            if (!check)
            {
                search.Ours += now - started;
                return false;
            }
            state.On = true;
            state.Started = now;
            return true;
        }

        private static void Compare(Search search, in Check check, bool same)
        {
            search.Game += Stopwatch.GetTimestamp() - check.Started;
            search.Checks++;
            search.Compared++;
            if (same) search.Wrong = 0;
            else if (++search.Wrong >= WrongAllowed)
            {
                search.Off = true;
                Plugin.Log.LogWarning($"Search for the {search.Name}: back to the game's own, the results differ.");
            }
            if (Time.unscaledTimeAsDouble < nextReport) return;
            if (nextReport > 0) Report();
            nextReport = Time.unscaledTimeAsDouble + ReportEvery;
        }

        private static bool Failed(Search search, Exception e)
        {
            search.Off = true;
            Plugin.Log.LogWarning($"Search for the {search.Name}: back to the game's own. {e}");
            return true;
        }

        private static void Report()
        {
            double us = 1e6 / Stopwatch.Frequency;
            IEnumerable<string> lines = All.Where(s => s.Runs > s.Compared && s.Compared > 0)
                .Select(s => $"{s.Name} {s.Runs} times, {s.Ours * us / (s.Runs - s.Compared):F0} microseconds instead of {s.Game * us / s.Compared:F0}");
            string text = string.Join("; ", lines);
            if (text != "") Plugin.Log.LogInfo($"Searches through all contacts: {text}.");
            foreach (Search search in All)
            {
                search.Runs = search.Compared = 0;
                search.Ours = search.Game = 0;
            }
        }
    }
}
