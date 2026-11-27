using System;
using Il2Cpp;
using Il2CppTLD.Gear;
using Il2CppTLD.IntBackedUnit;

namespace ItemWeightTweaker
{
    // The game keeps cached totals (Inventory.m_TotalWeight and Encumber.m_GearWeightKG) that
    // native code may not rebuild when only a scale factor changes. We sum GetItemWeightKG(false)
    // before and after the change and add the difference to both caches. If the game recalculates
    // on its own, it just overwrites our value with the same result. Weight-reduction buffs are
    // flagged dirty so they pick up the new item weights.
    internal static class WeightRefresh
    {
        internal static void ApplyChange(Action change, string reason)
        {
            ItemWeight before = ItemWeight.Zero;
            bool haveBefore = false;
            try
            {
                before = SumInventoryItems();
                haveBefore = true;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("sum-before", "Could not sum the inventory before a weight change: " + ex.Message);
            }

            change();

            if (!haveBefore)
            {
                RefreshInventoryPanel(false);
                return;
            }

            try
            {
                ItemWeight after = SumInventoryItems();
                ItemWeight delta = after - before;
                if (delta != ItemWeight.Zero)
                    CorrectCachedTotals(delta, reason);
                MarkWeightReductionBuffsDirty();
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("sum-after", "Could not update the inventory total after a weight change: " + ex.Message);
            }

            RefreshInventoryPanel(false);
        }

        internal static ItemWeight SumInventoryItems()
        {
            ItemWeight total = ItemWeight.Zero;
            Inventory inv = GameManager.GetInventoryComponent();
            if (inv == null)
                return total;
            Il2CppSystem.Collections.Generic.List<GearItemObject> items = inv.m_Items;
            if (items == null)
                return total;
            int count = items.Count;
            for (int i = 0; i < count; i++)
            {
                GearItemObject entry = items[i];
                if (entry == null)
                    continue;
                GearItem gi = entry.m_GearItem;
                if (gi == null)
                    continue;
                total = total + gi.GetItemWeightKG(false);
            }
            return total;
        }

        private static void CorrectCachedTotals(ItemWeight delta, string reason)
        {
            Inventory inv = GameManager.GetInventoryComponent();
            if (inv == null)
                return;

            ItemWeight oldTotal = inv.m_TotalWeight;
            inv.m_TotalWeight = ItemWeight.Max(ItemWeight.Zero, oldTotal + delta);

            // While a forced override weight is in effect, GetTotalWeightKG reports that instead.
            if (!inv.m_ForceOverrideWeight)
            {
                Encumber enc = GameManager.GetEncumberComponent();
                if (enc != null)
                    enc.m_GearWeightKG = ItemWeight.Max(ItemWeight.Zero, enc.m_GearWeightKG + delta);
            }

            if (Settings.settings != null && Settings.settings.debugLogging)
            {
                ItemWeightTweakerMod.DebugLog("Inventory total corrected by "
                    + IntBackedUnitExtensions.ToFormattedStringWithUnits(delta, 2u)
                    + " (" + reason + "). m_TotalWeight "
                    + IntBackedUnitExtensions.ToFormattedStringWithUnits(oldTotal, 2u) + " -> "
                    + IntBackedUnitExtensions.ToFormattedStringWithUnits(inv.m_TotalWeight, 2u)
                    + ", GetTotalWeightKG() now " + IntBackedUnitExtensions.ToFormattedStringWithUnits(inv.GetTotalWeightKG(), 2u) + ".");
            }
        }

        private static void MarkWeightReductionBuffsDirty()
        {
            Inventory inv = GameManager.GetInventoryComponent();
            if (inv == null)
                return;
            Il2CppSystem.Collections.Generic.List<WeightReductionBuff> buffs = inv.m_WeightReductionBuffs;
            if (buffs == null)
                return;
            int count = buffs.Count;
            for (int i = 0; i < count; i++)
            {
                WeightReductionBuff buff = buffs[i];
                if (buff != null)
                    buff.m_IsDirty = true;
            }
        }

        // markDirty also rebuilds the filtered item list; only do that when the popup closes,
        // or the selection can jump while the slider is being dragged.
        internal static void RefreshInventoryPanel(bool markDirty)
        {
            Panel_Inventory panel = InventoryUI.Panel;
            if (panel == null)
                return;
            try
            {
                if (!panel.IsEnabled())
                    return;
                panel.UpdateGearStatsBlock();
                panel.RefreshTable();
                if (markDirty)
                    panel.MarkDirty();
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("refresh-panel", "Could not refresh the inventory screen: " + ex.Message);
            }
        }
    }
}
