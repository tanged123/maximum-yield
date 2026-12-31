using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Keeps aces from shaking their jet apart in NO Aces High's own manoeuvres above about 800 km/h, see <see cref="SteadyPull"/>.
    /// The Macmillan jets have a flight computer that knows how strong their controls are, so it gets the turn that the mod asks for
    /// and flies it. All others are still steered directly, only calmer. Formations, intros, everything the game's own AI flies and
    /// the player's aircraft stay as they are.
    /// </summary>
    internal static class HardFlying
    {
        /// <summary>Under this name the first Macmillan jet to load looks after the controls of all of them.</summary>
        private const string MacmillanControls = "local.macmillan.albastru.electrice.handling";
        /// <summary>Steps without a manoeuvre after which the next one starts afresh.</summary>
        private const float Pause = 2.5f;

        private sealed class Flown
        {
            internal float Asked = float.NegativeInfinity, Held = float.NegativeInfinity;
            internal float Pitch, Roll, Yaw, Weight, Trim;
        }

        private static ManualLogSource log;
        private static Func<Aircraft, bool> manoeuvring, testing;
        private static Func<Aircraft, string> describe;
        private static Func<Aircraft, float> safeG, rushG;
        private static Func<string, ComputerLimits> computers;
        private static bool failed;

        private static readonly Dictionary<Aircraft, Flown> flown = new Dictionary<Aircraft, Flown>();
        private static readonly Dictionary<string, ComputerLimits> limits = new Dictionary<string, ComputerLimits>();

        internal static void Apply(Harmony harmony, Assembly aces, ManualLogSource logger)
        {
            log = logger;
            Type stunts = aces.GetType("NOAcesHigh.PostStall", true), flight = aces.GetType("NOAcesHigh.AceFlight", true);
            manoeuvring = Call<Func<Aircraft, bool>>(stunts, "IsManoeuvring");
            describe = Call<Func<Aircraft, string>>(stunts, "Describe");
            safeG = Call<Func<Aircraft, float>>(flight, "SafeG");
            rushG = Call<Func<Aircraft, float>>(flight, "RushG");
            testing = Call<Func<Aircraft, bool>>(aces.GetType("NOAcesHigh.FlightTest", true), "IsSubject");
            MethodInfo rates = AccessTools.DeclaredMethod(stunts, "ApplyRates", new[] { typeof(Aircraft), typeof(Vector3), typeof(float), typeof(float) })
                ?? throw new MissingMethodException("PostStall", "ApplyRates");
            harmony.Patch(rates, prefix: new HarmonyMethod(typeof(HardFlying), nameof(Before)), postfix: new HarmonyMethod(typeof(HardFlying), nameof(After)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), "FilterInputs") ?? throw new MissingMethodException("Aircraft", "FilterInputs"),
                prefix: new HarmonyMethod(typeof(HardFlying), nameof(Ask)) { priority = Priority.First });
        }

        /// <summary>The flight computer runs before the mod does, so it gets the turn asked for one step earlier.</summary>
        private static void Ask(Aircraft __instance)
        {
            if (flown.Count == 0 || !flown.TryGetValue(__instance, out Flown jet) || Time.fixedTime - jet.Asked > Pause * Time.fixedDeltaTime) return;
            ControlInputs inputs = __instance.GetInputs();
            inputs.pitch = Mathf.Lerp(inputs.pitch, jet.Pitch, jet.Weight);
            inputs.roll = Mathf.Lerp(inputs.roll, jet.Roll, jet.Weight);
            inputs.yaw = Mathf.Lerp(inputs.yaw, jet.Yaw, jet.Weight);
        }

        private static void Before(Aircraft a, out Vector3 __state)
        {
            ControlInputs inputs = a.GetInputs();
            __state = new Vector3(inputs.pitch, inputs.yaw, inputs.roll);
        }

        /// <param name="omega">The turn asked for, in radians a second.</param>
        /// <param name="k">How much of the stick the mod has. It lets go over 0.4 seconds.</param>
        /// <param name="__state">The stick before the mod moved it, which is what the flight computer wants.</param>
        private static void After(Aircraft a, Vector3 omega, float k, Vector3 __state)
        {
            if (failed) return;
            try
            {
                if (a.rb == null || !manoeuvring(a) || testing(a)) return;
                Vector3 velocity = a.rb.linearVelocity;
                float speed = velocity.magnitude, ours = SteadyPull.Takeover(speed);
                if (ours <= 0f) return;

                Rigidbody body = a.CockpitRB() ?? a.rb;
                Vector3 ask = Limited(a, body.transform.InverseTransformDirection(omega), speed);
                if (!flown.TryGetValue(a, out Flown jet))
                {
                    if (flown.Count > 32) flown.Clear();
                    flown[a] = jet = new Flown();
                }
                ControlInputs inputs = a.GetInputs();
                ComputerLimits computer = ComputerOf(a);
                if (computer != null && a.flightAssist && !a.gearDeployed)
                {
                    Vector3 degrees = ask * SteadyPull.Degrees;
                    jet.Pitch = computer.PitchStick(degrees.x, speed);
                    jet.Roll = computer.RollStick(degrees.z, speed, a.airDensity);
                    jet.Yaw = computer.YawStick(degrees.y, speed, a.airDensity);
                    jet.Weight = k * ours;
                    jet.Asked = Time.fixedTime;
                    inputs.pitch = Mathf.Lerp(inputs.pitch, __state.x, ours);
                    inputs.yaw = Mathf.Lerp(inputs.yaw, __state.y, ours);
                    inputs.roll = Mathf.Lerp(inputs.roll, __state.z, ours);
                    return;
                }
                if (Time.fixedTime - jet.Held > Pause * Time.fixedDeltaTime) jet.Trim = __state.x;
                jet.Held = Time.fixedTime;
                float rate = body.transform.InverseTransformDirection(body.angularVelocity).x;
                float stick = SteadyPull.Step(ref jet.Trim, ask.x - rate, speed, Time.fixedDeltaTime);
                inputs.pitch = Mathf.Lerp(inputs.pitch, Mathf.Lerp(__state.x, stick, k), ours);
            }
            catch (Exception ex)
            {
                failed = true;
                flown.Clear();
                log.LogError($"Aces fly their manoeuvres as NO Aces High makes them, which can shake a superplane apart: {ex}");
            }
        }

        /// <summary>The limits that the mod itself sets above 170 m/s.</summary>
        private static Vector3 Limited(Aircraft a, Vector3 ask, float speed)
        {
            float slower = 170f / speed;
            float mostG = describe(a).StartsWith("PullUp (phase", StringComparison.Ordinal) ? rushG(a) : safeG(a);
            float pull = Mathf.Min(3f, mostG * SteadyPull.Gravity / speed), roll = 5f * Mathf.Clamp(slower, 0.35f, 1f);
            return new Vector3(Mathf.Clamp(ask.x, -pull, pull), Mathf.Clamp(ask.y, -2f, 2f) * Mathf.Max(0.15f, slower * slower), Mathf.Clamp(ask.z, -roll, roll));
        }

        private static ComputerLimits ComputerOf(Aircraft a)
        {
            string key = a.definition == null ? "" : a.definition.jsonKey ?? "";
            if (limits.TryGetValue(key, out ComputerLimits known)) return known;
            computers = computers ?? FindComputers();
            limits[key] = known = computers(key);
            log.LogInfo($"{key}: " + (known != null ? "its own flight computer flies an ace's hard manoeuvres." : "an ace's hard manoeuvres are steered gently at speed."));
            return known;
        }

        /// <summary>Looked up at the first manoeuvre, when all aircraft mods have loaded. Without the Macmillan jets there is none.</summary>
        private static Func<string, ComputerLimits> FindComputers()
        {
            try
            {
                MethodInfo filter = AccessTools.DeclaredMethod(typeof(ControlsFilter.FlyByWire), "Filter");
                Type handling = Harmony.GetPatchInfo(filter)?.Postfixes.FirstOrDefault(patch => patch.owner == MacmillanControls)?.PatchMethod.DeclaringType;
                if (handling == null) return key => null;
                MethodInfo find = AccessTools.DeclaredMethod(handling.Assembly.GetType(handling.Namespace + ".Airframes", true), "Find", new[] { typeof(string) })
                    ?? throw new MissingMethodException("Airframes", "Find");
                float Number(object tune, string name) => (float)(AccessTools.DeclaredField(tune.GetType(), name) ?? throw new MissingFieldException("Tune", name)).GetValue(tune);
                ComputerLimits Read(object tune) => tune == null ? null
                    : new ComputerLimits(Number(tune, "Pull"), Number(tune, "Push"), Number(tune, "PitchRate"), Number(tune, "RollRate"), Number(tune, "YawRate"));
                Read(find.Invoke(null, new object[] { "XFA33B_Fenrir" }));
                return key => Read(find.Invoke(null, new object[] { key }));
            }
            catch (Exception ex)
            {
                log.LogWarning($"The Macmillan jets' flight computer has changed, so aces steer those jets directly too: {ex}");
                return key => null;
            }
        }

        private static T Call<T>(Type type, string name) where T : Delegate =>
            (T)Delegate.CreateDelegate(typeof(T), AccessTools.DeclaredMethod(type, name, new[] { typeof(Aircraft) }) ?? throw new MissingMethodException(type.Name, name));
    }
}
