using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace Rosomakha;

/// <summary>Builds the KR-37 and its entry in the game's list out of the FS-20's.</summary>
internal static class JumpJet
{
    /// <summary>The same key as in Boscali Summer, where the model comes from, so that missions and saved loadouts fit both.</summary>
    internal const string Key = "BS_KR37Rosomakha";

    /// <summary>The FS-20 Vortex, and the KR-67 Ifrit, which flies for the same side.</summary>
    internal const string VortexKey = "SmallFighter1", IfritKey = "Multirole1";

    /// <summary>"BSK7".</summary>
    private const int NetworkId = 0x42534B37;

    private const string Name = "KR-37 Rosomakha", Code = "KR-37";
    private const float Price = 70f;
    private const int Rank = 3;
    private const string Description =
        "A heavy jump jet with a crew of two, built to fight from roads, clearings and small decks. Two swivelling engines and four lift fans "
        + "hold it in the air, and it carries a full load of bombs and missiles once it has a short run to take off. Twelve cells in its back throw "
        + "small missiles upwards. It is heavy for its engines: it is slow for a fighter, turns wide, radar sees it from far away, and all its fans hang on one drive, so a "
        + "hit there ends the hovering.\n\n"
        + "Based on the KR-37 Rosomakha of Boscali Summer by GrabowMar, with changes.";

    internal static AircraftDefinition Build(AircraftDefinition vortex, string folder)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == NetworkId))
            throw new InvalidOperationException("another mod uses its network number");
        // The copy waits under a switched-off object, so that none of its scripts run.
        var templates = new GameObject(Key + "_Templates");
        templates.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(templates);
        AircraftDefinition definition = UnityEngine.Object.Instantiate(vortex);
        try
        {
            var kit = new Kit(folder, vortex.unitPrefab.GetComponent<Aircraft>());
            GameObject prefab = UnityEngine.Object.Instantiate(vortex.unitPrefab, templates.transform, false);
            prefab.name = Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(vortex.aircraftParameters);
            Describe(definition);
            var airframe = new Airframe(aircraft, kit);
            airframe.Dress();
            Handling.Apply(aircraft, definition.aircraftParameters);
            Stores.Apply(aircraft, definition.aircraftParameters, airframe);
            Pictures.Apply(definition, kit.Model, templates.transform);
            return definition;
        }
        catch
        {
            UnityEngine.Object.Destroy(templates);
            throw;
        }
    }

    private static void Describe(AircraftDefinition definition)
    {
        definition.name = Key;
        definition.jsonKey = Key;
        definition.unitName = Name;
        definition.code = Code;
        definition.WorkshopTag = Key;
        definition.description = Description;
        definition.value = Price;
        definition.radarSize = Handling.RadarSize;
        definition.roleIdentity = new RoleIdentity { antiAir = .8f, antiSurface = .8f, antiRadar = .3f };
        definition.length = 26.7f;
        definition.width = 19f;
        definition.height = 5.8f;
        definition.aircraftInfo = new AircraftInfo
        {
            emptyWeight = Handling.EmptyWeight, maxWeight = Handling.MostWeight, maxSpeed = Handling.ListedSpeed, stallSpeed = 0f, maneuverability = Handling.GLimit
        };
        definition.aircraftParameters.name = Key + "_Parameters";
        definition.aircraftParameters.aircraftName = Name;
        definition.aircraftParameters.rankRequired = Rank;
        definition.aircraftParameters.liveries = new List<AircraftParameters.Livery> { new AircraftParameters.Livery { name = Paint.Name } };
    }

    internal static void Register(Encyclopedia book, AircraftDefinition aircraft)
    {
        // The game can't weigh an aircraft that is switched off, as the template is, so it keeps the FS-20's weight.
        ((INetworkDefinition)aircraft).LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(aircraft);
        book.aircraft.Add(aircraft);
        Encyclopedia.Lookup.Add(aircraft.jsonKey, aircraft);
        book.SortByValue();
        AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
    }
}
