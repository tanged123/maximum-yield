using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// The F-4E works out every point of its three landing gear models again whenever a strut moved by a hundredth of a
    /// millimetre, which on the ground is in every frame. Here it waits until the strut has moved about as far as one
    /// pixel on the screen. The wheels themselves still move in every frame.
    /// </summary>
    internal static class PhantomGear
    {
        private const string Gear = "F4PhantomMod.F4GearArticulation";
        private const float LeastMove = 1e-5f, LeastTurn = 1e-4f; // the mod's own limits, in metres and degrees
        private const float SteeringArm = 0.5f; // metres from the axis the nose wheel turns around to the parts farthest out

        private static int frame = -1;
        private static Vector3 eye;
        private static float pixel; // the width of one pixel, one metre from the camera

        public static void Install(Harmony harmony)
        {
            Type type = SceneSearch.FindType(Gear);
            if (type == null) return; // not installed
            MethodInfo render = AccessTools.DeclaredMethod(type, "Render", new[] { typeof(float), typeof(Quaternion) })
                ?? throw new MissingMethodException(Gear, "Render");
            Plugin.Rewrite(harmony, render, typeof(PhantomGear), nameof(Replace));
            Targets.Others.Add(render);
            Plugin.Log.LogInfo("The F-4E's landing gear is only redone when the change can be seen.");
        }

        private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> code)
        {
            int moves = 0, turns = 0;
            foreach (CodeInstruction step in code)
            {
                bool move = step.opcode == OpCodes.Ldc_R4 && (float)step.operand == LeastMove;
                bool turn = step.opcode == OpCodes.Ldc_R4 && (float)step.operand == LeastTurn;
                if (!move && !turn)
                {
                    yield return step;
                    continue;
                }
                if (move) moves++;
                else turns++;
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(step);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PhantomGear), move ? nameof(Move) : nameof(Turn)));
            }
            if (moves != 1 || turns != 1) throw new InvalidOperationException($"The F-4E compares {moves} moves and {turns} turns instead of one each.");
        }

        /// <summary>How far a strut may move, in metres, before its model is redone.</summary>
        private static float Move(Component gear)
        {
            if (frame != Time.frameCount)
            {
                frame = Time.frameCount;
                Camera camera = Camera.main;
                pixel = camera ? 2 * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2) / Mathf.Max(1, camera.pixelHeight) : 0;
                if (camera) eye = camera.transform.position;
            }
            return Limit(Vector3.Distance(eye, gear.transform.position), pixel);
        }

        /// <summary>How far the nose wheel may turn, in degrees, before its model is redone.</summary>
        private static float Turn(Component gear) => Mathf.Max(LeastTurn, Move(gear) / SteeringArm * Mathf.Rad2Deg);

        internal static float Limit(float distance, float pixel) => Mathf.Max(LeastMove, distance * pixel);
    }
}
