using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Logging;

namespace FastStart
{
    /// <summary>
    /// Writes BepInEx/startup-times.log: every log line of a start with the seconds since the game was launched
    /// and the memory the game holds, for finding what is slow or large. Two minutes after the plugins have
    /// loaded it stops following the log, and adds one line of memory figures every 20 seconds,
    /// and every half second while the game closes.
    /// </summary>
    internal static class StartupLog
    {
        private const double KeepGoing = 120;

        private static readonly object Gate = new object();
        private static readonly StringBuilder Text = new StringBuilder();
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static double offset;
        private static Timer writer;
        private static volatile bool stopped;
        private static string path;

        internal static double Now => offset + Clock.Elapsed.TotalSeconds;

        private static double loadedAt;

        /// <summary>Called as soon as BepInEx looks at this patcher.</summary>
        public static void Begin()
        {
            using (Process process = Process.GetCurrentProcess())
                offset = (DateTime.UtcNow - process.StartTime.ToUniversalTime()).TotalSeconds - Clock.Elapsed.TotalSeconds;
            loadedAt = Now;
        }

        public static void Install()
        {
            path = Path.Combine(Paths.BepInExRootPath, "startup-times.log");
            File.WriteAllText(path, $"# {DateTime.Now:yyyy-MM-dd HH:mm:ss}. Seconds since the game was launched, seconds since the line before, MB of memory held (commit), change in MB, MB of it used by C# objects, source, line.\n");
            Logger.Listeners.Add(new Listener());
            Append("Fast Start", $"In place. BepInEx loaded its patchers {loadedAt:F3} s after the launch.");
            writer = new Timer(_ => Write(), null, 2000, 2000);
        }

        private static double last;
        private static long lastHeld;

        internal static void Add(string source, object data)
        {
            string line = data?.ToString() ?? "";
            int end = line.IndexOfAny(new[] { '\r', '\n' });
            if (end >= 0) line = line.Substring(0, end);
            if (line.Length > 160) line = line.Substring(0, 160);
            if (stopped) return;
            Append(source, line);
        }

        internal static void Append(string source, string line)
        {
            lock (Gate)
            {
                double now = Now;
                long held = Memory.HeldMB();
                Text.Append(now.ToString("F3")).Append('\t').Append((now - last).ToString("F3")).Append('\t')
                    .Append(held).Append('\t').Append(held - lastHeld).Append('\t')
                    .Append(GC.GetTotalMemory(false) >> 20).Append('\t')
                    .Append(source).Append('\t').Append(line).Append('\n');
                last = now;
                lastHeld = held;
            }
        }

        /// <summary>
        /// Called when the game begins to close: a line every half second until the process ends, so the last one
        /// shows how long closing took.
        /// </summary>
        internal static void FollowExit()
        {
            stopped = true;
            Append("Fast Start", "The game is closing.");
            writer.Change(0, 500);
        }

        private static double finish = double.MaxValue;

        private static void Write()
        {
            if (Now > finish && !stopped)
            {
                stopped = true;
                writer.Change(20000, 20000);
            }
            if (stopped) Append("Memory", Memory.Summary());
            string text;
            lock (Gate)
            {
                text = Text.ToString();
                Text.Clear();
            }
            try { if (text.Length > 0) File.AppendAllText(path, text); }
            catch (IOException) { }
        }

        /// <summary>
        /// Unity's own log, which BepInEx can't always pass on. Reached by reflection: this assembly loads
        /// before Unity's and must not refer to it.
        /// </summary>
        private static void ListenToUnity()
        {
            Type application = Type.GetType("UnityEngine.Application, UnityEngine.CoreModule");
            EventInfo log = application?.GetEvent("logMessageReceivedThreaded");
            if (log == null) return;
            MethodInfo handler = typeof(StartupLog).GetMethod(nameof(OnUnityLog), BindingFlags.NonPublic | BindingFlags.Static)
                .MakeGenericMethod(log.EventHandlerType.GetMethod("Invoke").GetParameters().Last().ParameterType);
            log.AddEventHandler(null, Delegate.CreateDelegate(log.EventHandlerType, handler));
        }

        private static void OnUnityLog<T>(string message, string stack, T type) => Add("Unity", message);

        private sealed class Listener : ILogListener
        {
            public void LogEvent(object sender, LogEventArgs e)
            {
                if (stopped) return;
                Add(e.Source.SourceName, e.Data);
                if (e.Source.SourceName != "BepInEx" || !(e.Data is string text) || text != "Chainloader startup complete") return;
                finish = Now + KeepGoing;
                try { MemoryCensus.Install(); }
                catch (Exception ex) { Patcher.Log.LogWarning($"memory census: left out. {ex.Message}"); }
                try { ListenToUnity(); }
                catch (Exception ex) { Patcher.Log.LogWarning($"startup times: Unity's log is left out. {ex.Message}"); }
                try { SongStreams.Install(); }
                catch (Exception ex) { Patcher.Log.LogWarning($"songs: not sped up. {ex.GetType().Name}: {ex.Message}"); }
                try { QuickExit.ListenForQuit(); }
                catch (Exception ex) { Patcher.Log.LogWarning($"closing the game: not sped up. {ex.GetType().Name}: {ex.Message}"); }
                BuildOnce.Finish();
                Patcher.Install("the F-4E's weapons", PhantomWeapons.Install);
                Patcher.Install("the Poeing planes' models", ModelReader.Install);
                PatchTimes.Report();
            }

            public void Dispose() { }
        }
    }
}
