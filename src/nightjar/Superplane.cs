using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace Nightjar;

/// <summary>Builds the XF-72 and its entry in the game's list out of the KR-67's.</summary>
internal static class Superplane
{
    /// <summary>The same key as in Boscali Summer, where the model comes from, so that missions and saved loadouts fit both.</summary>
    internal const string Key = "BS_Nightjar";
    internal const string IfritKey = "Multirole1";

    /// <summary>"BSNJ".</summary>
    private const int NetworkId = 0x42534E4A;

    private const string Name = "XF-72 Nightjar", Code = "XF-72";
    private const float Price = 450f;
    private const int Rank = 7;

    private const string Description =
        "A hypersonic interceptor clad in heat tiles, at home on the edge of space. Above 11 km and 1,800 km/h, full throttle lights its "
        + "scramjets, and they burn for as long as there is fuel. It then holds more than 5,000 km/h between 18 and 30 km, cruises at "
        + "Mach 4 with half throttle, and strikes aircraft, ground targets and satellites from there. Its shape is hard to see on radar, but its glowing skin can be seen from far "
        + "away by anything that looks for heat. It has no gun and turns like a ship. Down low and slow it is weak and heavy, and no match "
        + "for a fighter. Stay high and stay fast.\n\nBased on the XF-72 Nightjar of Boscali Summer by GrabowMar, with changes.";

    internal static AircraftDefinition Build(AircraftDefinition ifrit, string folder)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == NetworkId))
            throw new InvalidOperationException("another mod uses its network number");

        // The copy waits under a switched-off object, so that none of its scripts run.
        var templates = new GameObject(Key + "_Templates");
        templates.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(templates);
        AircraftDefinition definition = UnityEngine.Object.Instantiate(ifrit);
        try
        {
            var kit = new Kit(folder, ifrit.unitPrefab.GetComponent<Aircraft>());
            GameObject prefab = UnityEngine.Object.Instantiate(ifrit.unitPrefab, templates.transform, false);
            prefab.name = Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(ifrit.aircraftParameters);
            Describe(definition, ifrit.aircraftInfo);

            // The flames and the cockpit's screens ask it, so it comes first.
            aircraft.gameObject.AddComponent<HighSpeed>();
            new Airframe(aircraft, kit).Dress();
            Handling.Apply(aircraft, definition.aircraftParameters, templates.transform);
            Stores.Apply(aircraft, definition.aircraftParameters);
            Pictures.Apply(definition, kit.Model, templates.transform);
            return definition;
        }
        catch
        {
            UnityEngine.Object.Destroy(templates);
            throw;
        }
    }

    private static void Describe(AircraftDefinition definition, AircraftInfo like)
    {
        definition.name = Key;
        definition.jsonKey = Key;
        definition.unitName = Name;
        definition.code = Code;
        definition.WorkshopTag = Key;
        definition.description = Description;
        definition.value = Price;
        definition.radarSize = Handling.RadarSize;
        definition.roleIdentity = new RoleIdentity { antiAir = 1f, antiSurface = .6f };
        definition.length = 20.8f;
        definition.width = 11.8f;
        definition.height = 4.3f;
        definition.aircraftInfo = new AircraftInfo
        {
            emptyWeight = like.emptyWeight, maxWeight = like.maxWeight, maxSpeed = Handling.ListedSpeed, stallSpeed = Handling.StallSpeed, maneuverability = Handling.GLimit
        };
        definition.aircraftParameters.name = Key + "_Parameters";
        definition.aircraftParameters.aircraftName = Name;
        definition.aircraftParameters.rankRequired = Rank;
        definition.aircraftParameters.liveries = new List<AircraftParameters.Livery> { new AircraftParameters.Livery { name = Paint.Name } };
    }

    internal static void Register(Encyclopedia book, AircraftDefinition aircraft)
    {
        // The game can't weigh an aircraft that is switched off, as the template is, so it keeps the KR-67's weight.
        ((INetworkDefinition)aircraft).LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(aircraft);
        book.aircraft.Add(aircraft);
        Encyclopedia.Lookup.Add(aircraft.jsonKey, aircraft);
        book.SortByValue();
        AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
    }
}
