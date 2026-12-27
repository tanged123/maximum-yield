using UnityEngine;

namespace SmoothFrames
{
    /// <summary>What the game knows about one rotor at the start of a physics step, in the units it uses itself.</summary>
    internal struct RotorStep
    {
        public Quaternion Hub; // before the first part of the step
        public Vector3 Shaft; // from the hub
        public Vector3 HubPosition, CentreOfMass, Velocity, Spin, Air, SwashForward, SwashRight;
        public float AngularSpeed, Direction, Pitch, Roll, Collective, Density, DeltaTime;
        public float Lift, StallAngle, DragBase, DragExponent;
        public int Parts, Samples;
    }

    /// <summary>One blade. Positions and directions are as seen from the turning hub, where they don't change during a step.</summary>
    internal struct RotorBlade
    {
        public Vector3 Hinge, HingeRight, HingeForward; // the hinge
        public Vector3 Root, ParentRight, ParentUp, ParentForward; // where the blade begins, and what its angles are relative to
        public Vector3 Angles; // degrees, as the game stores them: x flaps, z pitches
        public float FlapAngle, FlapSpeed;
        public float Length, FullLength, FullMass, Inertia, SpringUp, SpringDown, Damping, CyclicTravel, CollectiveTravel, HubRadius, Washout, Stiffness, TipDistance;
    }

    /// <summary>
    /// The game's blade model (RotorShaft.RotorPhysics, SwashRotor.SetPitch and SampleForces), worked out with plain
    /// numbers. The game sets the angles of three objects per blade for every sample, up to 48 times a step, and asks
    /// Unity where that put them. Seen from the hub nothing but the blade moves, so here the air is turned instead.
    /// </summary>
    internal static class RotorMath
    {
        private const int MostSamples = 16;
        private static readonly float[] Reach = new float[MostSamples], TwistSin = new float[MostSamples], TwistCos = new float[MostSamples];

        public static bool Fits(int samples) => samples > 0 && samples <= MostSamples;

        /// <summary>Moves the blades on by one step. Returns the sum of the parts' forces, which the caller divides like the game does.</summary>
        public static void Run(in RotorStep step, RotorBlade[] blades, int count, out Vector3 force, out Vector3 torque, out float angles)
        {
            Quaternion toHub = Quaternion.Inverse(step.Hub);
            Vector3 air = toHub * (step.Velocity - step.Air), spin = toHub * step.Spin, up = toHub * Vector3.up;
            Vector3 centre = toHub * (step.CentreOfMass - step.HubPosition), shaft = toHub * step.Shaft;
            Vector3 swashForward = toHub * step.SwashForward, swashRight = toHub * step.SwashRight;
            float turn = step.AngularSpeed * step.Direction * step.DeltaTime;

            force = torque = Vector3.zero;
            angles = 0f;
            for (int part = 1; part <= step.Parts; part++)
            {
                float sin = Mathf.Sin(turn * part), cos = Mathf.Cos(turn * part);
                Vector3 partForce = Vector3.zero, partTorque = Vector3.zero;
                var seen = new Seen
                {
                    Air = Back(air, sin, cos), Spin = Back(spin, sin, cos), Up = Back(up, sin, cos), Centre = Back(centre, sin, cos),
                    Shaft = Back(shaft, sin, cos), SwashForward = Back(swashForward, sin, cos), SwashRight = Back(swashRight, sin, cos),
                };
                for (int i = 0; i < count; i++) angles += Sample(step, seen, ref blades[i], ref partForce, ref partTorque);
                force += Back(partForce, -sin, cos);
                torque += Back(partTorque, -sin, cos);
            }
            force = step.Hub * force;
            torque = step.Hub * torque;
        }

        /// <summary>
        /// How far the game's own torque can be off in a step. It takes the arms of the forces from positions relative to the
        /// origin, which are only as fine as a float: 4 mm at 50 km. The blades pull outwards with tons, so that is a lot of torque.
        /// </summary>
        public static float Rounding(in RotorStep step, RotorBlade[] blades, int count)
        {
            float pull = 0f;
            for (int i = 0; i < count; i++)
                pull += blades[i].FullMass * step.AngularSpeed * step.AngularSpeed * (blades[i].Length + blades[i].HubRadius);
            return pull * step.Parts * step.HubPosition.magnitude * 1.2e-7f; // the distance between two floats
        }

        /// <summary>The surroundings as seen from the hub in one part of the step.</summary>
        private struct Seen
        {
            public Vector3 Air, Spin, Up, Centre, Shaft, SwashForward, SwashRight;
        }

        /// <summary>Turns a direction back by the hub's turn around its own upward axis.</summary>
        private static Vector3 Back(Vector3 v, float sin, float cos) => new Vector3(v.x * cos - v.z * sin, v.y, v.x * sin + v.z * cos);

        // Written out number by number: this runs tens of thousands of times a second, and the game's Mono doesn't inline vector operators.
        private static float Sample(in RotorStep step, in Seen seen, ref RotorBlade b, ref Vector3 force, ref Vector3 torque)
        {
            float d = step.Direction;
            b.Angles.z = (Vector3.Dot(b.HingeForward, seen.SwashForward) * step.Pitch * -b.CyclicTravel
                - Vector3.Dot(b.HingeForward, seen.SwashRight) * step.Roll * b.CyclicTravel + step.Collective * b.CollectiveTravel) * d;

            // The blade's own axes: Unity turns by z, then x, then y.
            float sx = Mathf.Sin(b.Angles.x * Mathf.Deg2Rad), cx = Mathf.Cos(b.Angles.x * Mathf.Deg2Rad);
            float sy = Mathf.Sin(b.Angles.y * Mathf.Deg2Rad), cy = Mathf.Cos(b.Angles.y * Mathf.Deg2Rad);
            float sz = Mathf.Sin(b.Angles.z * Mathf.Deg2Rad), cz = Mathf.Cos(b.Angles.z * Mathf.Deg2Rad);
            Vector3 right = Turned(b, cz * cy + sz * sx * sy, sz * cx, -cz * sy + sz * sx * cy);
            Vector3 above = Turned(b, -sz * cy + cz * sx * sy, cz * cx, sz * sy + cz * sx * cy);
            Vector3 along = Turned(b, cx * sy, -sx, cx * cy);
            Vector3 flapUp = Vector3.Cross(along, b.HingeRight);

            int samples = step.Samples;
            float share = b.Length / (b.FullLength * samples);
            for (int i = 0; i < samples; i++)
            {
                Reach[i] = b.Length * (i + 1) * share;
                float twist = -b.Washout * (1f - Reach[i] / b.FullLength) * Mathf.Deg2Rad;
                TwistSin[i] = Mathf.Sin(twist);
                TwistCos[i] = Mathf.Cos(twist);
            }

            float flapCos = Mathf.Cos(Mathf.Abs(b.FlapAngle)), weight = b.FullMass * share * -9.81f, angle = 0f, moment = 0f;
            float fx = 0f, fy = 0f, fz = 0f, tx = 0f, ty = 0f, tz = 0f;
            for (int i = 0; i < samples; i++)
            {
                float reach = Reach[i];
                float px = b.Hinge.x + along.x * reach, py = b.Hinge.y + along.y * reach, pz = b.Hinge.z + along.z * reach;
                float cxr = px - seen.Centre.x, cyr = py - seen.Centre.y, czr = pz - seen.Centre.z;
                float speed = step.AngularSpeed * (reach + b.HubRadius) * flapCos, flap = reach * b.FlapSpeed;

                // The air that meets the blade here.
                float vx = speed * d * b.HingeRight.x + seen.Air.x + (seen.Spin.y * czr - seen.Spin.z * cyr) + flap * flapUp.x;
                float vy = speed * d * b.HingeRight.y + seen.Air.y + (seen.Spin.z * cxr - seen.Spin.x * czr) + flap * flapUp.y;
                float vz = speed * d * b.HingeRight.z + seen.Air.z + (seen.Spin.x * cyr - seen.Spin.y * cxr) + flap * flapUp.z;
                float square = vx * vx + vy * vy + vz * vz;

                // Its angle to the blade, which is twisted along its length.
                float across = (vx * right.x + vy * right.y + vz * right.z) * d, through = vx * above.x + vy * above.y + vz * above.z;
                angle = Mathf.Atan2(across * TwistSin[i] + through * TwistCos[i], across * TwistCos[i] - through * TwistSin[i]) * Mathf.Rad2Deg;
                float lift = angle * step.Lift, beyond = Mathf.Abs(angle) - step.StallAngle;
                if (beyond > 0f)
                    lift = Mathf.SmoothStep(lift, Mathf.Sin(2f * angle * Mathf.Deg2Rad) * (step.Lift * step.StallAngle), beyond * 0.1f);
                float drag = step.DragBase - Mathf.Cos(2f * angle * Mathf.Deg2Rad) * step.DragExponent + step.DragExponent;

                // Lift is square to the air and to the blade.
                float nx = (vy * along.z - vz * along.y) * d, ny = (vz * along.x - vx * along.z) * d, nz = (vx * along.y - vy * along.x) * d;
                float size = Mathf.Sqrt(nx * nx + ny * ny + nz * nz), flow = Mathf.Sqrt(square);
                float l = size > 1e-5f ? lift * square / size : 0f, w = flow > 1e-5f ? -drag * square / flow : 0f;
                float pull = b.FullMass * share * (speed * speed) / (reach + b.HubRadius);
                float x = l * nx + w * vx + weight * seen.Up.x + pull * b.HingeForward.x;
                float y = l * ny + w * vy + weight * seen.Up.y + pull * b.HingeForward.y;
                float z = l * nz + w * vz + weight * seen.Up.z + pull * b.HingeForward.z;

                moment += (x * flapUp.x + y * flapUp.y + z * flapUp.z) * reach;
                fx += x; fy += y; fz += z;
                float ax = seen.Shaft.x - px, ay = seen.Shaft.y - py, az = seen.Shaft.z - pz;
                tx += y * az - z * ay; ty += z * ax - x * az; tz += x * ay - y * ax;
            }

            // The blade flaps: a spring and a damper against the forces above.
            moment /= b.Stiffness;
            float spring = b.FlapAngle < 0f ? b.SpringDown : b.SpringUp;
            if (Mathf.Abs(b.FlapAngle) > 0.5f) spring *= 5f;
            moment += spring * -b.FlapAngle - b.FlapSpeed * b.Damping;
            b.FlapSpeed += step.DeltaTime * moment / b.Inertia;
            b.FlapAngle += step.DeltaTime * b.FlapSpeed;
            Vector3 held = moment / (b.Length * 0.7f) * flapUp, tip = b.Root + along * b.TipDistance;
            force += new Vector3(fx, fy, fz) * step.Density - held;
            torque += new Vector3(tx, ty, tz) - Vector3.Cross(held, (seen.Shaft - tip) * 0.7f);
            b.Angles.x = -b.FlapAngle * Mathf.Rad2Deg;
            return angle;
        }

        private static Vector3 Turned(in RotorBlade b, float x, float y, float z) => new Vector3(
            b.ParentRight.x * x + b.ParentUp.x * y + b.ParentForward.x * z,
            b.ParentRight.y * x + b.ParentUp.y * y + b.ParentForward.y * z,
            b.ParentRight.z * x + b.ParentUp.z * y + b.ParentForward.z * z);
    }
}
