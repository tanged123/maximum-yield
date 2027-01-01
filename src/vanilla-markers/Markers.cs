using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VanillaMarkers;

/// <summary>Puts the game's own marker pictures into the definitions of units that came with others.</summary>
internal static class Markers
{
    /// <summary>The game's pictures by name.</summary>
    private static readonly Dictionary<string, Sprite> known = new Dictionary<string, Sprite>();

    // Replaced by the check, which runs without Unity.
    internal static Func<Sprite, string> NameOf = sprite => sprite.name;
    internal static Func<UnitDefinition, bool> IsSubmarine = unit => unit.unitPrefab != null && unit.unitPrefab.GetComponent("SubController") != null;
    internal static Func<UnitDefinition, bool> HasAirbase = unit => unit.unitPrefab != null && unit.unitPrefab.GetComponentInChildren<Airbase>(true) != null;

    /// <summary>What the map shows for a unit whose list picture is ours: the picture that it had, or the game's.</summary>
    private static readonly Dictionary<UnitDefinition, Sprite> onMap = new Dictionary<UnitDefinition, Sprite>();

    /// <summary>The picture that the first unit with one of our pictures had before.</summary>
    private static readonly Dictionary<Sprite, Sprite> before = new Dictionary<Sprite, Sprite>();

    /// <summary>Units whose map picture has been drawn from their model, or couldn't be.</summary>
    private static readonly HashSet<UnitDefinition> modelled = new HashSet<UnitDefinition>();

    /// <summary>Takes a line for the log when a picture can't be drawn.</summary>
    internal static Action<string> Warn = _ => { };

    internal static bool Ready => known.Count > 0;

    /// <summary>The game's own HUD markers, as found so far.</summary>
    internal static IEnumerable<Sprite> OnHud => known.Where(entry => MarkerRules.IsHudMarker(entry.Key)).Select(entry => entry.Value).ToList();

    /// <summary>Call before mods add their units. What is known stays, so a mod's copy never takes the place of the original.</summary>
    internal static void Learn(Encyclopedia book)
    {
        foreach (UnitDefinition unit in Units(book))
        {
            Learn(unit.friendlyIcon, MarkerRules.IsHudMarker);
            Learn(unit.hostileIcon, MarkerRules.IsHudMarker);
            Learn(unit.mapIcon, MarkerRules.IsSharedMap);
        }
    }

    private static void Learn(Sprite sprite, Func<string, bool> isVanilla)
    {
        if (sprite == null) return;
        string name = NameOf(sprite);
        if (isVanilla(name) && (!known.TryGetValue(name, out Sprite old) || old == null)) known[name] = sprite;
    }

    /// <summary>Returns the names of the units that were changed.</summary>
    internal static List<string> ApplyAll(Encyclopedia book) => Units(book).Where(Apply).Select(unit => unit.unitName).ToList();

    /// <summary>Returns whether anything was changed. Units without a picture stay without one, except missiles and those that have a map symbol.</summary>
    internal static bool Apply(UnitDefinition unit)
    {
        if (unit == null || !Ready) return false;
        if (unit is MissileDefinition) return ApplyMissile(unit);
        // Many mods copy one of the game's units after it got our picture, so the copy never had another one.
        if (MapPictures.IsOurs(unit.mapIcon) && !onMap.ContainsKey(unit) && before.TryGetValue(unit.mapIcon, out Sprite original)) unit.mapIcon = original;
        bool friendly = IsForeign(unit.friendlyIcon), hostile = IsForeign(unit.hostileIcon);
        // The game has emplaced guns without a map picture. With the symbols they get one.
        bool map = !MapPictures.IsOurs(unit.mapIcon) && (MapPictures.Ready || IsForeign(unit.mapIcon));
        if (!friendly && !hostile && !map) return false;

        UnitKind kind = KindOf(unit);
        bool changed = map && Draw(unit, kind);
        if (changed) map = false;
        if (friendly || hostile)
        {
            string marker = MarkerRules.Hud(kind, unit.code, unit.roleIdentity.antiAir, unit.roleIdentity.antiSurface, unit.typeIdentity.radar);
            bool swapped = friendly && Replace(ref unit.friendlyIcon, MarkerRules.ForSide(marker, hostile: false));
            swapped |= hostile && Replace(ref unit.hostileIcon, MarkerRules.ForSide(marker, hostile: true));
            if (swapped) unit.iconSize = MarkerRules.Size(kind);
            changed |= swapped;
        }
        if (map && IsForeign(unit.mapIcon)) changed |= ReplaceMap(unit, kind);
        return changed;
    }

    /// <summary>
    /// All of the game's missiles have both pictures. A mod's missile without one is a plain square on the map, such as a copy that was
    /// made before the original got its pictures.
    /// </summary>
    private static bool ApplyMissile(UnitDefinition unit)
    {
        bool changed = false;
        if (known.TryGetValue(MarkerRules.ForSide("missile", hostile: false), out Sprite marker) && (unit.friendlyIcon != marker || unit.hostileIcon != marker))
        {
            unit.friendlyIcon = unit.hostileIcon = marker;
            unit.iconSize = MarkerRules.Size(UnitKind.Missile);
            changed = true;
        }
        if (known.TryGetValue(MarkerRules.MissileMap, out Sprite picture) && unit.mapIcon != picture)
        {
            unit.mapIcon = picture;
            unit.mapIconSize = MarkerRules.Size(UnitKind.Missile);
            unit.mapOrient = true;
            changed = true;
        }
        return changed;
    }

    private static bool ReplaceMap(UnitDefinition unit, UnitKind kind)
    {
        if (MarkerRules.HasOwnMapPicture(kind) || !Replace(ref unit.mapIcon, MarkerRules.Map(kind))) return false;
        unit.mapIconSize = MarkerRules.Size(kind);
        return true;
    }

    /// <summary>Whether the map shows another picture than the lists. Null is a rectangle, as the game draws it.</summary>
    internal static bool TryMap(UnitDefinition unit, out Sprite picture)
    {
        picture = null;
        return unit != null && MapPictures.IsOurs(unit.mapIcon) && onMap.TryGetValue(unit, out picture);
    }

    internal static void ShowOnMap(Image mark, Unit unit)
    {
        if (mark != null && unit is not null && TryMap(unit.definition, out Sprite picture)) mark.sprite = picture;
    }

    /// <summary>Remembers the game's picture for the map, and gives a vehicle or ship its symbol, and an aircraft its outline, for the lists.</summary>
    private static bool Draw(UnitDefinition unit, UnitKind kind)
    {
        if (!MapPictures.Ready) return false;
        bool redrawn = UnitTables.MapFromModel.Contains(unit.jsonKey ?? "") && modelled.Add(unit) && DrawModel(unit);
        if (kind == UnitKind.Aircraft)
        {
            if (redrawn) return true; // drawn in the lists' form already
            if (unit.mapIcon == null) return false;
            Sprite outline = MapPictures.OutlineOf(unit.mapIcon);
            if (outline == unit.mapIcon) return false;
            Remember(unit, outline);
            unit.mapIcon = outline;
            return true;
        }
        string name = MapSymbols.For(kind, unit.jsonKey, unit.code, unit.roleIdentity.antiAir, unit.roleIdentity.antiSurface, unit.typeIdentity.radar, unit.unitName);
        Sprite symbol = name == null ? null : MapPictures.Symbol(name);
        if (symbol == null) return false;
        if (IsForeign(unit.mapIcon)) ReplaceMap(unit, kind);
        Remember(unit, symbol);
        if (unit.mapIcon != null && (kind is UnitKind.Ship or UnitKind.Carrier or UnitKind.Submarine)) Shrink(unit);
        unit.mapIcon = symbol;
        return true;
    }

    /// <summary>Gives a unit that carries another one's map picture its own, drawn as long as the old one was.</summary>
    private static bool DrawModel(UnitDefinition unit)
    {
        try
        {
            Sprite drawn = MapPictures.Model(unit);
            if (drawn != null)
            {
                if (unit.mapIcon != null) unit.mapIconSize *= MapPictures.LengthOf(unit.mapIcon) / MapPictures.LengthOf(drawn);
                unit.mapIcon = drawn;
                return true;
            }
            Warn($"{unit.unitName} keeps another unit's map picture: its model has nothing to draw.");
        }
        catch (Exception e) { Warn($"{unit.unitName} keeps another unit's map picture: {e}"); }
        return false;
    }

    /// <summary>
    /// The aircraft and ships that show the same map picture, for the log. Variants of one airframe belong there; a new
    /// mod that isn't one needs map_from_model in its record.
    /// </summary>
    internal static List<string> Alike(Encyclopedia book) =>
        Units(book).Where(unit => unit is AircraftDefinition || unit is ShipDefinition)
            .GroupBy(unit => TryMap(unit, out Sprite picture) ? picture : unit.mapIcon)
            .Where(group => group.Key is not null && group.Count() > 1)
            .Select(group => string.Join(" = ", group.Select(unit => unit.unitName))).ToList();

    private static void Remember(UnitDefinition unit, Sprite ours)
    {
        onMap[unit] = unit.mapIcon;
        if (!before.ContainsKey(ours)) before[ours] = unit.mapIcon;
    }

    private static void Shrink(UnitDefinition unit)
    {
        try { unit.mapIconSize = MarkerRules.ShipSize(unit.mapIconSize, MapPictures.LengthOf(unit.mapIcon)); }
        catch (Exception) { } // a picture that can't be read keeps its size
    }

    private static bool IsForeign(Sprite sprite) =>
        sprite != null && !(known.TryGetValue(NameOf(sprite) ?? "", out Sprite original) && original == sprite);

    /// <summary>A copy of one of the game's pictures is swapped for the original. Anything else gets the wanted one.</summary>
    private static bool Replace(ref Sprite sprite, string wanted)
    {
        if (known.TryGetValue(NameOf(sprite) ?? "", out Sprite original)) sprite = original;
        else if (wanted == null) sprite = null;
        else if (known.TryGetValue(wanted, out Sprite vanilla)) sprite = vanilla;
        else return false;
        return true;
    }

    private static UnitKind KindOf(UnitDefinition unit)
    {
        switch (unit)
        {
            case AircraftDefinition _: return IsSubmarine(unit) ? UnitKind.Submarine : UnitKind.Aircraft;
            case MissileDefinition _: return UnitKind.Missile;
            case ShipDefinition _: return HasAirbase(unit) ? UnitKind.Carrier : UnitKind.Ship;
            case VehicleDefinition _: return UnitKind.Vehicle;
            case BuildingDefinition _: return UnitKind.Building;
            default: return UnitKind.Other;
        }
    }

    private static IEnumerable<UnitDefinition> Units(Encyclopedia book)
    {
        IEnumerable<UnitDefinition>[] lists = { book.aircraft, book.vehicles, book.missiles, book.buildings, book.ships, book.otherUnits };
        return lists.Where(list => list != null).SelectMany(list => list).Where(unit => unit != null);
    }
}
