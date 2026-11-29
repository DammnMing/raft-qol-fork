using HarmonyLib;
using RaftQoL.Core;

namespace RaftQoL.Features.Survival
{
    public enum DrainTier
    {
        Default,
        Slower15x,
        Slower2x,
    }

    // Slows down hunger and thirst depletion (including bonus bars) by 1.5x or 2x on the local player.
    public sealed class SurvivalDrain : Feature
    {
        public override string Id => "SurvivalDrain";
        public override string Module => "Survival";
        public override string Name => "Slower hunger & thirst";
        public override string Description => "Slow down hunger and thirst drain (including bonus bars) by 1.5x or 2x.";
        public override bool InVanillaPlus => false;
        public override bool InRelaxed => true;

        private static SurvivalDrain instance;

        private BepInEx.Configuration.ConfigEntry<DrainTier> drainTier;

        private Stat_Consumable hungerNormal;
        private Stat_Consumable hungerBonus;
        private Stat_Consumable thirstNormal;
        private Stat_Consumable thirstBonus;

        protected override void BindSettings()
        {
            drainTier = Bind(
                "Hunger & thirst drain",
                DrainTier.Default,
                DrainTier.Slower15x,
                "Slow down hunger and thirst depletion (Default 1x / 1.5x slower / 2x slower).");
        }

        protected override void OnEnable()
        {
            instance = this;
            CachePlayerStats();
        }

        public override void OnWorldLoaded() => CachePlayerStats();

        public override void OnWorldUnloaded() => ClearCache();

        protected override void OnDisable()
        {
            ClearCache();
            if (instance == this) instance = null;
        }

        private void ClearCache()
        {
            hungerNormal = null;
            hungerBonus = null;
            thirstNormal = null;
            thirstBonus = null;
        }

        private void CachePlayerStats()
        {
            ClearCache();
            var player = Game.LocalPlayer;
            if (player == null) return;
            var stats = player.Stats;
            if (stats == null) return;

            if (stats.stat_hunger != null)
            {
                hungerNormal = stats.stat_hunger.normalConsumable;
                hungerBonus = stats.stat_hunger.bonusConsumable;
            }
            if (stats.stat_thirst != null)
            {
                thirstNormal = stats.stat_thirst.normalConsumable;
                thirstBonus = stats.stat_thirst.bonusConsumable;
            }
        }

        private bool IsLocalHungerOrThirst(Stat_Consumable stat)
        {
            if (hungerNormal == null && thirstNormal == null && Game.LocalPlayer != null)
                CachePlayerStats();

            return stat == hungerNormal || stat == hungerBonus || stat == thirstNormal || stat == thirstBonus;
        }

        private static float Divisor(DrainTier tier)
        {
            switch (tier)
            {
                case DrainTier.Slower15x:
                    return 1.5f;
                case DrainTier.Slower2x:
                    return 2f;
                default:
                    return 1f;
            }
        }

        [HarmonyPatch(typeof(Stat_Consumable), "get_LostPerSecond")]
        private static class LostPerSecondPatch
        {
            private static void Postfix(Stat_Consumable __instance, ref float __result)
            {
                var self = instance;
                if (self == null || __result <= 0f) return;

                float divisor = Divisor(self.drainTier.Value);
                if (divisor <= 1f) return;

                if (self.IsLocalHungerOrThirst(__instance))
                    __result /= divisor;
            }
        }
    }
}
