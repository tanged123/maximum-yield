using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json;

namespace AceTiers
{
    /// <summary>A track for squadrons without music of their own. Its files are in a folder of its name.</summary>
    internal sealed class SharedTheme
    {
        [JsonProperty("name")] internal string Name;
        [JsonProperty("tier")] internal int Tier;
        /// <summary>Seconds between the beats that an intro is cut to, and where in the loop the first one is.</summary>
        [JsonProperty("beat")] internal float Beat;
        [JsonProperty("firstBeat")] internal float FirstBeat;
    }

    /// <summary>
    /// Fight music for the squadrons that the mod makes up, by tier. NO Aces High plays it like a squadron's own. Music that the
    /// player has put into the mod's Music folder goes first.
    /// </summary>
    internal static class SharedThemes
    {
        private const string List = "themes.json";
        /// <summary>The mod's name for each part of the music, and our file for it.</summary>
        private static readonly Dictionary<string, string> files = new Dictionary<string, string> { ["intro"] = "intro.ogg", ["loop"] = "theme.ogg", ["outro"] = "outro.ogg" };
        private static readonly string[] playable = { ".ogg", ".wav", ".mp3" };

        private static ManualLogSource log;
        private static string folder;
        private static List<SharedTheme> themes = new List<SharedTheme>();
        private static ConditionalWeakTable<object, SharedTheme> chosen = new ConditionalWeakTable<object, SharedTheme>();
        private static readonly Random random = new Random();
        /// <summary>What was played since a tier last ran out of themes, and the newest of all.</summary>
        private static readonly HashSet<string> heard = new HashSet<string>();
        private static string last;
        private static FieldInfo def, squadronFolder, tier, path;
        private static Type track;
        private static Func<string> playersMusic;

        /// <param name="where">The folder that holds a folder for each theme. Themes whose files are missing are left out.</param>
        internal static void Apply(Harmony harmony, Assembly acesHigh, string where, ManualLogSource logger)
        {
            log = logger;
            folder = where;
            Type music = acesHigh.GetType("NOAcesHigh.Music", true), flight = acesHigh.GetType("NOAcesHigh.ActiveEncounter", true);
            FieldInfo Field(Type type, string name) => AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.Name, name);
            track = AccessTools.Inner(music, "TrackRef") ?? throw new TypeLoadException("Music.TrackRef");
            path = Field(track, "Path");
            def = Field(flight, "Def");
            tier = Field(flight, "Tier");
            squadronFolder = Field(acesHigh.GetType("NOAcesHigh.SquadronDef", true), "Folder");
            MethodInfo find = AccessTools.DeclaredMethod(music, "Find") ?? throw new MissingMethodException("Music", "Find");
            MethodInfo own = AccessTools.DeclaredPropertyGetter(music, "Folder") ?? throw new MissingMethodException("Music", "Folder");
            playersMusic = (Func<string>)Delegate.CreateDelegate(typeof(Func<string>), own);

            themes = Read().Where(theme => files.Values.All(file => File.Exists(Path.Combine(folder, theme.Name, file)))).ToList();
            chosen = new ConditionalWeakTable<object, SharedTheme>();
            if (themes.Count == 0) return;
            harmony.Patch(find, postfix: new HarmonyMethod(typeof(SharedThemes), nameof(Fill)));
            log.LogInfo($"{themes.Count} themes for squadrons without music of their own.");
        }

        internal static List<SharedTheme> Read()
        {
            using (var reader = new StreamReader(typeof(SharedThemes).Assembly.GetManifestResourceStream(List)))
                return JsonConvert.DeserializeObject<List<SharedTheme>>(reader.ReadToEnd());
        }

        /// <summary>The theme that this squadron fights to, or null when it has other music or none. It stays the same for the whole fight.</summary>
        internal static SharedTheme For(object encounter)
        {
            if (themes.Count == 0 || encounter == null) return null;
            if (chosen.TryGetValue(encounter, out SharedTheme theme)) return theme;
            object squadron = def.GetValue(encounter);
            if (squadron != null && string.IsNullOrEmpty((string)squadronFolder.GetValue(squadron)) && !HasMusic(playersMusic()))
            {
                int level = Math.Max(1, Math.Min(3, (int)tier.GetValue(encounter)));
                theme = Next(themes.Where(one => one.Tier == level).ToList());
            }
            chosen.Add(encounter, theme);
            return theme;
        }

        /// <summary>A random theme that wasn't heard yet. Once all of them were, they start again, but not with the newest.</summary>
        private static SharedTheme Next(List<SharedTheme> tierThemes)
        {
            if (tierThemes.Count == 0) return null;
            if (tierThemes.All(one => heard.Contains(one.Name))) heard.ExceptWith(tierThemes.Select(one => one.Name));
            List<SharedTheme> fit = tierThemes.Where(one => !heard.Contains(one.Name)).ToList();
            if (fit.Count > 1) fit.RemoveAll(one => one.Name == last);
            SharedTheme next = fit[random.Next(fit.Count)];
            heard.Add(next.Name);
            last = next.Name;
            return next;
        }

        private static bool HasMusic(string where) => Directory.Exists(where)
            && Directory.EnumerateFiles(where, "*", SearchOption.AllDirectories).Any(file => playable.Contains(Path.GetExtension(file).ToLowerInvariant()));

        /// <summary>The mod looks for a part of a squadron's music and has found none.</summary>
        private static void Fill(object enc, string slot, ref object __result)
        {
            if (__result != null || !files.TryGetValue(slot, out string file)) return;
            try
            {
                SharedTheme theme = For(enc);
                if (theme == null) return;
                object found = Activator.CreateInstance(track, true);
                path.SetValue(found, Path.Combine(folder, theme.Name, file));
                __result = found;
            }
            catch (Exception ex)
            {
                themes.Clear();
                log.LogError($"Squadrons without music of their own fight in silence: {ex}");
            }
        }
    }
}
