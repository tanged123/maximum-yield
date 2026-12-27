using System;
using UnityEngine;

namespace Looks.Su25;

/// <summary>Where a moving part is: turned, then sized, then moved, in the aircraft's own axes (x right, y up, z ahead).</summary>
internal readonly struct Place
{
    internal readonly Vector3 At, Size;
    internal readonly Quaternion Turn;

    internal Place(Vector3 at, Quaternion turn, Vector3 size)
    {
        At = at;
        Turn = turn;
        Size = size;
    }

    internal static Place About(Quaternion turn, Vector3 centre) => new Place(centre - turn * centre, turn, Vector3.one);

    internal Vector3 Point(Vector3 p) => At + Turn * Vector3.Scale(Size, p);

    /// <summary>This movement after the other one. Only the inner one may change size, and only evenly.</summary>
    internal Place After(Place inner) => new Place(Point(inner.At), Turn * inner.Turn, inner.Size);
}

/// <summary>
/// The landing gear's movement, worked out in model/newgear.py, where model/hit.py also proves that nothing touches the hull, the
/// doors or the bays on the way. p is 0 with the gear down and 1 with it up. The right side is the left side's mirror image.
/// </summary>
internal static class GearPose
{
    /// <summary>How the main leg turns on its way, evenly spaced. From model/keys.txt.</summary>
    internal static Quaternion[] Keys;

    private static readonly Vector3
        Hinge = new Vector3(-.959f, -.452f, -.476f), WheelCentre = new Vector3(-1.248f, -1.3f, -.63f),
        RamTop = new Vector3(-1.05f, -.23f, -.32f), RamEnd = new Vector3(-.975f, -.769f, -.128f),
        BraceEnd = new Vector3(-.957f, -.745f, -.136f), Knee = new Vector3(-.588f, -.501f, -.052f), BraceTop = new Vector3(-.158f, -.173f, .021f),
        JackTop = new Vector3(-.205f, -.174f, .500f), KneeSide = new Vector3(0f, -.25f, 1f), ArmHinge = new Vector3(-.96f, -.91f, -.12f),
        NoseHinge = new Vector3(0f, -.26f, 3.09f), NoseArmHinge = new Vector3(0f, -1.11f, 3.13f),
        NoseRodTop = new Vector3(-.058f, -.215f, 3.32f), NoseRodEnd = new Vector3(-.058f, -.527f, 3.21f),
        DamperTop = new Vector3(-.959f, -.533f, -.543f), DamperEnd = new Vector3(-.959f, -1.103f, -.277f),
        ShockTop = new Vector3(-.058f, -.802f, 3.247f), ShockEnd = new Vector3(-.058f, -.938f, 3.278f),
        StayTop = new Vector3(-.0575f, -.913f, 3.077f), StayEnd = new Vector3(-.0575f, -1.089f, 2.8f);

    internal static readonly Vector3 NoseWheelCentre = new Vector3(-.055f, -1.434f, 2.874f);

    /// <summary>
    /// A part of the left or nose gear. rise is how far the ground pushes the wheel up, in metres. Rods lie along z in their own
    /// mesh and are laid between two points.
    /// </summary>
    internal static Place Of(string part, float p, float rise, float spin)
    {
        float l = Between(p, .15f, .80f), n = Ease(Between(p, .17f, .80f));
        switch (part)
        {
            case "static": return Rest;
            case "leg": return Leg(l);
            case "arm": return Arm(l, rise);
            case "damperRod": return Rod(Leg(l).Point(DamperTop), Arm(l, rise).Point(DamperEnd), true, 1f);
            case "damperTube": return Rod(Leg(l).Point(DamperTop), Arm(l, rise).Point(DamperEnd), false, 1f);
            case "wheel": return Arm(l, rise).After(Wheel(WheelCentre, spin, 1f - .07f * Soft(l / .4f)));
            case "ramBody": return Rod(RamTop, Leg(l).Point(RamEnd), true, 1f);
            case "ramRod": return Rod(RamTop, Leg(l).Point(RamEnd), false, 1f);
            case "link1": return Rod(Leg(l).Point(BraceEnd), KneeAt(l), true, 1f);
            case "link2": return Rod(BraceTop, KneeAt(l), true, 1f);
            case "jack": return Stretched(JackTop, KneeAt(l), Vector3.Distance(JackTop, Knee));
            case "noseLeg": return NoseLeg(n);
            case "noseArm": return NoseArm(n, rise);
            case "noseShock": return Stretched(NoseLeg(n).Point(ShockTop), NoseArm(n, rise).Point(ShockEnd), Vector3.Distance(ShockTop, ShockEnd));
            case "noseStay": return Stretched(NoseLeg(n).Point(StayTop), NoseArm(n, rise).Point(StayEnd), Vector3.Distance(StayTop, StayEnd));
            case "noseWheel": return NoseArm(n, rise).After(Wheel(NoseWheelCentre, spin, 1f));
            case "noseRodTop": return Rod(NoseRodTop, NoseLeg(n).Point(NoseRodEnd), true, 1f);
            case "noseRodLow": return Rod(NoseRodTop, NoseLeg(n).Point(NoseRodEnd), false, 1f);
        }
        float shut = 1f - Soft(Between(p, .80f, 1f)), passage = Soft(Between(p, 0f, .18f)) * shut;
        switch (part)
        {
            case "GearDoorFront": return Door(-.42f, -.73f, .27f, .053f, .071f, .996f, 100f * passage);
            case "GearDoorUp": return Door(-1.2f, -.51f, -.36f, -.034f, .076f, .997f, -130f * passage);
            case "GearDoorBack": return Door(-.42f, -.73f, .27f, -.023f, -.045f, -.999f, -(84f + 16f * Soft(Between(p, 0f, .18f))) * shut);
            case "GearDoorNoseBack": return Door(.26f, -.61f, 2.7f, .007f, -.049f, -.999f, -90f * Soft(Between(p, 0f, .20f)) * shut);
            case "GearDoorNoseFront": return Door(.26f, -.6f, 3.04f, 0f, -.029f, -1f, -90f * shut);
        }
        throw new ArgumentException("no such part of the landing gear: " + part);
    }

    private static Place Rest => new Place(Vector3.zero, Quaternion.identity, Vector3.one);

    private static Place Leg(float l)
    {
        Place turn = Place.About(LegTurn(l), Hinge);
        return new Place(turn.At + new Vector3(.03f * Soft((l - .05f) / .35f), 0f, 0f), turn.Turn, Vector3.one);
    }

    private static Place Arm(float l, float rise) => Leg(l).After(Place.About(Turn(Vector3.right, Lift(rise, ArmHinge, WheelCentre)), ArmHinge));

    private static Place NoseLeg(float n) => Place.About(Turn(Vector3.left, -100f * n), NoseHinge);

    private static Place NoseArm(float n, float rise) => NoseLeg(n).After(Place.About(Turn(Vector3.right, Lift(rise, NoseArmHinge, NoseWheelCentre)), NoseArmHinge));

    /// <summary>How many degrees an arm turns to raise its wheel by so many metres.</summary>
    private static float Lift(float rise, Vector3 hinge, Vector3 wheel)
    {
        float y = hinge.y - wheel.y, z = hinge.z - wheel.z, below = y / Mathf.Sqrt(y * y + z * z);
        return (Mathf.Asin(below) - Mathf.Asin(Mathf.Clamp(below - rise / Mathf.Sqrt(y * y + z * z), -1f, 1f))) * Mathf.Rad2Deg;
    }

    /// <summary>A tyre without load is a little smaller, which lets it through the opening.</summary>
    private static Place Wheel(Vector3 centre, float spin, float size)
    {
        Quaternion turn = Turn(Vector3.right, spin);
        return new Place(centre - turn * (centre * size), turn, Vector3.one * size);
    }

    private static Place Door(float x, float y, float z, float ax, float ay, float az, float degrees) => Place.About(Turn(new Vector3(ax, ay, az), degrees), new Vector3(x, y, z));

    /// <summary>The brace's knee: both links keep their length.</summary>
    private static Vector3 KneeAt(float l)
    {
        Vector3 a = Leg(l).Point(BraceEnd), b = BraceTop;
        float first = Vector3.Distance(BraceEnd, Knee), second = Vector3.Distance(Knee, BraceTop), apart = Vector3.Distance(a, b);
        Vector3 along = (b - a) / apart;
        apart = Mathf.Clamp(apart, Math.Abs(first - second) * 1.001f, (first + second) * .9995f);
        float x = (first * first - second * second + apart * apart) / 2f / apart, h = Mathf.Sqrt(Math.Max(0f, first * first - x * x));
        Vector3 out_ = KneeSide - along * Vector3.Dot(KneeSide, along);
        return a + along * x + out_ / out_.magnitude * h;
    }

    /// <summary>A rod from a towards b. Its mesh starts at a, or ends at b.</summary>
    private static Place Rod(Vector3 a, Vector3 b, bool startsAtA, float stretch) => new Place(startsAtA ? a : b, Along(b - a), new Vector3(1f, 1f, stretch));

    private static Place Stretched(Vector3 a, Vector3 b, float length) => Rod(a, b, true, Vector3.Distance(a, b) / length);

    /// <summary>Turns z along the rod and keeps the rod's x as near to the aircraft's x as it goes. model/export.py lays the meshes out the same way.</summary>
    internal static Quaternion Along(Vector3 direction)
    {
        Vector3 z = direction / direction.magnitude, y = Vector3.Cross(z, Vector3.right);
        y /= y.magnitude;
        return FromAxes(Vector3.Cross(y, z), y, z);
    }

    private static Quaternion LegTurn(float l)
    {
        float at = Travel(l) * (Keys.Length - 1), f;
        int i = Math.Min((int)at, Keys.Length - 2);
        f = at - i;
        Quaternion a = Keys[Math.Max(i - 1, 0)], b = Keys[i], c = Keys[i + 1], d = Keys[Math.Min(i + 2, Keys.Length - 1)];
        float Curve(float p0, float p1, float p2, float p3) => .5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f * f + (3f * p1 - p0 - 3f * p2 + p3) * f * f * f);
        float x = Curve(a.x, b.x, c.x, d.x), y = Curve(a.y, b.y, c.y, d.y), z = Curve(a.z, b.z, c.z, d.z), w = Curve(a.w, b.w, c.w, d.w), size = Mathf.Sqrt(x * x + y * y + z * z + w * w);
        return new Quaternion(x / size, y / size, z / size, w / size);
    }

    /// <summary>Even speed with a soft start and stop.</summary>
    private static float Travel(float t)
    {
        const float soft = .22f, speed = 1f / (1f - soft);
        float Start(float s) => speed * soft * (s / soft * (s / soft) * (s / soft) - .5f * (s / soft) * (s / soft) * (s / soft) * (s / soft));
        t = Mathf.Clamp01(t);
        return t < soft ? Start(t) : t > 1f - soft ? 1f - Start(1f - t) : speed * (t - soft / 2f);
    }

    private static float Between(float p, float from, float to) => (p - from) / (to - from);

    internal static float Soft(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (6f * t - 15f) + 10f);
    }

    private static Quaternion Turn(Vector3 axis, float degrees)
    {
        float half = degrees * Mathf.Deg2Rad / 2f;
        axis *= Mathf.Sin(half) / axis.magnitude;
        return new Quaternion(axis.x, axis.y, axis.z, Mathf.Cos(half));
    }

    private static Quaternion FromAxes(Vector3 x, Vector3 y, Vector3 z)
    {
        float trace = x.x + y.y + z.z;
        if (trace > 0f)
        {
            float s = Mathf.Sqrt(trace + 1f) * 2f;
            return new Quaternion((y.z - z.y) / s, (z.x - x.z) / s, (x.y - y.x) / s, s / 4f);
        }
        if (x.x > y.y && x.x > z.z)
        {
            float s = Mathf.Sqrt(1f + x.x - y.y - z.z) * 2f;
            return new Quaternion(s / 4f, (y.x + x.y) / s, (z.x + x.z) / s, (y.z - z.y) / s);
        }
        if (y.y > z.z)
        {
            float s = Mathf.Sqrt(1f + y.y - x.x - z.z) * 2f;
            return new Quaternion((y.x + x.y) / s, s / 4f, (z.y + y.z) / s, (z.x - x.z) / s);
        }
        else
        {
            float s = Mathf.Sqrt(1f + z.z - x.x - y.y) * 2f;
            return new Quaternion((z.x + x.z) / s, (z.y + y.z) / s, s / 4f, (x.y - y.x) / s);
        }
    }
}
