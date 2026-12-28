using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace Bustard;

/// <summary>Builds the UC-48 and its entry in the game's list out of the CI-22's.</summary>
internal static class Transport
{
    /// <summary>The same key as in Boscali Summer, where the model comes from, so that missions and saved loadouts fit both.</summary>
    internal const string Key = "BS_UC48Bustard";
    /// <summary>The CI-22 Cricket.</summary>
    internal const string CricketKey = "COIN";
    /// <summary>"BSU4".</summary>
    private const int NetworkId = 0x42535534;
    private const string Name = "UC-48 Bustard", Code = "UC-48";
    private const float Price = 25f;
    private const int Rank = 1;
    private const string Description =
        "A small transport with two propellers that takes off and lands where there is hardly a runway. Its hold takes six tonnes: a "
        + "supply pallet, an engineering vehicle or a pair of small unmanned ones, which roll out over the ramp on the ground or drop "
        + "in flight. Small blowers in the wings keep the air on its flaps, so that it stays in the air at low speed. One gearbox "
        + "drives both propellers, and either engine can turn them alone. Gunners at the side doors and four light pylons help it to "
        + "get away, but it is slow and has no armor.\n\n"
        + "Based on the UC-48 Bustard of Boscali Summer by GrabowMar, with changes.";

    internal static AircraftDefinition Build(AircraftDefinition cricket, string folder)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == NetworkId))
            throw new InvalidOperationException("another mod uses its network number");
        // The copy waits under a switched-off object, so that none of its scripts run.
        var templates = new GameObject(Key + "_Templates");
        templates.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(templates);
        AircraftDefinition definition = UnityEngine.Object.Instantiate(cricket);
        try
        {
            var kit = new Kit(folder, cricket.unitPrefab.GetComponent<Aircraft>());
            GameObject prefab = UnityEngine.Object.Instantiate(cricket.unitPrefab, templates.transform, false);
            prefab.name = Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(cricket.aircraftParameters);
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
        definition.roleIdentity = new RoleIdentity { antiAir = .05f, antiSurface = .25f, antiRadar = 0f };
        definition.length = 14.4f;
        definition.width = 17.1f;
        definition.height = 5f;
        definition.mass = PartRules.EmptyWeight;
        // Its tyres reach just under 2 m below its middle, and most of its length lies behind it.
        definition.spawnOffset = new Vector3(0f, 2f, 1.3f);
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
