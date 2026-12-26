using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// For every new BG-280 Bastion (in the menu, when its loadout is checked and when one spawns, the AI's too) the
    /// Courier mod works out what room its eight bay doors sweep: 101 positions of each door surface, and for each
    /// position it copies all points of the surface from Unity and goes through them. From one position to the next the
    /// surface only shifts, so here only the first is measured and the others are that box, shifted as far.
    /// </summary>
    internal static class BayDoorBoxes
    {
        private const string Bay = "Japensou.NuclearOption.Superheavy.SuperheavyForwardStowBay";

        private static ConstructorInfo newPoint, newBox;
        private static FieldInfo min, max, x, y, z;

        // The surface measured last, how it was turned, where it was and its box. The mod does one surface at a time.
        private static readonly WeakReference Surface = new WeakReference(null);
        private static Matrix4x4 measuredAt;
        private static Vector3 boxMin, boxMax;

        public static void Install(Harmony harmony)
        {
            Type type = SceneSearch.FindType(Bay);
            if (type == null) return; // not installed
            MethodInfo boundsOf = AccessTools.DeclaredMethod(type, "BoundsOf", new[] { typeof(Mesh), typeof(Matrix4x4) })
                ?? throw new MissingMethodException(Bay, "BoundsOf");
            Type box = boundsOf.ReturnType;
            min = AccessTools.DeclaredField(box, "Min") ?? throw new MissingFieldException(box.FullName, "Min");
            max = AccessTools.DeclaredField(box, "Max") ?? throw new MissingFieldException(box.FullName, "Max");
            Type point = min.FieldType;
            x = AccessTools.DeclaredField(point, "X") ?? throw new MissingFieldException(point.FullName, "X");
            y = AccessTools.DeclaredField(point, "Y") ?? throw new MissingFieldException(point.FullName, "Y");
            z = AccessTools.DeclaredField(point, "Z") ?? throw new MissingFieldException(point.FullName, "Z");
            newPoint = AccessTools.DeclaredConstructor(point, new[] { typeof(float), typeof(float), typeof(float) })
                ?? throw new MissingMethodException(point.FullName, "constructor");
            newBox = AccessTools.DeclaredConstructor(box, new[] { point, point }) ?? throw new MissingMethodException(box.FullName, "constructor");
            harmony.Patch(boundsOf, prefix: new HarmonyMethod(typeof(BayDoorBoxes), nameof(Before)), postfix: new HarmonyMethod(typeof(BayDoorBoxes), nameof(After)));
            Plugin.Log.LogInfo("The Bastion's bay doors are measured once instead of at 101 positions.");
        }

        private static bool Before(Mesh mesh, Matrix4x4 matrix, ref object __result, out bool __state)
        {
            __state = !ReferenceEquals(Surface.Target, mesh) || !SameTurn(matrix, measuredAt);
            if (__state) return true;
            var shift = new Vector3(matrix.m03 - measuredAt.m03, matrix.m13 - measuredAt.m13, matrix.m23 - measuredAt.m23);
            __result = newBox.Invoke(new[] { ToPoint(boxMin + shift), ToPoint(boxMax + shift) });
            return false;
        }

        private static void After(Mesh mesh, Matrix4x4 matrix, object __result, bool __state)
        {
            if (!__state) return;
            Surface.Target = mesh;
            measuredAt = matrix;
            boxMin = FromPoint(min.GetValue(__result));
            boxMax = FromPoint(max.GetValue(__result));
        }

        private static bool SameTurn(Matrix4x4 a, Matrix4x4 b) =>
            a.m00 == b.m00 && a.m01 == b.m01 && a.m02 == b.m02 &&
            a.m10 == b.m10 && a.m11 == b.m11 && a.m12 == b.m12 &&
            a.m20 == b.m20 && a.m21 == b.m21 && a.m22 == b.m22;

        private static object ToPoint(Vector3 p) => newPoint.Invoke(new object[] { p.x, p.y, p.z });
        private static Vector3 FromPoint(object p) => new Vector3((float)x.GetValue(p), (float)y.GetValue(p), (float)z.GetValue(p));
    }
}
