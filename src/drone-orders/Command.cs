using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// For the command view of another plugin, which finds this class by its name. A commander gives a carrier its task and its
/// drones follow from that. Three orders to the carrier are about its drones only, and count until they are taken back.
/// All of this is for the host.
/// </summary>
public static class Command
{
    internal enum Say { Send, Keep, Recall }

    /// <summary>
    /// Set by the command view. Whether it runs in this mission, and the task of an aircraft: its number (0 none, 1 patrol,
    /// 2 fight aircraft, 3 help the army, 4 strike, 5 radar, 6 stay ready), the middle of its area, and the target it was
    /// ordered to attack or null. Null if nobody commands it.
    /// </summary>
    public static Func<bool> Running;
    public static Func<Aircraft, (int Task, GlobalPosition Place, Unit Target)?> TaskOf;

    private sealed class Word
    {
        internal Say What;
        internal GlobalPosition Place;
        internal Unit Target;
    }

    private static readonly Dictionary<Aircraft, Word> words = new Dictionary<Aircraft, Word>();

    /// <summary>Whether this aircraft has drones, out or aboard, that can be told something.</summary>
    public static bool HasDrones(Aircraft aircraft) =>
        aircraft != null && (Fleet.Flight(aircraft) is Component flight && flight != null && Fleet.Out(flight).Count > 0 || Fleet.Loaded(aircraft));

    /// <summary>The aircraft that a drone belongs to, or null.</summary>
    public static Aircraft LeaderOf(Aircraft drone) => Fleet.DroneOf(drone, out Component flight) != null ? Fleet.Mother(flight) : null;

    /// <summary>Drones go to this place, or attack this target and then hunt around it.</summary>
    public static void Send(Aircraft carrier, GlobalPosition place, Unit target) => Tell(carrier, new Word { What = Say.Send, Place = place, Target = target });
    public static void Keep(Aircraft carrier) => Tell(carrier, new Word { What = Say.Keep });
    public static void Recall(Aircraft carrier) => Tell(carrier, new Word { What = Say.Recall });

    /// <summary>The drones work for their carrier's task again.</summary>
    public static void Release(Aircraft carrier) => words.Remove(carrier);

    /// <summary>"Send", "Keep", "Recall", or empty when the drones follow the task.</summary>
    public static string Current(Aircraft carrier) => carrier != null && words.TryGetValue(carrier, out Word word) ? word.What.ToString() : "";

    private static void Tell(Aircraft carrier, Word word)
    {
        foreach (Aircraft gone in words.Keys.Where(aircraft => aircraft == null || aircraft.disabled).ToArray()) words.Remove(gone);
        if (carrier != null && !carrier.disabled) words[carrier] = word;
    }

    /// <summary>False if nobody commands this aircraft.</summary>
    internal static bool Read(Aircraft aircraft, out Say? order, out Tactics.Task task, out GlobalPosition place, out Unit target)
    {
        (order, task, place, target) = (null, Tactics.Task.Free, default, null);
        if (aircraft == null || !Tactics.Commanded || !(TaskOf(aircraft) is (int number, GlobalPosition middle, Unit attack))) return false;
        task = Enum.IsDefined(typeof(Tactics.Task), number) ? (Tactics.Task)number : Tactics.Task.Free;
        (place, target) = (middle, attack != null && !attack.disabled ? attack : null);
        if (!words.TryGetValue(aircraft, out Word word)) return true;
        order = word.What;
        target = null;
        if (word.What == Say.Send) (place, target) = (word.Target != null && !word.Target.disabled ? word.Target.GlobalPosition() : word.Place, word.Target);
        return true;
    }
}
