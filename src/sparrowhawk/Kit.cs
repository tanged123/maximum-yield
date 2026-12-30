using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using MaximumYield.Shared.Deck;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>What the Sparrowhawks are dressed with, read once from the files next to this plugin.</summary>
internal sealed class Kit
{
    internal Model Model { get; }

    /// <summary>For each piece of the model, its mesh in every level of detail.</summary>
    internal (Model.Piece Piece, Mesh[] Meshes)[] Pieces { get; }

    /// <summary>The disc of a spinning rotor and its sound. Both are the game's own, from the VL-49 Tarantula.</summary>
    internal RotorLooks Rotor { get; }

    /// <summary>What the crew sees from inside.</summary>
    internal DeckKit Cockpit { get; }

    private readonly Material skin, metal, unlit;

    internal Kit(string folder, Aircraft vagrant, Aircraft tarantula)
    {
        unlit = vagrant.GetComponentsInChildren<MeshRenderer>(true).SelectMany(renderer => renderer.sharedMaterials)
            .FirstOrDefault(material => material != null && material.HasProperty("_Livery"))
            ?? throw new InvalidOperationException("the VT-7 has no skin that takes liveries");
        Model = Model.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        Pieces = Model.Pieces.Select(piece => (piece, Meshes.Make(piece))).ToArray();
        skin = Paint.Make(folder, "", unlit);
        metal = Paint.Make(folder, "metal-", unlit);
        Rotor = new RotorLooks(tarantula);
        Cockpit = new DeckKit(folder, "RH-68");
    }

    /// <summary>The formation strips wear the game's own skin while they are off. The game swaps in the glowing one.</summary>
    internal Material For(Model.Sheet sheet) => sheet switch { Model.Sheet.Skin => skin, Model.Sheet.Metal => metal, _ => unlit };
}
