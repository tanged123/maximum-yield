using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Answers most questions whether a turret's firing cones allow a direction with one multiplication per cone. The game
    /// measures an angle and turns two vectors each time. Where the two could round differently the answer is left to the game.
    /// </summary>
    internal struct ConeTest
    {
        public enum Answer { No, Yes, AskTheGame }

        // The game's angles are good to about a hundredth of a degree, which is at most 0.0002 in the cosine.
        private const float Margin = 0.0005f;

        // A direction the cones don't allow comes back as a vector only a few metres long, which the game takes for the
        // same as the target's only if the target is as near as that.
        private const float Near = 50f;

        public Vector3 Forward;
        public float Cosine;
        public bool Exclusion;

        public ConeTest(Vector3 forward, float angle, bool exclusion)
        {
            Forward = forward;
            // No angle is above 180 degrees or below 0.
            Cosine = angle >= 180f ? -2f : angle < 0f ? 2f : Mathf.Cos(angle * Mathf.Deg2Rad);
            Exclusion = exclusion;
        }

        /// <summary>The same answer as <c>FiringConeChecker.VectorWithinFiringCones</c>.</summary>
        public static Answer Within(ConeTest[] cones, int count, Vector3 to)
        {
            float length = to.magnitude;
            if (!(length > Near)) return Answer.AskTheGame;
            for (int i = 0; i < count; i++)
            {
                float past = Vector3.Dot(to, cones[i].Forward) / length - cones[i].Cosine;
                if (!(past > Margin || past < -Margin)) return Answer.AskTheGame;
                if (past > 0f != cones[i].Exclusion) continue;
                // Outside a cone it must be in. Inside one it must stay out of, the game turns it, and a later cone could turn it back.
                return cones[i].Exclusion ? Answer.AskTheGame : Answer.No;
            }
            return Answer.Yes;
        }
    }
}
