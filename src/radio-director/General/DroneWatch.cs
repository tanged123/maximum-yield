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
        }

        /// <summary>Every frame.</summary>
        public static void Update()
        {
            while (Speech.On && calls.Next(Speech.Clock, out string what, out int number))
                Radio.Raise(new Happening("drone." + what) { Unit = number == DroneCalls.Several ? "several" : number.ToString() });
        }
    }
}
