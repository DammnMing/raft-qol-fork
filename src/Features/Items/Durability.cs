using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using RaftQoL.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RaftQoL.Features.Items
{
    public enum DurabilityTier
    {
        Default,
        Double,
        Triple,
    }

    // Reduces durability consumption deterministically (1x / 2x / 3x) for worn equipment, hotbar tools/weapons,
    // and raft machine batteries (host applies to machines), and prevents empty hook/shovel durability loss.
    public sealed class Durability : Feature
    {
        public override string Id => "Durability";
        public override string Module => "Inventory";
        public override string Name => "Equipment & tool durability";
        public override string Description => "Reduce durability loss for equipment, tools, weapons, and batteries (1x / 2x / 3x), and prevent empty hook/shovel durability loss.";
        public override bool InVanillaPlus => false;
        public override bool InRelaxed => true;

        private static Durability instance;

        private static readonly FieldInfo CollectedItemsField = typeof(ItemCollector).GetField(
            "collectedItems", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo ClosestTreasurePointField = typeof(Shovel).GetField(
            "closestTreasurePoint", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private ConfigEntry<DurabilityTier> equipmentTier;
        private ConfigEntry<DurabilityTier> toolTier;

        private readonly Dictionary<object, int> carry = new Dictionary<object, int>();
        private readonly List<object> pruneBuffer = new List<object>();

        private int lastHookCollectFrame = -1;
        private bool lastHookCollectedEmpty;
        private Shovel activeShovel;

        protected override void BindSettings()
        {
            equipmentTier = Bind(
                "Equipment durability",
                DurabilityTier.Default,
                DurabilityTier.Double,
                "Durability tier for worn equipment (armor, flippers, air bottle, headlamp, zipline tool).");
            toolTier = Bind(
                "Tool durability",
                DurabilityTier.Default,
                DurabilityTier.Double,
                "Durability tier for tools, weapons, and raft machine batteries (host setting applies to machine batteries).");
        }

        protected override void OnEnable()
        {
            instance = this;
        }

        public override void OnWorldUnloaded()
        {
            ClearTransientState();
        }

        protected override void OnDisable()
        {
            ClearTransientState();
            if (instance == this) instance = null;
        }

        private void ClearTransientState()
        {
            carry.Clear();
            pruneBuffer.Clear();
            lastHookCollectFrame = -1;
            lastHookCollectedEmpty = false;
            activeShovel = null;
        }

        private static int Multiplier(DurabilityTier tier)
        {
            switch (tier)
            {
                case DurabilityTier.Double:
                    return 2;
                case DurabilityTier.Triple:
                    return 3;
                default:
                    return 1;
            }
        }

        private int ScaleLoss(object key, int incoming, int mult)
        {
            if (incoming <= 0 || mult <= 1 || key == null) return incoming;

            int rem;
            carry.TryGetValue(key, out rem);
            int total = rem + incoming;
            int actual = total / mult;
            int nextRem = total % mult;

            if (nextRem == 0)
                carry.Remove(key);
            else
                carry[key] = nextRem;

            if (carry.Count > 256)
                PruneCarry();

            return actual;
        }

        private void PruneCarry()
        {
            pruneBuffer.Clear();
            foreach (var key in carry.Keys)
            {
                var item = key as ItemInstance;
                if (item != null)
                {
                    if (item.Uses <= 0) pruneBuffer.Add(key);
                    continue;
                }
                if (key is Object unityObj && unityObj == null)
                    pruneBuffer.Add(key);
            }
            for (int i = 0; i < pruneBuffer.Count; i++)
                carry.Remove(pruneBuffer[i]);
            pruneBuffer.Clear();
        }

        [HarmonyPatch(typeof(Slot), nameof(Slot.IncrementUses))]
        private static class SlotIncrementUsesPatch
        {
            private static bool Prefix(Slot __instance, ref int amountOfUsesToAdd)
            {
                var self = instance;
                if (self == null || amountOfUsesToAdd >= 0 || !(__instance is Slot_Equip))
                    return true;

                int mult = Multiplier(self.equipmentTier.Value);
                if (mult <= 1) return true;

                int loss = -amountOfUsesToAdd;
                int actual = self.ScaleLoss(__instance.itemInstance, loss, mult);
                if (actual <= 0)
                    return false;

                amountOfUsesToAdd = -actual;
                return true;
            }
        }

        [HarmonyPatch(typeof(ItemCollector), nameof(ItemCollector.AddCollectedItemsToPlayer))]
        private static class ItemCollectorAddPatch
        {
            private static void Prefix(ItemCollector __instance, Network_Player collectingPlayer)
            {
                var self = instance;
                if (self == null || collectingPlayer == null || !collectingPlayer.IsLocalPlayer)
                    return;

                var list = CollectedItemsField != null ? CollectedItemsField.GetValue(__instance) as ICollection : null;
                self.lastHookCollectedEmpty = list == null || list.Count == 0;
                self.lastHookCollectFrame = Time.frameCount;
            }
        }

        [HarmonyPatch(typeof(Shovel), "DigDown")]
        private static class ShovelDigDownPatch
        {
            private static void Prefix(Shovel __instance)
            {
                var self = instance;
                if (self != null) self.activeShovel = __instance;
            }

            private static void Finalizer()
            {
                var self = instance;
                if (self != null) self.activeShovel = null;
            }
        }

        [HarmonyPatch(typeof(PlayerInventory), nameof(PlayerInventory.RemoveDurabillityFromHotSlot))]
        private static class HotSlotDurabilityPatch
        {
            private static bool Prefix(PlayerInventory __instance, ref int durabilityStacksToRemove, ref bool __result)
            {
                var self = instance;
                if (self == null || durabilityStacksToRemove <= 0)
                    return true;

                if (self.lastHookCollectFrame == Time.frameCount && self.lastHookCollectedEmpty)
                {
                    self.lastHookCollectedEmpty = false;
                    __result = true;
                    return false;
                }

                if (self.activeShovel != null && ClosestTreasurePointField != null)
                {
                    if (ClosestTreasurePointField.GetValue(self.activeShovel) == null)
                    {
                        __result = true;
                        return false;
                    }
                }

                int mult = Multiplier(self.toolTier.Value);
                if (mult <= 1) return true;

                ItemInstance item = __instance.GetSelectedHotbarItem();
                if (item == null) return true;

                int actual = self.ScaleLoss(item, durabilityStacksToRemove, mult);
                if (actual <= 0)
                {
                    __result = true;
                    return false;
                }

                durabilityStacksToRemove = actual;
                return true;
            }
        }

        [HarmonyPatch(typeof(Battery), nameof(Battery.RemoveBatteryUsesNetworked))]
        private static class BatteryUsesPatch
        {
            private static bool Prefix(Battery __instance, ref int usesToRemove, ref bool __result)
            {
                var self = instance;
                if (self == null || usesToRemove <= 0 || !Raft_Network.IsHost)
                    return true;

                int mult = Multiplier(self.toolTier.Value);
                if (mult <= 1) return true;

                int actual = self.ScaleLoss(__instance, usesToRemove, mult);
                if (actual <= 0)
                {
                    __result = true;
                    return false;
                }

                usesToRemove = actual;
                return true;
            }
        }
    }
}
