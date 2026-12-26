using System;
using System.Collections.Generic;
using System.Numerics;

namespace CourierFixes;

/// <summary>A place, a turn and a stretch: where the part's origin is, and where its own x, y and z axes point.</summary>
internal struct Frame
{
    internal Vector3 O, X, Y, Z;

    internal static readonly Frame Identity = new Frame { X = Vector3.UnitX, Y = Vector3.UnitY, Z = Vector3.UnitZ };

    internal static Frame At(float x, float y, float z) => Identity.Move(x, y, z);

    internal Vector3 Point(Vector3 p) => O + Direction(p);

    internal Vector3 Direction(Vector3 d) => X * d.X + Y * d.Y + Z * d.Z;

    internal Frame Move(float x, float y, float z)
    {
        Frame f = this;
        f.O = Point(new Vector3(x, y, z));
        return f;
    }

    internal Frame Stretch(float x, float y, float z) => new Frame { O = O, X = X * x, Y = Y * y, Z = Z * z };

    internal Frame TurnX(float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new Frame { O = O, X = X, Y = Y * c + Z * s, Z = Z * c - Y * s };
    }

    internal Frame TurnY(float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new Frame { O = O, X = X * c - Z * s, Y = Y, Z = Z * c + X * s };
    }

    internal Frame TurnZ(float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new Frame { O = O, X = X * c + Y * s, Y = Y * c - X * s, Z = Z };
    }

    /// <summary>This frame seen from outer, in which it stands.</summary>
    internal Frame Within(in Frame outer) =>
        new Frame { O = outer.Point(O), X = outer.Direction(X), Y = outer.Direction(Y), Z = outer.Direction(Z) };
}

/// <summary>
/// Where every part of the new landing gear stands at a moment of the retraction: 0 down, 1 up. The same sums as in
/// model/pose.py, which the renders were made with; check/gear compares the two. Axes are the modelling program's:
/// x right, y forward, z up.
/// </summary>
internal sealed class GearPose
{
    private const float Degrees = MathF.PI / 180f;
    private readonly IReadOnlyDictionary<string, float> size;

    internal GearPose(IReadOnlyDictionary<string, float> layout) => size = layout;

    internal static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Window(float p, float from, float to) => Smooth((p - from) / (to - from));

    private static Frame Aim(Vector3 a, Vector3 b, Vector3 side)
    {
        Vector3 z = Vector3.Normalize(b - a), y = Vector3.Normalize(Vector3.Cross(z, side));
        return new Frame { O = a, X = Vector3.Cross(y, z), Y = y, Z = z };
    }

    private static Frame Reach(Vector3 a, Vector3 b, Vector3 side) => Aim(a, b, side).Stretch(1f, 1f, Vector3.Distance(a, b));

    /// <summary>The knee of two links from a and b, bent towards outward.</summary>
    private static Vector3 Knee(Vector3 a, Vector3 b, float upper, float lower, Vector3 outward)
    {
        Vector3 u = Vector3.Normalize(b - a);
        float n = Math.Min(Vector3.Distance(a, b), (upper + lower) * .999f);
        float along = (upper * upper - lower * lower + n * n) / (2f * n);
        float height = MathF.Sqrt(Math.Max(0f, upper * upper - along * along));
        return a + u * along + Vector3.Normalize(outward - u * Vector3.Dot(outward, u)) * height;
    }

    /// <summary>One bogie around its own ground point: truck, foot, cylinder, jacks, six wheels front pair last, two links,
    /// trimmer. The presses are how far the front, middle and rear axles are pushed up.</summary>
    internal void Bogie(float p, float front, float middle, float rear, List<Frame> parts)
    {
        parts.Clear();
        float rise = Window(p, .10f, .80f);
        float press = Math.Min((front + middle + rear) / 3f, .45f) * (1f - rise);
        float pitch = MathF.Atan2(front - rear, 4.2f) * (1f - rise);
        float axle = size["wheelRadius"] + (size["axleStowed"] - size["wheelRadius"]) * rise + press;
        float low = size["cylinderDown"] + (size["cylinderStowed"] - size["cylinderDown"]) * rise;
        Frame pivot = Frame.At(0f, 0f, axle), tilt = pivot.TurnX(pitch);
        parts.Add(tilt);
        parts.Add(pivot);
        parts.Add(Frame.At(0f, 0f, low));
        parts.Add(Frame.Identity);
        for (int i = -1; i <= 1; i++)
        {
            parts.Add(tilt.Move(size["wheelOffset"], i * size["axlePitch"], 0f));
            parts.Add(tilt.Move(-size["wheelOffset"], i * size["axlePitch"], 0f).TurnZ(MathF.PI));
        }
        Vector3 top = new Vector3(0f, size["linkY"], low + size["linkTop"]), foot = new Vector3(0f, size["linkY"], axle + size["linkFoot"]);
        Vector3 knee = Knee(top, foot, size["linkUpper"], size["linkLower"], -Vector3.UnitY);
        parts.Add(Aim(top, knee, Vector3.UnitX));
        parts.Add(Aim(foot, knee, Vector3.UnitX).Stretch(.8f, 1f, 1f));
        Vector3 a = new Vector3(0f, size["trimY"], low + size["trimZ"]), b = tilt.Point(new Vector3(0f, size["trimBeamY"], size["trimBeamZ"]));
        parts.Add(Aim(a, b, Vector3.UnitX));
        parts.Add(Aim(b, a, Vector3.UnitX));
    }

    internal static readonly string[] BogieParts =
        { "Truck", "Foot", "Cylinder", "Jacks", "Wheel", "Wheel", "Wheel", "Wheel", "Wheel", "Wheel", "Link", "Link", "TrimBody", "TrimRod" };

    /// <summary>The outer or inner pair of leaves of one starboard bay and their two actuators, around the bay's middle.</summary>
    internal void Doors(float p, bool outer, List<Frame> parts)
    {
        parts.Clear();
        float open = 1f - Window(p, .80f, 1f), way = outer ? -1f : 1f;
        Frame hinge = Frame.At(size[outer ? "doorOuter" : "doorInner"], 0f, size["doorZ"] + .025f);
        Frame upper = (outer ? hinge.TurnZ(MathF.PI) : hinge).TurnY((90f + (outer ? size["doorOpen"] : 8f)) * open * Degrees);
        parts.Add(upper);
        parts.Add(upper.Move(size["doorUpper"] - .035f * open, 0f, .15f * MathF.Sqrt(open)).TurnY(-178f * Degrees * open));
        Vector3 a = upper.Point(new Vector3(size["doorUpper"] * .45f, 0f, .06f)), b = hinge.O + new Vector3(way * (outer ? .30f : .12f), 0f, .62f);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector3 o = Vector3.UnitY * (1.2f * i);
            parts.Add(Reach(b + o, Vector3.Lerp(b, a, .5f) + o, Vector3.UnitY));
            parts.Add(Reach(Vector3.Lerp(b, a, .3f) + o, a + o, Vector3.UnitY));
        }
    }

    internal static readonly string[] DoorParts = { "DoorUpper", "DoorLower", "RamBody", "RamRod", "RamBody", "RamRod" };

    /// <summary>The nose gear and its four doors, in the aircraft's frame.</summary>
    internal void Nose(float p, float press, float steerDegrees, List<Frame> parts)
    {
        parts.Clear();
        Vector3 axle = new Vector3(0f, size["noseAxleY"], size["noseRadius"]), pivot = new Vector3(0f, size["nosePivotY"], size["nosePivotZ"]);
        float length = Vector3.Distance(axle, pivot), swing = Window(p, .14f, .80f);
        float rake = MathF.Atan2(pivot.Y - axle.Y, pivot.Z - axle.Z), full = 92f * Degrees + rake;
        float slide = Math.Min(press, .5f) * (1f - swing);
        Frame strut = Frame.At(pivot.X, pivot.Y, pivot.Z).TurnX(-rake + full * swing);
        Frame fork = strut.Move(0f, 0f, slide - length).TurnZ(-steerDegrees * (1f - swing) * Degrees);
        parts.Add(strut);
        parts.Add(fork);
        foreach (string offset in new[] { "noseInner", "noseOuter" })
        {
            parts.Add(fork.Move(size[offset], 0f, 0f));
            parts.Add(fork.Move(-size[offset], 0f, 0f).TurnZ(MathF.PI));
        }
        Vector3 top = strut.Point(new Vector3(0f, -.24f, 1.22f - length)), foot = strut.Point(new Vector3(0f, -.24f, slide + .57f - length));
        Vector3 knee = Knee(top, foot, size["noseLink"], size["noseLink"], -strut.Y);
        parts.Add(Aim(top, knee, strut.X));
        parts.Add(Aim(foot, knee, strut.X).Stretch(.8f, 1f, 1f));
        for (int s = 1; s >= -1; s -= 2)
        {
            Vector3 a = new Vector3(s * .42f, pivot.Y - 1.6f, 4.35f), b = strut.Point(new Vector3(s * .20f, 0f, -1.15f));
            parts.Add(Reach(a, Vector3.Lerp(a, b, .55f), Vector3.UnitX));
            parts.Add(Reach(Vector3.Lerp(a, b, .3f), b, Vector3.UnitX));
        }
        float back = 1f - Window(p, .82f, 1f), front = Window(p, 0f, .14f) * back;
        for (int door = 0; door < 2; door++)
            for (int s = 1; s >= -1; s -= 2)
                parts.Add(Frame.At(s * size["noseDoorX"], 0f, size["noseDoorZ"]).TurnY(-s * size["noseDoorOpen"] * Degrees * (door == 0 ? back : front)).Stretch(s, 1f, 1f));
    }

    internal static readonly string[] NoseParts =
    {
        "NoseStrut", "NoseFork", "NoseWheel", "NoseWheel", "NoseWheel", "NoseWheel", "NoseLink", "NoseLink", "RamBody", "RamRod", "RamBody", "RamRod",
        "NoseDoorBack", "NoseDoorBack", "NoseDoorFront", "NoseDoorFront",
    };
}
