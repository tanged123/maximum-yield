using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using MaximumYield.Shared.Deck;
using UnityEngine;

namespace Lawin;

/// <summary>What the Lawins are dressed with, read once from the files next to this plugin.</summary>
internal sealed class Kit
{
    internal Model Model { get; }

    /// <summary>For each piece of the model, its mesh in every level of detail.</summary>
    internal (Model.Piece Piece, Mesh[] Meshes)[] Pieces { get; }

    /// <summary>What the crew sees from inside. The cabin above is what others see through the glass.</summary>
    internal DeckKit Cockpit { get; }

    private readonly Material skin, metal, cabin, glass;

    internal Kit(string folder, Aircraft compass)
    {
        MeshRenderer[] theirs = compass.GetComponentsInChildren<MeshRenderer>(true);
        Material painted = theirs.SelectMany(renderer => renderer.sharedMaterials).FirstOrDefault(material => material != null && material.HasProperty("_Livery"))
            ?? throw new InvalidOperationException("the T/A-30 has no skin that takes liveries");
        glass = theirs.FirstOrDefault(renderer => renderer.name == "canopyglass_F")?.sharedMaterial ?? throw new InvalidOperationException("the T/A-30 has no glass canopy");
        Model = Model.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        Pieces = Model.Pieces.Select(piece => (piece, Meshes.Make(piece))).ToArray();
        skin = Paint.Make(folder, "", painted);
        metal = Paint.Make(folder, "metal-", painted);
        cabin = Paint.Make(folder, "cabin-", painted);
        Cockpit = new DeckKit(folder, "FS-9B", glass);
    }

    /// <summary>Lamps and strips wear the paint around them while they are off. The game swaps in the glowing one.</summary>
    internal Material For(Model.Sheet sheet) => sheet switch { Model.Sheet.Skin => skin, Model.Sheet.Metal => metal, Model.Sheet.Cabin => cabin, Model.Sheet.Glass => glass, _ => skin };
}
