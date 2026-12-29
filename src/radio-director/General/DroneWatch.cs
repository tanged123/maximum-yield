using System;
using System.Reflection;
using HarmonyLib;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// The drones of the player's own carrier report in one voice. Listens by reflection to Drone Orders' Calls.Heard; without
    /// that plugin, or without the recordings in packs/drones, nothing is said.
    /// </summary>
    internal static class DroneWatch
    {
        private static readonly DroneCalls calls = new DroneCalls();

        public static void Reset() => calls.Clear();

        /// <summary>Called when every plugin has been loaded, because this one may come first.</summary>
        public static void Install()
        {
            FieldInfo heard = AccessTools.TypeByName("DroneOrders.Calls")?.GetField("Heard");
            if (heard == null) return;
            if (heard.FieldType != typeof(Action<string, int>))
            {
                Plugin.Log.LogWarning("Drone Orders changed: the drones don't report on the radio.");
                return;
            }
            heard.SetValue(null, new Action<string, int>((what, number) => { if (Speech.On) calls.Add(what, number, Speech.Clock); }));
            Plugin.Log.LogInfo("The player's drones report on the radio.");
            FieldInfo from = heard.DeclaringType.GetField("HeardFrom");
            if (from?.FieldType == typeof(Action<Aircraft, string>)) from.SetValue(null, new Action<Aircraft, string>((carrier, what) => Tell.Guard(() => Heard(carrier, what))));
        }

        /// <summary>In the RTS mode the pilot of the carrier tells the commander about its drones, and a loss is marked on the map.</summary>
        private static void Heard(Aircraft carrier, string what)
        {
            string report = RtsWords.Drones(what);
            if (report == null || !RtsWatch.Commanding || !Speech.On || carrier == null || carrier.disabled || !Listener.Side(out FactionHQ ours) || carrier.NetworkHQ != ours) return;
            if (what == "lost") Radio.Report(report, "", carrier, carrier.transform.position);
            if (Speakers.PoolOf(carrier) != null && !AceWatch.IsAce(carrier)) Tell.From(report, carrier);
        }

        /// <summary>Every frame.</summary>
        public static void Update()
        {
            while (Speech.On && calls.Next(Speech.Clock, out string what, out int number))
                Radio.Raise(new Happening("drone." + what) { Unit = number == DroneCalls.Several ? "several" : number.ToString() });
        }
    }
}
