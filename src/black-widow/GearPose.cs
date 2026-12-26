using System;
using UnityEngine;

namespace BlackWidow;

/// <summary>
/// Where a piece of the landing gear is, from the model's own animation. All in the aircraft's axes, as movements of the piece
/// away from where it is with the gear down.
/// </summary>
internal static class GearPose
{
    internal readonly struct Place
    {
        internal readonly Vector3 At;
        internal readonly Quaternion Turn;

        internal Place(Vector3 at, Quaternion turn)
        {
            At = at;
            Turn = turn;
        }

        /// <summary>First the other movement, then this one.</summary>
        internal Place After(Place first) => new Place(At + Turn * first.At, Turn * first.Turn);

        internal static Place About(Vector3 middle, Quaternion turn) => new Place(middle - turn * middle, turn);
    }

    /// <summary>The line the nose wheel steers about, straight up through its strut.</summary>
    internal static readonly Vector3 Steering = new Vector3(0f, 0f, 6.03f);

    /// <param name="step">How far through the movement, from 0 to its last step.</param>
    internal static Place Along(float[] track, float step)
    {
        int last = track.Length / 7 - 1;
        step = Mathf.Clamp(step, 0f, last);
        int a = Math.Min((int)step, last - 1);
        float share = step - a;
        return new Place(Vector3.Lerp(At(track, a), At(track, a + 1), share), Quaternion.Slerp(Turn(track, a), Turn(track, a + 1), share));
    }

    /// <summary>Which step of the spring's movement brings the wheel this far up.</summary>
    internal static float StepOf(float[] rise, float up)
    {
        for (int i = 1; i < rise.Length; i++)
            if (up < rise[i]) return i - 1 + Mathf.Clamp01((up - rise[i - 1]) / Mathf.Max(rise[i] - rise[i - 1], 1e-5f));
        return rise.Length - 1;
    }

    /// <param name="down">0 folded, 1 down.</param>
    /// <param name="up">How far the ground pushes the wheel up, in metres.</param>
    /// <param name="spin">How far the wheel has turned, in degrees. Only for tyres.</param>
    /// <param name="steer">How far the wheel is steered, in degrees. Only for the pieces that steer.</param>
    internal static Place Of(Model.Movement movement, Model.Wheel wheel, float down, float up, float spin, float steer)
    {
        if (down < 1f) return Along(movement.Fold, down * (movement.Fold.Length / 7 - 1));
        var place = new Place(Vector3.zero, Quaternion.identity);
        if (spin != 0f) place = Place.About(new Vector3(wheel.Middle[0], wheel.Middle[1], wheel.Middle[2]), Quaternion.Euler(spin, 0f, 0f));
        if (up > 0f) place = Along(movement.Press, StepOf(wheel.Rise, up)).After(place);
        if (steer != 0f) place = Place.About(Steering, Quaternion.Euler(0f, steer, 0f)).After(place);
        return place;
    }

    private static Vector3 At(float[] track, int step) => new Vector3(track[7 * step], track[7 * step + 1], track[7 * step + 2]);

    private static Quaternion Turn(float[] track, int step) => new Quaternion(track[7 * step + 3], track[7 * step + 4], track[7 * step + 5], track[7 * step + 6]);
}
