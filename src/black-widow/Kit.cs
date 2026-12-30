using System;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using MaximumYield.Shared.Deck;
using UnityEngine;

namespace BlackWidow;

/// <summary>Everything that the YF-23s are dressed with, read once from the files next to this plugin.</summary>
internal sealed class Kit
{
    internal static Kit Current { get; private set; }

    internal Model Model { get; }

    internal Paint Paint { get; }

    /// <summary>For each piece of the model, its mesh in every level of detail.</summary>
    internal (Model.Piece Piece, Mesh[] Meshes)[] Pieces { get; }

    /// <summary>The game's canopy glass, which cracks when hit.</summary>
    internal Material Canopy { get; }

    /// <summary>The game's skin where nothing is lit. The formation lights glow in another of the game's materials.</summary>
    internal Material Unlit { get; }

    internal DeckKit Cockpit { get; }

    internal Kit(string folder, Aircraft ifrit)
    {
        Material[] materials = ifrit.GetComponentsInChildren<MeshRenderer>(true).SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null).Distinct().ToArray();
        Material Find(string name) => materials.FirstOrDefault(material => material.name.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"the KR-67 has no material named {name}");
        Material skin = Find("Multirole1_skin");
        Canopy = Find("multirole1_canopy");
        Unlit = skin;
        Model = Model.Read(PackedFile.Take(Path.Combine(folder, "shapes.bin")));
        Pieces = Model.Pieces.Select(piece => (piece, Meshes.Make(piece))).ToArray();
        // Only the numbers of the landing gear's movement are needed from here on.
        foreach (Model.Piece piece in Model.Pieces)
            for (int level = 0; level < Model.Levels; level++)
                if (level != Pictures.Level) piece.Shapes[level] = null;
        Paint = new Paint(folder, skin);
        Cockpit = new DeckKit(folder, "YF-23", Find("Multirole1_glass_int"));
        Current = this;
    }

    internal void Forget() => Model.Pieces.Clear();
}
