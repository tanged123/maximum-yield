using System.Collections.Generic;

namespace GroundTraffic;

/// <summary>How many aircraft may be on their way to the runways of one airfield before launches wait.</summary>
internal static class Room
{
    /// <summary>Aircraft that stand still in line, and all that are on their way. One more of each per extra runway.</summary>
    private const int MostInLine = 3, MostOnTheirWay = 6;

    /// <summary>One that has stood this long counts twice: the airfield is behind.</summary>
    private const float LongStand = 60f;

    internal static bool HasRoom(IEnumerable<Mover> movers, int runways)
    {
        int leaving = 0, inLine = 0;
        foreach (Mover mover in movers)
        {
            if (mover.Phase != Phase.Outbound && (mover.Phase != Phase.TakingOff || mover.Rolling)) continue;
            leaving++;
            if (mover.StoodFor > 1f) inLine++;
            if (mover.StoodFor > LongStand) inLine++;
        }
        return leaving < MostOnTheirWay + runways - 1 && inLine < MostInLine + runways - 1;
    }
}
