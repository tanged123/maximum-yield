using System;
using System.Collections.Generic;

namespace Overwatch.Audio
{
    /// <summary>The parts that PilotVoices.cs and CrewVoices.cs use. This cast has a voice for everybody.</summary>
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
        internal string Voice, Key, Text, File, Sha256, Aircraft, Delivery, Location, Status;
        internal int PlayerSlot;
    }

    internal sealed class RecordedRadioLibrary
    {
        /// <summary>What the library has, by voice and event.</summary>
        internal static readonly Dictionary<string, RecordedRadioLine> Lines = new Dictionary<string, RecordedRadioLine>();

        internal bool TryPickFresh(string voice, string key, IDictionary<string, string> slots, Predicate<RecordedRadioLine> fresh, out RecordedRadioLine selected)
        {
            return Lines.TryGetValue(voice + "/" + key, out selected);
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

namespace Overwatch.Comms
{
    internal interface INavalCalloutSink
    {
        bool NavalSend(object ship, string key, int type, int priority, Func<bool> valid, Action finished, bool controller);
    }

    internal sealed class CommsDirector : INavalCalloutSink
    {
        bool INavalCalloutSink.NavalSend(object ship, string key, int type, int priority, Func<bool> valid, Action finished, bool controller) { return true; }

        public bool Send(string key, bool controller) { return ((INavalCalloutSink)this).NavalSend(null, key, 0, 0, null, null, controller); }
    }
}
