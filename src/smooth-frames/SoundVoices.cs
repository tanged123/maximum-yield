using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Unity mixes only a fixed number of sounds at once. When more are playing, it silences the least important ones, which can
    /// be heard as sounds that cut off. Counting them takes about a frame's worth of searching, so it is done rarely and only
    /// while the game runs slowly.
    /// </summary>
    internal static class SoundVoices
    {
        private const int MostCallers = 12;
        private static readonly string[] Complaints = { "Can not play a disabled audio source", "Can't remove AudioSource because" };
        private static readonly HashSet<string> Callers = new HashSet<string>();
        private static int looks;

        /// <summary>What plays at this moment, such as "310 sounds playing, 55 of them silenced (engine 20, gun 9)".</summary>
        public static string Count()
        {
            List<AudioSource> playing = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(s => s.isPlaying).ToList();
            List<AudioSource> silenced = playing.Where(s => s.isVirtual).ToList();
            return $"{playing.Count} sounds playing, {silenced.Count} of them silenced; most of all {Most(playing)}; silenced {Most(silenced)}";
        }

        private static string Most(List<AudioSource> sounds) => sounds.Count == 0 ? "none" : string.Join(", ",
            sounds.GroupBy(s => s.clip ? s.clip.name : "(no recording)").OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} {g.Count()}"));

        /// <summary>Unity's complaints about sounds don't say who caused them. This names each cause once.</summary>
        public static void Listen(string message, string trace, LogType type)
        {
            if (type != LogType.Warning && type != LogType.Error || looks >= 400 || Callers.Count >= MostCallers) return;
            if (!Complaints.Any(c => message.StartsWith(c, StringComparison.Ordinal))) return;
            looks++;
            string caller = string.Join(" < ", new StackTrace(false).GetFrames().Select(f => f.GetMethod())
                .Where(m => m != null && m.DeclaringType != typeof(SoundVoices) && m.DeclaringType?.Namespace?.StartsWith("UnityEngine", StringComparison.Ordinal) != true)
                .Take(3).Select(m => $"{m.DeclaringType?.FullName}.{m.Name}"));
            if (caller.Length > 0 && Callers.Add(caller)) Plugin.Log.LogInfo($"\"{message}\" comes from {caller}.");
        }
    }
}
