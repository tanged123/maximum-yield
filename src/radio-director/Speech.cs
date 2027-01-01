using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace RadioDirector;

/// <summary>Speaks what the <see cref="Director"/> decides: loads the recordings, plays them and shows the captions.</summary>
internal static class Speech
{
    /// <summary>Seconds a line without a recording takes: enough to read it.</summary>
    private static float ReadingTime(string words) => 2f + words.Length * 0.055f;

    internal static readonly Director Director = new Director(Environment.TickCount);
    internal static bool On { get; private set; }

    /// <summary>Seconds that only pass while the game does. The end of a mission halts the game, but not the last words.</summary>
    internal static float Clock { get; private set; }

    internal static bool Talking => On && Clock < until;

    private static readonly List<Script> packs = new List<Script>();
    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static AudioSource source;
    private static float until;
    private static float saved = float.NegativeInfinity; // when the list of heard lines was last written
    private static int loading; // changes with every mission, so that an old load stops

    /// <summary>Reads every pack. One that is broken is left out, with a line in the log that says why.</summary>
    internal static void ReadPacks(string folder)
    {
        packs.Clear();
        if (!Directory.Exists(folder)) return;
        foreach (string file in Directory.GetFiles(folder, "script.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            try
            {
                Script script = Script.Parse(File.ReadAllText(file));
                script.Folder = Path.GetDirectoryName(file);
                // Background talk is for the ears: as captions alone it would only be in the way.
                if (script.Mission == null && Directory.GetFiles(script.Folder, "*.ogg").Length == 0) continue;
                packs.Add(script);
            }
            catch (Exception e) when (e is InvalidDataException || e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Log.LogWarning($"{file} can't be used: {e.Message}");
            }
        }
        Plugin.Log.LogInfo($"{packs.Count} packs: {string.Join(", ", packs.Select(p => p.Mission ?? Path.GetFileName(p.Folder)))}");
    }

    private static string HeardFile => Path.Combine(BepInEx.Paths.CachePath, "tanged123.radiodirector.heard.txt");

    /// <summary>What was heard in earlier sessions, so that a new one doesn't begin with the same lines.</summary>
    internal static void ReadHeard()
    {
        try { if (File.Exists(HeardFile)) Director.Remember(File.ReadAllLines(HeardFile)); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Plugin.Log.LogInfo($"No list of heard lines: {e.Message}"); }
    }

    private static void SaveHeard()
    {
        saved = Clock;
        try
        {
            Directory.CreateDirectory(BepInEx.Paths.CachePath);
            File.WriteAllLines(HeardFile, Director.Heard);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Plugin.Log.LogInfo($"The heard lines can't be kept: {e.Message}"); }
    }

    /// <summary>A mission starts: its scripts listen from now on, and their recordings load.</summary>
    internal static void Begin(MonoBehaviour host, string mission)
    {
        End();
        List<Script> now = packs.FindAll(p => p.Mission == mission || p.Mission == null && Plugin.Reactions.Value != Amount.Off);
        if (now.Count == 0 || !Plugin.Enabled.Value) return;
        Director.ChatterGap = Plugin.Reactions.Value == Amount.Low ? 45f : 12f;
        Director.Who = Battlefield.Tell.Who;
        Director.Wall = () => (DateTime.UtcNow - new DateTime(2020, 1, 1)).TotalSeconds;
        Director.Start(now);
        On = true;
        host.StartCoroutine(Load(now.OrderBy(p => p.Mission == null).ToList(), loading));
    }

    internal static void End()
    {
        if (On) SaveHeard();
        On = false;
        loading++;
        until = 0f;
        if (source) source.Stop();
        foreach (AudioClip clip in clips.Values)
            if (clip) UnityEngine.Object.Destroy(clip);
        clips.Clear();
    }

    /// <summary>After an error: silence until the next mission, whose messages show in the game's message box again.</summary>
    internal static void GiveUp(Exception error)
    {
        Plugin.Log.LogError($"The radio is off until the next mission: {error}");
        End();
    }

    private static IEnumerable<string> Recordings(Script script)
    {
        foreach (Script.Line line in script.Lines.Values)
        {
            string[] voices = line.Voices ?? script.Cast[line.By].Voices;
            if (voices == null || voices.Length == 0) yield return Path.Combine(script.Folder, script.Recording(line, null));
            else
                foreach (string voice in voices) yield return Path.Combine(script.Folder, script.Recording(line, voice));
        }
    }

    /// <summary>In the order of the scripts, a mission's own first, so that its briefing is ready in time.</summary>
    private static IEnumerator Load(List<Script> scripts, int mine)
    {
        float started = Time.realtimeSinceStartup;
        int missing = 0;
        foreach (string file in scripts.SelectMany(Recordings).ToList())
        {
            if (!File.Exists(file))
            {
                missing++;
                continue;
            }
            using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, AudioType.OGGVORBIS))
            {
                ((DownloadHandlerAudioClip)request.downloadHandler).compressed = true; // a mission's lines would take 50 MB unpacked
                yield return request.SendWebRequest();
                if (mine != loading) yield break;
                if (request.result == UnityWebRequest.Result.Success) clips[file] = DownloadHandlerAudioClip.GetContent(request);
                else missing++;
            }
        }
        Plugin.Log.LogInfo($"{clips.Count} recordings ready after {Time.realtimeSinceStartup - started:0.0} s"
                           + (missing > 0 ? $", {missing} missing: those lines are text only" : ""));
    }

    /// <summary>Every frame.</summary>
    internal static void Update(MonoBehaviour host)
    {
        if (!On) return;
        bool halted = Time.timeScale == 0f && GameManager.gameResolution == GameResolution.Ongoing;
        if (source)
            if (halted) source.Pause();
            else source.UnPause();
        if (halted) return;
        Clock += Mathf.Min(Time.unscaledDeltaTime, 1f); // loading a map can take many seconds in one frame
        if (Talking && !Director.Interrupts) return;
        Cue? next = Director.Next(Clock, Radio.Blocked != null && Radio.Blocked());
        if (next != null) Speak(host, next.Value);
    }

    private static void Speak(MonoBehaviour host, Cue cue)
    {
        if (!source)
        {
            source = host.gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.bypassReverbZones = true;
            source.ignoreListenerPause = true; // Update pauses it, and lets the end of a mission be heard
            source.outputAudioMixerGroup = SoundManager.i.InterfaceMixer;
        }
        source.Stop();
        string file = Path.Combine(cue.Script.Folder, cue.Script.Recording(cue.Line, cue.Voice));
        float seconds = ReadingTime(cue.Line.Say);
        string caller = cue.Caller.Replace("{enemy}", Listener.Enemy);
        bool heard = clips.TryGetValue(file, out AudioClip clip) && clip;
        Plugin.Log.LogInfo($"{caller}: {cue.Line.Say}{(heard ? "" : " (text only)")}");
        if (heard)
        {
            seconds = clip.length;
            source.clip = clip;
            source.volume = Plugin.Volume.Value;
            source.Play();
        }
        until = Clock + seconds;
        if (Clock - saved > 30f) SaveHeard(); // the game may be closed without the mission ending
        if (Radio.Caption != null) Radio.Caption(caller, cue.Line.Say, cue.Speaker.Enemy, seconds);
        else SceneSingleton<GameplayUI>.i.GameMessage(caller + ": " + cue.Line.Say);
    }
}
