using System;
using System.Collections.Generic;

namespace NewMaps;

/// <summary>Reports a fault in one of our patches without letting it reach the game, and without filling the log.</summary>
internal static class PatchGuard
{
    private static readonly Dictionary<string, int> faults = new Dictionary<string, int>(StringComparer.Ordinal);

    internal static void Report(string place, Exception error)
    {
        faults.TryGetValue(place, out int count);
        faults[place] = ++count;
        if (count == 1) Plugin.Logger?.LogWarning("[" + place + "] failed: " + error);
        else if (count == 100 || count == 10000) Plugin.Logger?.LogWarning("[" + place + "] failed " + count + " times (" + error.GetType().Name + ").");
    }
}
