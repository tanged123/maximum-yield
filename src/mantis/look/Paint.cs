using System;
using System.Collections.Generic;
using System.Linq;
using Mantis.Family;
using UnityEngine;

namespace Mantis.Look;

/// <summary>
/// Gives the Mantis the game's own kind of aircraft paint, which shows bullet holes and soot on a damaged part, and a place on a livery's
/// picture for every painted piece. Without a livery it looks as the author painted it.
/// </summary>
internal static class Paint
{
    /// <summary>
    /// What Livery Pack looks for: a material of this name is paint, and the number after it is the quarter of a livery's picture that goes
    /// on it. 0 is the hull, 1 the intake on its back, 2 the tail, 3 all that has one plain colour (<see cref="PaintMap"/>).
    /// </summary>
    internal const string Name = "MQ53 Paint ";

    /// <summary>The hull's underside. The author squeezed it into a corner of the picture that is all this grey.</summary>
    private const int Underside = 2;
    private static readonly Color32 underside = new Color32(115, 117, 119, 255);

    private static readonly string[] plain = { "Controls", "Airframe" };
    private static readonly Dictionary<(Material, int), Material> made = new Dictionary<(Material, int), Material>();

    internal static void Put(Aircraft mantis, Aircraft donor)
    {
        Transform prefab = mantis.transform;
        Material game = donor.GetComponentsInChildren<MeshRenderer>(true).SelectMany(piece => piece.sharedMaterials)
            .FirstOrDefault(one => one != null && one.HasProperty("_Livery") && one.HasProperty("_HitPoints")) ?? throw new InvalidOperationException("the Q-4D's paint is of another kind now");

        MeshFilter body = Skins.Body(prefab);
        body.sharedMesh = Skins.Make(PaintMap.Under(Skins.Read(body.sharedMesh), Underside), "MQ53_Body", readable: true);
        MeshRenderer hull = body.GetComponent<MeshRenderer>();
        Material[] its = hull.sharedMaterials;
        for (int i = 0; i < its.Length; i++)
            if (its[i].name == "Grey") its[i] = i == Underside ? New(game, 3, One(underside, srgb: true), null, Gloss(0f, 0.4f)) : Of(its[i], 0, game);
        hull.sharedMaterials = its;
        Mark(Skins.Named(prefab, "MQ53 | Dorsal intake"), 1, game, "Grey", "Belly");
        Mark(Skins.Named(prefab, "MQ53 | V-tail"), 2, game, "Fins");

        int without = 0;
        foreach ((MeshRenderer piece, _) in Skins.Pieces(prefab).ToArray())
        {
            // The legs are bare metal, and the pods in the belly have thousands of corners for a hand's breadth of paint.
            if (!plain.Contains(piece.sharedMaterials[0]?.name) || Skins.IsUnder(piece.transform, "Landing Gear") && !piece.name.EndsWith(" door")) continue;
            MeshFilter shape = piece.GetComponent<MeshFilter>();
            if (shape.sharedMesh.vertexCount > 6000) continue;
            Sheet sheet = MeshReader.Read(shape.sharedMesh);
            if (sheet == null)
            {
                without++;
                continue;
            }
            shape.sharedMesh = Skins.Make(PaintMap.Onto(sheet, Skins.Flat(prefab.worldToLocalMatrix * piece.transform.localToWorldMatrix)), shape.sharedMesh.name + "_Painted");
            Mark(piece, 3, game, plain);
        }
        if (without > 0) Plugin.Log.LogWarning($"{without} small pieces of the MQ-53 can't be read, so they stay grey in every livery");
    }

    private static void Mark(MeshRenderer piece, int quarter, Material game, params string[] names) =>
        piece.sharedMaterials = piece.sharedMaterials.Select(one => one != null && names.Contains(one.name) ? Of(one, quarter, game) : one).ToArray();

    /// <summary>The same look as one of the author's materials, in the game's kind of paint.</summary>
    internal static Material Of(Material old, int quarter, Material game)
    {
        if (made.TryGetValue((old, quarter), out Material known) && known != null) return known;
        Texture Picture(string slot) => old.HasProperty(slot) ? old.GetTexture(slot) : null;
        return made[(old, quarter)] = New(game, quarter, Picture("_BaseMap") ?? One(old.GetColor("_BaseColor"), srgb: true), Picture("_BumpMap"),
            Picture("_MetallicGlossMap") ?? Gloss(old.GetFloat("_Metallic"), old.GetFloat("_Smoothness")));
    }

    private static Material New(Material game, int quarter, Texture colour, Texture relief, Texture gloss)
    {
        var paint = new Material(game) { name = Name + quarter };
        foreach (string slot in new[] { "_Basecolor", "_BasecolorDmg", "_Livery" }) Fill(paint, slot, colour); // the shader adds holes and soot itself
        foreach (string slot in new[] { "_Normal", "_NormalDmg" }) Fill(paint, slot, relief ?? One(new Color32(128, 128, 255, 255)));
        Fill(paint, "_Metallic", gloss);
        Fill(paint, "_AO", One(new Color32(255, 255, 255, 255))); // the game's is drawn for the Q-4D
        paint.SetFloat("_Glossiness", 0f); // it is in the picture
        paint.SetFloat("_HitPoints", 100f);
        return paint;
    }

    private static void Fill(Material paint, string slot, Texture picture)
    {
        if (paint.HasProperty(slot)) paint.SetTexture(slot, picture);
    }

    private static Texture Gloss(float metallic, float smooth) => One(new Color(metallic, 1f, 0f, smooth));

    /// <summary>A picture of one colour.</summary>
    private static Texture2D One(Color32 colour, bool srgb = false)
    {
        var picture = new Texture2D(1, 1, TextureFormat.RGBA32, false, !srgb) { name = "MQ53 " + colour };
        picture.SetPixels32(new[] { colour });
        picture.Apply(false, true);
        return picture;
    }
}
