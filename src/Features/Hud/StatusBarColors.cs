using System;
using System.Collections.Generic;
using HarmonyLib;
using RaftQoL.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RaftQoL.Features.Hud
{
    // Colors hunger and thirst UI bars by remaining percentage with highlighted bonus bars.
    public sealed class StatusBarColors : Feature
    {
        public override string Id => "StatusBarColors";
        public override string Module => "HUD";
        public override string Name => "Hunger & thirst bar colors";
        public override string Description => "Color hunger and thirst bars by remaining level (green / yellow / orange / red) with highlighted bonus bars.";
        public override bool InVanillaPlus => true;

        private static readonly Color HealthyColor = new Color(0.32f, 0.82f, 0.42f, 1f);
        private static readonly Color CautionColor = new Color(0.95f, 0.80f, 0.22f, 1f);
        private static readonly Color LowColor = new Color(0.96f, 0.47f, 0.16f, 1f);
        private static readonly Color CriticalColor = new Color(0.88f, 0.16f, 0.16f, 1f);
        private static readonly Color BonusHungerColor = new Color(1.00f, 0.84f, 0.25f, 1f);
        private static readonly Color BonusThirstColor = new Color(0.28f, 0.88f, 0.96f, 1f);

        private static StatusBarColors instance;

        private readonly Dictionary<Image, Color> originalColors = new Dictionary<Image, Color>();
        private PlayerStats cachedStats;

        protected override void OnEnable()
        {
            instance = this;
            RefreshLocalBars();
        }

        public override void OnWorldLoaded() => RefreshLocalBars();

        public override void OnWorldUnloaded() => RestoreAndClear();

        protected override void OnDisable()
        {
            RestoreAndClear();
            if (instance == this) instance = null;
        }

        private void RefreshLocalBars()
        {
            var player = Game.LocalPlayer;
            if (player == null) return;
            ApplyColors(player.Stats);
        }

        private void ApplyColors(PlayerStats stats)
        {
            if (stats == null) return;
            var canvas = stats.canvas;
            if (canvas == null) return;

            if (cachedStats != stats)
            {
                RestoreAndClear();
                cachedStats = stats;
            }

            if (stats.stat_hunger != null)
            {
                ApplyNormalBar(canvas.hungerSlider, stats.stat_hunger.normalConsumable);
                ApplyFixedBar(canvas.bonusHungerSlider, BonusHungerColor);
            }

            if (stats.stat_thirst != null)
            {
                ApplyNormalBar(canvas.thirstSlider, stats.stat_thirst.normalConsumable);
                ApplyFixedBar(canvas.bonusThirstSlider, BonusThirstColor);
            }
        }

        private void ApplyNormalBar(UISlider_Stat slider, Stat_Consumable stat)
        {
            if (slider == null || stat == null) return;
            float ratio = stat.Max > 0f ? Mathf.Clamp01(stat.Value / stat.Max) : 1f;
            Color target = PickTierColor(ratio);
            SetSliderColor(slider, target);
        }

        private void ApplyFixedBar(UISlider_Stat slider, Color color)
        {
            if (slider == null) return;
            SetSliderColor(slider, color);
        }

        private static Color PickTierColor(float ratio)
        {
            if (ratio > 0.60f) return HealthyColor;
            if (ratio > 0.30f) return CautionColor;
            if (ratio > 0.15f) return LowColor;
            return CriticalColor;
        }

        private void SetSliderColor(UISlider_Stat slider, Color rgbSource)
        {
            ApplyImageRgb(slider.sliderFill, rgbSource);
            ApplyImageRgb(slider.targetSliderFill, rgbSource);
        }

        private void ApplyImageRgb(Image image, Color rgbSource)
        {
            if (image == null) return;
            if (!originalColors.ContainsKey(image))
                originalColors[image] = image.color;

            Color current = image.color;
            if (Math.Abs(current.r - rgbSource.r) < 0.002f &&
                Math.Abs(current.g - rgbSource.g) < 0.002f &&
                Math.Abs(current.b - rgbSource.b) < 0.002f)
            {
                return;
            }

            image.color = new Color(rgbSource.r, rgbSource.g, rgbSource.b, current.a);
        }

        private void RestoreAndClear()
        {
            foreach (var pair in originalColors)
            {
                var image = pair.Key;
                if (image == null) continue;
                var orig = pair.Value;
                image.color = new Color(orig.r, orig.g, orig.b, image.color.a);
            }
            originalColors.Clear();
            cachedStats = null;
        }

        [HarmonyPatch(typeof(PlayerStats), "UpdateUISliders")]
        private static class UpdateUISlidersPatch
        {
            private static void Postfix(PlayerStats __instance)
            {
                var self = instance;
                if (self == null) return;
                var local = Game.LocalPlayer;
                if (local == null || __instance != local.Stats) return;
                self.ApplyColors(__instance);
            }
        }
    }
}
