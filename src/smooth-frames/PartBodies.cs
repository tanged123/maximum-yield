using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// When a plane changes to simplified flight, its parts give up their own physics bodies, which Unity only removes at the
    /// end of the frame. A part that breaks off before that asks for a new body and gets none. From then on it has no body, and
    /// the game's step that works out the air forces of all planes stops with an error at that part, in every physics step
    /// until the wreck is cleared: for that time no plane has any lift. The slower the game runs, the more physics steps there
    /// are in a frame, and the likelier it gets. Here such a part keeps its old body for the rest of the frame, and gets a new
    /// one in the next.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    internal sealed class PartBodies : MonoBehaviour
    {
        private const int MostLines = 20;

        private sealed class Waiting
        {
            public AeroPart Part;
            public int Frame;
            public float Mass, Drag;
            public Vector3 Velocity, Turn, Centre;
        }

        private static readonly List<Waiting> Parts = new List<Waiting>();
        private static bool repairing;
        private static int lines;

        public static void Install(Harmony harmony, GameObject host)
        {
            Plugin.Rewrite(harmony, AccessTools.Method(typeof(AeroPart), nameof(AeroPart.CreateRB)), typeof(PartBodies), nameof(Replace));
            harmony.Patch(AccessTools.Method(typeof(AeroJobSettings), nameof(AeroJobSettings.SetArgs_Update)),
                prefix: new HarmonyMethod(typeof(PartBodies), nameof(Renew)), finalizer: new HarmonyMethod(typeof(PartBodies), nameof(Repair)));
            host.AddComponent<PartBodies>();
        }

        internal static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> code)
        {
            int found = 0;
            foreach (CodeInstruction step in code)
            {
                if (step.operand is MethodInfo called && called.Name == nameof(GameObject.AddComponent) && called.ReturnType == typeof(Rigidbody))
                {
                    found++;
                    step.opcode = OpCodes.Call;
                    step.operand = AccessTools.Method(typeof(PartBodies), nameof(Body));
                }
                yield return step;
            }
            if (found != 1) throw new NotSupportedException($"it makes {found} bodies instead of one");
        }

        /// <summary>In place of part.gameObject.AddComponent&lt;Rigidbody&gt;().</summary>
        private static Rigidbody Body(GameObject part)
        {
            if (!part.TryGetComponent(out Rigidbody old)) return part.AddComponent<Rigidbody>();
            if (part.TryGetComponent(out AeroPart aero)) Wait(aero);
            return old;
        }

        private static void Wait(AeroPart part)
        {
            Parts.RemoveAll(p => ReferenceEquals(p.Part, part));
            // Until LateUpdate notes the real values.
            Parts.Add(new Waiting { Part = part, Frame = Time.frameCount, Mass = part.mass, Drag = 0.15f });
            if (++lines <= MostLines)
                Plugin.Log.LogInfo($"{part.name} of {(part.parentUnit ? part.parentUnit.unitName : "a wreck")} broke off while the plane changed to simplified flight. It gets a new body in the next frame.");
        }

        private void FixedUpdate() => Renew();

        // The last moment at which the old bodies can be read.
        private void LateUpdate()
        {
            foreach (Waiting waiting in Parts)
            {
                if (!waiting.Part || !waiting.Part.rb) continue;
                Rigidbody body = waiting.Part.rb;
                waiting.Mass = body.mass;
                waiting.Drag = body.linearDamping;
                waiting.Velocity = body.linearVelocity;
                waiting.Turn = body.angularVelocity;
                waiting.Centre = body.centerOfMass;
            }
        }

        private static void Renew()
        {
            for (int i = Parts.Count - 1; i >= 0; i--)
            {
                Waiting waiting = Parts[i];
                if (waiting.Frame == Time.frameCount && waiting.Part && waiting.Part.rb) continue; // the old body is still there
                Parts.RemoveAt(i);
                if (waiting.Part && !waiting.Part.rb) GiveBody(waiting);
            }
        }

        private static bool GiveBody(Waiting waiting)
        {
            AeroPart part = waiting.Part;
            if (!part.TryGetComponent(out Rigidbody body)) body = part.gameObject.AddComponent<Rigidbody>();
            if (!body) return false;
            body.mass = waiting.Mass;
            body.linearDamping = waiting.Drag;
            body.angularDamping = 0f;
            body.sleepThreshold = 0f;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            if (waiting.Centre != Vector3.zero) body.centerOfMass = waiting.Centre;
            body.linearVelocity = waiting.Velocity;
            body.angularVelocity = waiting.Turn;
            part.rb = body;
            return true;
        }

        /// <summary>
        /// If a part has lost its body in some other way, gives it one and starts the step again. An error with another cause
        /// goes on as before.
        /// </summary>
        private static Exception Repair(Exception __exception, AeroJobSettings __instance)
        {
            if (__exception == null || repairing) return __exception;
            int repaired = 0;
            for (int i = 0; i < __instance.countInJob; i++)
            {
                AeroPart part = __instance.partsInJob[i];
                if (!part || part.rb || !GiveBody(new Waiting { Part = part, Mass = Mathf.Max(part.mass, 1f), Drag = 0.15f })) continue;
                repaired++;
                if (++lines <= MostLines)
                    Plugin.Log.LogWarning($"{part.name} of {(part.parentUnit ? part.parentUnit.unitName : "a wreck")} had no body, which stopped the air forces of all planes. It has a new one.");
            }
            if (repaired == 0) return __exception;
            repairing = true;
            try { __instance.SetArgs_Update(); }
            catch (Exception e) { return e; }
            finally { repairing = false; }
            return null;
        }
    }
}
