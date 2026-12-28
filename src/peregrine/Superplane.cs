using System;
using System.Linq;
using HarmonyLib;
using MaximumYield.Shared;
using Mirage;
using UnityEngine;

namespace Peregrine;

/// <summary>Builds the FR-88 and its entry in the game's list out of the Huntsman's.</summary>
internal static class Superplane
{
    internal const string Key = "MY_FR88_Peregrine", HuntsmanKey = "NukeOps_Huntsmen";
    private const int NetworkId = 1318588466;

    /// <summary>
    /// The Huntsman's own plugin looks after aircraft whose object has this name: engine effects, fins, landing gear, screens, bay doors,
    /// lasers. So ours keeps it. What it does beyond that is found by markers on the aircraft, some of which Airframe takes away.
    /// </summary>
    internal const string ObjectName = "Huntsmen";

    private const string Name = "FR-88 Peregrine", Code = "FR-88";
    private const float Price = 450f, RadarSize = .001f;
    private const int Rank = 7;

    private const string Description =
        "A Huntsman rebuilt around two scramjets, meant to get in, strike and be gone. High and fast at full throttle the wings "
        + "sweep back into the hull, the exhausts close to a slot and the scramjets light: for some twenty seconds nothing keeps up with it. That burst can be seen from far away by anything "
        + "that looks for heat, its weapons stay locked until it has slowed down, and the engines then need a minute and a half to cool. Two "
        + "lasers in the shoulders fire forward, and doors on top of the engines hide thirty-two micromissiles for close range. It turns less "
        + "tightly than any other aircraft of its class. The cockpit is closed; its pilot sees the outside on screens.\n\nBased on the FR-80 Huntsman by Nomad (CC BY 4.0), with changes.";

    internal static AircraftDefinition Build(AircraftDefinition huntsman, string folder)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == NetworkId || other.PrefabHash == Micromissiles.NetworkId))
            throw new InvalidOperationException("another mod uses its network numbers");

        // The copy waits under a switched-off object, so that none of its scripts run.
        var templates = new GameObject(Key + "_Templates");
        templates.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(templates);
        AircraftDefinition definition = UnityEngine.Object.Instantiate(huntsman);
        try
        {
            GameObject prefab = UnityEngine.Object.Instantiate(huntsman.unitPrefab, templates.transform, false);
            prefab.name = ObjectName;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(huntsman.aircraftParameters);
            Describe(definition, folder);
            aircraft.RCS = RadarSize;

            var shapes = new Shapes(PackedFile.Take(System.IO.Path.Combine(folder, "shapes.bin")));
            var paint = new Paint(folder, aircraft);
            Liveries.Prepare(paint, folder);
            var wings = new WingShapes(PackedFile.Take(System.IO.Path.Combine(folder, "wings.bin")));
            var airframe = new Airframe(aircraft, shapes, wings, paint);
            airframe.Dress();
            Handling.Apply(aircraft, definition.aircraftParameters);
            WeaponMount lasers = Lasers.Build(prefab.transform, templates.transform);
            WeaponMount missiles = Micromissiles.Build(shapes, paint, templates.transform);
            Stores.Apply(aircraft, definition.aircraftParameters, lasers, missiles);
            return definition;
        }
        catch
        {
            UnityEngine.Object.Destroy(templates);
            throw;
        }
    }

    private static void Describe(AircraftDefinition definition, string folder)
    {
        definition.name = Key;
        definition.jsonKey = Key;
        definition.unitName = Name;
        definition.code = Code;
        definition.WorkshopTag = Key;
        definition.description = Description;
        definition.value = Price;
        definition.radarSize = RadarSize;
        definition.width = 22.1f;
        definition.mapIcon = Paint.Icon(folder, definition.mapIcon);
        AircraftInfo like = definition.aircraftInfo;
        definition.aircraftInfo = new AircraftInfo
        {
            emptyWeight = like.emptyWeight, maxWeight = like.maxWeight, maxSpeed = Handling.ListedSpeed, stallSpeed = like.stallSpeed, maneuverability = Handling.GLimit
        };
        definition.aircraftParameters.name = Key + "_Parameters";
        definition.aircraftParameters.aircraftName = Name;
        definition.aircraftParameters.rankRequired = Rank;
        definition.aircraftParameters.liveries = Liveries.Names.Select(name => new AircraftParameters.Livery { name = name }).ToList();
    }

    /// <summary>Enters the aircraft, its weapons and its missile in the game's list.</summary>
    internal static void Register(Encyclopedia book, AircraftDefinition aircraft)
    {
        // The game can't weigh an aircraft that is switched off, as the template is, so it keeps the Huntsman's weight.
        Number(book, aircraft);
        book.aircraft.Add(aircraft);
        Encyclopedia.Lookup.Add(aircraft.jsonKey, aircraft);
        foreach (WeaponMount mount in new[] { Lasers.Mount, Micromissiles.Mount })
        {
            Number(book, mount);
            book.weaponMounts.Add(mount);
            Encyclopedia.WeaponLookup[mount.jsonKey] = mount;
        }
        Number(book, Micromissiles.Definition);
        book.missiles.Add(Micromissiles.Definition);
        Encyclopedia.Lookup.Add(Micromissiles.Definition.jsonKey, Micromissiles.Definition);
        book.SortByValue();
        AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache")?.SetValue(book, null);
    }

    private static void Number<T>(Encyclopedia book, T entry) where T : INetworkDefinition
    {
        entry.LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(entry);
    }
}
