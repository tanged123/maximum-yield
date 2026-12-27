using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// The ace squadrons of NO Aces High, read by reflection because its types are internal. Without that mod, or
    /// after an update that renames something, there simply are no aces to talk about.
    /// </summary>
    internal static class AceWatch
    {
        private sealed class Seen
        {
            public int Alive;
            public bool HuntsUs;
            public bool Here;
        }

        private static bool looked;
        private static Func<Unit, bool> isAce;
        private static PropertyInfo live, aliveCount;
        private static FieldInfo targetHQ;
        private static PropertyInfo lead; // these three only make a report more precise
        private static FieldInfo squadronName, leaderAircraft;
        private static readonly Dictionary<object, Seen> squadrons = new Dictionary<object, Seen>();
        private static readonly List<object> gone = new List<object>();

        public static void Reset() => squadrons.Clear();

        private static void Bind()
        {
            looked = true;
            Type encounters = AccessTools.TypeByName("NOAcesHigh.Encounters"), encounter = AccessTools.TypeByName("NOAcesHigh.ActiveEncounter");
            if (encounters == null || encounter == null) return;
            MethodInfo ace = AccessTools.Method(encounters, "IsAce", new[] { typeof(Unit) });
            live = AccessTools.Property(encounters, "Live");
            aliveCount = AccessTools.Property(encounter, "AliveCount");
            targetHQ = AccessTools.Field(encounter, "TargetHQ");
            lead = AccessTools.Property(encounter, "LeadMember");
            squadronName = AccessTools.Field(encounter, "SquadronName");
            if (lead != null) leaderAircraft = AccessTools.Field(lead.PropertyType, "Aircraft");
            if (ace != null) isAce = (Func<Unit, bool>)Delegate.CreateDelegate(typeof(Func<Unit, bool>), ace);
            if (isAce == null || live == null || aliveCount == null || targetHQ == null)
            {
                live = null;
                Plugin.Log.LogWarning("NO Aces High changed: nobody will react to its squadrons.");
            }
        }

        public static bool IsAce(Unit unit)
        {
            if (!looked) Bind();
            return unit != null && isAce != null && isAce(unit);
        }

        private static void Report(string name, object encounter)
        {
            object leader = lead?.GetValue(encounter);
            var aircraft = leader == null ? null : leaderAircraft?.GetValue(leader) as Aircraft;
            Tell.Report(name, squadronName?.GetValue(encounter) as string, aircraft != null ? aircraft : null);
        }

        /// <summary>Compares the squadrons in the air with a second ago.</summary>
        public static void Look(FactionHQ ours)
        {
            if (!looked) Bind();
            if (live == null) return;
            foreach (Seen s in squadrons.Values) s.Here = false;
            foreach (object encounter in (IEnumerable)live.GetValue(null))
            {
                int alive = (int)aliveCount.GetValue(encounter);
                bool huntsUs = ReferenceEquals(targetHQ.GetValue(encounter), ours);
                if (!squadrons.TryGetValue(encounter, out Seen seen))
                {
                    if (alive == 0) continue; // still on its way
                    squadrons[encounter] = new Seen { Alive = alive, HuntsUs = huntsUs, Here = true };
                    if (huntsUs)
                    {
                        Report("aces.arrive", encounter);
                        Tell.About("enemy.aces");
                    }
                    continue;
                }
                seen.Here = true;
                seen.HuntsUs = huntsUs; // a spectator may follow the other side by now
                if (alive < seen.Alive && huntsUs)
                {
                    if (alive > 0) Tell.About("aces.down");
                    else Report("aces.defeated", encounter);
                    Tell.About("enemy.acesdown");
                }
                seen.Alive = alive;
            }
            gone.Clear();
            foreach (KeyValuePair<object, Seen> pair in squadrons)
                if (!pair.Value.Here) gone.Add(pair.Key);
            foreach (object encounter in gone)
            {
                Seen seen = squadrons[encounter];
                if (seen.HuntsUs && seen.Alive > 0) Tell.About("aces.left");
                squadrons.Remove(encounter);
            }
        }
    }
}
