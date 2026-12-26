using System;
using System.Linq;
using HarmonyLib;
using Mirage;
using UnityEngine;

namespace F15Eagle
{
    /// <summary>Builds one of the aircraft and its entry in the game's list out of the F-15EX's.</summary>
    internal static class Eagle
    {
        internal const string ExKey = "F15EX_MTD";

        /// <param name="kit">The model, or null without a screen.</param>
        internal static AircraftDefinition Build(AircraftDefinition ex, Variant variant, Kit kit)
        {
            if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == variant.NetworkId))
                throw new InvalidOperationException($"another mod uses the network number 0x{variant.NetworkId:X8}");

            // Like the F-15EX itself, the copy waits under a switched-off object, so that none of its scripts run.
            var templates = new GameObject(variant.Key + "_Templates");
            templates.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(templates);
            AircraftDefinition definition = UnityEngine.Object.Instantiate(ex);
            try
            {
                GameObject prefab = UnityEngine.Object.Instantiate(ex.unitPrefab, templates.transform, false);
                prefab.name = variant.Key;
                prefab.SetActive(true);
                prefab.GetComponent<NetworkIdentity>().PrefabHash = variant.NetworkId;
                Aircraft aircraft = prefab.GetComponent<Aircraft>();
                ((Unit)aircraft).definition = definition;
                definition.unitPrefab = prefab;
                definition.aircraftParameters = UnityEngine.Object.Instantiate(ex.aircraftParameters);
                Describe(definition, variant);
                aircraft.RCS = variant.RadarSize;

                var airframe = new Airframe(aircraft, variant);
                airframe.TakeOff();
                Nozzles nozzles = kit != null ? airframe.PutOn(kit) : null;
                airframe.CleanReferences();
                aircraft.gameObject.AddComponent<EagleEngines>().Fit(aircraft, variant, nozzles);
                Handling.Apply(aircraft, variant);
                Stores.Apply(aircraft, variant);
                foreach (Radar radar in prefab.GetComponentsInChildren<Radar>(true)) radar.RadarParameters.maxRange = variant.RadarRange;
                if (kit != null) Pictures.Apply(definition, variant, kit, templates.transform);
                definition.CacheMass();
                airframe.ReportLooseEnds();
                return definition;
            }
            catch
            {
                UnityEngine.Object.Destroy(templates);
                throw;
            }
        }

        private static void Describe(AircraftDefinition definition, Variant variant)
        {
            definition.name = variant.Key;
            definition.jsonKey = variant.Key;
            definition.unitName = variant.Name;
            definition.code = variant.Code;
            definition.WorkshopTag = variant.Key;
            definition.description = variant.Description;
            definition.value = variant.Price;
            definition.radarSize = variant.RadarSize;
            definition.roleIdentity = new RoleIdentity { antiAir = variant.AntiAir, antiSurface = variant.AntiSurface };
            definition.length = 19.43f;
            definition.aircraftInfo = new AircraftInfo
            {
                emptyWeight = variant.EmptyMass, maxWeight = variant.MaxWeight, maxSpeed = variant.Speed, stallSpeed = variant.StallSpeed, maneuverability = variant.Agility
            };
            definition.aircraftParameters.name = variant.Key + "_Parameters";
            definition.aircraftParameters.rankRequired = variant.Rank;
            definition.aircraftParameters.aircraftGLimit = Variant.Pull;
            Livery.List(definition.aircraftParameters, variant.Paint);
        }
    }
}
