using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Rosomakha;

/// <summary>
/// Gives the FS-20's landing gear the Rosomakha's legs. The springs, brakes, steering and sounds stay the FS-20's. The legs stand, fold
/// and open their doors where the model has them. After the recipe in Boscali Summer's Kr37Airframe (see LICENSE-Boscali-Summer.txt).
/// </summary>
internal sealed class Undercarriage
{
    private const float NoseRadius = .33f, MainRadius = .475f;

    /// <summary>How far the springs give under the parked aircraft, which the model shows.</summary>
    private const float NoseGives = .08f, MainGives = .13f;

    /// <summary>The main legs swing forwards, and slide up and back into the hull on the way.</summary>
    private static readonly Vector3 MainSlide = new Vector3(0f, .56f, -.2f);

    private const float FoldTime = 2.8f;

    private static readonly AccessTools.FieldRef<LandingGear, Transform>
        Hinge = Ref<Transform>("gearHinge"), CastPoint = Ref<Transform>("castPoint"), Axle = Ref<Transform>("axle"), StrutTurn = Ref<Transform>("strutRotationTransform");
    private static readonly AccessTools.FieldRef<LandingGear, GameObject> BumpStop = Ref<GameObject>("bumpStop"), Unsprung = Ref<GameObject>("unsprung");
    private static readonly AccessTools.FieldRef<LandingGear, Transform[]> Wheels = Ref<Transform[]>("wheels");
    private static readonly AccessTools.FieldRef<LandingGear, float>
        Radius = Ref<float>("wheelRadius"), Travel = Ref<float>("suspensionTravel"), FoldDegrees = Ref<float>("foldDegrees"),
        FoldSpeed = Ref<float>("foldSpeed"), StrutDegrees = Ref<float>("strutRotation");
    private static readonly AccessTools.FieldRef<LandingGear, Vector3> FoldMotion = Ref<Vector3>("hingeFoldMotion");
    private static readonly AccessTools.FieldRef<LandingGear, GearPart[]> MovingParts = Ref<GearPart[]>("movingParts");
    private static readonly AccessTools.FieldRef<LandingGear, List<LandingGear.GearDoor>> Doors = Ref<List<LandingGear.GearDoor>>("gearDoors");
    private static readonly AccessTools.FieldRef<LandingGear, Collider> BreakShape = Ref<Collider>("gearCollider");
    private static readonly AccessTools.FieldRef<LandingGear, AeroPart> CarriedBy = Ref<AeroPart>("attachedPart");
    private static readonly FieldInfo Joints = AccessTools.Field(typeof(LandingGear), "joints") ?? throw new MissingFieldException("LandingGear", "joints");

    private readonly Transform root;
    private readonly Model model;

    /// <summary>Everything of the model that a leg carries, by the mover's name.</summary>
    internal Dictionary<string, Transform> Holders { get; } = new Dictionary<string, Transform>(StringComparer.Ordinal);

    internal Undercarriage(Transform aircraft, Model shapes)
    {
        root = aircraft;
        model = shapes;
    }

    private static AccessTools.FieldRef<LandingGear, T> Ref<T>(string name) => AccessTools.FieldRefAccess<LandingGear, T>(name);

    /// <param name="end">F for the nose, L or R for the main legs.</param>
    internal void Fit(LandingGear gear, string end, IEnumerable<(Transform Hinge, float Open)> doors)
    {
        bool nose = end == "F";
        Vector3 wheelPlace = Place("foot_" + end);
        float radius = nose ? NoseRadius : MainRadius;

        Transform mount = Make("mount", CarriedBy(gear).transform, Place("leg_" + end), root.rotation);
        Transform hinge = Make("hinge", mount, mount.position, mount.rotation);
        // The leg's own scripts and its breaking shape move along. The old legs under them are empty by now.
        gear.transform.SetParent(hinge, false);
        gear.transform.SetPositionAndRotation(hinge.position, root.rotation);
        var shape = (BoxCollider)BreakShape(gear);
        shape.center = gear.transform.InverseTransformPoint(wheelPlace);
        shape.size = new Vector3(.3f, 2f * radius, nose ? 2f * radius : 2f);

        // With the springs pressed in by the aircraft's weight, the wheels are where the model has them.
        Transform oldWheel = Wheels(gear)[0], oldAxle = Unsprung(gear).transform;
        Transform stop = Make("stop", hinge, wheelPlace + root.up * (Travel(gear) - radius - (nose ? NoseGives : MainGives)), root.rotation);
        Transform foot = Make("foot", hinge, wheelPlace, root.rotation), axle = Make("axle", foot, wheelPlace, root.rotation);
        // The main legs have two wheels, one behind the other.
        Transform[] wheels = (nose ? new[] { "wheel_" } : new[] { "wheel_", "wheelaft_" }).Select(name => Make(name, axle, Place(name + end), root.rotation)).ToArray();
        // Dust, tyre sounds and the chocks hang on the old wheel.
        oldAxle.SetParent(foot, true);
        oldAxle.position += wheelPlace - oldWheel.position + root.up * (Radius(gear) - radius);

        Hinge(gear) = hinge;
        BumpStop(gear) = stop.gameObject;
        CastPoint(gear) = stop;
        Unsprung(gear) = foot.gameObject;
        Axle(gear) = axle;
        Wheels(gear) = wheels;
        Radius(gear) = radius;
        FoldDegrees(gear) = model.Movers["leg_" + end].Angle;
        FoldSpeed(gear) = FoldDegrees(gear) / FoldTime;
        FoldMotion(gear) = nose ? Vector3.zero : MainSlide;
        StrutTurn(gear) = axle;
        StrutDegrees(gear) = 0f;
        MovingParts(gear) = Array.Empty<GearPart>();
        Joints.SetValue(gear, Array.CreateInstance(Joints.FieldType.GetElementType(), 0));
        Doors(gear) = doors.Select(door => new LandingGear.GearDoor { transform = door.Hinge, closedAngle = Vector3.zero, openAngle = new Vector3(0f, 0f, door.Open) }).ToList();

        Holders.Add("leg_" + end, hinge);
        Holders.Add("foot_" + end, foot);
        Holders.Add("wheel_" + end, wheels[0]);
        if (!nose) Holders.Add("wheelaft_" + end, wheels[1]);

        Transform Make(string what, Transform parent, Vector3 at, Quaternion turned)
        {
            Transform thing = new GameObject($"KR37_{what}_{end}") { layer = gear.gameObject.layer }.transform;
            thing.SetParent(parent, false);
            thing.SetPositionAndRotation(at, turned);
            return thing;
        }
    }

    private Vector3 Place(string mover)
    {
        float[] at = model.Movers[mover].At;
        return root.TransformPoint(new Vector3(at[0], at[1], at[2]));
    }
}
