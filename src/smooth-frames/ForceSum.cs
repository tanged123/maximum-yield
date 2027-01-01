using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Adds up forces that push one body at different points. A force at a point is the same force at the centre of mass and a
    /// torque, which is also how Unity takes it, so one push with the sums moves the body as all the single ones would.
    /// </summary>
    internal struct ForceSum
    {
        private readonly Vector3 centre;
        public Vector3 Force, Torque;

        public ForceSum(Vector3 centreOfMass)
        {
            centre = centreOfMass;
            Force = Torque = Vector3.zero;
        }

        public void Add(Vector3 force, Vector3 at)
        {
            Force += force;
            Torque += Vector3.Cross(at - centre, force);
        }

        /// <summary>Unity refuses a force that isn't a number. One such part must not spoil the sum of the others.</summary>
        public static bool CanAdd(Vector3 force) => !float.IsNaN(force.x + force.y + force.z) && !float.IsInfinity(force.x + force.y + force.z);
    }
}
