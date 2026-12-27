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
