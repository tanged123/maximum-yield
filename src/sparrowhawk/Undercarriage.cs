using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Sparrowhawk;

/// <summary>
/// Gives the VT-7's landing gear the Sparrowhawk's legs. The springs, brakes, steering and sounds stay the VT-7's. The legs stand, fold
/// and open their doors where the model has them. After the recipe in Boscali Summer's Rh68Airframe (see LICENSE-Boscali-Summer.txt).
/// </summary>
internal sealed class Undercarriage
{
    private const float NoseRadius = .241f, MainRadius = .302f;

    /// <summary>The main legs fold inwards and back at once, about a line that is turned this far.</summary>
    private const float MainSkew = 42f, MainLift = .12f, FoldTime = 2.6f;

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
    internal void Fit(LandingGear gear, string end, IEnumerable<Transform> doors)
    {
        int side = end == "L" ? -1 : end == "R" ? 1 : 0;
        bool nose = side == 0;
        Vector3 wheelPlace = Place("wheel_" + end);
        float radius = nose ? NoseRadius : MainRadius;

        Transform mount = Make("mount", CarriedBy(gear).transform, Place("leg_" + end), root.rotation * Quaternion.Euler(0f, MainSkew * side, 0f));
        Transform hinge = Make("hinge", mount, mount.position, mount.rotation);
        // The leg's own scripts and its breaking shape move along. The old legs under them are empty by now.
        gear.transform.SetParent(hinge, false);
        gear.transform.SetPositionAndRotation(hinge.position, root.rotation);
        var shape = (BoxCollider)BreakShape(gear);
        shape.center = gear.transform.InverseTransformPoint(wheelPlace);
        shape.size = new Vector3(.3f, 2f * radius, 2f * radius);

        // The spring reaches as far below the wheel as it did on the VT-7, which stands on the ground at the same height.
        Transform oldWheel = Wheels(gear)[0], oldAxle = Unsprung(gear).transform;
        float below = Travel(gear) - Vector3.Dot(CastPoint(gear).position - oldWheel.position, root.up) - Radius(gear);
        Transform stop = Make("stop", hinge, wheelPlace + root.up * (Travel(gear) - radius - below), root.rotation);
        Transform foot = Make("foot", hinge, wheelPlace, root.rotation), axle = Make("axle", foot, wheelPlace, root.rotation), wheel = Make("wheel", axle, wheelPlace, root.rotation);
        // Dust, tyre sounds and the chocks hang on the old wheel.
        oldAxle.SetParent(foot, true);
        oldAxle.position += wheelPlace - oldWheel.position + root.up * (Radius(gear) - radius);

        Hinge(gear) = hinge;
        BumpStop(gear) = stop.gameObject;
        CastPoint(gear) = stop;
        Unsprung(gear) = foot.gameObject;
        Axle(gear) = axle;
        Wheels(gear) = new[] { wheel };
        Radius(gear) = radius;
        FoldDegrees(gear) = model.Movers["leg_" + end].Angle;
        FoldSpeed(gear) = FoldDegrees(gear) / FoldTime;
        FoldMotion(gear) = nose ? Vector3.zero : new Vector3(0f, MainLift, 0f);
        StrutTurn(gear) = axle;
        StrutDegrees(gear) = 90f * side;
        MovingParts(gear) = Array.Empty<GearPart>();
        Joints.SetValue(gear, Array.CreateInstance(Joints.FieldType.GetElementType(), 0));
        // A door rests open on the template. Its hinge is at no angle when shut.
        Doors(gear) = doors.Select(door => new LandingGear.GearDoor { transform = door, closedAngle = Vector3.zero, openAngle = new Vector3(0f, 0f, Signed(door.localEulerAngles.z)) }).ToList();

        Holders.Add("leg_" + end, hinge);
        Holders.Add("foot_" + end, foot);
        Holders.Add("wheel_" + end, wheel);

        Transform Make(string what, Transform parent, Vector3 at, Quaternion turned)
        {
            Transform thing = new GameObject($"RH68_{what}_{end}") { layer = gear.gameObject.layer }.transform;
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

    private static float Signed(float angle) => angle > 180f ? angle - 360f : angle;
}
