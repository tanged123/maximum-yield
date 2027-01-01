using System;
using System.Collections.Generic;
using System.Reflection;

namespace DroneOrders;

/// <summary>For other plugins: which aircraft belong to a carrier and are no aircraft of their own for its side.</summary>
public static class Carried
{
    private static MethodInfo known;
    private static readonly HashSet<Aircraft> leftOut = new HashSet<Aircraft>();

    internal static void Find() => known = Mothership.Method("Flight", "IsKnown");

    /// <summary>
    /// The drones of this carrier never count towards the number of computer aircraft that its side may have at once. They come on
    /// top of it, so whoever asks for this has to limit them. On the host, once the carrier is there.
    /// </summary>
    public static void LeaveOut(Aircraft carrier)
    {
        leftOut.RemoveWhere(one => one == null || one.disabled);
        if (carrier != null) leftOut.Add(carrier);
    }

    /// <summary>
    /// Set by another plugin: what a drone of a computer-flown carrier should attack (carrier, drone), or null for the usual choice. It is
    /// asked every two seconds for each drone that hunts. Guards stay, and a commander's order goes first.
    /// </summary>
    public static Func<Aircraft, Aircraft, Unit> Prey;

    internal static Unit PreyFor(Aircraft carrier, Aircraft drone)
    {
        if (Prey == null) return null;
        try
        {
            Unit wanted = Prey(carrier, drone);
            return wanted != null && !wanted.disabled ? wanted : null;
        }
        catch (Exception e)
        {
            Prey = null;
            Plugin.Log.LogError($"Another plugin's targets for drones don't work, so they choose for themselves: {e}");
            return null;
        }
    }

    internal static bool IsLeftOut(Aircraft carrier) => carrier != null && leftOut.Contains(carrier);

    /// <summary>True for a drone that a carrier launched, also after that carrier is gone. On the host.</summary>
    public static bool Is(Aircraft aircraft) =>
        known != null && aircraft != null && ((bool)known.Invoke(null, new object[] { aircraft.persistentID }) || Wingmen.IsComing(aircraft));
}
