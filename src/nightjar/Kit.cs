using System;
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

    internal Material Flame { get; }

    internal Cabin Cabin { get; }

    internal Kit(string folder, Aircraft ifrit)
    {
        Unlit = ifrit.GetComponentsInChildren<MeshRenderer>(true).SelectMany(renderer => renderer.sharedMaterials)
            .FirstOrDefault(material => material != null && material.name.StartsWith("Multirole1_skin", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("the KR-67 has no material named Multirole1_skin");
        Model = Model.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        Pieces = Model.Pieces.Select(piece => (piece, Meshes.Make(piece))).ToArray();
        Skin = Paint.Make(folder, Unlit);
        Flame = Paint.MakeFlame(folder);
        ScramFlame.Prepare(folder);
        Cabin = new Cabin(folder);
    }
}
