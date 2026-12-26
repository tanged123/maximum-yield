using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Counts which objects touch each other in the physics steps of a frame. An aircraft of many parts on a ship's deck
    /// can make a step take long, and Unity's own time for the step doesn't say which object it was. Unity only reports
    /// objects that have a script or a collider asking for contacts, so the real number can be higher.
    /// </summary>
    internal static class Contacts
    {
        private static readonly Dictionary<(int, int), int> ThisFrame = new Dictionary<(int, int), int>();

        public static void Install() => Physics.ContactEvent += Count;

        public static void Remove() => Physics.ContactEvent -= Count;

        public static void EndFrame() => ThisFrame.Clear();

        private static void Count(PhysicsScene scene, NativeArray<ContactPairHeader>.ReadOnly headers)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                ContactPairHeader header = headers[i];
                (int, int) bodies = (header.bodyInstanceID, header.otherBodyInstanceID);
                ThisFrame.TryGetValue(bodies, out int before);
                ThisFrame[bodies] = before + header.pairCount;
            }
        }

        /// <summary>The objects with the most touching parts, such as "KR67B and FleetCarrier1 40".</summary>
        public static string Most(int count)
        {
            var pairs = ThisFrame.GroupBy(p => (Name(p.Key.Item1), Name(p.Key.Item2))).Select(g => (g.Key, Sum: g.Sum(p => p.Value)))
                .OrderByDescending(p => p.Sum).Take(count).Select(p => $"{p.Key.Item1} and {p.Key.Item2} {p.Sum}");
            return $"{ThisFrame.Values.Sum()} contacts ({string.Join(", ", pairs)})";
        }

        private static string Name(int body)
        {
            var found = Resources.InstanceIDToObject(body) as Component;
            return found == null ? "the ground" : found.transform.root.name.Replace("(Clone)", "").Trim();
        }
    }
}
