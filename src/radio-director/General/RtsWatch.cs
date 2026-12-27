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
        private static bool commanding;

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
            Plugin.Log.LogInfo("Units answer orders in the RTS mode.");
        }

        private static void Heard(string what, Unit unit, Vector3 position, FactionHQ side) => Tell.Guard(() =>
        {
            if (!Speech.On || !GameManager.GetLocalHQ(out FactionHQ ours)) return;
            if (!commanding && what.StartsWith("order.", StringComparison.Ordinal))
            {
                commanding = true;
                Tell.ByCommand(RtsWords.Start);
            }
            string answer = RtsWords.Answer(what), report = RtsWords.Report(what, side == null || side == ours);
            if (answer != null && unit != null && !unit.disabled && !AceWatch.IsAce(unit)) Tell.From(answer, unit);
            else if (report != null) Tell.ByCommand(report);
        });

        /// <summary>One of the battle's events happened: the enemy commander may have something to say, if there is one.</summary>
        public static void Also(string name)
        {
            string taunt = commanding ? RtsWords.Taunt(name) : null;
            if (taunt != null) Tell.ByCommand(taunt);
        }
    }
}
