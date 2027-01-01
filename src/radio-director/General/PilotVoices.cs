using System;
using System.IO;
using System.Reflection;
using HarmonyLib;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Gives the ordinary pilots on Overwatch's radio voices of our own: two dozen characters, each with phrases that nobody
    /// else says. Every callsign belongs to one of them. A call is two recordings, the callsign and the phrase, which
    /// Overwatch joins as it does with its own.
    /// </summary>
    /// <remarks>
    /// Overwatch still decides who calls and when, and its files stay as they are. A callsign or an event that isn't in our
    /// pack keeps Overwatch's voice.
    /// </remarks>
    internal static class PilotVoices
    {
        /// <summary>What Overwatch puts before the name of a recorded voice.</summary>
        private const string Pool = "__radio_pool__:";

        private static PilotPack pack;
        private static OwnRecordings recordings;

        public static void Install(Harmony harmony, string packs)
        {
            string folder = Path.Combine(packs, "pilots");
            string list = Path.Combine(folder, "pilots.json");
            if (!File.Exists(list)) return;
            Type cast = AccessTools.TypeByName("Overwatch.Audio.ProductionCast");
            Type library = AccessTools.TypeByName("Overwatch.Speech.RecordedRadioLibrary");
            if (cast == null || library == null) return; // Overwatch isn't installed

            MethodInfo calling = AccessTools.Method(cast, "CapturedPilotVoice", new[] { typeof(string) });
            MethodInfo assigned = AccessTools.Method(cast, "AssignedVoice", new[] { typeof(string), typeof(string) });
            MethodInfo pick = OwnRecordings.FindPick(library);
            MethodInfo has = AccessTools.Method(library, "HasMatching");
            if (calling?.ReturnType != typeof(string) || assigned?.ReturnType != typeof(string) || pick == null || !IsHas(has))
            {
                Plugin.Log.LogWarning("Overwatch changed: its pilots keep its own voices.");
                return;
            }
            pack = PilotPack.Parse(File.ReadAllText(list), new Random());
            recordings = new OwnRecordings(folder);
            harmony.Patch(calling, postfix: new HarmonyMethod(typeof(PilotVoices), nameof(OwnCaller)));
            harmony.Patch(assigned, postfix: new HarmonyMethod(typeof(PilotVoices), nameof(OwnVictim)));
            harmony.Patch(pick, prefix: new HarmonyMethod(typeof(PilotVoices), nameof(Pick)));
            harmony.Patch(has, prefix: new HarmonyMethod(typeof(PilotVoices), nameof(Has)));
            Plugin.Log.LogInfo($"{pack.Voices} pilots of our own on Overwatch's radio, for {pack.Callsigns} callsigns.");
            PilotPack.Call any = pack.Any();
            recordings.Prepare("pilots", pack.Files, any.Name.File, any.Phrase.File);
        }

        public static bool Knows(string callsign) => pack != null && pack.Knows(callsign);

        private static bool IsHas(MethodInfo has)
        {
            ParameterInfo[] args = has?.GetParameters();
            return args?.Length == 3 && args[0].ParameterType == typeof(string) && args[1].ParameterType == typeof(string) && has.ReturnType == typeof(bool);
        }

        /// <summary>Whether a callsign, such as "Gopher 1-1", belongs to a drone.</summary>
        internal static bool IsDrone(string callsign)
        {
            int number = callsign == null ? -1 : callsign.LastIndexOf(' ');
            return number > 0 && UnitTables.Uncrewed.Contains(callsign.Substring(0, number));
        }

        /// <summary>Overwatch asks who speaks for a callsign, null if it has nobody. Then it leaves the call out.</summary>
        private static void OwnCaller(string __0, ref string __result)
        {
            if (IsDrone(__0)) __result = null;
            else if (pack.Knows(__0)) __result = Pool + OwnRecordings.Mark + __0;
        }

        /// <summary>The same for a unit that is hit by its own side. For a drone the controller speaks up instead.</summary>
        private static void OwnVictim(string __0, string __1, ref string __result)
        {
            if (__0 == "air" && IsDrone(__1)) __result = null;
            else if (__0 == "air" && pack.Knows(__1)) __result = OwnRecordings.Mark + __1;
        }

        /// <summary>Overwatch picks a recording for one of our voices.</summary>
        private static bool Pick(object[] __args, ref bool __result)
        {
            if (!IsOurs(__args[0], out string callsign)) return true;
            __result = false;
            __args[4] = null;
            try
            {
                if (pack.Next(callsign, (string)__args[1], out PilotPack.Call call)) __args[4] = Line(callsign, (string)__args[1], call);
                __result = __args[4] != null;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"{callsign} stays silent: {e.Message}");
            }
            return false;
        }

        private static bool Has(string __0, string __1, ref bool __result)
        {
            if (!IsOurs(__0, out string callsign)) return true;
            __result = pack.Has(callsign, __1);
            return false;
        }

        private static bool IsOurs(object name, out string callsign)
        {
            callsign = name is string s && s.StartsWith(OwnRecordings.Mark, StringComparison.Ordinal) ? s.Substring(OwnRecordings.Mark.Length) : null;
            return callsign != null;
        }

        /// <summary>The call as a line of Overwatch's catalogue, null if Overwatch doesn't take it.</summary>
        private static object Line(string callsign, string occasion, PilotPack.Call call)
        {
            object line = recordings.Line(callsign, $"{call.Name.Text}. {call.Phrase.Text}", null, call.Name.File, call.Phrase.File);
            if (line == null) return null;
            OwnRecordings.Tell(line, "Key", occasion);
            OwnRecordings.Tell(line, "Aircraft", callsign);
            return line;
        }
    }
}
