using System;
using System.Reflection;
using F15exMtd;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace F15Eagle
{
    /// <summary>
    /// The page on the right cockpit screen that shows what hangs where. The F-15EX's has eight stations at fixed places. Our
    /// aircraft keep some of the cards, tied to their own stations, and the picture behind them becomes their own front view.
    /// </summary>
    internal static class StoresPage
    {
        private static readonly AccessTools.FieldRef<F15CockpitDisplays, Aircraft> Owner = AccessTools.FieldRefAccess<F15CockpitDisplays, Aircraft>("aircraft");
        private static readonly AccessTools.FieldRef<F15CockpitDisplays, Image[]> Dots = AccessTools.FieldRefAccess<F15CockpitDisplays, Image[]>("stationDots");
        private static readonly FieldInfo Cards = AccessTools.Field(typeof(F15CockpitDisplays), "stationCards");
        private static readonly FieldInfo Station = AccessTools.Field(Cards.FieldType.GetElementType(), "SetIndex");
        private static readonly FieldInfo Title = AccessTools.Field(Cards.FieldType.GetElementType(), "Title");

        /// <summary>For each card of the F-15EX that stays: its place in that list, the station it now shows, and its title.</summary>
        private static readonly (int Card, int Station, string Title)[] Plain =
        {
            (1, Stores.Outer, "W.OUT"), (2, Stores.Heavy, "W.HVY"), (3, Stores.Inner, "W.IN"),
            (4, Stores.Gun, "GUN"), (5, Stores.Front, "FUS.F"), (6, Stores.Rear, "FUS.R")
        };

        /// <summary>The strike version has all of the F-15EX's stations but the outermost, which came last there.</summary>
        private static readonly (int Card, int Station, string Title)[] Strike =
        {
            (1, 6, "W.OUT"), (2, 5, "W.HVY"), (3, 4, "W.IN"), (4, 0, "GUN"), (5, 1, "CFT.FA"), (6, 2, "CFT.M"), (7, 3, "CFT.S")
        };

        internal static void AfterBuild(F15CockpitDisplays __instance)
        {
            Aircraft aircraft = Owner(__instance);
            Variant variant = aircraft == null ? null : Variant.Of(((Unit)aircraft).definition?.jsonKey);
            if (variant == null) return;
            try
            {
                Rearrange(__instance, variant);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"The {variant.Code}'s stores page keeps the F-15EX's layout: {ex}");
            }
        }

        private static void Rearrange(F15CockpitDisplays displays, Variant variant)
        {
            (int Card, int Station, string Title)[] shown = variant.HasTanks ? Strike : Plain;
            var all = (Array)Cards.GetValue(displays);
            if (all.Length != 8) throw new InvalidOperationException($"{all.Length} cards instead of 8");
            Array kept = Array.CreateInstance(Cards.FieldType.GetElementType(), shown.Length);
            for (int i = 0; i < all.Length; i++)
            {
                object card = all.GetValue(i);
                var title = (TextMeshProUGUI)Title.GetValue(card);
                int place = Array.FindIndex(shown, entry => entry.Card == i);
                var box = (RectTransform)title.transform.parent;
                box.gameObject.SetActive(place >= 0);
                if (place < 0) continue;
                Station.SetValue(card, shown[place].Station);
                title.text = shown[place].Title;
                box.anchoredPosition = new Vector2((place < 3 ? -120f : -60f * (shown.Length - 4)) + 120f * (place < 3 ? place : place - 3), box.anchoredPosition.y);
                kept.SetValue(card, place);
            }
            Cards.SetValue(displays, kept);

            // The dots are numbered as in the F-15EX: 5 to 8 are its tank stations, 11 and 12 the outermost pylons.
            Image[] dots = Dots(displays);
            foreach (int gone in variant.HasTanks ? new[] { 11, 12 } : new[] { 7, 8, 11, 12 }) dots[gone].gameObject.SetActive(false);
            var picture = (RectTransform)dots[5].transform.parent;
            Vector2 size = picture.sizeDelta;
            if (!variant.HasTanks)
            {
                dots[5].rectTransform.anchoredPosition = new Vector2(-0.104f * size.x, -0.262f * size.y);
                dots[6].rectTransform.anchoredPosition = new Vector2(0.104f * size.x, -0.262f * size.y);
            }
            if (Pictures.FrontViews.TryGetValue(variant.Key, out Sprite view)) picture.GetComponent<Image>().sprite = view;
        }
    }
}
