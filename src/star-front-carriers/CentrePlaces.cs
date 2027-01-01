using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using Place = System.ValueTuple<string, UnityEngine.Vector3, MountedMissile.RailDirection, float, float>;

namespace StarFrontCarriers
{
    /// <summary>
    /// Star Front hangs the Mjolnir from the middle of an aircraft it knows, whichever station it was picked for. On any
    /// other aircraft the missile's middle sits on the pylon, half inside the wing. This adds aircraft to its list.
    /// </summary>
    internal sealed class CentrePlaces
    {
        private const string Missile = "SF_AsatMissile_single";

        private const string CarrierModel = "SF_AsatCarrier_";

        /// <summary>
        /// Star Front's own values. Under the fuselage, as on the FS-12: pushed down. On the back, as on the KR-67 and F-22E:
        /// thrown up faster, or the aircraft would climb into the missile.
        /// </summary>
        private const float DropSpeed = 4f, ThrowSpeed = 8f, CarrierWeight = 120f;

        /// <summary>
        /// The one station that offers the missile, the missile's middle in metres from the aircraft's origin, and how far
        /// its nose is raised in degrees. Above the origin means on the back. README.md says how these were measured.
        /// </summary>
        private sealed class Fitting
        {
            internal readonly string Aircraft, Station;
            internal readonly float Height, Forward, Tilt;
            internal bool OnBack => Height > 0f;

            internal Fitting(string aircraft, string station, float height, float forward, float tilt = 0f)
            {
                Aircraft = aircraft;
                Station = station;
                Height = height;
                Forward = forward;
                Tilt = tilt;
            }
        }

        private static readonly Fitting[] Fittings =
        {
            new Fitting("ADA01B_Adler", "Inner Wing Pylons", 0.64f, -3.5f),
            new Fitting("X02S_StrikeWyvern", "Combined Weapon Bay", 0.9f, -2.5f),
            new Fitting("XFA27_Scarface", "Centerline Belly Station", 0.93f, -3.5f),
            new Fitting("ADF01_FALKEN", "Inner Wing Pylons", -0.66f, -1.5f, -6f),
            new Fitting("ADFX02_Morgan", "Centerline Heavy Pylon", -1.46f, 2.2f),
            new Fitting("ASFX_ShindenII", "Inner Wing Pylons", -1.46f, 1f),
            new Fitting("CFA44_Nosferatu", "Ventral Weapon Bay", -1.05f, -2f),
            new Fitting("BS_Nightjar", "Rear Weapon Bay", 1.2f, -1.5f),
        };

        /// <summary>The aircraft fitted so far, by the name of their prefab, which is what Star Front goes by.</summary>
        private static readonly Dictionary<string, Fitting> Fitted = new Dictionary<string, Fitting>();

        /// <summary>The stations on the aircraft in the game's list that got the missile.</summary>
        private static readonly HashSet<HardpointSet> FittedStations = new HashSet<HardpointSet>();

        private readonly Dictionary<string, Place> places;
        private readonly HashSet<string> done = new HashSet<string>();

        private CentrePlaces(Dictionary<string, Place> places)
        {
            this.places = places;
        }

        /// <summary>Star Front's list, or null without Star Front or with a version that keeps it differently.</summary>
        internal static CentrePlaces Find()
        {
            Type carrier = AccessTools.TypeByName("StarFront.CentreCarrier");
            if (carrier == null)
            {
                Plugin.Log.LogInfo("Star Front is not installed, nothing to do.");
                return null;
            }
            if (AccessTools.DeclaredField(carrier, "Places")?.GetValue(null) is Dictionary<string, Place> places)
                return new CentrePlaces(places);
            Plugin.Log.LogWarning("This version of Star Front stores its carriers differently, so the superplanes can't carry the Mjolnir.");
            return null;
        }

        /// <summary>Star Front's question whether a station takes the missile, or null before 0.1.8, which had none.</summary>
        internal static System.Reflection.MethodInfo Takes() =>
            AccessTools.DeclaredMethod(AccessTools.TypeByName("StarFront.CentreCarrier"), "Takes", new[] { typeof(HardpointSet) });

        internal static bool IsFitted(HardpointSet station) => station != null && FittedStations.Contains(station);

        /// <summary>Fits the missile to every listed aircraft that exists by now. Returns a line for each one.</summary>
        internal IEnumerable<string> Apply(Encyclopedia book)
        {
            // Star Front reads its list while adding the missile and expects its own stations then, so wait for that.
            if (Encyclopedia.WeaponLookup == null || !Encyclopedia.WeaponLookup.TryGetValue(Missile, out WeaponMount missile) || missile == null)
                yield break;

            foreach (Fitting fitting in Fittings)
            {
                string name = fitting.Aircraft, stationName = fitting.Station;
                AircraftDefinition definition = book.aircraft.FirstOrDefault(a => a != null && a.jsonKey == name);
                if (definition == null || definition.unitPrefab == null || !definition.unitPrefab.TryGetComponent(out Aircraft aircraft)) continue;
                HardpointSet[] stations = aircraft.weaponManager != null ? aircraft.weaponManager.hardpointSets : null;
                HardpointSet station = stations?.FirstOrDefault(set => set != null && set.name == stationName);
                if (station?.weaponOptions == null)
                {
                    if (stations != null && done.Add(name)) yield return $"{name} has no station named {stationName}, so it can't carry the Mjolnir.";
                    continue;
                }

                bool onBack = fitting.OnBack;
                places[definition.unitPrefab.name] = new Place(stationName, new Vector3(0f, fitting.Height, fitting.Forward),
                    onBack ? MountedMissile.RailDirection.Up : MountedMissile.RailDirection.Down, onBack ? ThrowSpeed : DropSpeed,
                    CarrierWeight);
                Fitted[definition.unitPrefab.name] = fitting;
                FittedStations.Add(station);

                // There is room for one, so no second station may offer it.
                foreach (HardpointSet other in stations)
                    if (other?.weaponOptions != null && other != station) other.weaponOptions.RemoveAll(mount => mount == missile);
                if (!station.weaponOptions.Contains(missile)) station.weaponOptions.Add(missile);
                if (done.Add(name)) yield return $"{name} can carry the Mjolnir {(onBack ? "on its back" : "under its belly")} ({stationName}).";
            }
        }

        /// <summary>
        /// Star Front looks for a carrier model named after the aircraft and has none for these, so the missile would float.
        /// This gives them the FS-12's, a short adapter that fits any flat belly, or upside down any flat back.
        /// </summary>
        internal static void UseAdapter(ref string model, ref Quaternion rotation)
        {
            if (model == null || !model.StartsWith(CarrierModel, StringComparison.Ordinal)) return;
            if (!Fitted.TryGetValue(model.Substring(CarrierModel.Length), out Fitting fitting)) return;
            model = CarrierModel + "Fighter1";
            // Half a turn about the missile's length. Written out, so that it also runs outside the game.
            rotation = fitting.OnBack ? new Quaternion(0f, 0f, 1f, 0f) : Quaternion.identity;
        }

        /// <summary>Lays the missile along a sloping fuselage, right after Star Front has hung it.</summary>
        internal static void Tilt(Aircraft aircraft, Loadout.Mount mount)
        {
            if (mount.WeaponMount == null || mount.WeaponMount.jsonKey != Missile) return;
            if (!Fitted.TryGetValue(aircraft.definition.unitPrefab.name, out Fitting fitting) || fitting.Tilt == 0f) return;
            Transform body = aircraft.GetComponent<UnitPart>().transform;
            for (int i = body.childCount - 1; i >= 0; i--)
            {
                Transform child = body.GetChild(i);
                if (child.name != "CentreCarrier") continue;
                child.rotation = aircraft.transform.rotation * Quaternion.Euler(-fitting.Tilt, 0f, 0f);
                return;
            }
        }
    }
}
