using System;
using System.Collections.Generic;
using System.Linq;

namespace AirfieldLimits;

/// <summary>Gives aircraft a place in the kind of hangar they belong in, where their mod doesn't offer them.</summary>
internal static class Guests
{
    /// <summary>Puts them on the hangar's own list, once. Later questions find them there.</summary>
    internal static AircraftDefinition[] Add(AircraftDefinition[] roster, HashSet<string> keys)
    {
        foreach (string key in keys)
        {
            if (Array.Exists(roster, aircraft => aircraft != null && aircraft.jsonKey == key)) continue;
            if (Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition unit)
                && unit is AircraftDefinition guest)
                roster = roster.Append(guest).ToArray();
        }
        return roster;
    }
}
