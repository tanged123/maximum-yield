using System;
using System.Collections.Generic;

namespace Overwatch.Audio
{
    /// <summary>The parts that PilotVoices.cs uses. This cast has a voice for everybody.</summary>
    internal sealed class ProductionCast
    {
        internal string CapturedPilotVoice(string callsign) { return "__radio_pool__:unit-1"; }
        internal string AssignedVoice(string kind, string callsign) { return "unit-1"; }
    }
}

namespace Overwatch.Speech
{
    internal sealed class ModularRadioRecipe
    {
        internal string[] Files;

        internal static bool TryLoad(string root, string row, out ModularRadioRecipe recipe, Func<string, bool> exists = null)
        {
            recipe = new ModularRadioRecipe { Files = new[] { row } };
            return true;
        }
    }

    internal sealed class RecordedRadioLine
    {
        internal ModularRadioRecipe Recipe;
        internal string Voice, Key, Text, File, Sha256, Aircraft;
    }

    internal sealed class RecordedRadioLibrary
    {
        internal bool TryPickFresh(string voice, string key, IDictionary<string, string> slots, Predicate<RecordedRadioLine> fresh, out RecordedRadioLine selected)
        {
            selected = null;
            return false;
        }

        internal bool HasMatching(string voice, string key, IDictionary<string, string> slots) { return false; }
    }
}

namespace Overwatch.Game
{
    /// <summary>Stands in for Overwatch, which can't be shipped here: the parts that Callsigns.cs uses.</summary>
    internal struct UnitLifecycleInfo
    {
        public uint Id;
        public string DefinitionKey;
        public bool IsAircraft;
        public bool IsHelicopter;
    }

    internal static class CallsignRoster
    {
        internal static string Override(UnitLifecycleInfo u, string config)
        {
            foreach (string pair in config.Split(';'))
                if (pair.StartsWith(u.DefinitionKey + "=")) return pair.Substring(u.DefinitionKey.Length + 1);
            return null;
        }
    }
}
