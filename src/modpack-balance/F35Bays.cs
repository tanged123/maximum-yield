using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Keeps the F-35A's internal weapons behind its closed bay doors. Its mod places them itself, with two mistakes:
    /// it assumes a bay that reaches a few centimetres through the doors, and it moves the missiles of a rack after the
    /// game has noted where they belong, so every reload puts the lower ones back outside.
    /// </summary>
    internal static class F35Bays
    {
        /// <summary>The F-35A, and the F-35B that Plane Variants makes from it.</summary>
        internal static readonly HashSet<string> Aircraft = new HashSet<string> { "F35A_Vector2080", "MY_F35B" };

        /// <summary>
        /// The room in the right bay in metres, in the aircraft's own axes; the left one mirrors it. Measured from the
        /// closed doors in the mod's own model. The doors curve up towards the outside, which sets the outer limit.
        /// </summary>
        private static readonly Vector3 Low = new Vector3(0.33f, -0.85f, -1.4f);
        private static readonly Vector3 High = new Vector3(1.38f, 0.05f, 3.05f);

        /// <summary>Boxes around round missiles overstate their size, so this much more still fits.</summary>
        private const float Slack = 0.02f;

        private static readonly AccessTools.FieldRef<MountedMissile, Vector3> RestPosition =
            AccessTools.FieldRefAccess<MountedMissile, Vector3>("mountedPosition");

        private static readonly Dictionary<WeaponMount, bool> tooBig = new Dictionary<WeaponMount, bool>();

        /// <summary>
        /// Runs after the mod's Driver.KeepInside, which it calls once for each rack it has placed. The side is -1 for
        /// left and 1 for right.
        /// </summary>
        internal static void AfterKeepInside(Component __instance, Transform rack, Component[] stores, int side)
        {
            Transform aircraft = __instance.transform;
            if (side != 0 && TryMeasure(stores, aircraft, out Vector3 low, out Vector3 high))
                rack.position += aircraft.TransformVector(IntoBay(low, high, side));
            foreach (Component store in stores)
                if (store is MountedMissile missile) RestPosition(missile) = missile.transform.localPosition;
        }

        /// <summary>The shortest move that brings a box into the bay. One that is too big for it is centred.</summary>
        internal static Vector3 IntoBay(Vector3 low, Vector3 high, int side)
        {
            float x = side < 0 ? Shift(low.x, high.x, -High.x, -Low.x) : Shift(low.x, high.x, Low.x, High.x);
            return new Vector3(x, Shift(low.y, high.y, Low.y, High.y), Shift(low.z, high.z, Low.z, High.z));
        }

        private static float Shift(float low, float high, float min, float max)
        {
            if (high - low > max - min) return (min + max - low - high) / 2f;
            return low < min ? min - low : high > max ? max - high : 0f;
        }

        internal static bool Fits(Vector3 size)
        {
            Vector3 room = High - Low;
            return size.x <= room.x + Slack && size.y <= room.y + Slack && size.z <= room.z + Slack;
        }

        internal static bool IsBay(HardpointSet station)
        {
            return station.hardpoints != null && station.hardpoints.Exists(point => point?.bayDoors != null && point.bayDoors.Length > 0);
        }

        /// <summary>Whether a rack would stick out of the closed bay however it is placed.</summary>
        internal static bool TooBig(WeaponMount mount)
        {
            if (tooBig.TryGetValue(mount, out bool known)) return known;
            bool result = false;
            if (mount.prefab != null)
            {
                Component[] stores = mount.prefab.GetComponentsInChildren<MountedMissile>(true);
                result = TryMeasure(stores, mount.prefab.transform, out Vector3 low, out Vector3 high) && !Fits(high - low);
            }
            return tooBig[mount] = result;
        }

        /// <summary>The box around the visible parts of some weapons, in the axes of the given transform.</summary>
        private static bool TryMeasure(Component[] stores, Transform axes, out Vector3 low, out Vector3 high)
        {
            low = Vector3.positiveInfinity;
            high = Vector3.negativeInfinity;
            foreach (Component store in stores)
            {
                foreach (MeshFilter filter in store.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;
                    Bounds bounds = filter.sharedMesh.bounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                        Vector3 point = axes.InverseTransformPoint(filter.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign)));
                        low = Vector3.Min(low, point);
                        high = Vector3.Max(high, point);
                    }
                }
            }
            return low.x <= high.x;
        }
    }
}
