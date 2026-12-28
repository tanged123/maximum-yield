using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Works out helicopter rotors with <see cref="RotorMath"/> instead of the game's own loop, which moves three objects
    /// per blade for every sample. The game's loop stays in place: it runs for each new rotor's first steps and for one
    /// step in 64 after that, and a rotor for which the two don't agree keeps it for good.
    /// </summary>
    internal static class Rotors
    {
        private const int FirstChecks = 60, CheckEvery = 64, WrongAllowed = 3;

        private static readonly AccessTools.FieldRef<RotorShaft, SwashRotor[]> Blades = Field<RotorShaft, SwashRotor[]>("rotors");
        private static readonly AccessTools.FieldRef<RotorShaft, Transform> Hub = Field<RotorShaft, Transform>("hubRotator"), SwashPlate = Field<RotorShaft, Transform>("swashPlate");
        private static readonly AccessTools.FieldRef<RotorShaft, UnitPart> Part = Field<RotorShaft, UnitPart>("unitPart");
        private static readonly AccessTools.FieldRef<RotorShaft, ForceAndTorque> Forces = Field<RotorShaft, ForceAndTorque>("forceAndTorque");
        private static readonly AccessTools.FieldRef<RotorShaft, bool> Unfolded = Field<RotorShaft, bool>("unfolded");
        private static readonly AccessTools.FieldRef<RotorShaft, int> Direction = Field<RotorShaft, int>("directionMult"), Parts = Field<RotorShaft, int>("frameSamples"), Samples = Field<RotorShaft, int>("radialSamples");
        private static readonly AccessTools.FieldRef<RotorShaft, float> Speed = Field<RotorShaft, float>("angularSpeed"), Pitch = Field<RotorShaft, float>("swashPlatePitch"),
            Roll = Field<RotorShaft, float>("swashPlateRoll"), Collective = Field<RotorShaft, float>("swashPlateCollective"), Lift = Field<RotorShaft, float>("liftNumber"),
            StallAngle = Field<RotorShaft, float>("stallAngle"), DragBase = Field<RotorShaft, float>("dragBase"), DragExponent = Field<RotorShaft, float>("dragExponent");

        private static readonly AccessTools.FieldRef<SwashRotor, Transform> Span = Field<SwashRotor, Transform>("span");
        private static readonly AccessTools.FieldRef<SwashRotor, float> Length = Field<SwashRotor, float>("length"), FullLength = Field<SwashRotor, float>("originalLength"),
            FullMass = Field<SwashRotor, float>("originalMass"), Inertia = Field<SwashRotor, float>("momentOfInertia"), SpringUp = Field<SwashRotor, float>("flapSpringUp"),
            SpringDown = Field<SwashRotor, float>("flapSpringDown"), Damping = Field<SwashRotor, float>("flapDamp"), CyclicTravel = Field<SwashRotor, float>("cyclicTravel"),
            CollectiveTravel = Field<SwashRotor, float>("collectiveTravel"), HubRadius = Field<SwashRotor, float>("hubRadius"), Washout = Field<SwashRotor, float>("washout"),
            Stiffness = Field<SwashRotor, float>("stiffnessMultiplier"), FlapSpeed = Field<SwashRotor, float>("flapAngularVelocity"), FlapAngle = Field<SwashRotor, float>("flapAngle"),
            ShaftSpeed = Field<SwashRotor, float>("shaftAngularSpeed");
        private static readonly AccessTools.FieldRef<SwashRotor, Aircraft> Craft = Field<SwashRotor, Aircraft>("aircraft");

        /// <summary>
        /// Mods that change how a blade works, but on their own aircraft only: who, which method, and the aircraft's key.
        /// Those aircraft keep the game's loop, and the change with it.
        /// </summary>
        private static readonly (string Owner, string Method, string Aircraft)[] OwnAircraftOnly =
        {
            ("behemoth.bigvepr.rules", "SetPitch", "Behemoth_BigVepr"), // more forward stick above 90 m/s
        };

        private static readonly HashSet<string> KeepGameLoop = new HashSet<string>();
        private static readonly ConditionalWeakTable<RotorShaft, State> States = new ConditionalWeakTable<RotorShaft, State>();
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private static bool usable;

        private sealed class State
        {
            public SwashRotor[] Rotors;
            public RotorBlade[] Blades;
            public int Steps, Wrong;
            public bool Checking, Off;
            public Vector3 Force, Torque;
            public Vector3 HubAt; // from the shaft
            public float Rounding;
        }

        private static AccessTools.FieldRef<T, F> Field<T, F>(string name) => AccessTools.FieldRefAccess<T, F>(name);

        public static void Install(Harmony harmony)
        {
            // Another mod that changes how a blade works must keep its say.
            foreach (string name in new[] { "SetPitch", "SampleForce", "SampleForces" })
            {
                if (!(Harmony.GetPatchInfo(AccessTools.Method(typeof(SwashRotor), name)) is HarmonyLib.Patches patches)) continue;
                foreach (string owner in patches.Owners)
                {
                    string aircraft = OwnAircraftOnly.FirstOrDefault(o => o.Owner == owner && o.Method == name).Aircraft;
                    if (aircraft == null) throw new NotSupportedException($"{owner} changes SwashRotor.{name}");
                    KeepGameLoop.Add(aircraft);
                    Plugin.Log.LogInfo($"SwashRotor.{name} is also changed by {owner}, for {aircraft} only, whose rotors keep the game's own sums.");
                }
            }
            MethodInfo physics = AccessTools.Method(typeof(RotorShaft), "RotorPhysics");
            string others = Harmony.GetPatchInfo(physics) is HarmonyLib.Patches physicsPatches
                ? string.Join(", ", physicsPatches.Transpilers.Select(p => p.owner).Distinct()) : "";
            try { Plugin.Rewrite(harmony, physics, typeof(Rotors), nameof(AddRun)); }
            catch (NotSupportedException e) when (others != "") { throw new NotSupportedException($"{others} changes RotorShaft.RotorPhysics too. {e.Message}", e); }
            if (others != "") Plugin.Log.LogInfo($"RotorShaft.RotorPhysics is also changed by {others}, but not the loop over the blades.");
            usable = true;
        }

        /// <summary>The loop over the parts of a step begins at <c>PartsDone(...)</c> instead of 0, and <c>After(this)</c> follows it.</summary>
        private static IEnumerable<CodeInstruction> AddRun(IEnumerable<CodeInstruction> code)
        {
            List<CodeInstruction> steps = code.ToList();
            FieldInfo hub = AccessTools.Field(typeof(RotorShaft), "hubRotator"), unfolded = AccessTools.Field(typeof(RotorShaft), "unfolded");
            // The step begins by turning the hub to where it was: the loop's counter is set to zero soon after.
            int turned = steps.FindIndex(s => s.Calls(AccessTools.PropertySetter(typeof(Transform), nameof(Transform.localEulerAngles))));
            int end = turned < 0 ? -1 : steps.FindIndex(turned, s => s.LoadsField(unfolded)) - 1;
            if (end < turned + 4 || steps[turned + 1].opcode != OpCodes.Ldc_R4 || steps[turned + 2].opcode != OpCodes.Stloc_3 || steps[turned + 3].opcode != OpCodes.Ldc_I4_0
                || steps[end].opcode != OpCodes.Ldarg_0 || !steps.Skip(turned).Take(end - turned).Any(s => s.LoadsField(hub)))
                throw new NotSupportedException("the game's loop looks different");
            // What another mod adds to the loop would be skipped with it.
            MethodInfo added = steps.Skip(turned).Take(end - turned).Select(s => s.operand).OfType<MethodInfo>().FirstOrDefault(m => !OfTheGame(m));
            if (added != null) throw new NotSupportedException($"the loop calls {added.DeclaringType?.FullName}.{added.Name}");

            steps.InsertRange(end, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(steps[end]),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Rotors), nameof(After))),
            });
            CodeInstruction zero = steps[turned + 3];
            steps.RemoveAt(turned + 3);
            steps.InsertRange(turned + 3, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(zero),
                new CodeInstruction(OpCodes.Ldloc_0), // the air's movement
                new CodeInstruction(OpCodes.Ldloc_2), // how long a part of the step lasts
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Rotors), nameof(PartsDone))),
            });
            return steps;
        }

        private static bool OfTheGame(MethodInfo method) => method.DeclaringType != null
            && (method.DeclaringType.Assembly == typeof(RotorShaft).Assembly || method.DeclaringType.Assembly.GetName().Name.StartsWith("UnityEngine", StringComparison.Ordinal));

        /// <summary>Does the loop's work and returns the number of parts, so that none are left, or returns 0 to let the game do them.</summary>
        private static int PartsDone(RotorShaft shaft, Vector3 air, float deltaTime) => Run(shaft, air, deltaTime) ? Parts(shaft) : 0;

        private static bool Run(RotorShaft shaft, Vector3 air, float deltaTime)
        {
            if (!States.TryGetValue(shaft, out State state))
            {
                state = new State { Off = shaft.aircraft != null && shaft.aircraft.definition != null && KeepGameLoop.Contains(shaft.aircraft.definition.jsonKey) };
                States.Add(shaft, state);
            }
            state.Checking = false;
            if (!usable || state.Off || PlayerSettings.debugVis) return false;
            try
            {
                if (!Read(shaft, state, air, deltaTime, out RotorStep step)) return false;
                RotorBlade[] blades = state.Blades;
                RotorMath.Run(step, blades, blades.Length, out state.Force, out state.Torque, out _);
                state.Checking = state.Steps <= FirstChecks || state.Steps % CheckEvery == 0;
                if (state.Checking) state.Rounding = RotorMath.Rounding(step, blades, blades.Length);
                if (state.Checking || !Finite(state.Force) || !Finite(state.Torque)) return false;

                Hub(shaft).Rotate(new Vector3(0f, step.AngularSpeed * step.Direction * Mathf.Rad2Deg * deltaTime * step.Parts, 0f), Space.Self);
                for (int i = 0; i < blades.Length; i++)
                {
                    SwashRotor rotor = state.Rotors[i];
                    FlapAngle(rotor) = blades[i].FlapAngle;
                    FlapSpeed(rotor) = blades[i].FlapSpeed;
                    ShaftSpeed(rotor) = step.AngularSpeed;
                    Span(rotor).localEulerAngles = blades[i].Angles;
                }
                ref ForceAndTorque sum = ref Forces(shaft);
                sum.force += state.Force;
                sum.torque += state.Torque;
                return true;
            }
            catch (Exception e)
            {
                state.Off = true;
                state.Checking = false;
                Report(shaft, e.ToString());
                return false;
            }
        }

        private static bool Read(RotorShaft shaft, State state, Vector3 air, float deltaTime, out RotorStep step)
        {
            step = default;
            SwashRotor[] rotors = Blades(shaft);
            if (!RotorMath.Fits(Samples(shaft)) || rotors.Length == 0) return false;
            Rigidbody body = Part(shaft).rb;
            Transform hub = Hub(shaft), swash = SwashPlate(shaft);
            step.Hub = hub.rotation;
            step.HubPosition = hub.position;
            step.CentreOfMass = body.worldCenterOfMass;
            step.Velocity = body.linearVelocity;
            step.Spin = body.angularVelocity;
            step.Air = air;
            step.SwashForward = swash.forward;
            step.SwashRight = swash.right;
            step.AngularSpeed = Speed(shaft);
            step.Direction = Direction(shaft);
            step.Pitch = Pitch(shaft);
            step.Roll = Roll(shaft);
            step.Collective = Collective(shaft);
            step.Density = Craft(rotors[0]).airDensity;
            step.DeltaTime = deltaTime;
            step.Lift = Lift(shaft);
            step.StallAngle = StallAngle(shaft);
            step.DragBase = DragBase(shaft);
            step.DragExponent = DragExponent(shaft);
            step.Parts = Parts(shaft);
            step.Samples = Samples(shaft);

            // Where the hinges sit on the hub changes only while the blades unfold. The checks look again, in case of a mod.
            bool look = state.Blades == null || state.Steps < FirstChecks || state.Steps % CheckEvery == CheckEvery - 1 || !Unfolded(shaft);
            state.Steps++;
            if (state.Blades == null)
            {
                state.Rotors = rotors;
                state.Blades = new RotorBlade[rotors.Length];
            }
            if (look && !Within(hub, shaft.transform, out state.HubAt, out _)) return false;
            step.Shaft = shaft.transform.rotation * -state.HubAt;
            for (int i = 0; i < rotors.Length; i++)
            {
                SwashRotor rotor = rotors[i];
                ref RotorBlade blade = ref state.Blades[i];
                Transform span = Span(rotor);
                if (look)
                {
                    Transform hinge = rotor.hinge;
                    if (!Within(hinge, hub, out blade.Hinge, out Quaternion hinged) || !Within(span.parent, hub, out _, out Quaternion parent)
                        || !Within(span, hub, out blade.Root, out Quaternion spanned) || !Within(rotor.tip, hub, out Vector3 tip, out _)) return false;
                    blade.HingeRight = hinged * Vector3.right;
                    blade.HingeForward = hinged * Vector3.forward;
                    blade.ParentRight = parent * Vector3.right;
                    blade.ParentUp = parent * Vector3.up;
                    blade.ParentForward = parent * Vector3.forward;
                    blade.TipDistance = Vector3.Dot(tip - blade.Root, spanned * Vector3.forward);
                    blade.FullLength = FullLength(rotor);
                    blade.FullMass = FullMass(rotor);
                    blade.Inertia = Inertia(rotor);
                    blade.SpringUp = SpringUp(rotor);
                    blade.SpringDown = SpringDown(rotor);
                    blade.Damping = Damping(rotor);
                    blade.CyclicTravel = CyclicTravel(rotor);
                    blade.CollectiveTravel = CollectiveTravel(rotor);
                    blade.HubRadius = HubRadius(rotor);
                    blade.Washout = Washout(rotor);
                    blade.Stiffness = Stiffness(rotor);
                }
                blade.Length = Length(rotor);
                blade.FlapSpeed = FlapSpeed(rotor);
                blade.FlapAngle = FlapAngle(rotor);
                // Unity gives other angles back than it was given once a blade stands nearly upright.
                if (!(Mathf.Abs(blade.FlapAngle) < 1.2f)) return false;
                blade.Angles = span.localEulerAngles;
            }
            return true;
        }

        /// <summary>
        /// Where a part sits on another one above it, worked out from the steps between them: positions relative to the
        /// origin are only good to millimetres when the helicopter is far away.
        /// </summary>
        private static bool Within(Transform part, Transform above, out Vector3 at, out Quaternion turn)
        {
            at = Vector3.zero;
            turn = Quaternion.identity;
            for (; part != above; part = part.parent)
            {
                if (part == null) return false;
                Quaternion local = part.localRotation;
                at = part.localPosition + local * Vector3.Scale(part.localScale, at);
                turn = local * turn;
            }
            return true;
        }

        /// <summary>Compares the game's result with ours when both were worked out.</summary>
        private static void After(RotorShaft shaft)
        {
            if (!States.TryGetValue(shaft, out State state) || !state.Checking) return;
            state.Checking = false;
            ForceAndTorque sum = Forces(shaft);
            float force = (sum.force - state.Force).magnitude / (sum.force.magnitude + 1000f), torque = Mathf.Max((sum.torque - state.Torque).magnitude - state.Rounding, 0f) / (sum.torque.magnitude + 1000f);
            float flap = 0f;
            for (int i = 0; i < state.Blades.Length; i++) flap = Mathf.Max(flap, Mathf.Abs(FlapAngle(state.Rotors[i]) - state.Blades[i].FlapAngle));
            // Far from the origin the game's torque is rough in more ways than Rounding counts, so it gets more room, and
            // only checks that fail in a row count: a rotor with wrong sums fails every one.
            if (force < 0.02f && torque < 0.05f && flap < 0.002f)
            {
                state.Wrong = 0;
                if (state.Steps == FirstChecks) Report(shaft, null);
                return;
            }
            if (++state.Wrong < WrongAllowed) return;
            state.Off = true;
            Report(shaft, $"the results differ: force {force:P1}, torque {torque:P1}, flapping {flap * Mathf.Rad2Deg:F2} degrees");
        }

        private static bool Finite(Vector3 v) => !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);

        /// <summary>Writes one line per kind of rotor and result.</summary>
        private static void Report(RotorShaft shaft, string problem)
        {
            string name = $"{(shaft.aircraft != null && shaft.aircraft.definition != null ? shaft.aircraft.definition.unitName : "?")}, {shaft.name}";
            if (!Reported.Add(name + (problem == null))) return;
            if (problem == null) Plugin.Log.LogInfo($"Rotor of {name}: the shorter sums give the game's result.");
            else Plugin.Log.LogWarning($"Rotor of {name}: keeps the game's own sums. {problem}");
        }
    }
}
