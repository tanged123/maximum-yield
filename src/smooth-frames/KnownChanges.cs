using System.Collections.Generic;

namespace SmoothFrames
{
    /// <summary>
    /// The changes by mods to the methods that FlightSums goes around. Each was read and does nothing for the planes of others.
    /// Any other change turns the short way off, for all planes. check/plugins finds those in a folder of plugins.
    /// </summary>
    internal static class KnownChanges
    {
        public static readonly HashSet<string> Names = new HashSet<string>
        {
            "JpT.NuclearOption.VortexConventional.Fs20VaporDriver+ReadLoads.Postfix",
            "JpT.NuclearOption.VortexConventional.Fs20FlightController+ElevonJob.Postfix",
            "JpT.NuclearOption.VortexConventional.Fs20TPartPhysics+PointVelocity.Postfix",
            "JpT.NuclearOption.VortexConventional.Fs20TPartPhysics+ApplyMoment.Prefix",
            "JpT.NuclearOption.VortexConventional.Fs20NetworkSurfaces+CompletedLoads.Postfix",
            "JpT.NuclearOption.VortexConventional.Fs20CHSStabilator+Job.Postfix",
            "Fs20ExSplitControl.MixInputs", "Fs20ENativeCanard.MixInputs",
            "JpT.NuclearOption.Kr67Family.Kr67X2.Area", "JpT.NuclearOption.Kr67Family.Kr67X2.Mix",
            "JpT.NuclearOption.Kr67Family.Kr67Ekt.WingJob", "JpT.NuclearOption.Kr67Family.Kr67Ekt.Mix",
            "JpT.NuclearOption.Kr67Family.NgadWingSpoiler.UpdateAerodynamics", "JpT.NuclearOption.Kr67Family.NgadTrailingControl.Mix",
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
            "B52Systems.FlappedAirfoil.Postfix", "B52Systems.AeroCentresPatch.Postfix", "B52Systems.FlapTrim.Postfix",
            "JAS39E.JAS39EPressurePoint.Refresh", "Mirage4000.Mirage4000PressurePoint.UpdatePoint", "Su47.Su47PressurePoint.Refresh",
            "Su47.Su47Actuator.Allocate",
            "Eroge.J36.J36Aerodynamics.UpdatePart", "Eroge.J36.J36Aerodynamics.UpdateLeadingFlap",
            "Reasonix.J20.AeroControl.Plugin.AfterNativePartUpdate",
            "J35Assembly.J35ControlAllocation.AfterNativeUpdate", "J35Assembly.J35ControlAllocation.AfterNativeAeroUpdate",
            "J35Assembly.J35DamageHooks.AfterJobUpdate",
        };
    }
}
