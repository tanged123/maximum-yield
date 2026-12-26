using System;
using System.Collections.Generic;
using System.Linq;
using F15exMtd;
using HarmonyLib;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>What the engines have to show: each nozzle, and its shapes for every opening in all levels of detail.</summary>
    internal sealed class Nozzles
    {
        internal Detail Detail { get; }
        internal (MeshFilter, Mesh[]) Left { get; }
        internal (MeshFilter, Mesh[]) Right { get; }

        internal Nozzles(Detail detail, (MeshFilter, Mesh[]) left, (MeshFilter, Mesh[]) right)
        {
            Detail = detail;
            Left = left;
            Right = right;
        }
    }

    /// <summary>
    /// Two engines with round nozzles that open and close but don't steer. The F-15EX/MTD's own engine script still runs
    /// the show, with its speed curves, sounds and afterburner; this one runs after it and corrects what differs.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class EagleEngines : MonoBehaviour
    {
        // What the F-15EX's script sets for each engine: newtons dry, and what the afterburner adds.
        private const float ExDry = 71392f, ExBurner = 49916f;

        /// <summary>From the F-15EX's nozzle to the model's, which ends further aft and further out. Metres, for the right side.</summary>
        private static readonly Vector3 Moved = new Vector3(0.023f, 0f, -0.28f);

        /// <summary>How wide the game's flame is at scale 1, against the nozzle's opening.</summary>
        private const float FlameWidth = 0.68f;

        private static readonly AccessTools.FieldRef<Turbojet, Vector3> Steering = AccessTools.FieldRefAccess<Turbojet, Vector3>("thrustVectoring");
        private static readonly AccessTools.FieldRef<Turbojet, float> FuelUse = AccessTools.FieldRefAccess<Turbojet, float>("fuelConsumptionMax");
        private static readonly System.Reflection.FieldInfo Burners = AccessTools.Field(typeof(JetNozzle), "afterburners");
        private static readonly AccessTools.FieldRef<object, float> BurnerThrust = AccessTools.FieldRefAccess<object, float>(AccessTools.Field(Burners.FieldType.GetElementType(), "thrust"));
        private static readonly AccessTools.FieldRef<object, float> BurnerFuelUse = AccessTools.FieldRefAccess<object, float>(AccessTools.Field(Burners.FieldType.GetElementType(), "fuelConsumption"));
        private static readonly Side Left = new Side("Left"), Right = new Side("Right");

        /// <summary>The engines of every aircraft of ours in the air, with their afterburners.</summary>
        private static readonly Dictionary<Turbojet, (EagleEngines Owner, object[] Burners)> Flying = new Dictionary<Turbojet, (EagleEngines, object[])>();

        [SerializeField] private F15Engines ex;
        [SerializeField] private float dryShare = 1f, burnerShare = 1f;
        [SerializeField] private Detail detail;
        [SerializeField] private MeshFilter leftNozzle, rightNozzle;

        /// <summary>For each opening all levels of detail.</summary>
        [SerializeField] private Mesh[] leftShapes = Array.Empty<Mesh>(), rightShapes = Array.Empty<Mesh>();

        /// <param name="nozzles">Null without a screen.</param>
        internal void Fit(Aircraft aircraft, Variant variant, Nozzles nozzles)
        {
            ex = aircraft.GetComponent<F15Engines>();
            if (ex == null) throw new InvalidOperationException("the F-15EX's engine script is missing");
            dryShare = variant.Dry / ExDry;
            burnerShare = variant.Burner / ExBurner;
            foreach (Side side in new[] { Left, Right })
            {
                Turbojet engine = side.Engine(ex);
                engine.maxThrust = variant.Dry;
                FuelUse(engine) = variant.DryFuel;
                Steering(engine) = Vector3.zero;
                foreach (object burner in BurnersOf(side.Nozzle(ex)))
                {
                    BurnerThrust(burner) = variant.Burner;
                    BurnerFuelUse(burner) = variant.BurnerFuel;
                }
                var moved = new Vector3(side == Left ? -Moved.x : Moved.x, Moved.y, Moved.z);
                foreach (Transform effect in new[] { side.Flame(ex), side.Glow(ex) })
                    if (effect != null) effect.position += aircraft.transform.TransformDirection(moved);
            }
            if (nozzles == null) return;
            detail = nozzles.Detail;
            (leftNozzle, leftShapes) = nozzles.Left;
            (rightNozzle, rightShapes) = nozzles.Right;
        }

        private static object[] BurnersOf(JetNozzle nozzle) => ((object[])Burners.GetValue(nozzle)).Where(burner => burner != null).ToArray();

        private void Awake()
        {
            foreach (Side side in new[] { Left, Right }) Flying[side.Engine(ex)] = (this, BurnersOf(side.Nozzle(ex)));
        }

        private void OnDestroy()
        {
            // An engine that was shot off may be gone already, so look for it by reference.
            foreach (Turbojet engine in Flying.Keys.Where(engine => engine == null || ex != null && (engine == Left.Engine(ex) || engine == Right.Engine(ex))).ToArray())
                Flying.Remove(engine);
        }

        /// <summary>The F-15EX sets thrust and steering before every physics step. This runs right after that.</summary>
        internal static void BeforeEngine(Turbojet __instance)
        {
            if (!Flying.TryGetValue(__instance, out (EagleEngines Owner, object[] Burners) flying) || flying.Owner == null) return;
            __instance.maxThrust *= flying.Owner.dryShare;
            foreach (object burner in flying.Burners) BurnerThrust(burner) *= flying.Owner.burnerShare;
            Steering(__instance) = Vector3.zero;
        }

        private void LateUpdate()
        {
            Turn(Left, leftNozzle, leftShapes);
            Turn(Right, rightNozzle, rightShapes);
        }

        private void Turn(Side side, MeshFilter nozzle, Mesh[] shapes)
        {
            float opening = Mathf.Clamp01(side.Opening(ex));
            if (nozzle != null)
            {
                Mesh shape = shapes[Mathf.RoundToInt(opening * (Nozzle.Openings - 1)) * Model.Levels + detail.Level];
                if (nozzle.sharedMesh != shape) nozzle.sharedMesh = shape;
            }
            Transform flame = side.Flame(ex), glow = side.Glow(ex);
            float width = Nozzle.ExitRadius(opening) / FlameWidth;
            if (flame != null) flame.localScale = new Vector3(width, width, 1f);
            width = 0.45f + 0.15f * opening;
            if (glow != null) glow.localScale = new Vector3(width, width, FlameWidth);
        }

        /// <summary>One side of the F-15EX's engine script.</summary>
        private sealed class Side
        {
            internal readonly AccessTools.FieldRef<F15Engines, Turbojet> Engine;
            internal readonly AccessTools.FieldRef<F15Engines, JetNozzle> Nozzle;
            internal readonly AccessTools.FieldRef<F15Engines, Transform> Flame, Glow;
            internal readonly AccessTools.FieldRef<F15Engines, float> Opening;

            internal Side(string name)
            {
                Engine = AccessTools.FieldRefAccess<F15Engines, Turbojet>("engine" + name);
                Nozzle = AccessTools.FieldRefAccess<F15Engines, JetNozzle>("nozzle" + name);
                Flame = AccessTools.FieldRefAccess<F15Engines, Transform>("flameAnchor" + name);
                Glow = AccessTools.FieldRefAccess<F15Engines, Transform>("glow" + name);
                Opening = AccessTools.FieldRefAccess<F15Engines, float>("aperture" + name);
            }
        }
    }
}
