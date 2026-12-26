using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>Everything that both aircraft are dressed with, read once from the files next to this plugin.</summary>
    internal sealed class Kit
    {
        internal const string ModelFile = "F15.model.gz";

        internal List<(Model.Piece Piece, Mesh[] Meshes)> Pieces { get; }

        internal Paint Paint { get; }

        /// <summary>Clear glass for lamps, and the game's canopy glass, which cracks when hit.</summary>
        internal Material LampGlass { get; }
        internal Material CanopyGlass { get; }

        internal Kit(string folder, Aircraft ex)
        {
            Material[] materials = ex.GetComponentsInChildren<MeshRenderer>(true).Select(renderer => renderer.sharedMaterial).Where(material => material != null).Distinct().ToArray();
            Material Find(string name) => materials.FirstOrDefault(material => material.name.StartsWith(name, StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"the F-15EX has no material named {name}");
            LampGlass = Find("F15EX Clear Glass");
            CanopyGlass = materials.FirstOrDefault(material => material.name == "F-15EX/MTD Canopy Exterior") ?? LampGlass;
            // Its first livery, or its bare skin while no livery was put on yet.
            Material skin = materials.FirstOrDefault(material => material.name.StartsWith("F15EX Livery", StringComparison.Ordinal)) ?? Find("F15EX Airframe");

            using MemoryStream file = PackedFile.Open(Path.Combine(folder, ModelFile));
            Pieces = Model.Read(file).Pieces.Select(piece => (piece, Airframe.IsNozzle(piece) ? Meshes.MakeNozzle(piece) : Meshes.Make(piece))).ToList();
            Paint = new Paint(folder, skin);
        }
    }
}
