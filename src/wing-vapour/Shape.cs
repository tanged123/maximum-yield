using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace WingVapour;

/// <summary>
/// Finds the wings of one aircraft in the shape that is drawn. Its colliders won't do: some modded jets keep those of the aircraft they
/// were made from. The game keeps most shapes only on the graphics card, so they are fetched from there in the background, which takes
/// some frames. Done once for each type of aircraft; <see cref="Craft"/> remembers the result.
/// </summary>
internal sealed class Shape
{
    /// <summary>Pieces smaller than this (m) both ways are no part of a wing's outline.</summary>
    private const float Small = .6f;

    /// <summary>More bytes than any wing has: something else, left out.</summary>
    private const long Huge = 64_000_000;

    private sealed class Piece
    {
        internal Transform Holder;
        internal Matrix4x4 Place;

        /// <summary>As plain numbers; for a shape that had to be fetched, made from the bytes below.</summary>
        internal float[] Xyz;
        internal int[] Triangles;

        internal byte[] Points, Corners;
        internal int Count, Stride, Offset;
        internal bool Half, Wide;
        internal SubMeshDescriptor[] Parts;
        internal bool Here => Xyz != null || Points != null && Corners != null;
    }

    private readonly List<Piece> pieces = new();
    private readonly Relief relief = new();
    private Task work;

    internal List<Layout.Station> Left { get; private set; } = new();
    internal List<Layout.Station> Right { get; private set; } = new();
    internal float HalfSpan => relief.HalfSpan;

    internal Transform Holder(int part) => pieces[part].Holder;

    /// <summary>A place on the aircraft, as seen from the piece it lies on when the shape was taken.</summary>
    internal Vector3 Inside(int part, Vector3 place) => pieces[part].Place.inverse.MultiplyPoint3x4(place);

    internal Shape(Transform root)
    {
        var far = new HashSet<Renderer>(); // simpler copies for the distance
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>())
        {
            LOD[] steps = group.GetLODs();
            for (int i = 1; i < steps.Length; i++) far.UnionWith(steps[i].renderers);
            if (steps.Length > 0) far.ExceptWith(steps[0].renderers);
        }
        Matrix4x4 home = root.worldToLocalMatrix;
        foreach (MeshRenderer drawn in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!drawn.enabled || far.Contains(drawn) || !drawn.TryGetComponent(out MeshFilter filter)) continue;
            Mesh mesh = filter.sharedMesh;
            Material paint = drawn.sharedMaterial;
            if (mesh == null || paint == null || paint.renderQueue >= (int)RenderQueue.GeometryLast) continue; // glass, glow, other vapour
            Matrix4x4 place = home * drawn.transform.localToWorldMatrix;
            Vector3 size = mesh.bounds.size;
            Vector3 x = place.MultiplyVector(new Vector3(size.x, 0f, 0f)), y = place.MultiplyVector(new Vector3(0f, size.y, 0f)),
                z = place.MultiplyVector(new Vector3(0f, 0f, size.z));
            if (Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x) < Small && Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z) < Small) continue;
            if (Fetch(mesh) is not { } piece) continue;
            piece.Holder = drawn.transform;
            piece.Place = place;
            pieces.Add(piece);
        }
    }

    private static Piece Fetch(Mesh mesh)
    {
        if (mesh.isReadable) return new Piece { Xyz = Flat(mesh.vertices), Triangles = mesh.triangles };
        VertexAttributeFormat format = mesh.GetVertexAttributeFormat(VertexAttribute.Position);
        if (format != VertexAttributeFormat.Float32 && format != VertexAttributeFormat.Float16) return null;
        int stream = mesh.GetVertexAttributeStream(VertexAttribute.Position);
        GraphicsBuffer points = mesh.GetVertexBuffer(stream), corners = mesh.GetIndexBuffer();
        if (points == null || corners == null || (long)points.count * points.stride > Huge || (long)corners.count * corners.stride > Huge)
        {
            points?.Dispose();
            corners?.Dispose();
            return null;
        }
        var piece = new Piece
        {
            Count = mesh.vertexCount, Stride = mesh.GetVertexBufferStride(stream), Offset = mesh.GetVertexAttributeOffset(VertexAttribute.Position),
            Half = format == VertexAttributeFormat.Float16, Wide = mesh.indexFormat == IndexFormat.UInt32, Parts = new SubMeshDescriptor[mesh.subMeshCount]
        };
        for (int i = 0; i < piece.Parts.Length; i++) piece.Parts[i] = mesh.GetSubMesh(i);
        Bring(points, bytes => piece.Points = bytes);
        Bring(corners, bytes => piece.Corners = bytes);
        return piece;
    }

    // What arrives stays only for that frame, so it is copied at once.
    private static void Bring(GraphicsBuffer from, Action<byte[]> to) => AsyncGPUReadback.Request(from, answer =>
    {
        to(answer.hasError ? Array.Empty<byte>() : answer.GetData<byte>().ToArray());
        from.Dispose();
    });

    private static float[] Flat(Vector3[] points)
    {
        var flat = new float[3 * points.Length];
        for (int i = 0; i < points.Length; i++) { flat[3 * i] = points[i].x; flat[3 * i + 1] = points[i].y; flat[3 * i + 2] = points[i].z; }
        return flat;
    }

    /// <summary>Asked every frame: whether the wings are found, or known to be missing.</summary>
    internal bool Ready()
    {
        if (work != null)
        {
            if (!work.IsCompleted) return false;
            if (work.Exception != null) throw work.Exception;
            return true;
        }
        if (!pieces.TrueForAll(piece => piece.Here)) return false;
        work = Task.Run(Find);
        return false;
    }

    // Not on the game's thread: only numbers from here on.
    private void Find()
    {
        for (int part = 0; part < pieces.Count; part++)
        {
            Piece piece = pieces[part];
            Matrix4x4 m = piece.Place;
            if (piece.Xyz == null) Read(piece);
            float[] from = piece.Xyz;
            var to = new float[from.Length];
            for (int i = 0; i < from.Length; i += 3)
            {
                float x = from[i], y = from[i + 1], z = from[i + 2];
                to[i] = m.m00 * x + m.m01 * y + m.m02 * z + m.m03;
                to[i + 1] = m.m10 * x + m.m11 * y + m.m12 * z + m.m13;
                to[i + 2] = m.m20 * x + m.m21 * y + m.m22 * z + m.m23;
            }
            relief.Add(to, piece.Triangles, part);
            piece.Xyz = null;
            piece.Triangles = null;
            piece.Points = piece.Corners = null;
        }
        if (relief.HalfSpan < 1f) return;
        Left = Layout.Wing(-1f, relief.HalfSpan, relief.Front, relief.Back, relief.Feel);
        Right = Layout.Wing(1f, relief.HalfSpan, relief.Front, relief.Back, relief.Feel);
    }

    private static void Read(Piece piece)
    {
        piece.Xyz = Array.Empty<float>();
        piece.Triangles = Array.Empty<int>();
        if (piece.Points.Length == 0 || piece.Corners.Length == 0) return;
        var xyz = new float[3 * piece.Count];
        for (int i = 0; i < piece.Count; i++)
            for (int axis = 0; axis < 3; axis++)
            {
                int at = i * piece.Stride + piece.Offset;
                xyz[3 * i + axis] = piece.Half ? Relief.Half(BitConverter.ToUInt16(piece.Points, at + 2 * axis)) : BitConverter.ToSingle(piece.Points, at + 4 * axis);
            }
        var triangles = new List<int>();
        foreach (SubMeshDescriptor part in piece.Parts)
        {
            if (part.topology != MeshTopology.Triangles) continue;
            for (int i = part.indexStart; i < part.indexStart + part.indexCount; i++)
                triangles.Add(part.baseVertex + (piece.Wide ? BitConverter.ToInt32(piece.Corners, 4 * i) : BitConverter.ToUInt16(piece.Corners, 2 * i)));
        }
        piece.Xyz = xyz;
        piece.Triangles = triangles.ToArray();
    }
}
