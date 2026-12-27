using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using HarmonyLib;
using Newtonsoft.Json;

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
        /// <summary>What the names of these voices begin with inside Overwatch.</summary>
        private const string Mark = "own-pilot:";

        /// <summary>What Overwatch puts before the name of a recorded voice.</summary>
        private const string Pool = "__radio_pool__:";

        private static PilotPack pack;
        private static string folder;
        private static Type lineType;
        private static MethodInfo recipeOf;
        private static FieldInfo voice, key, text, file, sha, aircraft, recipe;

        public static void Install(Harmony harmony, string packs)
        {
            folder = Path.Combine(packs, "pilots");
            string list = Path.Combine(folder, "pilots.json");
            if (!File.Exists(list)) return;
            Type cast = AccessTools.TypeByName("Overwatch.Audio.ProductionCast");
            Type library = AccessTools.TypeByName("Overwatch.Speech.RecordedRadioLibrary");
            if (cast == null || library == null) return; // Overwatch isn't installed

            MethodInfo calling = AccessTools.Method(cast, "CapturedPilotVoice", new[] { typeof(string) });
            MethodInfo assigned = AccessTools.Method(cast, "AssignedVoice", new[] { typeof(string), typeof(string) });
            MethodInfo pick = AccessTools.Method(library, "TryPickFresh");
            MethodInfo has = AccessTools.Method(library, "HasMatching");
            if (calling?.ReturnType != typeof(string) || assigned?.ReturnType != typeof(string) || !IsPick(pick) || !IsHas(has) || !FindLine(pick))
            {
                Plugin.Log.LogWarning("Overwatch changed: its pilots keep its own voices.");
                return;
            }
            pack = PilotPack.Parse(File.ReadAllText(list), new Random());
            harmony.Patch(calling, postfix: new HarmonyMethod(typeof(PilotVoices), nameof(OwnCaller)));
            harmony.Patch(assigned, postfix: new HarmonyMethod(typeof(PilotVoices), nameof(OwnVictim)));
            harmony.Patch(pick, prefix: new HarmonyMethod(typeof(PilotVoices), nameof(Pick)));
            harmony.Patch(has, prefix: new HarmonyMethod(typeof(PilotVoices), nameof(Has)));
            Plugin.Log.LogInfo($"{pack.Voices} pilots of our own on Overwatch's radio, for {pack.Callsigns} callsigns.");
            new Thread(Prepare) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Pilots' recordings" }.Start();
        }

        public static bool Knows(string callsign) => pack != null && pack.Knows(callsign);

        private static bool IsPick(MethodInfo pick)
        {
            ParameterInfo[] args = pick?.GetParameters();
            return args?.Length == 5 && args[0].ParameterType == typeof(string) && args[1].ParameterType == typeof(string) && args[4].IsOut && pick.ReturnType == typeof(bool);
        }

        private static bool IsHas(MethodInfo has)
        {
            ParameterInfo[] args = has?.GetParameters();
            return args?.Length == 3 && args[0].ParameterType == typeof(string) && args[1].ParameterType == typeof(string) && has.ReturnType == typeof(bool);
        }

        private static bool FindLine(MethodInfo pick)
        {
            lineType = pick.GetParameters()[4].ParameterType.GetElementType();
            FieldInfo Field(string name) => AccessTools.Field(lineType, name);
            voice = Field("Voice");
            key = Field("Key");
            text = Field("Text");
            file = Field("File");
            sha = Field("Sha256");
            aircraft = Field("Aircraft");
            recipe = Field("Recipe");
            if (recipe == null || new[] { voice, key, text, file, sha, aircraft }.Any(f => f?.FieldType != typeof(string))) return false;
            recipeOf = AccessTools.Method(recipe.FieldType, "TryLoad",
                new[] { typeof(string), typeof(string), recipe.FieldType.MakeByRefType(), typeof(Func<string, bool>) });
            return recipeOf != null;
        }

        /// <summary>Overwatch asks who speaks for a callsign, null if it has nobody.</summary>
        private static void OwnCaller(string __0, ref string __result)
        {
            if (pack.Knows(__0)) __result = Pool + Mark + __0;
        }

        /// <summary>The same for a unit that is hit by its own side.</summary>
        private static void OwnVictim(string __0, string __1, ref string __result)
        {
            if (__0 == "air" && pack.Knows(__1)) __result = Mark + __1;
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
            callsign = name is string s && s.StartsWith(Mark, StringComparison.Ordinal) ? s.Substring(Mark.Length) : null;
            return callsign != null;
        }

        /// <summary>The call as a line of Overwatch's catalogue, null if a recording is missing.</summary>
        private static object Line(string callsign, string occasion, PilotPack.Call call)
        {
            string row = JsonConvert.SerializeObject(new Dictionary<string, string>
            {
                ["part_count"] = "2",
                ["part0_file"] = call.Name.File, ["part0_sha256"] = Hash(call.Name.File),
                ["part1_file"] = call.Phrase.File, ["part1_sha256"] = Hash(call.Phrase.File)
            });
            var args = new object[] { folder, row, null, null };
            if (!(bool)recipeOf.Invoke(null, args) || args[2] == null) return null;
            object line = Activator.CreateInstance(lineType, true);
            voice.SetValue(line, Mark + callsign);
            key.SetValue(line, occasion);
            text.SetValue(line, $"{call.Name.Text}. {call.Phrase.Text}");
            file.SetValue(line, Path.Combine(folder, call.Phrase.File));
            sha.SetValue(line, Hash(call.Phrase.File));
            aircraft.SetValue(line, callsign);
            recipe.SetValue(line, args[2]);
            return line;
        }

        private static readonly ConcurrentDictionary<string, string> hashes = new ConcurrentDictionary<string, string>();

        /// <summary>
        /// Takes the checksums of all recordings beside the game's own work, and makes one call for nobody, because the first
        /// call is the slowest. Done while a pilot calls, reading the two files held up the picture by up to 40 ms.
        /// </summary>
        private static void Prepare()
        {
            try
            {
                Stopwatch watch = Stopwatch.StartNew();
                Line("Nobody", "none", pack.Any());
                foreach (string name in pack.Files) Hash(name);
                Plugin.Log.LogInfo($"{hashes.Count} recordings of the pilots prepared in {watch.ElapsedMilliseconds} ms, beside the game.");
            }
            catch (Exception e)
            {
                // Each call then prepares its own recordings.
                Plugin.Log.LogWarning("The pilots' recordings couldn't be prepared: " + e.Message);
            }
        }

        /// <summary>Overwatch only plays a file whose checksum it was given.</summary>
        private static string Hash(string name)
        {
            if (hashes.TryGetValue(name, out string known)) return known;
            using (SHA256 sums = SHA256.Create())
            {
                var hex = new StringBuilder();
                foreach (byte b in sums.ComputeHash(File.ReadAllBytes(Path.Combine(folder, name)))) hex.Append(b.ToString("x2"));
                return hashes[name] = hex.ToString();
            }
        }
    }
}
