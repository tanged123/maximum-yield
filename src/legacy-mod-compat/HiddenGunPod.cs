using System;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// Keeps the gun pod inside the XFA-33B Fenrir out of sight.
    ///
    /// The Fenrir's two built-in cannons are copies of the A-19 Brawler's 30 mm pod. Its mod only switches the pod's drawing
    /// off, and switches the weapons of an aircraft back on when the view changes, so the pod could still hang below the
    /// hull. Marking the mounted pod as never drawn (1.6.3) didn't hold in every case either. So the pod loses its shapes:
    /// whatever switches it on, there is nothing to draw. This happens to the mod's own copy, before the game mounts it, so
    /// every pod made from it is empty and the Brawler keeps its own. Muzzle flash, smoke, sound and shots stay.
    /// </summary>
    [HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
    internal static class HiddenGunPod
    {
        internal const string Gun = "Fenrir_30mm_Rotary";

        private static GameObject emptied;
        private static Mesh nothing;

        private static void Prefix(Loadout.Mount mount)
        {
            WeaponMount gun = mount.WeaponMount;
            if (gun == null || gun.jsonKey != Gun || gun.prefab == null || gun.prefab == emptied) return;
            emptied = gun.prefab;
            try
            {
                Plugin.Log?.LogInfo($"The Fenrir's gun pod: {Empty(gun.prefab)} shapes taken out");
            }
            catch (Exception ex) // the gun has to be mounted all the same
            {
                Plugin.Log?.LogError($"A gun pod may hang below the Fenrir: {ex}");
            }
        }

        /// <summary>An empty shape in place of each one: other mods read a weapon's shapes and may not expect none.</summary>
        private static int Empty(GameObject pod)
        {
            if (nothing == null) nothing = new Mesh { name = "Fenrir_NoPod", hideFlags = HideFlags.HideAndDontSave };
            int shapes = 0;
            foreach (MeshFilter shape in pod.GetComponentsInChildren<MeshFilter>(true))
            {
                shape.sharedMesh = nothing;
                shapes++;
            }
            foreach (SkinnedMeshRenderer shape in pod.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                shape.sharedMesh = nothing;
                shapes++;
            }
            return shapes;
        }
    }
}
