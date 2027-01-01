using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NuclearOption.AddressableScripts;
using NuclearOption.AddressableScripts.ModFoldersImpl;
using Random = UnityEngine.Random;

namespace LiveryPack;

/// <summary>
/// The hangar offers the liveries of both sides, where the game offers the player's own. An aircraft that the player opens for the
/// first time still arrives in one of their own side. The computer's aircraft and drones ask for their side's list themselves and get only that.
/// </summary>
[HarmonyPatch]
internal static class HangarChoice
{
    /// <summary>Where the player's own side's liveries stand in the list that the hangar shows now.</summary>
    private static readonly List<int> own = new List<int>();

    /// <summary>Only the hangar fills its list this way.</summary>
    [HarmonyPatch]
    private static class BothSides
    {
        private static MethodBase TargetMethod() => AccessTools.GetDeclaredMethods(typeof(LoadoutSelector)).Single(method => method.Name == nameof(LoadoutSelector.RefreshLiveryOptions) && method.IsStatic);

        private static void Prefix(AircraftDefinition aircraft, ref string aircraftFaction, bool allowFactionLivery)
        {
            own.Clear();
            if (!allowFactionLivery) return;
            var mine = new List<(LiveryKey key, string label)>();
            var all = new List<(LiveryKey key, string label)>();
            LoadoutSelector.GetLiveryOptions(mine, aircraft, aircraftFaction, true);
            LoadoutSelector.GetLiveryOptions(all, aircraft, null, true);
            own.AddRange(Places(mine, all));
            aircraftFaction = null;
        }
    }

    internal static IEnumerable<int> Places(List<(LiveryKey key, string label)> mine, List<(LiveryKey key, string label)> all) =>
        Enumerable.Range(0, all.Count).Where(place => mine.Exists(option => option.key.Equals(all[place].key)));

    /// <summary>The game picks the first livery at random from the whole list.</summary>
    [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.LoadDefaults)), HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> OwnSideFirst(IEnumerable<CodeInstruction> code)
    {
        bool found = false;
        foreach (CodeInstruction step in code)
        {
            if (step.opcode == OpCodes.Call && step.operand is MethodInfo method && method.DeclaringType?.FullName == "UnityEngine.Random" && method.Name == "Range" && method.ReturnType == typeof(int))
            {
                found = true;
                step.operand = AccessTools.Method(typeof(HangarChoice), nameof(First));
            }
            yield return step;
        }
        if (!found) Plugin.Log?.LogWarning("An aircraft may arrive in the hangar in the other side's livery: the game picks the first one in another way now.");
    }

    internal static int First(int from, int to)
    {
        int[] places = own.Where(place => place >= from && place < to).ToArray();
        return places.Length > 0 ? places[Random.Range(0, places.Length)] : Random.Range(from, to);
    }

    /// <summary>A livery file that its maker gave to one side goes onto the other side's aircraft too. Otherwise the choice would show the standard paint.</summary>
    [HarmonyPatch(typeof(Skins), nameof(Skins.CanLoad), new[] { typeof(LiveryKey), typeof(AircraftDefinition), typeof(string), typeof(string) }, new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    [HarmonyPrefix]
    private static void AnySide(ref string faction) => faction = "";
}
