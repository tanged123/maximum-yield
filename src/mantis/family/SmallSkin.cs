using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mantis.Family;

/// <summary>The Mantis's model made smaller, with shorter wings that fold back along the hull: what the air-launched version looks like.</summary>
internal sealed class SmallSkin
{
    /// <summary>Names of the model's own, for its camera ball.</summary>
    private static readonly string[] Ball = { "Fairing", "Swivel", "Housing" };

    /// <summary>Beyond this share of the screen's height it is drawn with everything on it, and below the other not at all.</summary>
    private const float Near = 0.12f, Gone = 0.004f;

    /// <summary>How coarse it may be from afar, in metres of the full-size model.</summary>
    private const float Coarse = 0.07f;

    internal readonly Transform Root;

    /// <summary>The right wing's hinge and the left one's. They stand straight when the wings are spread.</summary>
    internal readonly Transform[] Hinges = new Transform[2];

    /// <param name="mantis">The finished Mantis. It is copied first, because the doors of its landing gear have to be shut.</param>
    internal SmallSkin(GameObject mantis, Transform shelf)
    {
        Transform model = UnityEngine.Object.Instantiate(mantis, shelf, false).transform;
        model.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            ShutDoors(model);
            Root = new GameObject("Skin").transform;
            Root.SetParent(shelf, false);
            Build(model);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(model.gameObject);
        }
        Root.localPosition = Skins.Real(Layout.SmallAt);
        Root.localScale = Vector3.one * Layout.Small;
    }

    private static void ShutDoors(Transform model)
    {
        foreach (LandingGear leg in model.GetComponentsInChildren<LandingGear>(true))
            foreach (object door in (IEnumerable)Methods.Field(typeof(LandingGear), "gearDoors").GetValue(leg))
                ((Transform)Methods.Field(door.GetType(), "transform").GetValue(door)).localEulerAngles = (Vector3)Methods.Field(door.GetType(), "closedAngle").GetValue(door);
    }

    private void Build(Transform model)
    {
        Layout.Span span = Layout.ShortWings;
        Layout.Hinge hinge = Layout.Carried;
        MeshFilter body = Skins.Body(model);
        Material[] paint = body.GetComponent<MeshRenderer>().sharedMaterials;
        List<(MeshRenderer Piece, Vector3 Middle)> pieces = Skins.Pieces(model).Where(one => one.Piece.transform != body.transform).ToList();

        // One frame for what sits on the wings' roots and one on each wing. They shorten whatever is in them.
        var roots = new Transform[2];
        var wings = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1f : -1f;
            roots[i] = Frame(side > 0f ? "root_R" : "root_L", Root, new Vector3(span.Frame(side), 0f, 0f), span.Factor);
            System.Numerics.Vector3 at = hinge.On(side);
            Hinges[i] = Frame(side > 0f ? "wing_R" : "wing_L", Root, new Vector3(span.X(at.X), at.Y, at.Z), 1f);
            wings[i] = Frame("Shorter", Hinges[i], new Vector3(span.Frame(side), 0f, 0f) - Hinges[i].localPosition, span.Factor);
        }

        Sheet whole = Skins.Read(body.sharedMesh);
        (Sheet rest, Sheet right) = whole.Cut(System.Numerics.Vector3.UnitX, hinge.At.X, FoldedSkin.End);
        (Sheet hull, Sheet left) = rest.Cut(-System.Numerics.Vector3.UnitX, hinge.At.X, FoldedSkin.End);
        hull = span.Apply(hull);
        var near = new List<Renderer>();
        var far = new List<Renderer>();
        // The AC-91 draws what stands in its hangars by itself, and knows a far shape by "lod1" in its name.
        foreach ((Sheet sheet, Transform parent, string name) in new[] { (hull, Root, "Hull"), (right, wings[0], "WingR"), (left, wings[1], "WingL") })
        {
            near.Add(Skins.Piece(name, parent, Skins.Make(sheet, "MQ53L_" + name, readable: parent == Root), paint).GetComponent<Renderer>());
            far.Add(Skins.Piece(name + "_lod1", parent, Skins.Make(sheet.Coarser(Coarse), "MQ53L_" + name + "_far", readable: parent == Root), paint).GetComponent<Renderer>());
        }

        foreach ((MeshRenderer piece, Vector3 middle) in pieces)
        {
            if (Skins.IsUnder(piece.transform, "Landing Gear") && Skins.Above(piece.transform, DoorOf(piece.name), model) == null) continue;
            bool wing = span.Changes(new System.Numerics.Vector3(middle.x, middle.y, middle.z));
            int side = middle.x > 0f ? 0 : 1;
            Transform parent = !wing ? Root : Mathf.Abs(middle.x) > hinge.At.X ? wings[side] : roots[side];
            Transform copy = Skins.Piece(piece.name, parent, piece.GetComponent<MeshFilter>().sharedMesh, piece.sharedMaterials).transform;
            copy.localPosition = model.InverseTransformPoint(piece.transform.position) + (Ball.Contains(piece.name) ? Vector3.up * Layout.BallUp : Vector3.zero);
            copy.localRotation = Quaternion.Inverse(model.rotation) * piece.transform.rotation;
            copy.localScale = piece.transform.lossyScale;
            near.Add(copy.GetComponent<Renderer>());
        }

        var distances = Root.gameObject.AddComponent<LODGroup>();
        distances.SetLODs(new[] { new LOD(Near, near.ToArray()), new LOD(Gone, far.ToArray()) });
        distances.RecalculateBounds();
    }

    /// <summary>The doors stay, shut. The wheels and legs are the Q-4D's.</summary>
    private static string DoorOf(string piece) => piece.EndsWith(" door") ? piece + " Hinge" : "";

    private static Transform Frame(string name, Transform parent, Vector3 at, float width)
    {
        Transform frame = new GameObject(name).transform;
        frame.SetParent(parent, false);
        frame.localPosition = at;
        frame.localScale = new Vector3(width, 1f, 1f);
        return frame;
    }

    /// <summary>A place on the full-size Mantis, seen from the small one.</summary>
    internal static Vector3 Place(float x, float y, float z) => Skins.Real(Layout.SmallAt) + new Vector3(Layout.ShortWings.X(x), y, z) * Layout.Small;
}
