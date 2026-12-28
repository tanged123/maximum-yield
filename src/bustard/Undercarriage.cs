using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Bustard;

/// <summary>
/// Gives the CI-22's landing gear the Bustard's legs, which never fold. Steering, brakes and sounds stay the CI-22's. The weaker springs
/// of a small aircraft are replaced.
/// </summary>
internal sealed class Undercarriage
{
    private const float NoseRadius = .29f, MainRadius = .405f;
    /// <summary>Newtons for each metre, and for each metre a second.</summary>
    private const float NoseSpring = 130000f, MainSpring = 360000f, NoseDamping = 20000f, MainDamping = 40000f;
    /// <summary>How far the springs give under the parked aircraft with a full tank, which the model shows.</summary>
    private const float NoseGives = .05f, MainGives = .1f;

    private static readonly AccessTools.FieldRef<LandingGear, Transform>
        Hinge = Ref<Transform>("gearHinge"), CastPoint = Ref<Transform>("castPoint"), Axle = Ref<Transform>("axle"), StrutTurn = Ref<Transform>("strutRotationTransform");
    private static readonly AccessTools.FieldRef<LandingGear, GameObject> BumpStop = Ref<GameObject>("bumpStop"), Unsprung = Ref<GameObject>("unsprung");
    private static readonly AccessTools.FieldRef<LandingGear, Transform[]> Wheels = Ref<Transform[]>("wheels");
    private static readonly AccessTools.FieldRef<LandingGear, float>
        Radius = Ref<float>("wheelRadius"), Travel = Ref<float>("suspensionTravel"), FoldDegrees = Ref<float>("foldDegrees"), StrutDegrees = Ref<float>("strutRotation"),
        Spring = Ref<float>("springRate"), Damping = Ref<float>("dampingRate"), Contact = Ref<float>("contactArea"), Slows = Ref<float>("extendedDrag");
    private static readonly AccessTools.FieldRef<LandingGear, Vector3> FoldMotion = Ref<Vector3>("hingeFoldMotion"), RestAngles = Ref<Vector3>("hingeBaseAngles");
    private static readonly AccessTools.FieldRef<LandingGear, GearPart[]> MovingParts = Ref<GearPart[]>("movingParts");
    private static readonly AccessTools.FieldRef<LandingGear, List<LandingGear.GearDoor>> Doors = Ref<List<LandingGear.GearDoor>>("gearDoors");
    private static readonly AccessTools.FieldRef<LandingGear, Collider> BreakShape = Ref<Collider>("gearCollider");
    private static readonly AccessTools.FieldRef<LandingGear, AeroPart> CarriedBy = Ref<AeroPart>("attachedPart");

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
    internal void Fit(LandingGear gear, string end)
    {
        bool nose = end == "F";
        float[] at = model.Movers["wheel_" + end].At;
        Vector3 wheelPlace = root.TransformPoint(new Vector3(at[0], at[1], at[2]));
        float radius = nose ? NoseRadius : MainRadius;
        AeroPart part = CarriedBy(gear);
        Transform hinge = Make("hinge", part.transform, wheelPlace + root.up * .5f);
        // The old legs and all that bends them go along, empty by now.
        gear.transform.SetParent(hinge, false);
        gear.transform.SetPositionAndRotation(hinge.position, root.rotation);
        var shape = (BoxCollider)BreakShape(gear);
        shape.center = gear.transform.InverseTransformPoint(wheelPlace);
        shape.size = new Vector3(.25f, 2f * radius, 2f * radius);

        // With the springs pressed in by the aircraft's weight, the wheels are where the model has them.
        Transform oldWheel = Wheels(gear)[0], oldAxle = Unsprung(gear).transform;
        Transform stop = Make("stop", hinge, wheelPlace + root.up * (Travel(gear) - radius - (nose ? NoseGives : MainGives)));
        Transform foot = Make("foot", hinge, wheelPlace), axle = Make("axle", foot, wheelPlace), wheel = Make("wheel", axle, wheelPlace);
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
        Spring(gear) = nose ? NoseSpring : MainSpring;
        Damping(gear) = nose ? NoseDamping : MainDamping;
        Contact(gear) *= 3f;
        // The drag of the part already counts the legs.
        Slows(gear) = PartRules.Parts[PartRules.Bare(part.name)].Drag;
        FoldDegrees(gear) = 0f;
        FoldMotion(gear) = RestAngles(gear) = Vector3.zero;
        StrutTurn(gear) = axle;
        StrutDegrees(gear) = 0f;
        MovingParts(gear) = Array.Empty<GearPart>();
        Doors(gear) = new List<LandingGear.GearDoor>();
        // The fork of the nose wheel steers with it. The lower links of the main legs go up and down with theirs.
        Holders.Add("leg_" + end, axle);
        Holders.Add("wheel_" + end, wheel);

        Transform Make(string what, Transform parent, Vector3 place)
        {
            Transform thing = new GameObject($"UC48_{what}_{end}") { layer = gear.gameObject.layer }.transform;
            thing.SetParent(parent, false);
            thing.SetPositionAndRotation(place, root.rotation);
            return thing;
        }
    }
}
