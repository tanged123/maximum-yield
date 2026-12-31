using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using MaximumYield.Shared.Deck;
using UnityEngine;

namespace Rosomakha;

/// <summary>What the Rosomakhas are dressed with, read once from the files next to this plugin.</summary>
internal sealed class Kit
{
    internal Model Model { get; }

    /// <summary>For each piece of the model, its mesh in every level of detail.</summary>
    internal (Model.Piece Piece, Mesh[] Meshes)[] Pieces { get; }

    internal DeckKit Cockpit { get; }

    private readonly Material skin, metal, unlit, glass;

    internal Kit(string folder, Aircraft vortex)
    {
        MeshRenderer[] theirs = vortex.GetComponentsInChildren<MeshRenderer>(true);
        unlit = theirs.SelectMany(renderer => renderer.sharedMaterials).FirstOrDefault(material => material != null && material.HasProperty("_Livery"))
            ?? throw new InvalidOperationException("the FS-20 has no skin that takes liveries");
        glass = theirs.FirstOrDefault(renderer => renderer.name == "canopy")?.sharedMaterial ?? throw new InvalidOperationException("the FS-20 has no glass canopy");
        Model = Model.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        Pieces = Model.Pieces.Select(piece => (piece, Meshes.Make(piece))).ToArray();
        skin = Paint.Make(folder, "", unlit);
        metal = Paint.Make(folder, "metal-", unlit);
        Cockpit = new DeckKit(folder, "KR-37", glass);
    }

    /// <summary>Lamps wear the game's own skin while they are off. The game swaps in the glowing one.</summary>
    internal Material For(Model.Sheet sheet) => sheet switch { Model.Sheet.Skin => skin, Model.Sheet.Metal => metal, Model.Sheet.Glass => glass, _ => unlit };
}
