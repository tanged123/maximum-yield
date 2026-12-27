using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SmoothFrames
{
    /// <summary>
    /// Unity draws all menus and markers with the last camera, whose time can't be split. So this notes what was open in each
    /// frame, to compare that camera's time with and without it, and lists how much each canvas gives it to draw.
    /// </summary>
    internal static class Menus
    {
        private const string Rts = "GroundControlRts.CommanderModeController";
        private const int Shown = 25;

        private static Component rts;
        private static Func<Component, bool> active;
        private static FieldInfo panels;
        private static MethodInfo hidden;
        private static int frame = -1;
        private static string open;

        private sealed class Load
        {
            public int Canvases, Pieces, Switches;
        }

        public static void Install()
        {
            Type type = SceneSearch.FindType(Rts);
            if (type == null) return; // not installed
            rts = BepInEx.Bootstrap.Chainloader.PluginInfos.Values.Select(p => p.Instance).Where(p => p && p.GetType().Assembly == type.Assembly)
                .Select(p => p.GetComponent(type)).FirstOrDefault(c => c);
            MethodInfo isActive = AccessTools.PropertyGetter(type, "IsActive");
            panels = AccessTools.Field(type, "overlayUi");
            hidden = panels == null ? null : AccessTools.PropertyGetter(panels.FieldType, "CommanderUiHidden");
            if (rts && isActive != null && hidden != null) active = c => (bool)isActive.Invoke(c, null);
            else Plugin.Log.LogWarning("frame-cost.log can't tell when the RTS view is open.");
        }

        /// <summary>What is open in this frame.</summary>
        public static string Open()
        {
            if (frame == Time.frameCount) return open;
            frame = Time.frameCount;
            string view = "";
            if (active != null && rts && active(rts))
                view = panels.GetValue(rts) is object ui && (bool)hidden.Invoke(ui, null) ? ", RTS view without panels" : ", RTS view";
            return open = (DynamicMap.mapMaximized ? "map open" : "map closed") + view;
        }

        /// <summary>A line for each canvas that is showing something, the one with the most changes of picture first.</summary>
        public static void Write(StringBuilder text)
        {
            var loads = new Dictionary<string, Load>();
            var pieces = new List<Graphic>();
            foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.isActiveAndEnabled) continue;
                canvas.GetComponentsInChildren(pieces);
                int count = 0, switches = 0;
                Material material = null;
                Texture picture = null;
                foreach (Graphic piece in pieces)
                {
                    CanvasRenderer drawn = piece.canvasRenderer;
                    if (!piece.isActiveAndEnabled || !piece.canvas || !piece.canvas.enabled || drawn.cull || drawn.absoluteDepth < 0 || drawn.GetInheritedAlpha() <= 0) continue;
                    Material its = piece.materialForRendering;
                    Texture shown = piece.mainTexture;
                    count++;
                    if (count > 1 && ReferenceEquals(its, material) && ReferenceEquals(shown, picture)) continue;
                    switches++;
                    material = its;
                    picture = shown;
                }
                if (count == 0) continue;
                string name = $"{canvas.name} of {canvas.transform.root.name}, {canvas.renderMode}";
                if (!loads.TryGetValue(name, out Load load)) loads[name] = load = new Load();
                load.Canvases++;
                load.Pieces += count;
                load.Switches += switches;
            }
            text.Append($"-- menus and markers at this moment ({Open()}): changes of picture or material (at most one draw call each), pieces, canvases\n");
            foreach (KeyValuePair<string, Load> load in loads.OrderByDescending(l => l.Value.Switches).Take(Shown))
                text.Append($"{load.Value.Switches}\t{load.Value.Pieces}\t{load.Value.Canvases}\t{load.Key}\n");
        }
    }
}
