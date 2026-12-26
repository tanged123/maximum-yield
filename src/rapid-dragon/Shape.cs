using System.Collections.Generic;
using UnityEngine;

namespace RapidDragon
{
    internal enum Paint { Panel, Frame, Metal, Inside, Strap, Chute, Yellow, Black, Letters, Control }

    /// <summary>A mesh put together from blocks and bars, each in one paint. It asks nothing of the graphics card.</summary>
    internal sealed class Shape
    {
        /// <summary>One colour for each <see cref="Paint"/>, in the same order. Frame and straps follow Eroge's pallets: blue-grey steel and near-black webbing.</summary>
        internal static readonly Color32[] Colours =
        {
            new Color32(176, 180, 178, 255), new Color32(92, 110, 118, 255), new Color32(124, 138, 145, 255), new Color32(58, 61, 63, 255),
            new Color32(38, 44, 46, 255), new Color32(88, 94, 62, 255), new Color32(206, 160, 30, 255), new Color32(30, 31, 32, 255),
            new Color32(48, 52, 56, 255), new Color32(66, 72, 70, 255)
        };

        internal readonly List<Vector3> Points = new List<Vector3>();
        internal readonly List<Vector3> Normals = new List<Vector3>();
        internal readonly List<Vector2> Places = new List<Vector2>();
        internal readonly List<int> Faces = new List<int>();

        /// <summary>A block that lies along the axes, by its middle and its size.</summary>
        internal void Block(Paint paint, float x, float y, float z, float width, float height, float length) =>
            Solid(paint, new Vector3(x, y, z), new Vector3(width * .5f, 0f, 0f), new Vector3(0f, height * .5f, 0f), new Vector3(0f, 0f, length * .5f));

        /// <summary>A square bar from one point to another. <paramref name="side"/> may not point along the bar.</summary>
        internal void Bar(Paint paint, Vector3 from, Vector3 to, Vector3 side, float width, float depth)
        {
            Vector3 along = to - from;
            Vector3 up = Unit(Vector3.Cross(along, side));
            Solid(paint, (from + to) * .5f, Unit(Vector3.Cross(up, along)) * (width * .5f), up * (depth * .5f), along * .5f);
        }

        /// <summary>A block by its middle and three half edges, which must turn like x, y and z.</summary>
        private void Solid(Paint paint, Vector3 middle, Vector3 x, Vector3 y, Vector3 z)
        {
            Face(paint, middle + x, y, z);
            Face(paint, middle - x, z, y);
            Face(paint, middle + y, z, x);
            Face(paint, middle - y, x, z);
            Face(paint, middle + z, x, y);
            Face(paint, middle - z, y, x);
        }

        /// <summary>Unity draws the side from which a triangle runs clockwise, which is the side that Cross(a, b) points to.</summary>
        private void Face(Paint paint, Vector3 middle, Vector3 a, Vector3 b)
        {
            int first = Points.Count;
            Vector3 normal = Unit(Vector3.Cross(a, b));
            var place = new Vector2(((int)paint + .5f) / Colours.Length, .5f);
            foreach (Vector3 corner in new[] { middle - a - b, middle + a - b, middle + a + b, middle - a + b })
            {
                Points.Add(corner);
                Normals.Add(normal);
                Places.Add(place);
            }
            Faces.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        private static Vector3 Unit(Vector3 v) => v / Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
    }
}
