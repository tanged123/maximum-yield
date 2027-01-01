using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// The mod reports every step of every drone. What the drone list shows is left out, and what the pilot has to know
/// stays: a loss, a drone without weapons or fuel, an order that can't be carried out, and the last reload.
/// </summary>
internal static class Messages
{
    private static readonly Regex Shown = new Regex(
        @"on approach: arrestor arm down$|^Empty stealth pod released$|moved to the hold$|brought up from the hold|" +
        @"back in its pod, rearming|recovered, rearming;|^Hammerheads? [\d, ]+ returning$|Wasps away|Eyeball (away|on its way)|" +
        @"^Hammerhead (\d+ )?(launched|goes out again) \(|" +
        @"^(Hammerhead \d+|\d+ Hammerheads): (attack|escort me|hold|come home|hunt)");

    private static readonly Regex Ready = new Regex(@"^(Hammerhead(?: \d+)?) rearmed and ready \(.*?(, not enough money for a \w+(?: \w+)*)?\); (.*)$");

    internal static void Install(Harmony harmony) =>
        harmony.Patch(Mothership.Method("Deck", "Report"), prefix: new HarmonyMethod(typeof(Messages), nameof(BeforeReport)));

    /// <summary>Without a list on the screen the messages are the only news, so all of them stay.</summary>
    private static void BeforeReport(Component __instance, ref string text)
    {
        var carrier = __instance.GetComponent<Aircraft>();
        Note(carrier, text);
        if (Calls.OfPlayer(carrier, text)) text = For(text);
    }

    /// <summary>Every report goes into the log, also those of the computer's carriers: launches, orders, returns and losses.</summary>
    internal static void Note(Aircraft carrier, string text)
    {
        if (carrier != null) Plugin.Log.LogInfo(Noted(carrier.definition.unitName, carrier.Player != null, text));
    }

    internal static string Noted(string carrier, bool player, string text) => $"{carrier} ({(player ? "player" : "computer")}): {Named(text).Replace("\n", "; ")}";

    /// <summary>What the pilot reads of a report, after the radio has had it.</summary>
    internal static string For(string text)
    {
        Calls.Tell(text);
        if (DroneList.Draw != null) text = Needed(text);
        return Named(text);
    }

    /// <summary>Not every drone is a Hammerhead, and on the radio they are all "drone" too.</summary>
    internal static string Named(string text) => text.Replace("No Hammerhead", "No drone").Replace("A Hammerhead", "A drone").Replace("Those Hammerhead", "Those drone").Replace(" Hammerhead", " drone").Replace("Hammerhead", "Drone").Replace("hammerhead", "drone").Replace("your last Mercator", "your last aircraft");

    /// <summary>The lines worth a message; empty when there are none, which the mod doesn't show.</summary>
    internal static string Needed(string text) => string.Join("\n", text.Split('\n').Select(Line).Where(line => line.Length > 0));

    private static string Line(string line)
    {
        Match ready = Ready.Match(line);
        if (ready.Success)
        {
            string last = ready.Groups[3].Value.StartsWith("that was the last") ? ", that was the last reload" : "";
            return ready.Groups[2].Success || last.Length > 0 ? $"{ready.Groups[1].Value} ready{ready.Groups[2].Value}{last}" : "";
        }

        return Shown.IsMatch(line) ? "" : line;
    }
}
