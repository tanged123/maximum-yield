using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Keeps aces in play when the player leaves the map: they go for others of that side who are in it, and wait near the border when
    /// there are none. By itself NO Aces High chases its target to any distance. See <see cref="BorderRule"/> for the distances.
    /// </summary>
    internal static class Border
    {
        private sealed class Course
        {
            internal bool Back;
            internal float NextLook;
            internal Spot Middle;
        }

        private sealed class Hunt
        {
            internal float NextLook, NextPlace;
            internal Aircraft Instead;
            internal Spot Middle;
            internal bool Placed, Told;
        }

        private const float LookEvery = 0.5f, RetargetEvery = 3f, PlaceEvery = 15f, Height = 3000f;

        private static ManualLogSource log;
        private static AcesHigh aces;
        private static Battlefield field;
        private static Func<Aircraft, Aircraft> targetOf;
        private static Func<FactionHQ, IEnumerable<Aircraft>> flying;
        private static Func<Vector3, float> ground;
        private static FieldInfo targetSide, chosen, name;
        private static bool failed;

        private static readonly Dictionary<Aircraft, Course> courses = new Dictionary<Aircraft, Course>();
        private static readonly Dictionary<object, Hunt> hunts = new Dictionary<object, Hunt>();

        internal static void Apply(Harmony harmony, AcesHigh mod, ManualLogSource logger)
        {
            log = logger;
            aces = mod;
            field = new Battlefield(mod.Mod);
            Type encounters = mod.Mod.GetType("NOAcesHigh.Encounters", true), encounter = mod.Mod.GetType("NOAcesHigh.ActiveEncounter", true);
            targetOf = Battlefield.Call<Func<Aircraft, Aircraft>>(encounters, "TargetOf", typeof(Aircraft));
            flying = Battlefield.Call<Func<FactionHQ, IEnumerable<Aircraft>>>(encounters, "SideAircraft", typeof(FactionHQ));
            ground = Battlefield.Call<Func<Vector3, float>>(mod.Mod.GetType("NOAcesHigh.TerrainTactics", true), "GroundY", typeof(Vector3));
            targetSide = Field(encounter, "TargetHQ");
            chosen = Field(encounter, "TargetUnits");
            name = Field(encounter, "SquadronName");
            MethodInfo main = Method(encounters, "TargetAircraft", encounter), hunted = Method(encounters, "HuntedAircraft", typeof(Aircraft));
            MethodInfo hold = Method(mod.Mod.GetType("NOAcesHigh.GroundWar", true), "TryGetHold", typeof(Aircraft), typeof(GlobalPosition).MakeByRefType(), typeof(float).MakeByRefType());
            MethodInfo reset = Method(encounters, "ResetForMission");
            harmony.Patch(main, postfix: new HarmonyMethod(typeof(Border), nameof(PreferInside)));
            harmony.Patch(hunted, postfix: new HarmonyMethod(typeof(Border), nameof(OnlyInPlay)));
            harmony.Patch(hold, postfix: new HarmonyMethod(typeof(Border), nameof(TurnBack)));
            harmony.Patch(reset, postfix: new HarmonyMethod(typeof(Border), nameof(Reset)));
        }

        private static void Reset()
        {
            courses.Clear();
            hunts.Clear();
        }

        /// <summary>
        /// The squadron's target has left the map: somebody else of that side who is in it, players first. With nobody there it stays the
        /// target, because the mod sends aces home that have none. Aircraft picked by hand in its test menu stay too.
        /// </summary>
        private static void PreferInside(object enc, ref Aircraft __result)
        {
            try
            {
                if (enc == null || __result == null || !field.Half(out Spot half)) return;
                if (BorderRule.Outside(Battlefield.At(__result), half) <= BorderRule.Room || ((ICollection)chosen.GetValue(enc)).Count > 0) return;
                Aircraft lead = aces.Flying(enc).FirstOrDefault();
                if (lead == null) return;
                Spot from = Battlefield.At(lead);
                if (BorderRule.InPlay(Battlefield.At(__result), from, half)) return;
                Hunt hunt = HuntOf(enc);
                if (Time.time >= hunt.NextLook || hunt.Instead != null && (hunt.Instead.disabled || BorderRule.Outside(Battlefield.At(hunt.Instead), half) > BorderRule.Room))
                {
                    hunt.NextLook = Time.time + RetargetEvery;
                    Aircraft before = hunt.Instead;
                    hunt.Instead = flying((FactionHQ)targetSide.GetValue(enc))
                        .Where(other => BorderRule.Outside(Battlefield.At(other), half) <= BorderRule.Room)
                        .OrderBy(other => other.Player == null).ThenBy(other => other == before ? 0f : Battlefield.At(other).To(from)).FirstOrDefault();
                    if (hunt.Instead != null && hunt.Instead != before)
                        log.LogInfo($"{name.GetValue(enc)}: its target has left the map, so it goes for {hunt.Instead.unitName}.");
                }
                if (hunt.Instead != null) __result = hunt.Instead;
            }
            catch (Exception ex) { Report(ex); }
        }

        /// <summary>The mod deals out targets and picks its manoeuvres from this list, which has every player of the side.</summary>
        private static void OnlyInPlay(Aircraft ace, ref IEnumerable<Aircraft> __result)
        {
            if (ace != null && __result != null) __result = InPlay(ace, __result);
        }

        private static IEnumerable<Aircraft> InPlay(Aircraft ace, IEnumerable<Aircraft> hunted)
        {
            bool known = field.Half(out Spot half);
            foreach (Aircraft other in hunted)
                if (!known || other == null || BorderRule.InPlay(Battlefield.At(other), Battlefield.At(ace), half)) yield return other;
        }

        /// <summary>
        /// The mod asks here whether an ace holds off instead of attacking. Leaving for good, formation and the turn after a missile shot
        /// come before that, and dodging missiles goes on whatever the answer is.
        /// </summary>
        private static void TurnBack(Aircraft a, ref bool __result, ref GlobalPosition destination, ref float throttle)
        {
            try
            {
                if (a == null || !field.Half(out Spot half)) return;
                if (!courses.TryGetValue(a, out Course course))
                {
                    foreach (Aircraft gone in courses.Keys.Where(jet => jet == null || jet.disabled).ToList()) courses.Remove(gone);
                    courses[a] = course = new Course();
                }
                if (Time.time >= course.NextLook)
                {
                    course.NextLook = Time.time + LookEvery;
                    Look(a, course, half);
                }
                if (!course.Back) return;
                __result = true;
                throttle = 0.85f;
                destination = Around(a, course.Middle);
            }
            catch (Exception ex) { Report(ex); }
        }

        private static void Look(Aircraft a, Course course, Spot half)
        {
            object enc = aces.Encounter(a);
            // The mod asks for ordinary aircraft too, and answers with its main squadron for those. A convoy has its own course across the map.
            if (aces.Member(enc, a) == null || aces.Convoy(enc)) { course.Back = false; return; }
            Aircraft target = aces.Attacks(a) ? null : targetOf(a);
            Spot at = Battlefield.At(a);
            Spot? there = target == null || target.disabled ? (Spot?)null : Battlefield.At(target);
            course.Back = BorderRule.TurnBack(at, there, half, course.Back);
            if (!course.Back) return;
            Hunt hunt = HuntOf(enc);
            if (!hunt.Placed || Time.time >= hunt.NextPlace)
            {
                hunt.Placed = true;
                hunt.NextPlace = Time.time + PlaceEvery;
                hunt.Middle = BorderRule.WaitAt(there ?? at, half, field.Of((FactionHQ)targetSide.GetValue(enc), 0f));
            }
            course.Middle = hunt.Middle;
            if (hunt.Told) return;
            hunt.Told = true;
            log.LogInfo($"{name.GetValue(enc)} turns back at the map's border" +
                (there == null ? "." : $", its target is {BorderRule.Outside(there.Value, half) / 1000f:0} km outside."));
        }

        /// <summary>A point ahead on the circle, at a height clear of the ground.</summary>
        private static GlobalPosition Around(Aircraft a, Spot middle)
        {
            GlobalPosition at = a.GlobalPosition();
            double bearing = Math.Atan2(at.x - middle.X, at.z - middle.Z) + Math.PI / 6d;
            Vector3 here = a.transform.position;
            float floor = ground(here);
            // The mod answers NaN over the sea, which is at height 0.
            float above = float.IsNaN(floor) ? at.y : here.y - floor;
            // Up if they are low, down only gently: they come back to a fight with that height.
            float climb = Math.Max(Height - above, -200f);
            return new GlobalPosition(middle.X + BorderRule.Circle * (float)Math.Sin(bearing), at.y + climb, middle.Z + BorderRule.Circle * (float)Math.Cos(bearing));
        }

        private static Hunt HuntOf(object enc)
        {
            if (!hunts.TryGetValue(enc, out Hunt hunt)) hunts[enc] = hunt = new Hunt();
            return hunt;
        }

        private static void Report(Exception ex)
        {
            if (failed) return;
            failed = true;
            log.LogWarning($"Aces may chase somebody out of the map: {ex}");
        }

        private static MethodInfo Method(Type type, string method, params Type[] parameters) =>
            AccessTools.DeclaredMethod(type, method, parameters) ?? throw new MissingMethodException(type.Name, method);

        private static FieldInfo Field(Type type, string field) => AccessTools.DeclaredField(type, field) ?? throw new MissingFieldException(type.Name, field);
    }
}
