using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace SmoothFrames
{
    /// <summary>
    /// The F-4E decides which weapons it can carry by looking for hundreds of words in each weapon's names and description,
    /// without regard to upper and lower case. It does that for all weapons of all mods when the first one is picked in the
    /// hangar (2.2 of 3 seconds), and for its own 570 each time one is picked (most of 0.4 seconds). Here each weapon's texts
    /// are put in upper case once, and the words are then found with a plain comparison. The answers stay the same.
    /// </summary>
    internal static class PhantomWords
    {
        private const string Loader = "F4PhantomMod.F4Loader", Search = "HasKw";

        /// <summary>Between two texts, so that no word is found across them. No keyword holds it.</summary>
        private const char Border = '\0';

        /// <summary>What the mod's own search reads. If a new version reads anything else, it keeps its own search.</summary>
        private static readonly string[] Reads = { "jsonKey", "get_name", "mountName", "weaponName", "shortName", "description" };

        private static readonly Dictionary<WeaponMount, Texts> Known = new Dictionary<WeaponMount, Texts>();
        private static readonly Dictionary<string, string> Words = new Dictionary<string, string>();

        public static void Install(Harmony harmony)
        {
            Type loader = SceneSearch.FindType(Loader);
            if (loader == null) return; // not installed
            MethodInfo search = AccessTools.DeclaredMethod(loader, Search, new[] { typeof(WeaponMount), typeof(string[]) }) ?? throw new MissingMethodException(Loader, Search);
            string[] reads = ReadBy(search);
            if (!reads.OrderBy(name => name).SequenceEqual(Reads.OrderBy(name => name)))
                throw new NotSupportedException("It now reads " + string.Join(", ", reads) + ".");
            harmony.Patch(search, prefix: new HarmonyMethod(typeof(PhantomWords), nameof(Find)));
            Plugin.Log.LogInfo("The F-4E finds the weapons it can carry with a shorter search.");
        }

        /// <summary>The names of the texts a method reads from a weapon.</summary>
        internal static string[] ReadBy(MethodBase method) => PatchProcessor.ReadMethodBody(method)
            .Select(step => step.Value is FieldInfo field && field.FieldType == typeof(string) ? field.Name
                : step.Value is MethodInfo called && called.Name == "get_name" ? called.Name : null)
            .Where(name => name != null).Distinct().ToArray();

        private static bool Find(WeaponMount __0, string[] __1, ref bool __result)
        {
            __result = false;
            if (__0 == null || __1 == null || __1.Length == 0) return false;
            WeaponInfo info = __0.info;
            bool described = info != null;
            if (!Known.TryGetValue(__0, out Texts texts)) Known[__0] = texts = new Texts();
            __result = texts.Contain(__1, __0.jsonKey, __0.name, __0.mountName,
                described ? info.weaponName : null, described ? info.shortName : null, described ? info.description : null);
            return false;
        }

        /// <summary>The six texts of one weapon, joined and in upper case.</summary>
        internal sealed class Texts
        {
            private string key, name, mount, weapon, brief, description, joined;

            /// <summary>Whether one of the words is in one of the texts. Other mods rename weapons, so changed texts are joined anew.</summary>
            public bool Contain(string[] words, string key, string name, string mount, string weapon, string brief, string description)
            {
                if (joined == null || key != this.key || name != this.name || mount != this.mount || weapon != this.weapon || brief != this.brief || description != this.description)
                {
                    this.key = key;
                    this.name = name;
                    this.mount = mount;
                    this.weapon = weapon;
                    this.brief = brief;
                    this.description = description;
                    joined = string.Join(Border.ToString(), key, name, mount, weapon, brief, description).ToUpperInvariant();
                }
                foreach (string word in words)
                    if (!string.IsNullOrEmpty(word) && joined.IndexOf(Upper(word), StringComparison.Ordinal) >= 0) return true;
                return false;
            }
        }

        private static string Upper(string word)
        {
            if (!Words.TryGetValue(word, out string upper)) Words[word] = upper = word.ToUpperInvariant();
            return upper;
        }
    }
}
