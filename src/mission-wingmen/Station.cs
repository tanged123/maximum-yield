using System;

namespace MissionWingmen;

/// <summary>Where a wingman without a target flies, as plain sums on the map: x to the east, z to the north, in metres.</summary>
internal static class Station
{
    /// <summary>
    /// The place to be: between the player and what the mission wants next, so that wingmen meet the enemy no later than the player
    /// does, but never so far ahead that they fight the mission alone.
    /// </summary>
    internal static (float x, float z) Ahead((float x, float z) player, (float x, float z) goal, float lead)
    {
        float x = goal.x - player.x, z = goal.z - player.z, distance = (float)Math.Sqrt(x * x + z * z);
        if (distance <= lead) return goal;
        return (player.x + x / distance * lead, player.z + z / distance * lead);
    }

    /// <summary>
    /// The point to steer at. Far from the station that is the station. Close to it, it is a point further along a circle around it,
    /// because the game's autopilot turns wildly when it reaches what it steers at.
    /// </summary>
    internal static (float x, float z) Steer((float x, float z) self, (float x, float z) station, float radius, bool clockwise)
    {
        float x = self.x - station.x, z = self.z - station.z, distance = (float)Math.Sqrt(x * x + z * z);
        if (distance > 2f * radius) return station;
        double angle = distance < 1f ? 0.0 : Math.Atan2(x, z);
        angle += clockwise ? Math.PI / 3 : -Math.PI / 3;
        // A little outside the circle, as an aircraft that steers at a point on it cuts the corner.
        return (station.x + (float)Math.Sin(angle) * radius * 1.3f, station.z + (float)Math.Cos(angle) * radius * 1.3f);
    }
}
