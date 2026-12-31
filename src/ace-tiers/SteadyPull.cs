using System;

namespace AceTiers
{
    /// <summary>
    /// How hard a manoeuvre may work the stick of a fast jet. NO Aces High moves the control surfaces itself, and from about
    /// 1,030 km/h on it stops easing off with speed. A jet with strong controls then answers more than it was asked for, is steered
    /// back too hard, and swings until its wings break. Plain numbers only, so check/rules can fly a model with it.
    /// </summary>
    internal static class SteadyPull
    {
        internal const float Degrees = 57.29578f, Gravity = 9.81f;
        /// <summary>Metres per second. Below the first the mod steers as it always did, above the second only this does.</summary>
        internal const float From = 200f, Full = 240f;
        /// <summary>The speed from which NO Aces High eases off. The strength of a control surface grows with the square of the speed.</summary>
        private const float Eases = 170f;
        /// <summary>Stick per radian a second of error, and how many times a second the lasting part of an error is added.</summary>
        private const float Strength = 1.6f, TrimRate = 4f;

        internal static float Takeover(float speed) => Clamp((speed - From) / (Full - From), 0f, 1f);

        /// <summary>
        /// One step of steering the surfaces directly. The trim holds what the pull needs all the time, so the stick can be gentle
        /// without the pull getting weaker.
        /// </summary>
        /// <param name="error">Rate asked for minus rate flown, in radians a second.</param>
        internal static float Step(ref float trim, float error, float speed, float seconds)
        {
            float strength = Strength * Math.Min(1f, Eases / speed * (Eases / speed));
            float stick = trim + strength * error;
            if (Math.Abs(stick) < 1f || stick * error < 0f) trim = Clamp(trim + TrimRate * strength * error * seconds, -1f, 1f);
            return Clamp(stick, -1f, 1f);
        }

        internal static float Clamp(float value, float least, float most) => value < least ? least : value > most ? most : value;
    }

    /// <summary>
    /// What full stick means to the flight computer of a Macmillan jet, in its own numbers. Rates in degrees a second, nose down and
    /// roll left positive as in the game.
    /// </summary>
    internal sealed class ComputerLimits
    {
        /// <summary>Turns g into degrees a second at one metre a second.</summary>
        private const float PerG = SteadyPull.Gravity * SteadyPull.Degrees;

        private readonly float pull, push, pitch, roll, yaw;

        internal ComputerLimits(float pull, float push, float pitch, float roll, float yaw)
        {
            if (!(pull > 0f && push > 0f && pitch > 0f && roll > 0f && yaw > 0f)) throw new ArgumentException("limits that aren't above 0");
            (this.pull, this.push, this.pitch, this.roll, this.yaw) = (pull, push, pitch, roll, yaw);
        }

        /// <summary>The stick that makes the computer fly this rate.</summary>
        internal float PitchStick(float rate, float speed) =>
            Share(rate, Math.Min(pitch, (rate <= 0f ? pull : push) * PerG / Math.Max(65f, speed)));

        internal float RollStick(float rate, float speed, float density) => -Share(rate, roll * SteadyPull.Clamp(Felt(speed, density) / 202f, 0.38f, 1.07f));

        internal float YawStick(float rate, float speed, float density) => Share(rate, yaw * SteadyPull.Clamp(Felt(speed, density) / 185f, 0.45f, 1.06f));

        private static float Felt(float speed, float density) => speed * (float)Math.Sqrt(Math.Max(0f, density));
        private static float Share(float rate, float most) => SteadyPull.Clamp(rate / most, -1f, 1f);
    }
}
