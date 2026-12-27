using HarmonyLib;
using UnityEngine;

namespace VanillaMarkers;

/// <summary>
/// Puts the marks of <see cref="MapMark"/> on the game's map, which is also the minimap, the RTS mode's map and the map
/// behind NOWT's menus. A unit's own map picture stays the plain symbol, because the lists show that.
/// </summary>
internal static class MapMarks
{
    /// <summary>The game's size of a mark on the screen, before the unit's own factor and the player's setting.</summary>
    private const float GameSize = 15f;

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(UnitMapIcon), nameof(UnitMapIcon.SetIcon)), postfix: First(nameof(AfterSet)));
        // First, because the RTS mode enlarges the marks after this.
        harmony.Patch(AccessTools.DeclaredMethod(typeof(UnitMapIcon), nameof(UnitMapIcon.UpdateIcon)), postfix: First(nameof(AfterUpdate)));
    }

    private static HarmonyMethod First(string name) => new HarmonyMethod(typeof(MapMarks), name) { priority = Priority.First };

    private static void AfterSet(UnitMapIcon __instance)
    {
        if (__instance.iconImage == null || !MapPictures.TryMark(__instance.iconImage.sprite, out MapPictures.Mark mark)) return;
        __instance.iconImage.sprite = mark.Sprite;
        // The game's map marks only add light to the map, so a dark rim wouldn't show. Null is the normal UI material.
        __instance.iconImage.material = null;
    }

    /// <summary>The game has just placed, turned and scaled the mark.</summary>
    private static void AfterUpdate(UnitMapIcon __instance, float mapInverseScale)
    {
        // The definition, not the image: it tells apart a mark from a picture that something else has put on the image.
        if (__instance.iconImage == null || __instance.unit == null || !MapPictures.TryMark(__instance.unit.definition.mapIcon, out MapPictures.Mark mark)) return;
        Transform image = __instance.iconImage.transform;
        if (!mark.IsSymbol)
        {
            image.localScale *= MapMark.OutlineSize;
            return;
        }
        // One size for all: the game draws emplaced guns as wide and long as they are, and turns vehicles with their heading.
        image.localScale = Vector3.one * (mapInverseScale * GameSize * MapMark.SymbolSize * SceneSingleton<MapOptions>.i.iconSize);
        image.eulerAngles = Vector3.zero;
    }
}
