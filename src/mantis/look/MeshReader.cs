using System;
using System.Linq;
using Mantis.Family;
using UnityEngine;
using UnityEngine.Rendering;
using Flat = System.Numerics.Vector3;

namespace Mantis.Look;

/// <summary>Reads a small mesh. The author left most of them on the graphics card only, so those are fetched from there.</summary>
internal static class MeshReader
{
    /// <returns>Null if this one can't be read, for example on a server without a graphics card.</returns>
    internal static Sheet Read(Mesh mesh)
    {
        if (mesh.isReadable) return Skins.Read(mesh);
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || mesh.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32) return null;
        int stream = mesh.GetVertexAttributeStream(VertexAttribute.Position), stride = mesh.GetVertexBufferStride(stream), offset = mesh.GetVertexAttributeOffset(VertexAttribute.Position);
        byte[] points = Fetch(mesh.GetVertexBuffer(stream)), corners = Fetch(mesh.GetIndexBuffer());
        if (points == null || corners == null || points.Length < stride * mesh.vertexCount) return null;
        var at = new Vector3[mesh.vertexCount];
        for (int i = 0; i < at.Length; i++)
        {
            int from = i * stride + offset;
            at[i] = new Vector3(BitConverter.ToSingle(points, from), BitConverter.ToSingle(points, from + 4), BitConverter.ToSingle(points, from + 8));
        }
        bool wide = mesh.indexFormat == IndexFormat.UInt32;
        var copy = new Mesh { indexFormat = mesh.indexFormat, vertices = at, subMeshCount = mesh.subMeshCount };
        for (int part = 0; part < mesh.subMeshCount; part++)
        {
            SubMeshDescriptor its = mesh.GetSubMesh(part);
            if (its.topology != MeshTopology.Triangles) return null;
            copy.SetTriangles(Enumerable.Range(its.indexStart, its.indexCount).Select(i => its.baseVertex + (wide ? BitConverter.ToInt32(corners, i * 4) : BitConverter.ToUInt16(corners, i * 2))).ToArray(), part);
        }
        // Edges are sharp in these because their corners are double, so the normals come out as they were.
        copy.RecalculateNormals();
        Sheet sheet = Skins.Read(copy);
        UnityEngine.Object.Destroy(copy);
        return sheet;
    }

    private static byte[] Fetch(GraphicsBuffer from)
    {
        if (from == null) return null;
        using (from)
        {
            var bytes = new byte[from.count * from.stride];
            from.GetData(bytes);
            return bytes;
        }
    }
}
