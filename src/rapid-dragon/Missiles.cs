using UnityEngine;

namespace RapidDragon
{
    /// <summary>The B-52J mod's missiles: a copy of how they look folded, for the boxes, and their direction.</summary>
    internal static class Missiles
    {
        internal const string Guid = "com.ironman1213.b52systems";

        /// <summary>
        /// Version 0.9.2 of the mod draws its missiles with the nose along z, but hangs that drawing turned by half a circle, so
        /// the tail is in front. A later version that hangs it straight is left as it is.
        /// </summary>
        internal static bool NoseFirst = true;

        /// <summary>What the mod calls the part that shows the missile.</summary>
        private const string Model = "B52_model";

        /// <summary>The folded missile is .51 m high without its tail fin. This is the middle of its body, from the lowest point.</summary>
        private const float Belly = .26f;

        internal static bool Backwards(Transform part) => NoseFirst && part.name == Model && (part.localRotation * Vector3.forward).z < -.9f;

        /// <summary>Turns the missile that flies. The model's middle is its own zero, so it stays where it was.</summary>
        internal static void Turn(GameObject missile)
        {
            foreach (Transform part in missile.GetComponentsInChildren<Transform>(true))
                if (Backwards(part)) part.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Copies what is seen of a missile on a rack below <paramref name="cell"/>, and moves the cell so that the middle of the
        /// missile's body sits at <paramref name="seat"/>. The missile that flies later starts at the cell. False when nothing is seen.
        /// </summary>
        internal static bool Copy(Transform missile, Transform cell, Vector3 seat)
        {
            Transform folded = Pallets.Child(cell, "Folded");
            folded.localScale = missile.localScale;
            var low = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 high = -low;
            CopyParts(missile, folded, cell, ref low, ref high);
            if (low.x > high.x) return false;
            Vector3 middle = (low + high) * .5f;
            cell.localPosition = seat - new Vector3(middle.x, low.y + Belly, middle.z);
            return true;
        }

        private static void CopyParts(Transform from, Transform to, Transform cell, ref Vector3 low, ref Vector3 high)
        {
            MeshRenderer look = from.GetComponent<MeshRenderer>();
            MeshFilter shape = from.GetComponent<MeshFilter>();
            if (look != null && look.enabled && shape != null && shape.sharedMesh != null)
            {
                to.gameObject.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
                to.gameObject.AddComponent<MeshRenderer>().sharedMaterials = look.sharedMaterials;
                Bounds box = shape.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
                    Vector3 point = Up(to, cell, box.center + Vector3.Scale(box.extents, sign));
                    low = Vector3.Min(low, point);
                    high = Vector3.Max(high, point);
                }
            }
            for (int i = 0; i < from.childCount; i++)
            {
                Transform part = from.GetChild(i);
                if (!part.gameObject.activeSelf || part.GetComponentInChildren<MeshRenderer>(true) == null) continue;
                Transform copy = Pallets.Child(to, part.name);
                copy.localPosition = part.localPosition;
                copy.localRotation = Backwards(part) ? Quaternion.identity : part.localRotation;
                copy.localScale = part.localScale;
                CopyParts(part, copy, cell, ref low, ref high);
            }
        }

        private static Vector3 Up(Transform part, Transform cell, Vector3 point)
        {
            for (; part != cell; part = part.parent) point = part.localPosition + part.localRotation * Vector3.Scale(part.localScale, point);
            return point;
        }
    }
}
