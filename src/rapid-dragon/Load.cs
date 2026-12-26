namespace RapidDragon
{
    /// <summary>A missile that comes in boxes, and the rack and missile of the B-52J mod that it is taken from.</summary>
    internal sealed class Load
    {
        internal readonly string Id, Name, Rack, Missile;

        private Load(string id, string name, string rack, string missile)
        {
            Id = id;
            Name = name;
            Rack = rack;
            Missile = missile;
        }

        internal string Title => "Rapid Dragon " + Id;
        internal string LabelKey => "RapidDragon_Contact_" + Id;
        internal string PalletKey => Pallets.KeyStart + "RapidDragon_" + Id.Replace("-", "");

        internal static readonly Load[] All =
        {
            new Load("JASSM-ER", "AGM-158B JASSM-ER", "B52_AGM158B_bayx8", "B52_AGM158B"),
            new Load("LRASM", "AGM-158C LRASM", "B52_AGM158C_bayx8", "B52_AGM158C")
        };
    }
}
