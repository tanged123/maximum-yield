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
    /// A folder of our recordings, in the form in which Overwatch plays its own: a line of its catalogue, made of one or more
    /// files with their checksums.
    /// </summary>
    internal sealed class OwnRecordings
    {
        /// <summary>What the names of our voices begin with inside Overwatch.</summary>
        public const string Mark = "own-pilot:";

        /// <summary>What a line says about itself. Overwatch fills in more, which a copy keeps.</summary>
        public static readonly string[] Facts = { "Voice", "Key", "Text", "Aircraft", "Delivery", "Location", "Status" };

        private static Type lineType;
        private static MethodInfo recipeOf, copy;
        private static FieldInfo file, sha, recipe, slot;
        private static readonly Dictionary<string, FieldInfo> facts = new Dictionary<string, FieldInfo>();

        private readonly string folder;
        private readonly ConcurrentDictionary<string, string> hashes = new ConcurrentDictionary<string, string>();

        public OwnRecordings(string folder) => this.folder = folder;

        /// <summary>How many recordings are ready to be played.</summary>
        public int Prepared => hashes.Count;

        /// <summary>
        /// Finds Overwatch's method that picks a recording, whose last argument is the line. Null if Overwatch isn't as expected.
        /// </summary>
        public static MethodInfo FindPick(Type library)
        {
            MethodInfo pick = AccessTools.Method(library, "TryPickFresh");
            ParameterInfo[] args = pick?.GetParameters();
            if (args?.Length != 5 || pick.ReturnType != typeof(bool) || !args[4].IsOut) return null;
            if (args[0].ParameterType != typeof(string) || args[1].ParameterType != typeof(string)) return null;
            if (!args[2].ParameterType.IsAssignableFrom(typeof(Dictionary<string, string>))) return null;

            lineType = args[4].ParameterType.GetElementType();
            foreach (string fact in Facts) facts[fact] = AccessTools.Field(lineType, fact);
            file = AccessTools.Field(lineType, "File");
            sha = AccessTools.Field(lineType, "Sha256");
            recipe = AccessTools.Field(lineType, "Recipe");
            slot = AccessTools.Field(lineType, "PlayerSlot");
            copy = AccessTools.Method(typeof(object), "MemberwiseClone");
            if (recipe == null || slot?.FieldType != typeof(int) || facts.Values.Concat(new[] { file, sha }).Any(f => f?.FieldType != typeof(string))) return null;
            recipeOf = AccessTools.Method(recipe.FieldType, "TryLoad",
                new[] { typeof(string), typeof(string), recipe.FieldType.MakeByRefType(), typeof(Func<string, bool>) });
            return recipeOf == null ? null : pick;
        }

        public static string Fact(object line, string name) => (string)facts[name].GetValue(line);

        public static void Tell(object line, string name, string value) => facts[name].SetValue(line, value);

        /// <summary>
        /// A line that plays these files one after the other. It is new, or a copy of Overwatch's line with everything that
        /// Overwatch knows about it. Null if Overwatch doesn't take the files.
        /// </summary>
        public object Line(string voice, string text, object original, params string[] files)
        {
            object parts = null;
            if (files.Length > 1)
            {
                var row = new Dictionary<string, string> { ["part_count"] = files.Length.ToString() };
                for (int i = 0; i < files.Length; i++)
                {
                    row[$"part{i}_file"] = files[i];
                    row[$"part{i}_sha256"] = Hash(files[i]);
                }
                var args = new object[] { folder, JsonConvert.SerializeObject(row), null, null };
                if (!(bool)recipeOf.Invoke(null, args) || args[2] == null) return null;
                parts = args[2];
            }
            object line = original == null ? Activator.CreateInstance(lineType, true) : copy.Invoke(original, null);
            Tell(line, "Voice", Mark + voice);
            Tell(line, "Text", text);
            string last = files[files.Length - 1];
            file.SetValue(line, Path.Combine(folder, last));
            sha.SetValue(line, Hash(last));
            recipe.SetValue(line, parts);
            slot.SetValue(line, 0); // Overwatch would otherwise cut its recording of the player's callsign into ours
            return line;
        }

        /// <summary>
        /// Takes the checksums of all recordings beside the game's own work, and makes one call for nobody, because the first
        /// call is the slowest. Done while somebody calls, reading the files held up the picture by up to 40 ms.
        /// </summary>
        public void Prepare(string whose, IEnumerable<string> files, params string[] example)
        {
            new Thread(() =>
            {
                try
                {
                    Stopwatch watch = Stopwatch.StartNew();
                    Line("Nobody", "", null, example);
                    foreach (string name in files) Hash(name);
                    Plugin.Log.LogInfo($"{hashes.Count} recordings of the {whose} prepared in {watch.ElapsedMilliseconds} ms, beside the game.");
                }
                catch (Exception e)
                {
                    // Each call then prepares its own recordings.
                    Plugin.Log.LogWarning($"The {whose}' recordings couldn't be prepared: {e.Message}");
                }
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Recordings of the " + whose }.Start();
        }

        /// <summary>Overwatch only plays a file whose checksum it was given.</summary>
        private string Hash(string name)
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
