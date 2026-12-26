using System;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace FastStart
{
    /// <summary>
    /// Shows that mods are still loading. The aircraft mods build their planes inside a single frame of the game,
    /// about half a minute in which it draws nothing and answers no click, so it looked frozen.
    /// </summary>
    internal static class LoadingNotice
    {
        private static string LastStart => Path.Combine(Paths.CachePath, "FastStart", "last-start.txt");

        public static void Install()
        {
            var settings = new ConfigFile(Path.Combine(Paths.ConfigPath, "tanged123.faststart.cfg"), true);
            if (!settings.Bind("Loading", "Show Loading Panel", true,
                "Show a strip with a progress bar along the bottom while mods load, and keep Windows from greying the game out when it is clicked then.").Value) return;

            LoadingPanel.KeepWindowNormal();
            var progress = new LoadingProgress(ReadLastStart());
            var listener = new Listener(progress);
            Logger.Listeners.Add(listener);
            LoadingPanel.Start(() => progress.At(StartupLog.Now), e => Patcher.Log.LogWarning($"loading panel: left out. {e.GetType().Name}: {e.Message}"));
        }

        private static double ReadLastStart()
        {
            try { return double.Parse(File.ReadAllText(LastStart), CultureInfo.InvariantCulture); }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException) { return 0; }
        }

        private static void SaveLastStart(double seconds)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LastStart));
                File.WriteAllText(LastStart, seconds.ToString("F1", CultureInfo.InvariantCulture));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        private sealed class Listener : ILogListener
        {
            private readonly LoadingProgress progress;
            private readonly object gate = new object();

            public Listener(LoadingProgress progress) => this.progress = progress;

            public void LogEvent(object sender, LogEventArgs e)
            {
                bool finished;
                lock (gate) finished = progress.Read(e.Source.SourceName, e.Data?.ToString());
                if (finished) SaveLastStart(StartupLog.Now);
            }

            public void Dispose() { }
        }
    }
}
