namespace LightCarrier;

/// <summary>
/// Where things are on the ship, in metres from its middle: x to starboard, y up, z forward. The ski-jump's shape is that of
/// model/shapes.py: change both. Needs nothing of the game.
/// </summary>
internal static class Layout
{
    /// <summary>The flight deck's height.</summary>
    internal const float Deck = 4.11f;

    /// <summary>The middle of the take-off lane, and its width to the game. Aircraft line up at Start, ahead of the lift.</summary>
    internal const float Lane = 6f, LaneWidth = 12f, Start = -19.1f;

    /// <summary>The ski-jump: where it begins and ends, and how steep it is at its end, in degrees.</summary>
    internal const float RampStart = 14f, RampEnd = 47.2f, RampAngle = 13f;

    /// <summary>
    /// How much higher the lane's end is to the game than its start. The game refuses a runway that climbs by 3% of its length,
    /// so this stays below the lip, as it does on the game's Hyperion.
    /// </summary>
    internal const float Climb = 1.7f;

    /// <summary>Short landings roll out from the stern to the foot of the ski-jump.</summary>
    internal const float LandingStart = -41f, LandingEnd = 20.3f;

    /// <summary>Where aircraft are served: between the ski-jump and the island.</summary>
    internal const float ServiceX = -5.5f, ServiceZ = 13f;

    /// <summary>Over the tower and the bridge's roof, so that the new island doesn't stand in the radars' way.</summary>
    internal const float RadarHeight = 20.8f, BridgeEyes = 12.6f;
}
