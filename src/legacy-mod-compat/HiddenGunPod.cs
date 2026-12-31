using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// Keeps the gun pod inside the XFA-33B Fenrir out of sight.
    ///
    /// The Fenrir's two built-in cannons are copies of the A-19 Brawler's 30 mm pod, which its mod hides. On leaving the
    /// cockpit view the mod switches every weapon on the aircraft back on, except those marked as never drawn. It gives its
    /// guns that mark as they are mounted, but looks for the pod in the first object on the mounting point. After a change of
    /// loadout that is still the old pod, which the game removes at the end of the frame, so the new one stays unmarked and
    /// later hangs below the hull. This marks the pod that was really mounted.
    /// </summary>
    [HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
    internal static class HiddenGunPod
    {
        internal const string Gun = "Fenrir_30mm_Rotary";

        // Before the Fenrir's own step, which remembers for its camouflage which weapons are drawn.
        [HarmonyPriority(Priority.First)]
        private static void Postfix(Loadout.Mount mount, GameObject __result)
        {
            if (__result == null || mount.WeaponMount == null || mount.WeaponMount.jsonKey != Gun) return;
            // Only the shapes: muzzle flash and smoke are renderers too.
            foreach (Renderer part in __result.GetComponentsInChildren<Renderer>(true))
                if (part is MeshRenderer || part is SkinnedMeshRenderer) part.forceRenderingOff = true;
        }
    }
}
