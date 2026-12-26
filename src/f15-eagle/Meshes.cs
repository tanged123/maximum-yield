using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace F15Eagle
{
    /// <summary>Turns the model's pieces into the game's meshes. Both aircraft use the same ones.</summary>
    internal static class Meshes
    {
        internal static Mesh[] Make(Model.Piece piece) => piece.Shapes.Select((shape, level) => Make(shape, shape.Points, Name(piece, level))).ToArray();

        /// <summary>Every opening of a nozzle, each in all levels of detail.</summary>
        internal static Mesh[] MakeNozzle(Model.Piece piece) => Enumerable.Range(0, Nozzle.Openings).SelectMany(step =>
            piece.Shapes.Select((shape, level) => Make(shape, Nozzle.Open(shape.Points, step / (Nozzle.Openings - 1f)), $"{Name(piece, level)} {step}"))).ToArray();

        private static string Name(Model.Piece piece, int level) => $"F-15 {piece.Part}/{piece.Pivot} {piece.Sheet} {level}";

        private static Mesh Make(Model.Shape shape, float[] points, string name)
        {
            int count = points.Length / 3;
            Vector3[] places = Vectors(points), normals = Vectors(shape.Normals);
            var uv = new Vector2[count];
            var tangents = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                uv[i] = new Vector2(shape.Places[2 * i], shape.Places[2 * i + 1]);
                // The normal map is flat, so any direction along the surface will do.
                Vector3 along = Vector3.Cross(normals[i], Mathf.Abs(normals[i].y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                tangents[i] = new Vector4(along.x, along.y, along.z, 1f);
            }
            var mesh = new Mesh { name = name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(places);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Vector3[] Vectors(float[] numbers)
        {
            var vectors = new Vector3[numbers.Length / 3];
            for (int i = 0; i < vectors.Length; i++) vectors[i] = new Vector3(numbers[3 * i], numbers[3 * i + 1], numbers[3 * i + 2]);
            return vectors;
        }
    }
}
