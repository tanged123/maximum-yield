using HarmonyLib;
using UnityEngine;

namespace PlaneVariants;

/// <summary>
/// One aircraft that this plugin makes from another. A class that derives from it gives the numbers and changes the copy; making the copy,
/// listing it and handing it to the hangars is the same for all (<see cref="Roster"/>).
/// </summary>
internal abstract class Variant
{
    /// <summary>The key of the aircraft that it is made from.</summary>
    internal abstract string From { get; }

    internal abstract string Key { get; }
    internal abstract string Name { get; }

    /// <summary>Its number in network games. No other aircraft may have the same one.</summary>
    internal abstract int NetworkId { get; }

    /// <summary>One sentence for the settings file.</summary>
    internal abstract string Summary { get; }

    /// <summary>What the pack paints it in, as the hangar calls it, if it has a paint of its own. The original's liveries are left out then.</summary>
    internal virtual string OwnPaint => null;

    /// <summary>Patches for what the original's mod does only for its own aircraft.</summary>
    internal virtual void Patch(Harmony harmony) { }

    /// <summary>Numbers, text and equipment. The copy is switched off, so none of its scripts run.</summary>
    internal abstract void Change(AircraftDefinition definition, Aircraft aircraft);

    /// <summary>Puts weapons on its pylons. Other mods enter theirs later than the game does, so this runs each time the list is filled.</summary>
    internal virtual void Stock(Aircraft aircraft, Aircraft original) { }

    internal bool Is(Unit unit) => unit != null && unit.definition != null && unit.definition.jsonKey == Key;
}
