using System;
using UnityEngine;

namespace Mantis.Family;

/// <summary>Cuts the hull's wings off at a hinge and hangs them there again, so that they can turn.</summary>
internal static class FoldedSkin
{
    /// <summary>The hull's material for the closed ends: plain grey.</summary>
    internal const int End = 1;

    /// <returns>The right hinge and the left one. They stand straight, and the wing's frame is the hull's.</returns>
    /// <param name="middle">What else happens to the piece that stays.</param>
    internal static Transform[] Cut(MeshFilter body, Layout.Hinge hinge, Func<Sheet, Sheet> middle, string name)
    {
        Material[] paint = body.GetComponent<MeshRenderer>().sharedMaterials;
        (Sheet rest, Sheet right) = Skins.Read(body.sharedMesh).Cut(System.Numerics.Vector3.UnitX, hinge.At.X, End);
        (Sheet hull, Sheet left) = rest.Cut(-System.Numerics.Vector3.UnitX, hinge.At.X, End);
        body.sharedMesh = Skins.Make(middle(hull), name + "_Hull", readable: true);
        Transform Hang(Sheet wing, float side)
        {
            var turns = new GameObject(side > 0f ? "wing_R" : "wing_L").transform;
            turns.SetParent(body.transform.parent, false);
            turns.localPosition = Skins.Real(hinge.On(side));
            Skins.Piece("Panel", turns, Skins.Make(wing, name + "_" + turns.name), paint).transform.localPosition = -turns.localPosition;
            return turns;
        }
        return new[] { Hang(right, 1f), Hang(left, -1f) };
    }

    internal static Quaternion[] Folded(Layout.Hinge hinge) => new[] { Skins.Real(hinge.Folded(1f)), Skins.Real(hinge.Folded(-1f)) };
}
