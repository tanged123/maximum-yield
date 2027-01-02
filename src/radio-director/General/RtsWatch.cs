using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// The RTS mode: units answer the player's orders, the operations room reports, and the enemy commander comments.
    /// Listens by reflection to Theater Command's CommandFeed.Raised; without that mod, or before 0.12.0, it stays quiet.
    /// </summary>
    internal static class RtsWatch
    {
        private const float ReportEvery = 480f; // seconds between two words on how the battle goes

        private static bool commanding;
        private static float reported;
        private static Func<string> subject; // what Theater Command's event is about, if it says so

        /// <summary>Whether the player has given an order in this mission.</summary>
        public static bool Commanding => commanding;

        public static void Reset() => commanding = false;

        /// <summary>Called when every plugin has been loaded, because this one may come first.</summary>
        public static void Install()
        {
            EventInfo raised = AccessTools.TypeByName("GroundControlRts.CommandFeed")?.GetEvent("Raised");
            if (raised == null) return;
            if (raised.EventHandlerType != typeof(Action<string, Unit, Vector3, FactionHQ>))
            {
                Plugin.Log.LogWarning("Theater Command changed: nobody will answer orders on the radio.");
                return;
            }
            raised.AddEventHandler(null, new Action<string, Unit, Vector3, FactionHQ>(Heard));
            MethodInfo about = AccessTools.PropertyGetter(raised.DeclaringType, "Subject"); // since 0.20.0
            if (about != null && about.IsStatic && about.ReturnType == typeof(string)) subject = (Func<string>)Delegate.CreateDelegate(typeof(Func<string>), about);
            Plugin.Log.LogInfo("Units answer orders in the RTS mode.");
        }

        private static void Heard(string what, Unit unit, Vector3 position, FactionHQ side) => Tell.Guard(() =>
        {
            if (!Speech.On || !Listener.Side(out FactionHQ ours)) return;
            if (!commanding && what.StartsWith("order.", StringComparison.Ordinal))
            {
                commanding = true;
                reported = Speech.Clock;
                Tell.ByCommand(RtsWords.Start);
            }
            string name = subject?.Invoke();
            string answer = RtsWords.Answer(what), report = RtsWords.Report(what, side == null || side == ours, name);
            bool speaks = unit != null && !unit.disabled && Speakers.PoolOf(unit) != null && !Uncrewed.Is(unit.definition) && !AceWatch.IsAce(unit);
            if (speaks && SquadWatch.IsSquad(unit) && SquadWords.Instead(answer ?? report ?? "") is string own && Radio.Listens(own))
            {
                Tell.From(own, unit, SquadWords.Kind(unit.definition.jsonKey));
                return;
            }
            if (answer != null && speaks) Tell.From(answer, unit, Called(unit));
            else if (report == null) return;
            else if (what == "unit.ready")
            {
                if (speaks) Tell.From(report, unit, Called(unit)); // a newcomer checks in, or nobody does
            }
            else if (what == "base.attacked" && UnityEngine.Random.Range(0, 2) == 0 && Speakers.Near(position, Pool.Ground, ours, false, 6000f) is var crews && crews.Count > 0)
                Tell.From(report, crews[0]);
            else
            {
                var building = unit == null ? null : unit.definition as BuildingDefinition;
                Tell.ByCommand(report, RtsWords.Subject(name) ?? RtsWords.Subject(building == null ? null : building.buildingType.ToString()));
            }
        });

        /// <summary>What a unit's own lines call it, or null.</summary>
        internal static string Called(Unit unit)
        {
            if (unit is Aircraft aircraft)
            {
                Pilot pilot = aircraft.pilots.Length > 0 ? aircraft.pilots[0] : null;
                return pilot == null ? null : pilot.pilotType == Pilot.PilotType.Helo ? "heli" : pilot.pilotType == Pilot.PilotType.Plane ? "jet" : null;
            }
            if (unit is Ship) return unit.definition.unitName.Contains("Submarine") ? "sub" : "ship";
            return unit.definition is VehicleDefinition v ? RtsWords.Vehicle(v.vehicleType.ToString()) : null;
        }

        /// <summary>Once a second: now and then a word on how the battle goes, which is 1 for winning and -1 for losing.</summary>
        public static void Look(int verdict)
        {
            if (!commanding || Speech.Clock - reported < ReportEvery) return;
            reported = Speech.Clock;
            Tell.ByCommand(RtsWords.Standing(verdict));
        }

        /// <summary>One of the battle's events happened: the enemy commander may have something to say, if there is one.</summary>
        public static void Also(string name)
        {
            string taunt = commanding ? RtsWords.Taunt(name) : null;
            if (taunt != null) Tell.ByCommand(taunt);
        }
    }
}
