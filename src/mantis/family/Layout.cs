using System;
using System.Numerics;

namespace Mantis.Family;

/// <summary>
/// The measures of the three variants, in metres from the Mantis's origin, x to the right and z ahead. Nothing here needs the game, so
/// check/rules can draw the variants with the same numbers.
/// </summary>
internal static class Layout
{
    /// <summary>Everything at the wings' width and further back than this is the tail, which keeps its shape.</summary>
    internal const float Tail = -4.2f;

    /// <summary>Longer or shorter wings: beyond <paramref name="From"/> on both sides, x grows by this factor.</summary>
    internal readonly struct Span
    {
        internal readonly float From, Factor;

        internal Span(float from, float factor)
        {
            From = from;
            Factor = factor;
        }

        internal float X(float x) => MathF.Abs(x) <= From ? x : MathF.Sign(x) * (From + (MathF.Abs(x) - From) * Factor);

        /// <summary>A scaled frame has to stand here to do the same to all that is in it.</summary>
        internal float Frame(float side) => side * From * (1f - Factor);

        internal bool Changes(Vector3 at) => MathF.Abs(at.X) > From && at.Z > Tail;

        internal Sheet Apply(Sheet sheet)
        {
            Span its = this;
            return sheet.Moved(at => its.Changes(at) ? new Vector3(its.X(at.X), at.Y, at.Z) : at, at => its.Changes(at) ? its.Factor : 1f);
        }
    }

    /// <summary>The high-altitude version: 23 m become 35.</summary>
    internal static readonly Span LongWings = new Span(1.6f, 1.6f);

    /// <summary>The air-launched version's wings, before the whole drone is made smaller.</summary>
    internal static readonly Span ShortWings = new Span(1.4f, 0.72f);

    /// <summary>The air-launched version's size, and where its middle lies in the Q-4D that it is built on.</summary>
    internal const float Small = 0.64f;
    internal static readonly Vector3 SmallAt = new Vector3(0f, -0.1f, 0.62f);

    /// <summary>How far its camera ball moves up into the hull, before the whole is made smaller. Otherwise it would hang below a bay's doors.</summary>
    internal const float BallUp = 0.5f;

    /// <summary>A wing's hinge on the right side, and how it lies folded. The left side mirrors it.</summary>
    internal readonly struct Hinge
    {
        internal readonly Vector3 At;
        private readonly Quaternion folded;

        internal Hinge(Vector3 at, Quaternion turn)
        {
            At = at;
            folded = turn;
        }

        internal Vector3 On(float side) => new Vector3(At.X * side, At.Y, At.Z);

        internal Quaternion Folded(float side) => side > 0f ? folded : new Quaternion(folded.X, -folded.Y, -folded.Z, folded.W);
    }

    /// <summary>The carrier version folds its wings up between flap and aileron, leaning in a little. It is 13 m wide then.</summary>
    internal static readonly Hinge Carrier = new Hinge(new Vector3(6.22f, 0.1f, -1.3f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 97f * MathF.PI / 180f));

    /// <summary>
    /// The air-launched version lays its wings back along the hull, on edge with the front edge down: the wing's length points back, its
    /// depth down and its thickness to the side. They lean down to the back as much as the wing is swept.
    /// </summary>
    internal static readonly Hinge Carried = new Hinge(new Vector3(2.1f, 0.04f, -0.36f),
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, -13f * MathF.PI / 180f) * Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1f, 1f, -1f)), 120f * MathF.PI / 180f));

    /// <summary>The ship radar's dome between the nose wheel's doors and the main ones.</summary>
    internal static Sheet SeaDome => Sheet.Dome(new Vector3(0f, -0.5f, 1.22f), 0.62f, -0.44f, 0.62f, 0.62f);

    internal static readonly Vector3 SeaDomeEye = new Vector3(0f, -0.8f, 1.22f);

    /// <summary>The air radar's long dome under the tail half, and the satellite aerial's hump on top of the nose.</summary>
    internal static Sheet HighDome => Sheet.Dome(new Vector3(0f, -0.3f, -2.75f), 0.62f, -0.66f, 1.05f, 1.55f);
    internal static Sheet HighHump => Sheet.Dome(new Vector3(0f, 0.62f, 3.55f), 0.62f, 0.56f, 1.2f, 1.75f);
    internal static readonly Vector3 HighDomeEye = new Vector3(0f, -0.8f, -2.5f);

    /// <summary>The flashing light behind the cockpit moves up onto the hump.</summary>
    internal const float BeaconUp = 0.25f;
}
