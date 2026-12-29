using System.Reflection;

namespace DroneOrders;

/// <summary>For other plugins: which aircraft belong to a carrier and are no aircraft of their own for its side.</summary>
public static class Carried
{
    private static MethodInfo known;

    internal static void Find() => known = Mothership.Method("Flight", "IsKnown");

    /// <summary>True for a drone that a carrier launched, also after that carrier is gone. On the host.</summary>
    public static bool Is(Aircraft aircraft) =>
        known != null && aircraft != null && ((bool)known.Invoke(null, new object[] { aircraft.persistentID }) || Wingmen.IsComing(aircraft));
}
