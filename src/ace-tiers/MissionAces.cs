using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Lets a mission call a named squadron when its story needs it, and go on when the squadron is beaten or leaves. The mission
    /// asks through the names of its objectives (<see cref="MissionAsk"/>). In such a mission no other squadron turns up.
    /// </summary>
    internal static class MissionAces
    {
        private const string OurCopies = "-modded";
        /// <summary>Seconds between two looks at the mission, and before another try when a squadron couldn't be launched.</summary>
        private const float Pause = 0.5f, TryAgain = 10f;
        private const int Tries = 3;
        /// <summary>A player counts as flying from this speed (m/s) and height over the ground (m) on.</summary>
        private const float FlyingSpeed = 60f, FlyingHeight = 50f;

        /// <summary>One squadron that the mission called in, and how many of its pilots were shot down.</summary>
        private sealed class Called
        {
            internal string Squadron;
            internal object Encounter;
            internal bool Hostile;
            internal int Down;
        }

        private static ManualLogSource log;
        private static FieldInfo handmade, name, folder, members, callsign, alive, ended, skipMission;
        private static MethodInfo launchEnemy, launchAlly;
        private static Func<bool> authoritative, introPlays;
        private static Func<FactionHQ, Player[]> flying;

        // Launching needs the whole game, so check/game puts its own in place of these.
        private static Func<FactionHQ, bool> flies = side => Flying(side).Any();
        private static Func<object, FactionHQ, object> enemy = LaunchEnemy;
        private static Func<object, object, object> ally = LaunchAlly;

        // Everything below belongs to the mission of this runner.
        private static MissionRunner runner;
        private static bool ours;
        private static float nextLook;
        private static readonly List<Called> called = new List<Called>();
        private static readonly HashSet<string> down = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, (int Failed, float Next)> tries = new Dictionary<string, (int, float)>();

        internal static void Apply(Harmony harmony, Assembly acesHigh, ManualLogSource logger)
        {
            log = logger;
            Type Find(string type) => acesHigh.GetType("NOAcesHigh." + type, true);
            FieldInfo Field(Type type, string field) => AccessTools.DeclaredField(type, field) ?? throw new MissingFieldException(type.Name, field);
            MethodInfo Method(Type type, string method) => AccessTools.DeclaredMethod(type, method) ?? throw new MissingMethodException(type.Name, method);
            Func<bool> Question(Type type, string property) =>
                (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), AccessTools.DeclaredPropertyGetter(type, property) ?? throw new MissingMethodException(type.Name, property));

            Type encounters = Find("Encounters"), squadron = Find("SquadronDef"), session = Find("Session");
            handmade = Field(Find("Squadrons"), "Handmade");
            name = Field(squadron, "Squadron");
            folder = Field(squadron, "Folder");
            members = Field(Find("ActiveEncounter"), "Members");
            ended = Field(Find("ActiveEncounter"), "Ended");
            callsign = Field(Find("AceMember"), "Callsign");
            alive = Field(Find("AceMember"), "Alive");
            skipMission = Field(Find("SettingsMenu"), "SkipThisMission");
            launchEnemy = WithDefaults(Method(encounters, "Launch"), "target", "targetHQ", "chosen");
            launchAlly = WithDefaults(Method(encounters, "LaunchSupport"), "hostile", "chosen");
            authoritative = Question(session, "Authoritative");
            introPlays = Question(Find("IntroDirector"), "Active");
            flying = (Func<FactionHQ, Player[]>)Delegate.CreateDelegate(typeof(Func<FactionHQ, Player[]>), Method(session, "FlyingPlayers"));

            harmony.Patch(Method(encounters, "Tick"), prefix: new HarmonyMethod(typeof(MissionAces), nameof(Look)));
            harmony.Patch(Method(encounters, "OnAceDown"), prefix: new HarmonyMethod(typeof(MissionAces), nameof(CountDown)));
        }

        /// <summary>The method, once it is sure that it has these parameters and that all others may be left out.</summary>
        private static MethodInfo WithDefaults(MethodInfo method, params string[] given)
        {
            ParameterInfo[] all = method.GetParameters();
            return given.All(wanted => all.Any(parameter => parameter.Name == wanted)) && all.All(parameter => parameter.HasDefaultValue || given.Contains(parameter.Name))
                ? method : throw new MissingMethodException(method.DeclaringType.Name, method.Name);
        }

        private static object Invoke(MethodInfo method, params (string Name, object Value)[] given) =>
            method.Invoke(null, method.GetParameters().Select(parameter =>
                given.Any(one => one.Name == parameter.Name) ? given.First(one => one.Name == parameter.Name).Value : parameter.DefaultValue).ToArray());

        private static object LaunchEnemy(object squadron, FactionHQ side)
        {
            Player target = Flying(side).First();
            return Invoke(launchEnemy, ("target", target.Aircraft), ("targetHQ", side), ("chosen", squadron));
        }

        private static object LaunchAlly(object squadron, object hostile) => Invoke(launchAlly, ("hostile", hostile), ("chosen", squadron));

        /// <summary>The mod counts players on the ground too, and an intro over a parked jet would be wasted.</summary>
        private static IEnumerable<Player> Flying(FactionHQ side) =>
            flying(side).Where(player => player.Aircraft.speed > FlyingSpeed && player.Aircraft.radarAlt > FlyingHeight);

        /// <summary>Runs before the mod's own look at the war, so that it never gets to launch a squadron of its choice first.</summary>
        private static void Look()
        {
            try
            {
                MissionRunner now = authoritative() ? MissionManager.Runner : null;
                if (now != runner) Begin(now);
                if (!ours || Time.unscaledTime < nextLook) return;
                nextLook = Time.unscaledTime + Pause;
                skipMission.SetValue(null, true);
                // Completing an objective changes the list.
                foreach (Objective objective in runner.ActiveObjectives.ToList())
                {
                    MissionAsk ask = MissionAsk.Read(objective.SavedObjective.UniqueName);
                    if (ask != null && Done(ask, objective.FactionHQ)) runner.CompleteObjective(objective);
                }
            }
            catch (Exception ex)
            {
                // The mission's own timers still carry it on.
                ours = false;
                log.LogError($"This mission can't call ace squadrons any more: {ex}");
            }
        }

        private static void Begin(MissionRunner now)
        {
            runner = now;
            called.Clear();
            down.Clear();
            tries.Clear();
            nextLook = 0f;
            ours = now != null && MissionManager.CurrentMission?.RuntimeObjectives?.AllObjectives
                .Any(objective => MissionAsk.Read(objective.SavedObjective.UniqueName)?.Kind == MissionAskKind.Enemy) == true;
            if (ours) log.LogInfo("This mission calls its ace squadrons itself, so no others turn up.");
        }

        private static bool Done(MissionAsk ask, FactionHQ side)
        {
            Called known = called.LastOrDefault(one => Same(one.Squadron, ask.Who) && one.Hostile == (ask.Kind != MissionAskKind.Ally));
            switch (ask.Kind)
            {
                case MissionAskKind.Enemy:
                    if (known != null) return Ended(known);
                    if (side == null)
                    {
                        log.LogError($"The objective that calls {ask.Who} has no side to call it against.");
                        return true;
                    }
                    // Nobody to hunt yet, or another squadron is being shown.
                    if (introPlays() || !flies(side)) return false;
                    return !Call(ask, squadron => enemy(squadron, side), true);
                case MissionAskKind.Ally:
                    if (known != null) return true;
                    Called against = called.LastOrDefault(one => one.Hostile && !Ended(one));
                    if (against == null) return true;
                    if (introPlays()) return false;
                    int before = called.Count;
                    return !Call(ask, squadron => ally(squadron, against.Encounter), false) || called.Count > before;
                case MissionAskKind.PilotDown:
                    return down.Contains(ask.Who);
                default:
                    return known != null && ((ICollection)members.GetValue(known.Encounter)).Count - known.Down <= ask.Left;
            }
        }

        /// <returns>False when the squadron will never come, so the mission has to go on without it.</returns>
        private static bool Call(MissionAsk ask, Func<object, object> launch, bool hostile)
        {
            string key = ask.Kind + ask.Who;
            tries.TryGetValue(key, out (int Failed, float Next) before);
            if (Time.unscaledTime < before.Next) return true;
            object squadron = ((IEnumerable)handmade.GetValue(null)).Cast<object>().Where(one => Same((string)name.GetValue(one), ask.Who))
                .OrderByDescending(one => ((string)folder.GetValue(one) ?? "").EndsWith(OurCopies, StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
            if (squadron == null)
            {
                log.LogError($"The mission calls {ask.Who}, but there is no such squadron.");
                return false;
            }
            object encounter = launch(squadron);
            if (encounter != null)
            {
                called.Add(new Called { Squadron = ask.Who, Encounter = encounter, Hostile = hostile });
                log.LogInfo($"{ask.Who} {(hostile ? "called in" : "called to help")} by the mission.");
                return true;
            }
            tries[key] = (before.Failed + 1, Time.unscaledTime + TryAgain);
            if (before.Failed + 1 < Tries) return true;
            log.LogError($"{ask.Who} couldn't be launched, so the mission goes on without it.");
            return false;
        }

        private static bool Ended(Called one) => (bool)ended.GetValue(one.Encounter);

        private static bool Same(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

        /// <summary>The mod marks the pilot as gone right after this. A pilot that only left was marked before and isn't counted.</summary>
        private static void CountDown(object enc, object member)
        {
            try
            {
                Called one = called.FirstOrDefault(known => ReferenceEquals(known.Encounter, enc));
                if (one == null || Ended(one) || !(bool)alive.GetValue(member)) return;
                one.Down++;
                if (one.Hostile) down.Add((string)callsign.GetValue(member));
            }
            catch (Exception ex) { log.LogError($"The mission misses that an ace was shot down: {ex}"); }
        }
    }
}
