using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ErogeCompat
{
    /// <summary>
    /// 0.35 cockpits have a terrain warning lamp and cargo icons on the weapon display, and the game assumes both exist.
    /// The J-36's cockpit has neither, so invisible stand-ins are added when the cockpit is created.
    /// </summary>
    internal static class CockpitRepairs
    {
        [HarmonyPatch(typeof(CockpitWarningLights), "Awake")]
        [HarmonyPrefix]
        private static void AddTerrainLamp(CockpitWarningLights __instance, ref Renderer ___terrainWarningRenderer)
        {
            if (___terrainWarningRenderer) return;
            ___terrainWarningRenderer = Child(__instance.transform, "TerrainWarningStandIn").AddComponent<MeshRenderer>();
            ___terrainWarningRenderer.enabled = false;
        }

        [HarmonyPatch(typeof(WeaponStatus), "SetCurrentStation")]
        [HarmonyPrefix]
        private static void AddCargoIcons(Image ___weaponImage, ref Image ___cargoImage, ref Image ___cargoAirdroppableImage)
        {
            if (!___weaponImage) return;
            if (!___cargoImage) ___cargoImage = Icon(___weaponImage, "CargoStandIn");
            if (!___cargoAirdroppableImage) ___cargoAirdroppableImage = Icon(___weaponImage, "AirdropStandIn");
        }

        private static Image Icon(Image beside, string name)
        {
            // Kept tiny: the game turns these on only for cargo, which the J-36 cannot carry.
            Image icon = Child(beside.transform.parent, name).AddComponent<Image>();
            icon.rectTransform.sizeDelta = Vector2.zero;
            icon.enabled = false;
            return icon;
        }

        private static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent, worldPositionStays: false);
            return child;
        }
    }
}
