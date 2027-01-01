using System;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// Makes the vapour over the JF-17's wings in hard turns one soft cloud. The mod draws two domed sheets above each wing, which look
    /// like stacked plates from the side. They are hidden, and <see cref="WingCloud"/> fills the same space with many faint puffs.
    /// </summary>
    internal static class WingVapour
    {
        internal const string Thunder = "com.jf17.compat035";

        private const string Effects = "JF17Compat035.JF17AceCombatAirflowFX";

        private static AccessTools.FieldRef<object, Transform> root;
        private static AccessTools.FieldRef<object, Material> material;
        private static AccessTools.FieldRef<object, MeshRenderer[]> left, right;

        internal static void Install(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(Thunder, out PluginInfo mod)) return;
            Hook(harmony, mod.Instance.GetType().Assembly.GetType(Effects, true));
        }

        /// <summary>Looks everything up first, so that a changed version of the mod is left alone as a whole.</summary>
        internal static void Hook(Harmony harmony, Type effects)
        {
            root = Field<Transform>(effects, "_fxRoot");
            material = Field<Material>(effects, "_overWingMat");
            left = Field<MeshRenderer[]>(effects, "_overWingRendsL");
            right = Field<MeshRenderer[]>(effects, "_overWingRendsR");
            var build = AccessTools.DeclaredMethod(effects, "BuildEffects") ?? throw new MissingMethodException(Effects, "BuildEffects");
            harmony.Patch(build, postfix: new HarmonyMethod(typeof(WingVapour), nameof(AfterBuild)));
        }

        private static AccessTools.FieldRef<object, T> Field<T>(Type type, string name)
        {
            var field = AccessTools.DeclaredField(type, name);
            if (field == null || field.FieldType != typeof(T)) throw new MissingFieldException(type.FullName, name);
            return AccessTools.FieldRefAccess<object, T>(field);
        }

        private static void AfterBuild(object __instance)
        {
            try
            {
                Transform parent = root(__instance);
                if (parent == null || parent.GetComponentInChildren<WingCloud>(true) != null) return;
                var cloud = new GameObject("Wing cloud") { layer = WingCloud.Layer };
                cloud.transform.SetParent(parent, false);
                cloud.AddComponent<WingCloud>().Follow(material(__instance), left(__instance)[0], right(__instance)[0]);
                // The mod goes on switching its sheets on and off by G load and damage, which the cloud follows. They just aren't drawn.
                foreach (MeshRenderer sheet in left(__instance)) sheet.forceRenderingOff = true;
                foreach (MeshRenderer sheet in right(__instance)) sheet.forceRenderingOff = true;
                Plugin.Log.LogInfo("The JF-17's wing vapour is one soft cloud");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The JF-17's wing vapour stays in two layers: {e}");
            }
        }
    }
}
