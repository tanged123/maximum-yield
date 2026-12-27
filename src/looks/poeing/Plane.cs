using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Looks.Poeing;

/// <summary>What one aircraft is made of, by the names Poeing Pack gives its own files.</summary>
internal sealed class Plane
{
    internal string Name => Switch.Name;

    internal Switch Switch;

    /// <summary>The mod's main picture. Its material gets our relief and gloss.</summary>
    internal string Surface;

    /// <summary>The mod's models that we replace by files of the same name.</summary>
    internal string[] Models;

    /// <summary>The mod's pictures that we replace. Ours have the ending .tex.</summary>
    internal string[] Pictures;

    /// <summary>The cockpit's own sheet, where the mod keeps the cockpit on the main one and we don't.</summary>
    internal string Cockpit;

    /// <summary>Where the unrolled skin lies on the sheet, for the badges that the mod places by it.</summary>
    internal string Charts;

    internal string Relief => Path.ChangeExtension(Surface, ".relief.tex");

    internal string Gloss => Path.ChangeExtension(Surface, ".gloss.tex");

    internal IEnumerable<string> Files => Models.Concat(Pictures.Select(OnDisk)).Concat(new[] { Relief, Gloss, Cockpit, Charts }.Where(file => file != null));

    internal static string OnDisk(string picture) => Path.ChangeExtension(picture, ".tex");

    internal static Plane[] All() => new[]
    {
        new Plane { Switch = Wanted("E-9"), Surface = "eagle.jpg", Models = new[] { "eagle.bin" }, Pictures = new[] { "eagle.jpg", "wear-eagle.jpg" } },
        new Plane
        {
            Switch = Wanted("P-5"), Surface = "neptune.jpg", Models = new[] { "neptune.bin", "neptune-gear.bin" }, Cockpit = "neptune.cockpit.tex",
            Pictures = new[] { "neptune.jpg", "neptune-naval.jpg", "wear-neptune.jpg", "wear-neptune-naval.jpg" },
        },
        new Plane { Switch = Wanted("YAL-1"), Surface = "paint.png", Models = new[] { "shape.bin" }, Pictures = new[] { "paint.png", "wear-paint.jpg" }, Charts = "paint.charts.txt" },
    };

    private static Switch Wanted(string name) => new Switch(Switch.Aircraft, name, "New model and paint.", new Earlier(PoeingLook.Before, "Aircraft", name));
}
