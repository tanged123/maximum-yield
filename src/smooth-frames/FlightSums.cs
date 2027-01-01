using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// In every physics step the game hands each part of each plane to its flight sums and takes the force back, and about
    /// twenty changes by plane mods run for each part as well, although each of them only concerns the mod's own plane. Planes
    /// that none of these mods own take a short way here: the game's own code without the changes, and in simplified flight,
    /// where all parts push the same body, the forces are added up and given to Unity once per plane. Each plane takes the long
    /// way first and now and then after that; if it gives another result, the plane stays on it.
    /// </summary>
    internal static class FlightSums
    {
        /// <summary>Changes that were read: each does nothing for the planes of others. Any other change turns the short way off.</summary>
        private static readonly HashSet<string> Known = new HashSet<string>
        {
            "JpT.NuclearOption.VortexConventional.Fs20VaporDriver+ReadLoads.Postfix",
            "JpT.NuclearOption.VortexConventional.Fs20FlightController+ElevonJob.Postfix",
            "JpT.NuclearOption.VortexConventional.Fs20TPartPhysics+PointVelocity.Postfix",
            "JpT.NuclearOption.VortexConventional.Fs20TPartPhysics+ApplyMoment.Prefix",
            "JpT.NuclearOption.VortexConventional.Fs20NetworkSurfaces+CompletedLoads.Postfix",
            "Fs20ExSplitControl.MixInputs", "Fs20ENativeCanard.MixInputs",
            "JpT.NuclearOption.Kr67Family.Kr67X2.Area", "JpT.NuclearOption.Kr67Family.Kr67X2.Mix",
            "JpT.NuclearOption.Kr67Family.Kr67Ekt.WingJob", "JpT.NuclearOption.Kr67Family.Kr67Ekt.Mix",
            "JpT.NuclearOption.Kr67Family.NgadWingSpoiler.UpdateAerodynamics",
            "JpT.NuclearOption.Kr67Family.Krb67aWingActuator.UpdateElevon",
            "JpT.NuclearOption.Kr67Family.Kr67Vapor.ReadLoad",
            "Japensou.NuclearOption.Superheavy.SuperheavyFlightDynamics+ReplaceDonorAero.Prefix",
            "Japensou.NuclearOption.Superheavy.SuperheavyFlightDynamics+ReplaceDonorAero.Finalizer",
            "Japensou.NuclearOption.CurrentDamage.NativePartitionIntegration+OwnedJobBounds.Postfix",
            "Japensou.NuclearOption.CurrentDamage.NativePartitionIntegration+OwnedJobDiagnostics.Prefix",
            "Japensou.NuclearOption.CurrentDamage.CourierWaterline.AfterUpdateJobFields",
            "Japensou.NuclearOption.Fs42.Fs42Vapor.Read",
            "NukeOps.NX.SplitFlapPatch.BeforeUpdate", "EA36.EA36HighSpeedStability.AfterUpdateJobFields",
            "Centurion.SurfaceRules.AfterUpdateJobFields",
            "Centurion.LiftDistanceLimit.AllowExtendedSpan", // only decides when the game writes an error
            "B52Systems.FlappedAirfoil.Postfix", "B52Systems.AeroCentresPatch.Postfix",
            "JAS39E.JAS39EPressurePoint.Refresh", "Mirage4000.Mirage4000PressurePoint.UpdatePoint", "Su47.Su47PressurePoint.Refresh",
            "Eroge.J36.J36Aerodynamics.UpdatePart", "Eroge.J36.J36Aerodynamics.UpdateLeadingFlap",
            "Reasonix.J20.AeroControl.Plugin.AfterNativePartUpdate",
        };

        /// <summary>The planes of those mods, by the start of their key. They are also known by the mods' components on them.</summary>
        private static readonly string[] Owned =
        {
            "JP_", "jp_", "B52J", "JAS39E_Gripen", "Mirage4000", "Su47_Berkut", "J20_NativeMinimum", "Eroge_J36_Yulong",
            "NukeOps_Huntsmen", "baanish_centurion", "EA36_AC8",
        };

        // A mod may add its components a moment after the plane appears.
        private const float New = 4f, LookWhileNew = 4f, LookLater = 30f, PatchesEvery = 30f;
        private const int FirstChecks = 60, CheckEvery = 64;

        private static readonly AccessTools.FieldRef<AeroPart, PtrAllocation<AeroPartFields>> Fields = AccessTools.FieldRefAccess<AeroPart, PtrAllocation<AeroPartFields>>("JobFields");
        private static readonly AccessTools.FieldRef<ControlSurface, PtrAllocation<ControlSurfaceFields>> SurfaceFields = AccessTools.FieldRefAccess<ControlSurface, PtrAllocation<ControlSurfaceFields>>("JobFields");
        private static readonly AccessTools.FieldRef<ControlSurface, Aircraft> Craft = AccessTools.FieldRefAccess<ControlSurface, Aircraft>("aircraft");

        private sealed class Plane
        {
            public bool Own, Short, Check, Differs;
            public float Since, LookAgain;
            public int Step, Steps;
        }

        private static readonly ConditionalWeakTable<Unit, Plane> Planes = new ConditionalWeakTable<Unit, Plane>();
        private static readonly HashSet<Assembly> Changers = new HashSet<Assembly>();
        private static readonly HashSet<string> Reported = new HashSet<string>();
        private static readonly List<MonoBehaviour> Scripts = new List<MonoBehaviour>();
        private static readonly Plane NoPlane = new Plane();
        private static MethodInfo[] changed;
        private static bool allowed;
        private static float patchesAgain, stepTime = -1f;
        private static int step;

        // The plane asked about last: the parts of one come one after another.
        private static Unit last;
        private static Plane lastPlane;

        // The forces added up so far.
        private static Rigidbody body;
        private static ForceSum sum;

        public static void Install(Harmony harmony)
        {
            changed = new[]
            {
                AccessTools.Method(typeof(AeroPart), nameof(AeroPart.UpdateJobFields)), AccessTools.Method(typeof(AeroPart), nameof(AeroPart.ApplyJobFields)),
                AccessTools.Method(typeof(ControlSurface), nameof(ControlSurface.UpdateJobFields)),
            };
            // Copies of the game's methods as they are without any mod.
            harmony.CreateReversePatcher(changed[0], new HarmonyMethod(typeof(FlightSums), nameof(GameUpdate))).Patch(HarmonyReversePatchType.Original);
            harmony.CreateReversePatcher(changed[1], new HarmonyMethod(typeof(FlightSums), nameof(GameApply))).Patch(HarmonyReversePatchType.Original);
            harmony.CreateReversePatcher(changed[2], new HarmonyMethod(typeof(FlightSums), nameof(GameSurface))).Patch(HarmonyReversePatchType.Original);
            MethodInfo finish = AccessTools.Method(typeof(AeroJobSettings), nameof(AeroJobSettings.FinishJob));
            harmony.Patch(finish, postfix: new HarmonyMethod(typeof(FlightSums), nameof(Push)));
            Plugin.Rewrite(harmony, AccessTools.Method(typeof(ControlJobSettings), nameof(ControlJobSettings.SetArgs_Update)), typeof(FlightSums), nameof(CallOurs));
            Plugin.Rewrite(harmony, AccessTools.Method(typeof(AeroJobSettings), nameof(AeroJobSettings.SetArgs_Update)), typeof(FlightSums), nameof(CallOurs));
            Plugin.Rewrite(harmony, finish, typeof(FlightSums), nameof(CallOurs));
        }

        private static IEnumerable<CodeInstruction> CallOurs(IEnumerable<CodeInstruction> code)
        {
            List<CodeInstruction> steps = code.ToList();
            int found = 0;
            foreach (CodeInstruction one in steps)
            {
                string ours = one.Calls(changed[0]) ? nameof(Update) : one.Calls(changed[1]) ? nameof(Apply) : one.Calls(changed[2]) ? nameof(UpdateSurface) : null;
                if (ours == null) continue;
                one.opcode = OpCodes.Call;
                one.operand = AccessTools.Method(typeof(FlightSums), ours);
                found++;
            }
            return found == 1 ? steps : throw new NotSupportedException("the game's loop over the parts looks different");
        }

        [MethodImpl(MethodImplOptions.NoInlining)] private static void GameUpdate(AeroPart part) => throw new NotImplementedException();
        [MethodImpl(MethodImplOptions.NoInlining)] private static void GameApply(AeroPart part) => throw new NotImplementedException();
        [MethodImpl(MethodImplOptions.NoInlining)] private static void GameSurface(ControlSurface surface) => throw new NotImplementedException();

        // ---- in place of the game's calls

        private static void Update(AeroPart part)
        {
            Plane plane = Of(part.parentUnit);
            if (!plane.Short)
            {
                part.UpdateJobFields();
                return;
            }
            GameUpdate(part);
            if (!plane.Check) return;
            // The first run took the depth under water away.
            AeroPartFields ours = Fields(part).Ref();
            part.UpdateJobFields();
            ref AeroPartFields theirs = ref Fields(part).Ref();
            theirs.submergedAmount = ours.submergedAmount;
            if (ours.velocity.Equals(theirs.velocity) && ours.mass == theirs.mass && ours.wingArea == theirs.wingArea && ours.dragArea == theirs.dragArea
                && ours.wingEffectiveness == theirs.wingEffectiveness && ours.airfoilID == theirs.airfoilID && ours.airflowChanneling == theirs.airflowChanneling
                && ours.centerOfLift.Equals(theirs.centerOfLift) && ours.collisionExtents.Equals(theirs.collisionExtents) && ours.buoyancy == theirs.buoyancy) return;
            Keep(plane, part.parentUnit);
        }

        private static void Apply(AeroPart part)
        {
            Unit unit = part.parentUnit;
            Plane plane = Of(unit);
            if (!plane.Short || plane.Check)
            {
                Vector3 before = plane.Check && Fields(part).IsCreated ? Fields(part).Ref().force : default, turning = plane.Check && Fields(part).IsCreated ? Fields(part).Ref().torque : default;
                part.ApplyJobFields();
                if (plane.Check && Fields(part).IsCreated && !(before.Equals(Fields(part).Ref().force) && turning.Equals(Fields(part).Ref().torque))) Keep(plane, unit);
                return;
            }
            ref PtrAllocation<AeroPartFields> fields = ref Fields(part);
            if (!part.HasSimplePhysics() || !fields.IsCreated || part.IsDetached())
            {
                GameApply(part);
                return;
            }
            ref AeroPartFields result = ref fields.Ref();
            Rigidbody pushed = part.rb;
            if (result.splashed || result.angularDragChanged || pushed is null || !ReferenceEquals(pushed, unit.rb)
                || !ForceSum.CanAdd(result.force))
            {
                GameApply(part);
                return;
            }
            if (!ReferenceEquals(pushed, body))
            {
                Push();
                sum = new ForceSum(pushed.worldCenterOfMass);
                body = pushed;
            }
            sum.Add(result.force, part.LiftNormal.TransformPoint(part.CenterOfLift));
        }

        private static void UpdateSurface(ControlSurface surface)
        {
            Plane plane = Of(Craft(surface));
            if (!plane.Short)
            {
                surface.UpdateJobFields();
                return;
            }
            GameSurface(surface);
            if (!plane.Check) return;
            ControlSurfaceFields ours = SurfaceFields(surface).Ref();
            surface.UpdateJobFields();
            ref ControlSurfaceFields theirs = ref SurfaceFields(surface).Ref();
            if (ours.controlInputs.Equals(theirs.controlInputs) && ours.pitchRange == theirs.pitchRange && ours.rollRange == theirs.rollRange && ours.yawRange == theirs.yawRange
                && ours.brakeRange == theirs.brakeRange && ours.currentPitch == theirs.currentPitch && ours.currentRoll == theirs.currentRoll && ours.currentYaw == theirs.currentYaw
                && ours.maxSplit == theirs.maxSplit && ours.splitDrag == theirs.splitDrag && ours.yawSplitFactor == theirs.yawSplitFactor && ours.servoSpeed == theirs.servoSpeed
                && ours.flap == theirs.flap && ours.gearState == theirs.gearState && ours.IsDetached == theirs.IsDetached) return;
            Keep(plane, Craft(surface));
        }

        /// <summary>Gives Unity the sum for one plane.</summary>
        private static void Push()
        {
            if (body is null) return;
            Rigidbody pushed = body;
            body = null;
            if (pushed == null) return;
            pushed.AddForce(sum.Force);
            pushed.AddTorque(sum.Torque);
        }

        // ---- which planes

        private static Plane Of(Unit unit)
        {
            float now = Time.fixedTime;
            if (now != stepTime) NewStep(now);
            if (!allowed || unit is null) return NoPlane;
            if (ReferenceEquals(unit, last)) return lastPlane;
            if (!Planes.TryGetValue(unit, out Plane plane))
            {
                plane = new Plane { Since = now, LookAgain = now + New };
                Planes.Add(unit, plane);
            }
            last = unit;
            lastPlane = plane;
            if (plane.Step == step) return plane;
            plane.Step = step;
            if (now >= plane.LookAgain && !plane.Own && !plane.Differs)
            {
                plane.LookAgain = now + (now - plane.Since < 3 * New ? LookWhileNew : LookLater);
                plane.Own = IsOwned(unit);
                if (plane.Own) plane.Short = plane.Check = false;
                else plane.Short = true;
            }
            if (!plane.Short) return plane;
            plane.Steps++;
            plane.Check = plane.Steps <= FirstChecks || plane.Steps % CheckEvery == 0;
            return plane;
        }

        private static void NewStep(float now)
        {
            // The clock starts again with each scene.
            if (now < stepTime || now >= patchesAgain)
            {
                patchesAgain = now + PatchesEvery;
                ReadPatches();
            }
            stepTime = now;
            step++;
            last = null;
        }

        private static void Keep(Plane plane, Unit unit)
        {
            plane.Differs = true;
            plane.Short = plane.Check = false;
            Say($"{unit.definition?.unitName ?? unit.name} keeps the long way through the flight sums: a mod changes them.");
        }

        private static bool IsOwned(Unit unit)
        {
            if (!unit || unit.definition == null) return true;
            string key = unit.definition.jsonKey ?? "";
            if (Owned.Any(o => key.StartsWith(o, StringComparison.Ordinal))) return true;
            bool owned = Has(unit);
            // In full flight the parts no longer hang below the plane.
            foreach (UnitPart part in unit.partLookup) owned = owned || part && Has(part);
            Scripts.Clear();
            return owned;

            bool Has(Component of)
            {
                of.GetComponentsInChildren(true, Scripts);
                foreach (MonoBehaviour script in Scripts)
                    if (script is object && Changers.Contains(script.GetType().Assembly)) return true;
                return false;
            }
        }

        private static void ReadPatches()
        {
            bool ok = true;
            foreach (MethodInfo method in changed)
            {
                HarmonyLib.Patches patches = Harmony.GetPatchInfo(method);
                if (patches == null) continue;
                foreach (Patch patch in patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Finalizers).Concat(patches.Transpilers))
                {
                    MethodInfo change = patch.PatchMethod;
                    if (change?.DeclaringType == null || change.DeclaringType.Assembly == typeof(FlightSums).Assembly) continue;
                    string name = $"{change.DeclaringType.FullName}.{change.Name}";
                    Changers.Add(change.DeclaringType.Assembly);
                    if (Known.Contains(name)) continue;
                    ok = false;
                    Say($"All planes keep the long way through the flight sums: {name} of {patch.owner} changes {method.DeclaringType.Name}.{method.Name} and hasn't been read yet.");
                }
            }
            if (ok && !allowed) Say($"Flight sums: planes of other mods than the {Changers.Count} that change them take the short way.");
            allowed = ok;
        }

        private static void Say(string line)
        {
            if (Reported.Add(line)) Plugin.Log.LogInfo(line);
        }
    }
}
