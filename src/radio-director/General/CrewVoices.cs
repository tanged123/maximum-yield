using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Adds ground crews and controllers of our own to Overwatch's radio. Its own stay: only the callsigns in our pack are ours,
    /// and at a tower the two controllers take turns from mission to mission.
    /// </summary>
    /// <remarks>
    /// Overwatch still decides who calls, when and why, and picks one of its lines. That line is then said by our crew in its
    /// own words. Whatever our pack doesn't have stays as Overwatch picked it.
    /// </remarks>
    internal static class CrewVoices
    {
        private static CrewPack pack;
        private static OwnRecordings recordings;

        public static void Install(Harmony harmony, string packs)
        {
            string folder = Path.Combine(packs, "crews");
            string list = Path.Combine(folder, "crews.json");
            if (!File.Exists(list)) return;
            Type library = AccessTools.TypeByName("Overwatch.Speech.RecordedRadioLibrary");
            if (library == null) return; // Overwatch isn't installed
            MethodInfo pick = OwnRecordings.FindPick(library);
            if (pick == null)
            {
                Plugin.Log.LogWarning("Overwatch changed: its ground crews and towers keep its own voices.");
                return;
            }
            pack = CrewPack.Parse(File.ReadAllText(list), new Random());
            recordings = new OwnRecordings(folder);
            harmony.Patch(pick, postfix: new HarmonyMethod(typeof(CrewVoices), nameof(Picked)));
            Plugin.Log.LogInfo($"{pack.Crews} ground crews of our own on Overwatch's radio, and controllers for {pack.Towers} towers.");
            string any = pack.Files.First();
            recordings.Prepare("ground crews", pack.Files, any, any);
        }

        public static bool Knows(string callsign) => pack != null && pack.Knows(callsign);

        /// <summary>Which of our voices speaks under this callsign, or null.</summary>
        public static string VoiceOf(string callsign) => pack?.VoiceOf(callsign);

        public static void NewMission() => pack?.NewMission();

        /// <summary>
        /// Overwatch has picked one of its recordings, the last argument. That one can't come as part of __args: Harmony leaves
        /// it out there, because it is an "out" argument.
        /// </summary>
        private static void Picked(IDictionary<string, string> __2, object __3, ref object __4, ref bool __result)
        {
            if (!__result || __4 == null) return;
            object picked = __4;
            try
            {
                string crew = Slot(__2, "ground_callsign");
                if (pack.Knows(crew))
                {
                    string occasion = Occasion(crew, picked);
                    if (occasion == null) return;
                    __4 = Call(crew, occasion, picked, __3 as Delegate);
                    __result = __4 != null;
                    return;
                }
                CrewPack.Clip reply = pack.Reply(Slot(__2, "tower_station"), OwnRecordings.Fact(picked, "Text"), out string controller);
                if (reply != null) __4 = recordings.Line(controller, reply.Text, picked, reply.File) ?? picked;
            }
            catch (Exception e)
            {
                __4 = picked;
                __result = true;
                Plugin.Log.LogWarning($"A crew keeps Overwatch's voice: {e.Message}");
            }
        }

        private static string Slot(IDictionary<string, string> slots, string name) =>
            slots != null && slots.TryGetValue(name, out string value) ? value : null;

        /// <summary>
        /// What our pack calls the occasion of this line: with its status, with how it is said, or neither. Null if our crew
        /// has nothing for it. That includes the lines that name a place, and what others say to the crew.
        /// </summary>
        private static string Occasion(string crew, object line)
        {
            string place = OwnRecordings.Fact(line, "Location"), key = OwnRecordings.Fact(line, "Key");
            if (!string.IsNullOrEmpty(place) && place != "none") return null;
            string[] names = { key + "/" + OwnRecordings.Fact(line, "Status"), key + "/" + OwnRecordings.Fact(line, "Delivery"), key };
            return names.FirstOrDefault(name => pack.Phrases(crew, name).Count > 0);
        }

        /// <summary>
        /// The crew's call. Overwatch may have a condition, so that nobody asks for help twice in the same words. Null if every
        /// phrase fails it, and Overwatch then lets the crew wait, as it does when its own lines run out.
        /// </summary>
        private static object Call(string crew, string occasion, object picked, Delegate fresh)
        {
            CrewPack.Clip name = pack.Name(crew, occasion);
            foreach (CrewPack.Clip phrase in pack.Phrases(crew, occasion))
            {
                object line = recordings.Line(crew, $"{name.Text}. {phrase.Text}", picked, name.File, phrase.File);
                if (line == null) return picked;
                if (fresh != null && !(bool)fresh.DynamicInvoke(line)) continue;
                pack.Said(phrase);
                return line;
            }
            return null;
        }
    }
}
