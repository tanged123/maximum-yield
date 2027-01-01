using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Plays a squadron's own <see cref="IntroScript"/>, or one for any squadron, in place of NO Aces High's stock shots. The mod still decides
    /// when it is safe to cut away, slows the game down, ends the cut when a missile comes and
    /// lets the player skip it. When no script fits the flight, everything is as the mod made it.
    /// </summary>
    internal static class Intros
    {
        private const float LowFlight = 1500f, OverGround = 15f;
        /// <summary>The card stays this long once the player has the jet back, as long as the mod keeps its own.</summary>
        private const float AfterCut = 0.7f;
        /// <summary>Below this height (m) the jets are left to the mod.</summary>
        private const float LowestMove = 500f;
        /// <summary>Seconds that the FR-88's exhausts take to close before the flame comes.</summary>
        private const float ScramjetStart = 0.9f;
        /// <summary>The radius (m) from which NO Aces High counts an aircraft as large.</summary>
        private const float LargeJet = 13f;

        private static ManualLogSource log;
        internal static ManualLogSource Log => log;
        private static Settings settings;
        private static Mod mod;

        // The one intro that is being prepared or shown.
        private static object plan, encounter;
        private static IntroScript script;
        private static bool speaks, spoke;
        private static int nextLine;
        private static float cut;
        private static readonly IntroSteady steady = new IntroSteady();
        private static IntroShot standFor;
        private static GlobalPosition stand;
        // How the jets fly it, up to which physics step it has seen them, and whether the scramjets are lit.
        private static IntroFlight flight;
        private static float seen;
        private static readonly HashSet<Rigidbody> bodies = new HashSet<Rigidbody>();
        private static bool lit;
        private static string lastShared;
        private static string subtitle;
        private static float subtitleEnds;

        internal static void Apply(Harmony harmony, Assembly acesHigh, Settings chosen, ManualLogSource logger)
        {
            log = logger;
            settings = chosen;
            mod = new Mod(acesHigh);
            HarmonyMethod Own(string name) => new HarmonyMethod(typeof(Intros), name);
            harmony.Patch(mod.PlanFor, postfix: Own(nameof(Prepare)));
            harmony.Patch(mod.Start, postfix: Own(nameof(OnTheBeat)));
            harmony.Patch(mod.UpdateCamera, prefix: Own(nameof(Film)));
            harmony.Patch(mod.UpdatePrewarm, prefix: Own(nameof(Prewarm)));
            harmony.Patch(mod.PlayIntroLine, prefix: Own(nameof(AlreadySpoke)));
            harmony.Patch(mod.Window, postfix: Own(nameof(EntranceTime)));
            harmony.Patch(mod.Fly, prefix: Own(nameof(Steer)));
            harmony.Patch(mod.Deconflict, prefix: Own(nameof(Together)));
            harmony.Patch(mod.DrawCard, prefix: Own(nameof(Draw)));
        }

        /// <summary>The mod plans an intro. The plan becomes ours when the squadron has a script that fits.</summary>
        private static void Prepare(object __result, object enc, bool cinematic)
        {
            try
            {
                if (!cinematic) return;
                plan = script = null;
                if (!settings.OwnIntros || mod.Multiplayer) return;
                List<object> flying = mod.Flying(enc);
                IntroScript read = Own(enc, flying) ?? Shared(enc, flying);
                if (read == null) return;
                plan = __result;
                encounter = enc;
                script = read;
                // A squadron that is back, helps a friend or attacks the ground says something that fits that instead.
                speaks = read.Radio.Count > 0 && mod.FirstHunt(enc);
                spoke = false;
                nextLine = 0;
                standFor = null;
                flight = null;
                seen = -1f;
                lit = false;
                steady.Reset();
                subtitle = null;
                mod.SetShots(plan, read.Entrance ?? "classic");
                Time(0f);
            }
            catch (Exception ex) { GiveUp(ex); }
        }

        /// <summary>The intro in the squadron's folder, or null when there is none for these pilots.</summary>
        private static IntroScript Own(object enc, List<object> flying)
        {
            string folder = mod.Folder(enc);
            string file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, IntroScript.FileName);
            if (file == null || !File.Exists(file)) return null;
            try
            {
                IntroScript read = IntroScript.Read(File.ReadAllText(file));
                string missing = read.Pilots.FirstOrDefault(pilot => flying.All(member => mod.Callsign(member) != pilot));
                if (missing == null) return read;
                log.LogInfo($"{mod.Name(enc)} comes without {missing}, so it gets an intro for any squadron.");
            }
            catch (Exception ex) { log.LogWarning($"{mod.Name(enc)}'s own intro can't be used: {ex.Message}. It gets one for any squadron."); }
            return null;
        }

        /// <summary>One of the intros for any squadron that suits this many jets, but not the last one again. Null when none does.</summary>
        private static IntroScript Shared(object enc, List<object> flying)
        {
            // Helicopters can't fly the moves, and a large aircraft doesn't roll for show.
            if (flying.Any(member => mod.IsHelicopter(mod.Jet(member)))) return null;
            bool large = flying.Any(member => mod.Jet(member).maxRadius > LargeJet);
            List<IntroScript> fit = IntroShelf.Read().Where(one => flying.Count >= one.Fewest && flying.Count <= one.Most
                && !(large && one.Moves.Any(move => move.Rolls != 0f || move.Scissors != 0f))).ToList();
            if (fit.Count == 0) return null;
            if (fit.Count > 1) fit.RemoveAll(one => one.Name == lastShared);
            IntroScript chosen = fit[UnityEngine.Random.Range(0, fit.Count)];
            lastShared = chosen.Name;
            chosen.Cast(flying.Select(mod.Callsign).ToList());
            SharedTheme theme = SharedThemes.For(enc);
            if (theme != null) chosen.KeepTime(theme.Beat, theme.FirstBeat);
            return chosen;
        }

        /// <summary>The intro starts now: cut away on the next beat of the theme, which has been playing for a moment.</summary>
        private static void OnTheBeat()
        {
            try
            {
                if (!Ours) return;
                float theme = mod.ThemeTime;
                Time(theme);
                log.LogInfo($"{mod.Name(encounter)} has {(script.Name == null ? "its own intro" : $"the intro \"{script.Name}\"")}: {script.Shots.Count} shots in {script.Length:0.0} s, cut away {theme + cut:0.00} s into the theme.");
            }
            catch (Exception ex) { GiveUp(ex); }
        }

        private static void Time(float theme)
        {
            cut = script.CutIn(theme);
            mod.SetTimes(plan, cut, cut + script.Card, cut + script.Length);
        }

        private static bool Ours => script != null && ReferenceEquals(mod.CurrentPlan, plan);

        private static bool Film(CameraStateManager cam)
        {
            try
            {
                if (!Ours) return true;
                float seconds = mod.Clock - cut;
                Speak(seconds);
                IntroShot shot = script.ShotAt(seconds);
                mod.Pace(shot.Pace);
                LightScramjets(seconds);
                if (!Look(seconds, Mathf.Min(1f, mod.GameSpeed * shot.Pace), out IntroView view)) return true;
                cam.cameraPivot.localPosition = view.Position.ToGlobalPosition().AsVector3();
                cam.transform.localPosition = Vector3.zero;
                cam.transform.rotation = Quaternion.LookRotation(view.LookAt - cam.transform.position, view.Up);
                cam.mainCamera.fieldOfView = view.FieldOfView;
                cam.cameraVelocity = Vector3.zero;
                return false;
            }
            catch (Exception ex)
            {
                GiveUp(ex);
                return true;
            }
        }

        /// <summary>The mod renders the first shot in secret for a second, so that everything in it is loaded.</summary>
        private static bool Prewarm()
        {
            try
            {
                if (script != null) IntroCard.Warm();
                Camera camera = mod.PrewarmCamera;
                if (script == null || camera == null || !ReferenceEquals(mod.PrimedPlan, plan) || !Look(0f, 1f, out IntroView view)) return true;
                standFor = null; // the flight goes on until the real cut
                steady.Reset();
                camera.transform.position = view.Position;
                camera.transform.rotation = Quaternion.LookRotation(view.LookAt - view.Position, view.Up);
                camera.fieldOfView = view.FieldOfView;
                return false;
            }
            catch (Exception ex)
            {
                GiveUp(ex);
                return true;
            }
        }

        private static bool Look(float seconds, float gameSpeed, out IntroView view)
        {
            view = default;
            List<object> flying = mod.Flying(encounter);
            if (flying.Count == 0) return false;
            IntroShot shot = script.ShotAt(seconds);
            // A pilot who was lost during the intro leaves the shot to the leader.
            Aircraft jet = mod.Jet(flying.FirstOrDefault(member => mod.Callsign(member) == shot.Pilot) ?? flying[0]);
            Vector3 velocity = jet.rb != null ? jet.rb.linearVelocity : jet.transform.forward * 200f;
            Vector3 ahead = velocity.sqrMagnitude > 1f ? velocity : jet.transform.forward;
            var subject = new IntroSubject(jet.transform.position, ahead, Size(jet));
            if (shot.Pilot == null)
            {
                List<Vector3> places = flying.Select(member => mod.Jet(member).transform.position).ToList();
                Vector3 centre = places.Aggregate((a, b) => a + b) / places.Count;
                subject = new IntroSubject(centre, ahead, Mathf.Max(Size(jet) * 2.5f, places.Max(place => Vector3.Distance(place, centre)) + Size(jet)));
            }
            subject = steady.Follow(shot, seconds, jet.transform.position, subject);
            Vector3? standing = null;
            if (shot.Stays)
            {
                if (standFor != shot)
                {
                    standFor = shot;
                    stand = shot.Stand(subject, velocity.magnitude * gameSpeed).ToGlobalPosition();
                }
                standing = stand.ToLocalPosition();
            }
            view = shot.Place(subject, shot.Through(seconds), standing);
            view.Position.y = Mathf.Max(view.Position.y, Ground(jet, view.Position) + OverGround);
            return true;
        }

        /// <summary>
        /// The mod asks here, for each ace and physics step, whether the intro flies the jet. It steers with the same controls that
        /// the mod's own entrances use, and a push keeps the jet in its place, see <see cref="IntroFlight"/>. The ground goes first.
        /// </summary>
        private static bool Steer(Aircraft a, ref bool __result)
        {
            try
            {
                if (!Moving(a, out string pilot)) return true;
                if (!flight.Fly(pilot, mod.Clock - cut, a.radarAlt < LowFlight ? 0f : -1f, out Vector3 rates, out Vector3 push)) return true;
                mod.Turn(a, rates);
                if (a.LocalSim) Push(a, push);
                __result = true;
                return false;
            }
            catch (Exception ex)
            {
                GiveUp(ex);
                return true;
            }
        }

        /// <summary>The mod pulls two aces apart that come within 50 m of each other. In a move they are meant to be that close.</summary>
        private static bool Together(Aircraft a, ref bool __result)
        {
            try
            {
                if (!Moving(a, out string pilot) || script.MoveOf(pilot, mod.Clock - cut) == null || flight.TooClose(pilot)) return true;
                __result = false;
                return false;
            }
            catch (Exception ex)
            {
                GiveUp(ex);
                return true;
            }
        }

        /// <summary>Whether the intro has moves for this jet's flight now, and knows where everybody is.</summary>
        private static bool Moving(Aircraft a, out string pilot)
        {
            pilot = null;
            if (!Ours || script.Moves.Count == 0 || !mod.Playing || mod.Clock < cut || a == null || a.rb == null || a.radarAlt < LowestMove) return false;
            List<object> flying = mod.Flying(encounter).Where(one => mod.Jet(one).rb != null).ToList();
            object member = flying.FirstOrDefault(one => mod.Jet(one) == a);
            if (member == null) return false;
            pilot = mod.Callsign(member);
            if (flight == null) flight = new IntroFlight(script, mod.GameSpeed);
            if (seen == UnityEngine.Time.fixedTime) return true;
            seen = UnityEngine.Time.fixedTime;
            flight.See(seen, flying.Select(one =>
            {
                Aircraft jet = mod.Jet(one);
                Transform body = jet.rb.transform;
                return new IntroJet { Pilot = mod.Callsign(one), Position = body.position.ToGlobalPosition().AsVector3(), Velocity = jet.rb.linearVelocity, Forward = body.forward, Up = body.up, Size = Size(jet) };
            }).ToList());
            return true;
        }

        /// <summary>Every piece of the aircraft gets the same, so nothing pulls at its joints.</summary>
        private static void Push(Aircraft jet, Vector3 push)
        {
            bodies.Clear();
            bodies.Add(jet.rb);
            foreach (UnitPart part in jet.partLookup)
                if (part != null && part.rb != null && !part.IsDetached()) bodies.Add(part.rb);
            foreach (Rigidbody body in bodies) body.AddForce(push, ForceMode.Acceleration);
        }

        /// <summary>Asks the FR-88 for its scramjets early enough that the flame is there when the script wants it.</summary>
        private static void LightScramjets(float seconds)
        {
            if (lit || script.Scramjets == null || seconds < 0f || script.GameTime(seconds, script.ScramjetsAt, mod.GameSpeed) > ScramjetStart) return;
            lit = true;
            object member = mod.Flying(encounter).FirstOrDefault(one => mod.Callsign(one) == script.Scramjets);
            Component scramjet = member == null ? null : mod.Jet(member).GetComponent("Scramjet");
            MethodInfo show = scramjet == null ? null : AccessTools.Method(scramjet.GetType(), "Show", new[] { typeof(float) });
            if (show != null) show.Invoke(scramjet, new object[] { script.GameTime(seconds, script.Length, mod.GameSpeed) });
            else log.LogInfo($"{script.Scramjets} has no scramjets to show.");
        }

        private static float Size(Aircraft jet) => Mathf.Max(jet.definition.length, jet.definition.width, 10f);

        private static float Ground(Aircraft jet, Vector3 at)
        {
            float below = jet.transform.position.y - Mathf.Max(0f, jet.radarAlt);
            if (jet.radarAlt >= LowFlight) return below;
            float there = mod.GroundY(at);
            return float.IsNaN(there) ? below : there;
        }

        private static void Speak(float seconds)
        {
            while (speaks && nextLine < script.Radio.Count && script.Radio[nextLine].At <= seconds)
            {
                IntroLine line = script.Radio[nextLine++];
                spoke = true;
                subtitle = line.Text;
                subtitleEnds = mod.Clock + mod.Say(encounter, line.Pilot, line.Text);
            }
        }

        /// <summary>The leader has said something in the intro, so the mod's line after it is left out.</summary>
        private static bool AlreadySpoke()
        {
            if (!Ours || !spoke) return true;
            mod.LineIsPlayed();
            return false;
        }

        /// <summary>The mod lets the jets fly an entrance at fixed times. Ours comes when the script says.</summary>
        private static void EntranceTime(ref (float start, float end) __result)
        {
            if (!Ours || script.Entrance == null) return;
            float start = cut + script.EntranceAt;
            __result = (start, start + __result.end - __result.start);
        }

        /// <summary>Our card in place of the mod's: each pilot by name, then the squadron. The HUD with its captions is away during the cut.</summary>
        private static bool Draw()
        {
            try
            {
                if (!Ours || !mod.Playing) return true;
                if (Event.current.type != EventType.Repaint) return false;
                float now = mod.Clock, seconds = now - cut;
                if (seconds < 0f) return false;
                int depth = GUI.depth;
                Color before = GUI.color;
                GUI.depth = -1000;
                IntroCard.Vignette(IntroCard.Fade(script.Length - seconds));

                Color colour = mod.Colour(encounter);
                IntroShot shot = script.ShotAt(seconds);
                object pilot = shot.Named ? mod.Flying(encounter).FirstOrDefault(member => mod.Callsign(member) == shot.Pilot) : null;
                if (seconds >= script.Card)
                    IntroCard.Name(mod.Emblem(encounter, now), colour, mod.Name(encounter), mod.Title(encounter), mod.Designation(encounter),
                        seconds - script.Card, IntroCard.Fade(script.Length + AfterCut - seconds));
                else if (pilot != null)
                    IntroCard.Name(mod.Emblem(encounter, now), colour, shot.Pilot, mod.PilotName(pilot) + "  /  " + mod.Jet(pilot).definition.unitName,
                        mod.Designation(encounter), seconds - shot.Start, 1f);
                if (subtitle != null && now < subtitleEnds && mod.Subtitles) IntroCard.Radio(subtitle, IntroCard.Fade(subtitleEnds - now));
                GUI.color = before;
                GUI.depth = depth;
                return false;
            }
            catch (Exception ex)
            {
                GiveUp(ex);
                return true;
            }
        }

        /// <summary>Back to the mod's own camera for the rest of this intro.</summary>
        private static void GiveUp(Exception ex)
        {
            script = null;
            plan = null;
            log.LogError($"An intro of ours failed, NO Aces High's own goes on: {ex}");
        }

        /// <summary>What this uses of NO Aces High, by name because none of it is public. Throws if something is gone.</summary>
        private sealed class Mod
        {
            internal readonly MethodInfo PlanFor, Start, UpdateCamera, UpdatePrewarm, PlayIntroLine, Window, Fly, Deconflict, DrawCard;

            private readonly Type shots;
            private readonly FieldInfo planShots, cutIn, cardAt, cameraEnd, total, currentPlan, primedPlan, prewarm, linePlayed;
            private readonly FieldInfo def, folder, name, title, designation, emblem, members, met, supporting, mission, netId;
            private readonly FieldInfo aircraft, callsign, pilotName, alive, lead;
            private readonly FieldInfo sectionStart, musicState, playingUntil, slowMotion, ownsTime, setScale, subtitles;
            private readonly MethodInfo colourOf, showLocal, readingTime, frameAt;
            private readonly Func<float> clock, now;
            private readonly Func<bool> playing, multiplayer, slowAllowed;
            private readonly Func<Vector3, float> groundY;
            private readonly Func<Aircraft, bool> isHelicopter;
            private readonly Action<Aircraft, Vector3, float, float> applyRates;

            internal Mod(Assembly mod)
            {
                Type Find(string type) => mod.GetType("NOAcesHigh." + type, true);
                FieldInfo Field(Type type, string field) => AccessTools.DeclaredField(type, field) ?? throw new MissingFieldException(type.Name, field);
                MethodInfo Method(Type type, string method) => AccessTools.DeclaredMethod(type, method) ?? throw new MissingMethodException(type.Name, method);
                Func<T> Getter<T>(Type type, string property) =>
                    (Func<T>)Delegate.CreateDelegate(typeof(Func<T>), AccessTools.DeclaredPropertyGetter(type, property) ?? throw new MissingMethodException(type.Name, property));

                Type director = Find("IntroDirector"), introPlan = Find("IntroPlan"), flight = Find("ActiveEncounter"), pilot = Find("AceMember");
                Type music = Find("Music"), chatter = Find("Chatter"), plugin = Find("Plugin");
                shots = Find("IntroShots");
                PlanFor = Method(introPlan, "For");
                Start = Method(director, "Start");
                UpdateCamera = Method(director, "UpdateCamera");
                UpdatePrewarm = Method(director, "UpdatePrewarm");
                PlayIntroLine = Method(director, "PlayIntroLine");
                Window = Method(Find("Entrances"), "Window");
                Fly = Method(Find("Entrances"), "Fly");
                Deconflict = Method(Find("FormationFlying"), "Deconflict");
                DrawCard = Method(Find("TitleCard"), "OnGUI");

                planShots = Field(introPlan, "Shots");
                cutIn = Field(introPlan, "CutIn");
                cardAt = Field(introPlan, "CardAt");
                cameraEnd = Field(introPlan, "CameraEnd");
                total = Field(introPlan, "Total");
                currentPlan = Field(director, "_plan");
                primedPlan = Field(director, "_primedPlan");
                prewarm = Field(director, "_prewarm");
                linePlayed = Field(director, "_linePlayed");
                ownsTime = Field(director, "_ownsTime");
                setScale = Field(director, "_setScale");

                def = Field(flight, "Def");
                folder = Field(Find("SquadronDef"), "Folder");
                name = Field(flight, "SquadronName");
                title = Field(flight, "Title");
                designation = Field(flight, "Designation");
                emblem = Field(flight, "Emblem");
                members = Field(flight, "Members");
                met = Field(flight, "PriorMeetings");
                supporting = Field(flight, "Supporting");
                mission = Field(flight, "Mission");
                netId = Field(flight, "NetId");
                aircraft = Field(pilot, "Aircraft");
                callsign = Field(pilot, "Callsign");
                pilotName = Field(pilot, "PilotName");
                alive = Field(pilot, "Alive");
                lead = Field(pilot, "Lead");

                sectionStart = Field(music, "_sectionStartedAt");
                musicState = Field(music, "_state");
                playingUntil = Field(Find("VoiceLines"), "<PlayingUntil>k__BackingField");
                slowMotion = Field(plugin, "IntroSlowMotion");
                subtitles = Field(plugin, "RadioSubtitles");
                colourOf = Method(chatter, "ColourOf");
                showLocal = Method(chatter, "ShowLocal");
                readingTime = Method(Find("RadioDirector"), "ReadingTime");
                frameAt = Method(Find("Emblem"), "FrameAt");
                clock = Getter<float>(director, "Clock");
                now = Getter<float>(Find("Clock"), "Now");
                playing = Getter<bool>(director, "Playing");
                slowAllowed = Getter<bool>(director, "SlowMotionAllowed");
                multiplayer = Getter<bool>(Find("Session"), "MultiplayerRules");
                groundY = (Func<Vector3, float>)Delegate.CreateDelegate(typeof(Func<Vector3, float>), Method(Find("TerrainTactics"), "GroundY"));
                isHelicopter = (Func<Aircraft, bool>)Delegate.CreateDelegate(typeof(Func<Aircraft, bool>),
                    AccessTools.DeclaredMethod(Find("Helos"), "Is", new[] { typeof(Aircraft) }) ?? throw new MissingMethodException("Helos", "Is"));
                applyRates = (Action<Aircraft, Vector3, float, float>)Delegate.CreateDelegate(
                    typeof(Action<Aircraft, Vector3, float, float>), Method(Find("PostStall"), "ApplyRates"));
            }

            internal float Clock => clock();
            internal bool Playing => playing();
            internal bool Multiplayer => multiplayer();
            internal bool Subtitles => ((ConfigEntry<bool>)subtitles.GetValue(null)).Value;
            internal float GameSpeed => slowAllowed() ? Mathf.Clamp(((ConfigEntry<float>)slowMotion.GetValue(null)).Value, 0.05f, 1f) : 1f;
            /// <summary>
            /// Runs the game faster or slower than the mod's slow motion, within the cut only: the mod keeps what is set here and goes back
            /// to full speed at the end, provided that its own note of the speed is right.
            /// </summary>
            internal void Pace(float pace)
            {
                if (!(bool)ownsTime.GetValue(null)) return;
                float now = (float)setScale.GetValue(null), wanted = Mathf.Min(1f, GameSpeed * pace);
                // A different speed is somebody else's, such as the pause menu's.
                if (Mathf.Abs(UnityEngine.Time.timeScale - now) > 0.001f || Mathf.Abs(wanted - now) < 0.001f) return;
                setScale.SetValue(null, wanted);
                UnityEngine.Time.timeScale = wanted;
            }

            /// <summary>
            /// Moves the stick for a turn (radians a second, about the axes of the world) at full throttle. This is what the mod flies its own
            /// manoeuvres with, and it keeps the jet within the g that its wings can take.
            /// </summary>
            internal void Turn(Aircraft jet, Vector3 rates) => applyRates(jet, rates, 1f, 1f);

            internal object CurrentPlan => currentPlan.GetValue(null);
            internal object PrimedPlan => primedPlan.GetValue(null);
            internal Camera PrewarmCamera => (Camera)prewarm.GetValue(null);
            /// <summary>How far the squadron's theme has got; 0 when it isn't playing.</summary>
            internal float ThemeTime => musicState.GetValue(null).ToString() == "Loop" ? Mathf.Max(0f, now() - (float)sectionStart.GetValue(null)) : 0f;

            internal void SetShots(object plan, string kind) => planShots.SetValue(plan, Enum.Parse(shots, kind, true));

            internal void SetTimes(object plan, float cut, float card, float end)
            {
                cutIn.SetValue(plan, cut);
                cardAt.SetValue(plan, card);
                total.SetValue(plan, (float)total.GetValue(plan) - (float)cameraEnd.GetValue(plan) + end);
                cameraEnd.SetValue(plan, end);
            }

            internal string Folder(object encounter) => def.GetValue(encounter) is object squadron ? (string)folder.GetValue(squadron) : null;
            internal string Name(object encounter) => (string)name.GetValue(encounter);
            internal string Title(object encounter) => (string)title.GetValue(encounter);
            internal string Designation(object encounter) => (string)designation.GetValue(encounter);
            internal Texture2D Emblem(object encounter, float at) =>
                emblem.GetValue(encounter) is object picture ? (Texture2D)frameAt.Invoke(picture, new object[] { at }) : null;
            internal Color Colour(object encounter) => (Color)colourOf.Invoke(null, new[] { encounter });
            internal bool FirstHunt(object encounter) =>
                (int)met.GetValue(encounter) == 0 && supporting.GetValue(encounter) == null && mission.GetValue(encounter).ToString() == "Hunt";

            /// <summary>Everyone still in the air, the leader first.</summary>
            internal List<object> Flying(object encounter) => ((IEnumerable)members.GetValue(encounter)).Cast<object>()
                .Where(member => (bool)alive.GetValue(member) && Jet(member) != null && !Jet(member).disabled)
                .OrderByDescending(member => (bool)lead.GetValue(member)).ToList();

            internal Aircraft Jet(object member) => (Aircraft)aircraft.GetValue(member);
            internal string Callsign(object member) => (string)callsign.GetValue(member);
            internal string PilotName(object member) => (string)pilotName.GetValue(member);
            internal bool IsHelicopter(Aircraft jet) => isHelicopter(jet);
            internal float GroundY(Vector3 at) => groundY(at);
            internal void LineIsPlayed() => linePlayed.SetValue(null, true);

            /// <summary>Says a line the way the mod does, with its recording if there is one. Returns how long it takes.</summary>
            internal float Say(object encounter, string pilot, string text)
            {
                showLocal.Invoke(null, new[] { pilot, Colour(encounter), text, true, null, netId.GetValue(encounter) });
                float recorded = (float)playingUntil.GetValue(null) - UnityEngine.Time.unscaledTime;
                return recorded > 0.3f ? recorded : (float)readingTime.Invoke(null, new object[] { text });
            }
        }
    }
}
