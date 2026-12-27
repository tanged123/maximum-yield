using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>Builds the RH-68 and its entry in the game's list out of the VT-7's.</summary>
internal static class Tiltrotor
{
    /// <summary>The same key as in Boscali Summer, where the model comes from, so that missions and saved loadouts fit both.</summary>
    internal const string Key = "BS_RH68Sparrowhawk";
    /// <summary>The VT-7 Vagrant and the VL-49 Tarantula.</summary>
    internal const string VagrantKey = "VTOLTrainer1", TarantulaKey = "QuadVTOL1";

    /// <summary>"BSR8".</summary>
    private const int NetworkId = 0x42535238;

    private const string Name = "RH-68 Sparrowhawk", Code = "RH-68";
    private const float Price = 60f;
    private const int Rank = 2;

    private const string Description =
        "An attack tiltrotor with a crew of two. It takes off and hovers like a helicopter, then tilts its rotors forward and "
        + "outruns every one of them. Its hull hides most of its weapons and its exhaust, so radar and heat seekers find it late. The gun under "
        + "the nose turns by itself. It is no jet: it climbs slowly, turns wide at speed, and one lost rotor ends the flight.\n\n"
        + "Based on the RH-68 Sparrowhawk of Boscali Summer by GrabowMar, with changes.";

    internal static AircraftDefinition Build(AircraftDefinition vagrant, AircraftDefinition tarantula, string folder)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == NetworkId))
            throw new InvalidOperationException("another mod uses its network number");

        // The copy waits under a switched-off object, so that none of its scripts run.
        var templates = new GameObject(Key + "_Templates");
        templates.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(templates);
        AircraftDefinition definition = UnityEngine.Object.Instantiate(vagrant);
        try
        {
            var kit = new Kit(folder, vagrant.unitPrefab.GetComponent<Aircraft>(), tarantula.unitPrefab.GetComponent<Aircraft>());
            GameObject prefab = UnityEngine.Object.Instantiate(vagrant.unitPrefab, templates.transform, false);
            prefab.name = Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(vagrant.aircraftParameters);
            Describe(definition, vagrant.aircraftInfo);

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
        definition.roleIdentity = new RoleIdentity { antiAir = .2f, antiSurface = 1f };
        definition.length = 13.4f;
        definition.width = 18.4f;
        definition.height = 5.1f;
        definition.aircraftInfo = new AircraftInfo
        {
            emptyWeight = like.emptyWeight, maxWeight = like.maxWeight, maxSpeed = Handling.ListedSpeed, stallSpeed = 0f, maneuverability = Handling.GLimit
        };
        definition.aircraftParameters.name = Key + "_Parameters";
        definition.aircraftParameters.aircraftName = Name;
        definition.aircraftParameters.rankRequired = Rank;
        definition.aircraftParameters.liveries = new List<AircraftParameters.Livery> { new AircraftParameters.Livery { name = Paint.Name } };
    }

    internal static void Register(Encyclopedia book, AircraftDefinition aircraft)
    {
        // The game can't weigh an aircraft that is switched off, as the template is, so it keeps the VT-7's weight.
        ((INetworkDefinition)aircraft).LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(aircraft);
        book.aircraft.Add(aircraft);
        Encyclopedia.Lookup.Add(aircraft.jsonKey, aircraft);
        book.SortByValue();
        AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
    }
}
