using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;

namespace Nightjar;

/// <summary>What the Nightjars are dressed with, read once from the files next to this plugin.</summary>
internal sealed class Kit
{
    internal Model Model { get; }

    /// <summary>For each piece of the model, its mesh in every level of detail.</summary>
    internal (Model.Piece Piece, Mesh[] Meshes)[] Pieces { get; }

    internal Material Skin { get; }

    /// <summary>The game's skin where nothing is lit. The formation lights glow in another of the game's materials.</summary>
    internal Material Unlit { get; }

    private readonly Dictionary<Material, Material> dulled = new Dictionary<Material, Material>();

    internal Kit(string folder, Aircraft ifrit)
    {
        Unlit = ifrit.GetComponentsInChildren<MeshRenderer>(true).SelectMany(renderer => renderer.sharedMaterials)
            .FirstOrDefault(material => material != null && material.name.StartsWith("Multirole1_skin", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("the KR-67 has no material named Multirole1_skin");
        Model = Model.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        Pieces = Model.Pieces.Select(piece => (piece, Meshes.Make(piece))).ToArray();
        Skin = Paint.Make(folder, Unlit);
    }

    /// <summary>
    /// The landing gear's paint and pistons without their shine. The KR-67 has them in pale plastic and in mirror chrome, which glare
    /// under the dark hull. Copies, so the KR-67 keeps its own; any other material comes back as it is.
    /// </summary>
    internal Material Dulled(Material theirs)
    {
        if (theirs == null) return theirs;
        if (dulled.TryGetValue(theirs, out Material ours)) return ours;
        (float grey, float metal, float smooth)? look = theirs.name switch
        {
            "Multirole1_gear" => (.36f, 0f, .15f),
            "Mirror" => (.42f, .6f, .45f),
            _ => null
        };
        if (look is not var (grey, metal, smooth)) return theirs;
        ours = new Material(theirs) { name = "XF-72 " + theirs.name };
        ours.SetColor("_BaseColor", new Color(grey, grey, grey, 1f));
        ours.SetFloat("_Metallic", metal);
        ours.SetFloat("_Smoothness", smooth);
        return dulled[theirs] = ours;
    }
}
