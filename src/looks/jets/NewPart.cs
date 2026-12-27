using System.Linq;
using UnityEngine;

namespace Looks.Jets;

/// <summary>A whole new mesh for one part of an aircraft, as model/export.py writes it.</summary>
internal sealed class NewPart
{
    /// <summary>The group of the mod's model that the part belongs to, and its name there.</summary>
    internal string Group, Name;

    /// <summary>How many points the mod's own mesh has.</summary>
    private int before;

    private Shape shape;

    /// <summary>How far each point moves when the part bends, for each way it can.</summary>
    private (string name, Vector3[] moves)[] bends;

    internal static NewPart[] Read(Reader file, bool withBends)
    {
        var all = new NewPart[file.Short()];
        for (int a = 0; a < all.Length; a++)
        {
            NewPart one = all[a] = new NewPart { Group = file.Text(), Name = file.Text(), before = file.Short() };
            int count = file.Short();
            one.shape = Shape.Read(file, count);
            one.shape.Corners = new[] { file.Corners() };
            one.bends = new (string, Vector3[])[withBends ? file.Byte() : 0];
            for (int i = 0; i < one.bends.Length; i++) one.bends[i] = (file.Text(), file.Many<Vector3>(count));
        }
        file.End();
        return all;
    }

    /// <summary>Another version of the mod may have changed the part.</summary>
    internal bool Fits(Mesh mesh) => mesh != null && mesh.isReadable && mesh.vertexCount == before && mesh.blendShapeCount == bends.Length;

    internal void Replace(Mesh mesh)
    {
        mesh.ClearBlendShapes();
        mesh.Clear();
        shape.Fill(mesh);
        if (bends.Length == 0) return;
        // The nozzles open and close as one bone with a shape that bends, as the mod sets them up.
        mesh.bindposes = new[] { Matrix4x4.identity };
        mesh.boneWeights = Enumerable.Repeat(new BoneWeight { weight0 = 1f }, shape.Points.Length).ToArray();
        foreach ((string name, Vector3[] moves) in bends) mesh.AddBlendShapeFrame(name, 100f, moves, null, null);
    }
}
