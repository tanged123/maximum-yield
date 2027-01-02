using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace PlaneVariants;

/// <summary>Makes the variants once, and keeps them in the game's list and in the hangars.</summary>
internal static class Roster
{
    private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> available = AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

    private static readonly Dictionary<Variant, AircraftDefinition> built = new Dictionary<Variant, AircraftDefinition>();
    private static readonly HashSet<Variant> tried = new HashSet<Variant>();
    private static readonly ConditionalWeakTable<Hangar, AircraftDefinition[]> seen = new ConditionalWeakTable<Hangar, AircraftDefinition[]>();
    private static Variant[] wanted = Array.Empty<Variant>();

    /// <summary>The game's list, while it is being filled.</summary>
    internal static Encyclopedia Book { get; private set; }

    internal static IReadOnlyDictionary<Variant, AircraftDefinition> Built => built;

    internal static void Choose(Variant[] variants) => wanted = variants;

    /// <summary>Called whenever the game has filled its list, which then needs the variants again. One that fails leaves the others alone.</summary>
    internal static void Enter(Encyclopedia book)
    {
        Book = book;
        bool entered = false;
        foreach (Variant variant in wanted)
        {
            if (!Encyclopedia.Lookup.TryGetValue(variant.From, out UnitDefinition unit) || unit is not AircraftDefinition original)
            {
                if (tried.Add(variant)) Plugin.Log.LogInfo($"No {variant.Name}: {variant.From} isn't installed");
                continue;
            }
            if (!built.TryGetValue(variant, out AircraftDefinition definition))
            {
                if (!tried.Add(variant)) continue;
                definition = Try(variant, original);
                if (definition == null) continue;
                built.Add(variant, definition);
            }
            if (!Encyclopedia.Lookup.ContainsKey(variant.Key))
            {
                ((INetworkDefinition)definition).LookupIndex = book.IndexLookup.Count;
                book.IndexLookup.Add(definition);
                book.aircraft.Add(definition);
                Encyclopedia.Lookup.Add(variant.Key, definition);
                entered = true;
            }
            try
            {
                variant.Stock(definition.unitPrefab.GetComponent<Aircraft>(), original.unitPrefab.GetComponent<Aircraft>());
            }
            catch (Exception problem)
            {
                Plugin.Log.LogError($"The {variant.Name} lacks some weapons: {problem}");
            }
        }
        if (!entered) return;
        book.SortByValue();
        Methods.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache").SetValue(book, null);
    }

    private static AircraftDefinition Try(Variant variant, AircraftDefinition original)
    {
        try
        {
            AircraftDefinition definition = Copy(variant, original);
            Plugin.Log.LogInfo($"{variant.Name} made from the {original.unitName}: {definition.mass:0} kg empty");
            return definition;
        }
        catch (Exception problem)
        {
            Plugin.Log.LogError($"No {variant.Name}: {problem}");
            return null;
        }
    }

    /// <summary>The copy waits under an object that is switched off, so none of its scripts run.</summary>
    private static AircraftDefinition Copy(Variant variant, AircraftDefinition original)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == variant.NetworkId)) throw new InvalidOperationException("another mod uses its network number");
        var shelf = new GameObject(variant.Key + "_Templates");
        shelf.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(shelf);
        try
        {
            AircraftDefinition definition = UnityEngine.Object.Instantiate(original);
            GameObject prefab = UnityEngine.Object.Instantiate(original.unitPrefab, shelf.transform, false);
            prefab.name = definition.name = definition.jsonKey = variant.Key;
            // The name that livery files go by. All that fit the original fit this one too.
            definition.WorkshopTag = string.IsNullOrEmpty(original.WorkshopTag) ? original.unitName : original.WorkshopTag;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = variant.NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(original.aircraftParameters);
            definition.aircraftParameters.name = variant.Key + "_Parameters";
            definition.unitName = definition.aircraftParameters.aircraftName = variant.Name;
            if (variant.OwnPaint != null) definition.aircraftParameters.liveries = Painted(original.aircraftParameters, variant.OwnPaint);
            // The stations are shared with nobody, but their lists of weapons may still be the original's.
            foreach (HardpointSet set in aircraft.weaponManager.hardpointSets) set.weaponOptions = set.weaponOptions.ToList();
            variant.Change(definition, aircraft);
            aircraft.RCS = definition.radarSize;
            // The game can't weigh an aircraft that is switched off.
            definition.mass = definition.aircraftInfo.emptyWeight = prefab.GetComponentsInChildren<UnitPart>(true).Sum(part => part.GetMass());
            return definition;
        }
        catch
        {
            UnityEngine.Object.Destroy(shelf);
            throw;
        }
    }

    /// <summary>
    /// One livery for either side. It points to the original's first picture, which our plugin Looks exchanges for the variant's own, so
    /// without Looks the variant is painted like its original.
    /// </summary>
    private static List<AircraftParameters.Livery> Painted(AircraftParameters original, string name)
    {
        AircraftParameters.Livery first = original.liveries.FirstOrDefault() ?? throw new InvalidOperationException("its original has no livery");
        return new List<AircraftParameters.Livery> { new AircraftParameters.Livery { name = name, assetReference = first.assetReference } };
    }

    /// <summary>Macmillan's mods enter their aircraft in a hangar as late as when someone asks what it has. The game asks often, so a list is looked at once.</summary>
    internal static void BeforeOffer(Hangar __instance)
    {
        if (__instance == null || built.Count == 0 || (seen.TryGetValue(__instance, out AircraftDefinition[] known) && ReferenceEquals(known, available(__instance)))) return;
        BeforeAddHangar(__instance);
        seen.Remove(__instance);
        if (available(__instance) != null) seen.Add(__instance, available(__instance));
    }

    /// <summary>Offers each variant wherever its original is offered. Airfield Limits then has its own say.</summary>
    internal static void BeforeAddHangar(Hangar hangar)
    {
        AircraftDefinition[] offered = hangar == null ? null : available(hangar);
        if (offered == null || built.Count == 0) return;
        bool Offers(string key) => offered.Any(one => one != null && one.jsonKey == key);
        AircraftDefinition[] added = built.Where(one => Offers(one.Key.From) && !Offers(one.Key.Key)).Select(one => one.Value).ToArray();
        if (added.Length > 0) available(hangar) = offered.Concat(added).ToArray();
    }
}
