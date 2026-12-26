using System;
using System.Collections.Generic;
using System.Globalization;

namespace FastStart
{
    /// <summary>
    /// Follows a start through its log lines and says what the loading panel should show. The bar is the time
    /// since the launch against the time the last start took. Written from the game's thread and read from the
    /// panel's.
    /// </summary>
    internal sealed class LoadingProgress
    {
        /// <summary>After this many seconds the panel goes away, whatever the log says.</summary>
        private const double GiveUp = 300;

        private readonly double expected;
        private readonly List<string> plugins = new List<string>();
        private volatile string current = "";
        private volatile bool busy = true, done;

        /// <param name="expected">Seconds the last start took to reach the main menu, or 0 if unknown.</param>
        public LoadingProgress(double expected) => this.expected = expected;

        /// <summary>Takes one log line. True when it is the one that ends the loading.</summary>
        public bool Read(string source, string line)
        {
            if (done || line == null) return false;
            if (source == "BepInEx")
            {
                if (line.StartsWith("Loading [") && line.EndsWith("]")) Add(line.Substring(9, line.Length - 10));
                return false;
            }
            if (source != "Unity Log")
            {
                if (plugins.Contains(source)) current = source;
                return false;
            }
            if (line.Contains("[StartupTimer]"))
            {
                // The game draws its logo between these two and needs no panel.
                if (line.Contains("FirstFrame")) busy = false;
                else if (line.Contains("MainMenu.Awake")) busy = true;
                else if (line.Contains("MainMenu loaded")) return done = true;
                return false;
            }
            // Many mods start their lines with a short name of their own, such as [Su-57].
            int end = line.StartsWith("[") ? line.IndexOf(']') : -1;
            if (end < 5) return false;
            string tag = line.Substring(1, end - 1);
            string plugin = plugins.Find(name => name.IndexOf(tag, StringComparison.OrdinalIgnoreCase) >= 0);
            if (plugin != null) current = plugin;
            return false;
        }

        private void Add(string nameAndVersion)
        {
            int space = nameAndVersion.LastIndexOf(' ');
            current = space > 0 ? nameAndVersion.Substring(0, space) : nameAndVersion;
            plugins.Add(current);
        }

        /// <summary>What to show at <paramref name="now"/> seconds after the launch; null once loading is over.</summary>
        public PanelContent? At(double now)
        {
            if (done || now > GiveUp) return null;
            string seconds = now.ToString("F0", CultureInfo.InvariantCulture);
            return new PanelContent
            {
                Visible = busy,
                Title = "LOADING MODS",
                Left = current,
                Progress = expected > 0 ? (float)Math.Min(0.98, now / expected) : -1,
                Right = expected > now ? $"{seconds} of about {expected.ToString("F0", CultureInfo.InvariantCulture)} s" : $"{seconds} s",
            };
        }
    }
}
