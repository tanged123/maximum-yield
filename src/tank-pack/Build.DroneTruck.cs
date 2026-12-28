using System;
using System.Linq;
using NuclearOption.SavedMission;
using RoadPathfinding;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TankPack;

/// <summary>
/// The drone truck: the game's carriers in small. It is an airbase with one hangar, the box on its back, so players and the
/// computer launch from it as from a ship. DroneHangar.cs has what the game does differently for ships.
/// </summary>
internal sealed partial class Build
{
    /// <param name="angle">How far the box rises for a launch, and how far its doors swing. In degrees.</param>
    /// <param name="wait">Between two launches, in seconds.</param>
    internal void DroneTruck(float angle, float doorAngle, float wait)
    {
        Transform box = Find("upfit");
        Fold(Enumerable.Empty<object>());
        foreach (Transform old in box.Cast<Transform>().ToArray()) Object.DestroyImmediate(old.gameObject);
        upper = box.GetComponent<UnitPart>();
        Put(box, "gun", "chassis");
        Wear(root, "chassis");
        Wear(box, "gun");
        Solid(box, "gun");

        foreach (GameObject wheel in Of.Vehicle.Wheels[unit]) Object.DestroyImmediate(wheel);
        Of.Vehicle.Wheels[unit] = file.Near.Keys.Where(k => k.StartsWith("axle")).Select(axle => Piece(root, axle, "chassis").gameObject).ToArray();
        Of.Vehicle.WheelSize[unit] = file.Near["axle1"].Bounds().extents.y;

        // The ram's head sits this far from its foot, under the box. It has to reach there again when the box is up.
        Vector3 foot = file.Pivots["ram"], hinge = file.Pivots["gun"], reach = new Vector3(0f, .32f, 3.1f);
        Vector3 up = hinge + Quaternion.Euler(-angle, 0f, 0f) * (foot + reach - hinge) - foot;
        float Rises(Vector3 way) => Mathf.Atan2(way.y, way.z) * Mathf.Rad2Deg;
        Transform ram = Piece(root, "ram", "chassis"), rod = Piece(ram, "rod", "ram");

        var hangar = root.gameObject.AddComponent<DroneHangar>();
        hangar.Wait = wait;
        AddAirbase(new[]
        {
            Door(box, new Vector3(-angle, 0f, 0f), Vector3.zero),
            Door(Piece(box, "door_left", "gun"), new Vector3(0f, doorAngle, 0f), Vector3.zero),
            Door(Piece(box, "door_right", "gun"), new Vector3(0f, -doorAngle, 0f), Vector3.zero),
            Door(ram, new Vector3(Rises(reach) - Rises(up), 0f, 0f), Vector3.zero),
            Door(rod, Vector3.zero, reach.normalized * (up.magnitude - reach.magnitude)),
        }, Child(box, "mouth"));
    }

    /// <summary>One of our parts that the game's vehicle doesn't have.</summary>
    private Transform Piece(Transform on, string part, string over)
    {
        Transform piece = Child(on, part);
        Put(piece, part, over);
        Wear(piece, part);
        return piece;
    }

    private static HangarDoor Door(Transform part, Vector3 turns, Vector3 slides) => new HangarDoor { transform = part, openAngle = turns, openPos = slides };

    private void AddAirbase(HangarDoor[] doors, Transform mouth)
    {
        root.gameObject.AddComponent<Capture>();
        var airbase = root.gameObject.AddComponent<Airbase>();
        // A part of its own, because the game may move it when a mission is edited.
        airbase.center = Child(root, "airbase center");
        // The hangar menu shows the chosen drone beside the truck.
        airbase.aircraftSelectionTransform = Child(root, "drone on show");
        airbase.aircraftSelectionTransform.localPosition = new Vector3(14f, 0f, 0f);
        airbase.runways = Array.Empty<Airbase.Runway>();
        airbase.verticalLandingPoints = Array.Empty<Airbase.VerticalLandingPoint>();
        Of.Base.Unit[airbase] = unit;
        Of.Base.Settings[airbase] = new SavedAirbase { DisplayName = Vehicle.Name, Capturable = false, CaptureRange = 50f };
        Of.Base.ServicePoints[airbase] = Array.Empty<Transform>();
        Of.Base.Lights[airbase] = Array.Empty<Renderer>();
        Of.Base.OnShow[airbase] = Array.Empty<GameObject>();
        Of.Base.Roads[airbase] = new RoadNetwork();

        mouth.localPosition = file.Shots[0];
        var hangar = root.gameObject.AddComponent<Hangar>();
        hangar.attachedUnit = unit;
        Of.Hangar.Needs[hangar] = upper;
        Of.Hangar.Offers[hangar] = Array.Empty<AircraftDefinition>();
        Of.Hangar.OpensFirst[hangar] = true;
        Of.Hangar.Doors[hangar] = doors;
        Of.Hangar.Lights[hangar] = Array.Empty<HangarLighting>();
        Of.Hangar.Spawn[hangar] = mouth;
        // At 1 the game moves a door by a fifth of its way each second. More makes it slower.
        Of.Hangar.DoorSpeed[hangar] = 1f;
        Of.Hangar.Clear[hangar] = 30f;
    }
}
