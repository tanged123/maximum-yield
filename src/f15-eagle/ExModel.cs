using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using F15exMtd;
using HarmonyLib;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>The F-15EX's own scripts that move its model, as far as the new shapes have to fit in with them.</summary>
    internal sealed class ExModel
    {
        private static readonly AccessTools.FieldRef<F15Visual, Transform[]> Gear = AccessTools.FieldRefAccess<F15Visual, Transform[]>("gearPivots");
        private static readonly AccessTools.FieldRef<F15Visual, Transform[]> Body = AccessTools.FieldRefAccess<F15Visual, Transform[]>("bodyPivots");
        private static readonly AccessTools.FieldRef<F15Structure, GameObject[]> ClosedGear = AccessTools.FieldRefAccess<F15Structure, GameObject[]>("closedGearCarriers");
        private static readonly AccessTools.FieldRef<F15Cockpit, Transform> JettisonRoot = AccessTools.FieldRefAccess<F15Cockpit, Transform>("jettisonRoot");
        private static readonly AccessTools.FieldRef<F15Cockpit, Renderer[]> JettisonOutside = AccessTools.FieldRefAccess<F15Cockpit, Renderer[]>("jettisonExterior");

        private static readonly Func<Transform, bool> IsVisual = (Func<Transform, bool>)Delegate.CreateDelegate(typeof(Func<Transform, bool>),
            AccessTools.Method(typeof(F15Structure), "IsCustomVisual") ?? throw new MissingMethodException("F15Structure", "IsCustomVisual"));

        private readonly F15Visual visual;
        private readonly F15Structure structure;
        private readonly F15Cockpit cockpit;
        private readonly object extend;
        private readonly MethodInfo sample;

        internal ExModel(Aircraft aircraft)
        {
            visual = aircraft.GetComponent<F15Visual>();
            structure = aircraft.GetComponent<F15Structure>();
            cockpit = aircraft.GetComponent<F15Cockpit>();
            if (visual == null || structure == null || cockpit == null) throw new InvalidOperationException("the F-15EX lacks one of its scripts");

            object model = AccessTools.Property(typeof(F15Plugin), "Model")?.GetValue(null) ?? throw new MissingMemberException("F15Plugin", "Model");
            object actor = ((IDictionary)AccessTools.Field(model.GetType(), "Actors").GetValue(model))["F15EX_GearOn"];
            extend = ((IDictionary)AccessTools.Field(actor.GetType(), "Clips").GetValue(actor))["Gear_Extend"];
            sample = AccessTools.Method(extend.GetType(), "Sample", new[] { typeof(Transform[]), typeof(float) }) ?? throw new MissingMethodException("Motion", "Sample");
        }

        /// <summary>The part of the canopy that opens and is thrown off when the crew bails out.</summary>
        internal Transform Canopy => JettisonRoot(cockpit) ?? throw new InvalidOperationException("the canopy has no hinge");

        /// <summary>What belongs to that part when seen from outside.</summary>
        internal Renderer[] CanopyOutside
        {
            set => JettisonOutside(cockpit) = value;
        }

        /// <summary>One for each leg. They show while the gear is up and hold the closed doors.</summary>
        internal GameObject[] ClosedDoors => ClosedGear(structure).Where(carrier => carrier != null).ToArray();

        internal Transform Pivot(string name) => Gear(visual).Concat(Body(visual)).FirstOrDefault(pivot => pivot != null && pivot.name == name)
            ?? throw new InvalidOperationException($"the F-15EX has no moving piece {name}");

        /// <summary>0 for gear up, 1 for down. The finished aircraft waits with it up.</summary>
        internal void MoveGear(float extension) => sample.Invoke(extend, new object[] { Gear(visual), extension });

        /// <summary>True for the shapes of the F-15EX's body, but not for its flames, its cockpit seen from inside, or its broken edges.</summary>
        internal static bool IsBody(Renderer renderer) => IsVisual(renderer.transform) && !renderer.name.StartsWith("F15EX_Exhaust_", StringComparison.Ordinal);
    }
}
