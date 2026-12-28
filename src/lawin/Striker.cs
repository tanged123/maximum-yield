using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace Lawin;

/// <summary>Builds the FS-9B and its entry in the game's list out of the T/A-30's.</summary>
internal static class Striker
{
    /// <summary>The same key as in Boscali Summer, where the model comes from, so that missions and saved loadouts fit both.</summary>
    internal const string Key = "BS_FS9BLawin";
    /// <summary>The T/A-30 Compass.</summary>
    internal const string CompassKey = "trainer";
    /// <summary>"BSF9".</summary>
    private const int NetworkId = 0x42534639;
    private const string Name = "FS-9B Lawin", Code = "FS-9B";
    private const float Price = 30f;
    private const int Rank = 2;
    private const string Description =
        "A cheap strike jet with a crew of two, sold to air forces that need many of them. The nose slopes down so that both see the ground "
        + "ahead, and the high wings leave room for bombs. It is faster than other attack jets and gets away once its bombs are gone, but it "
        + "has no radar, little armor and only one engine duct, so a hit there hurts.\n\n"
        + "Based on the FS-9B Lawin of Boscali Summer by GrabowMar, with a new shape and other changes.";

    internal static AircraftDefinition Build(AircraftDefinition compass, string folder)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == NetworkId))
            throw new InvalidOperationException("another mod uses its network number");
        // The copy waits under a switched-off object, so that none of its scripts run.
        var templates = new GameObject(Key + "_Templates");
        templates.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(templates);
        AircraftDefinition definition = UnityEngine.Object.Instantiate(compass);
        try
        {
            var kit = new Kit(folder, compass.unitPrefab.GetComponent<Aircraft>());
            GameObject prefab = UnityEngine.Object.Instantiate(compass.unitPrefab, templates.transform, false);
            prefab.name = Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(compass.aircraftParameters);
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
        definition.roleIdentity = new RoleIdentity { antiAir = .45f, antiSurface = .7f, antiRadar = 0f };
        definition.length = 15.5f;
        definition.width = 8.9f;
        definition.height = 4.95f;
        definition.mass = PartRules.EmptyWeight;
        // Its tyres reach 2.1 m below its middle, and most of its length lies ahead of it.
        definition.spawnOffset = new Vector3(0f, 2.15f, -1.4f);
        definition.aircraftInfo = new AircraftInfo
        {
            emptyWeight = PartRules.EmptyWeight, maxWeight = Handling.MostWeight, maxSpeed = Handling.ListedSpeed, stallSpeed = Handling.StallSpeed, maneuverability = Handling.GLimit
        };
        definition.aircraftParameters.name = Key + "_Parameters";
        definition.aircraftParameters.aircraftName = Name;
        definition.aircraftParameters.rankRequired = Rank;
        definition.aircraftParameters.liveries = new List<AircraftParameters.Livery> { new AircraftParameters.Livery { name = Paint.Name } };
    }

    internal static void Register(Encyclopedia book, AircraftDefinition aircraft)
    {
        // The game can't weigh an aircraft that is switched off, as the template is, so the weight is set by hand above.
        ((INetworkDefinition)aircraft).LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(aircraft);
        book.aircraft.Add(aircraft);
        Encyclopedia.Lookup.Add(aircraft.jsonKey, aircraft);
        book.SortByValue();
        AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
    }
}
