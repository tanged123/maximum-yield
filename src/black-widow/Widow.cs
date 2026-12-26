using System;
using System.Linq;
using Mirage;
using UnityEngine;

namespace BlackWidow;

/// <summary>Builds the YF-23 and its entry in the game's list out of the KR-67's.</summary>
internal static class Widow
{
    /// <summary>The same key and network number as in the mod that the model comes from, so that saved loadouts and missions fit both.</summary>
    internal const string Key = "AC7_YF23_BlackWidowII";
    private const int NetworkId = 1492359987;

    internal const string IfritKey = "Multirole1";

    private const string Name = "YF-23 Black Widow II", Code = "YF-23";
    private const float Price = 200f, RadarSize = 0.0008f;
    private const int Rank = 5;

    private const string Description =
        "The aircraft that lost to the Raptor, now in service. The Black Widow II trades some of the Raptor's agility for speed and an even "
        + "smaller radar return. Its engines exhaust into cooled troughs on top of the tail, which hide their heat from below. All weapons are "
        + "carried inside, so it never gives itself away, but it can't take the heavy loads that other fighters hang under their wings.";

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
            Describe(definition);
            aircraft.RCS = RadarSize;

            var airframe = new Airframe(aircraft, kit);
            airframe.Dress();
            Handling.Apply(aircraft, definition.aircraftParameters);
            Stores.Apply(aircraft, airframe, definition.aircraftParameters);
            Pictures.Apply(definition, Key, kit, templates.transform);
            kit.Forget();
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
        definition.radarSize = RadarSize;
        definition.roleIdentity = new RoleIdentity { antiAir = 1f, antiSurface = 0.6f };
        // The game can't weigh an aircraft that is switched off, as the template is.
        definition.mass = Handling.EmptyMass;
        definition.length = 20.5f;
        definition.width = 13.3f;
        definition.height = 4.5f;
        definition.spawnOffset = new Vector3(definition.spawnOffset.x, 2.16f, definition.spawnOffset.z);
        definition.aircraftInfo = new AircraftInfo
        {
            emptyWeight = Handling.EmptyMass, maxWeight = Handling.MaxWeight, maxSpeed = Handling.TopSpeed, stallSpeed = Handling.StallSpeed, maneuverability = 8f
        };
        definition.aircraftParameters.name = Key + "_Parameters";
        definition.aircraftParameters.aircraftName = Name;
        definition.aircraftParameters.rankRequired = Rank;
        Livery.List(definition.aircraftParameters);
    }
}
