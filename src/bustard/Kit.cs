using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using MaximumYield.Shared.Deck;
using UnityEngine;

namespace Bustard;

/// <summary>What the Bustards are dressed with, read once from the files next to this plugin.</summary>
internal sealed class Kit
{
    internal Model Model { get; }

    /// <summary>For each piece of the model, its mesh in every level of detail.</summary>
    internal (Model.Piece Piece, Mesh[] Meshes)[] Pieces { get; }

    /// <summary>What the crew sees from inside. The cabin sheet is what others see through the glass.</summary>
    internal DeckKit Cockpit { get; }

    private readonly Material skin, metal, cabin, unlit, glass;

    internal Kit(string folder, Aircraft cricket)
    {
        MeshRenderer[] theirs = cricket.GetComponentsInChildren<MeshRenderer>(true);
        unlit = theirs.SelectMany(renderer => renderer.sharedMaterials).FirstOrDefault(material => material != null && material.HasProperty("_Livery"))
            ?? throw new InvalidOperationException("the CI-22 has no skin that takes liveries");
        glass = theirs.FirstOrDefault(renderer => renderer.name == "canopyGlass_F_exterior")?.sharedMaterial ?? throw new InvalidOperationException("the CI-22 has no glass canopy");
        Model = Model.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        Pieces = Model.Pieces.Select(piece => (piece, Meshes.Make(piece))).ToArray();
        skin = Paint.Make(folder, "", unlit);
        metal = Paint.Make(folder, "metal-", unlit);
        cabin = Paint.Make(folder, "cabin-", unlit);
        Cockpit = new DeckKit(folder, "UC-48", glass);
    }

    /// <summary>Lamps wear the game's own skin while they are off. The game swaps in the glowing one.</summary>
    internal Material For(Model.Sheet sheet) => sheet switch { Model.Sheet.Skin => skin, Model.Sheet.Metal => metal, Model.Sheet.Cabin => cabin, Model.Sheet.Glass => glass, _ => unlit };
}
