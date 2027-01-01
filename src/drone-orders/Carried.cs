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

    internal static bool IsLeftOut(Aircraft carrier) => carrier != null && leftOut.Contains(carrier);

    /// <summary>True for a drone that a carrier launched, also after that carrier is gone. On the host.</summary>
    public static bool Is(Aircraft aircraft) =>
        known != null && aircraft != null && ((bool)known.Invoke(null, new object[] { aircraft.persistentID }) || Wingmen.IsComing(aircraft));
}
