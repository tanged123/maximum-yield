using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// The list of the drones that are out. Whoever draws the HUD sets <see cref="Draw"/>, and gets the lines five times a
/// second while the player flies a carrier with drones out. Without it, and over the open map, the mod draws its own list.
/// </summary>
public static class DroneList
{
    /// <summary>The lines, and which of them are warnings. No lines: nothing to show. NOWT sets this at start-up.</summary>
    public static Action<string[], bool[]> Draw;

    private const float Every = 0.2f;

    private static ConfigEntry<bool> wanted;
    private static FieldInfo theirPanel, drones, craft, number, kind, doing, target, arms, fuel, fallen;
    private static PropertyInfo inWork, supplies;
    private static MethodInfo called, shortName;
    private static Type deck;
    private static float next;

    internal static void Install(Harmony harmony)
    {
        wanted = Mothership.ListSwitch();
        theirPanel = Mothership.Field("StatusPanel", "_panel");
        drones = Mothership.Field("Flight", "Out");
        fallen = Mothership.Field("Flight", "Fallen");
        inWork = Mothership.Property("Flight", "InWork");
        craft = Mothership.Field("Drone", "Craft");
        number = Mothership.Field("Drone", "Number");
        kind = Mothership.Field("Drone", "Name");
        doing = Mothership.Field("Drone", "Now");
        target = Mothership.Field("Drone", "After");
        arms = Mothership.Field("Drone", "Arms");
        fuel = Mothership.Field("Drone", "Fuel");
        deck = Mothership.Type("Deck");
        supplies = Mothership.Property("Deck", "Supplies");
        called = Mothership.Method("Hammerheads", "Called");
        shortName = Mothership.Method("Hammerheads", "ShortName");
        harmony.Patch(Mothership.Method("StatusPanel", "Show"), prefix: new HarmonyMethod(typeof(DroneList), nameof(BeforeShow)));
    }

    /// <summary>The mod calls this in every frame in which the player flies a carrier.</summary>
    private static bool BeforeShow(Component flight)
    {
        if (Draw == null || !wanted.Value || DynamicMap.mapMaximized) return true;
        if (theirPanel.GetValue(null) is Component panel && panel != null) UnityEngine.Object.Destroy(panel.gameObject);
        if (Time.unscaledTime < next && Time.unscaledTime > next - 1f) return false;

        next = Time.unscaledTime + Every;
        List<Row> rows = Read(flight);
        Draw(rows.Select(row => row.Text).ToArray(), rows.Select(row => row.Warn).ToArray());
        return false;
    }

    private static List<Row> Read(Component flight)
    {
        var lines = new List<(int Number, Row Row)>();
        foreach (object drone in (IEnumerable)drones.GetValue(flight))
        {
            if (craft.GetValue(drone) as Aircraft == null) continue;
            var prey = target.GetValue(drone) as Unit;
            string name = prey == null ? "" : (string)called.Invoke(null, new object[] { prey });
            int its = (int)number.GetValue(drone);
            lines.Add((its, Row.Flying(its, (string)kind.GetValue(drone), doing.GetValue(drone).ToString(), name,
                (string)arms.GetValue(drone), (float)fuel.GetValue(drone))));
        }

        foreach (var (its, name, until) in (List<(int, string, float)>)fallen.GetValue(flight))
            if (Time.timeSinceLevelLoad < until) lines.Add((its, Row.Lost(its, name)));

        foreach (var (its, key, _, left, _) in (IEnumerable<(int, string, string, float, bool)>)inWork.GetValue(flight))
            lines.Add((its, Row.Rearming(its, (string)shortName.Invoke(null, new object[] { key }), left)));

        List<Row> rows = lines.OrderBy(line => line.Number).Select(line => line.Row).ToList();
        Component aboard = flight.GetComponent(deck);
        if (rows.Count > 0 && aboard != null) rows.Add(Row.Reloads((int)supplies.GetValue(aboard)));
        return rows;
    }
}
