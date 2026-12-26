using System.Collections.Generic;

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

        internal static readonly Load[] All =
        {
            new Load("JASSM-ER", "AGM-158B JASSM-ER", "B52_AGM158B_bayx8", "B52_AGM158B"),
            new Load("LRASM", "AGM-158C LRASM", "B52_AGM158C_bayx8", "B52_AGM158C")
        };
    }

    /// <summary>
    /// A plane whose cargo bay takes the boxes, and how they stand in it. Metres, on the aircraft. Floor and first place follow
    /// Eroge's pallets, which stand in the same bays; our boxes are 0.2 m longer.
    /// </summary>
    internal sealed class Bay
    {
        /// <summary>From one box to the next: 4.74 m of box and a hand's breadth.</summary>
        internal const float Step = 4.8f;

        internal string Key, Pattern;
        internal bool C75;
        internal int Boxes, Rows, Abreast;
        internal float Floor, First, Sideways, Exit, Scale;

        internal const int Columns = 3;

        /// <summary>
        /// The real C-17 takes up to five boxes of nine, and the C-130 two of six. The C-75 and MC-260 are their stand-ins.
        /// </summary>
        internal static readonly IReadOnlyList<Bay> All = new[]
        {
            new Bay { Key = "CargoJet1", Pattern = DropSystem.PatternKey + "C75", C75 = true, Boxes = 5, Rows = 3, Abreast = 2, Floor = -2.435f, First = -6.6f, Sideways = 1.55f, Exit = 23f, Scale = 1f },
            new Bay { Key = "Aryx_CargoPlane1", Pattern = DropSystem.PatternKey + "MC260", Boxes = 2, Rows = 2, Abreast = 1, Floor = -3.67f, First = -8.35f, Exit = 19f, Scale = 1f / .95f }
        };

        internal string RackKey(Load load) => "RapidDragon_" + load.Id.Replace("-", "") + (C75 ? "_C75" : "_MC260");

        /// <summary>The box that leaves first stands at the ramp. On the C-75 they stand in pairs, and an odd one in front.</summary>
        internal UnityEngine.Vector3 Place(int box) => new UnityEngine.Vector3(
            Abreast == 1 ? 0f : box % 2 == 0 ? -Sideways : Sideways, Floor + new Crate(Columns, Rows).Height * .5f, First + box / Abreast * Step);
    }
}
