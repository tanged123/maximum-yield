using UnityEngine;

namespace VanillaMarkers;

/// <summary>
/// For other plugins that draw a unit over the world or a map. They find this by name, so the names here must stay.
/// </summary>
public static class MapIcons
{
    /// <summary>
    /// The version with a dark edge of a unit's map picture (<c>UnitDefinition.mapIcon</c>), or the picture itself if it has
    /// none. White takes the colour of the image. It needs the normal UI material: one that adds light hides the edge.
    /// </summary>
    public static Sprite WithDarkEdge(Sprite mapIcon) => MapPictures.TryMark(mapIcon, out MapPictures.Mark mark) ? mark.Sprite : mapIcon;
}
