using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppTLD.Gear;
using Il2CppTLD.IntBackedUnit;
using UnityEngine;

namespace ItemWeightTweaker
{
    internal enum WeightCategory
    {
        None,
        Food,
        FirstAid,
        Firestarting,
        Tool,
        Material,
        Other
    }

    // Works out the weight factor for a GearItem and applies it to the value
    // the game reads (GetItemWeightKG / GetSingleItemWeightKG). The stored
    // GearItem.WeightKG is never written, so saves, calories and harvesting
    // keep the real mass.
    internal static class WeightScaler
    {
        internal const int NormalMinPercent = 25;
        internal const int CheatMinPercent = 0;
        internal const int MaxPercent = 100;
        internal const float MaxFactor = 1f;

        private static bool s_cheat;
        internal static int MinPercent => s_cheat ? CheatMinPercent : NormalMinPercent;

        private sealed class ItemInfo
        {
            internal bool eligible;
            internal string key;
            internal WeightCategory category;
        }

        // Keyed by Unity instance ID, which is unique for the session and never reused.
        private static readonly Dictionary<int, ItemInfo> s_infoCache = new Dictionary<int, ItemInfo>();

        // Category percentages actually in effect. Copied from Mod Settings on load and on confirm
        // so an inventory total correction can compare the old and new values (see WeightRefresh).
        private static bool s_enabled = true;
        private static readonly int[] s_categoryPercent = new int[7] { 100, 100, 100, 100, 100, 100, 100 };

        // One of the three weight methods may call another internally. Only the outermost call
        // is scaled, so a value is never multiplied twice.
        [ThreadStatic] private static int t_depth;

        // When true, the postfixes leave the result alone (used to read an item's normal weight).
        [ThreadStatic] private static bool t_bypass;

        internal static bool Enabled => s_enabled;

        internal static void ApplySettingsSnapshot()
        {
            ItemWeightTweakerSettings s = Settings.settings;
            if (s == null)
                return;
            s_enabled = s.enabled;
            s_cheat = s.physicsIsOptional;
            s_categoryPercent[(int)WeightCategory.Food] = ClampPercent(s_cheat ? s.foodPercentCheat : s.foodPercent);
            s_categoryPercent[(int)WeightCategory.FirstAid] = ClampPercent(s_cheat ? s.firstAidPercentCheat : s.firstAidPercent);
            s_categoryPercent[(int)WeightCategory.Firestarting] = ClampPercent(s_cheat ? s.firestartingPercentCheat : s.firestartingPercent);
            s_categoryPercent[(int)WeightCategory.Tool] = ClampPercent(s_cheat ? s.toolPercentCheat : s.toolPercent);
            s_categoryPercent[(int)WeightCategory.Material] = ClampPercent(s_cheat ? s.materialPercentCheat : s.materialPercent);
            s_categoryPercent[(int)WeightCategory.Other] = ClampPercent(s_cheat ? s.otherPercentCheat : s.otherPercent);
        }

        // Per-item values below 25% are kept in the file even when the cheat is off,
        // and simply apply as 25% until it's turned back on.
        internal static int ClampStoredPercent(int percent)
        {
            if (percent < CheatMinPercent)
                return CheatMinPercent;
            if (percent > MaxPercent)
                return MaxPercent;
            return percent;
        }

        internal static int ClampPercent(int percent)
        {
            if (percent < MinPercent)
                return MinPercent;
            if (percent > MaxPercent)
                return MaxPercent;
            return percent;
        }

        internal static void ClearCache()
        {
            s_infoCache.Clear();
        }

        internal static void ResetGuards()
        {
            t_depth = 0;
            t_bypass = false;
        }

        private static ItemInfo GetInfo(GearItem gi)
        {
            int id = gi.GetInstanceID();
            ItemInfo info;
            if (s_infoCache.TryGetValue(id, out info))
                return info;

            info = new ItemInfo();
            info.key = Il2Cpp.Utils.SanitizePrefabName(gi.name);
            info.eligible = IsEligibleUncached(gi);
            info.category = info.eligible ? GetCategoryUncached(gi) : WeightCategory.None;

            // Don't cache before the item has its data; components might not be wired up yet.
            if (gi.GearItemData != null)
                s_infoCache[id] = info;
            return info;
        }

        private static bool IsEligibleUncached(GearItem gi)
        {
            // Clothing and accessories (tool belt, crampons...) are Clothing Tweaker's job.
            if (gi.m_ClothingItem != null)
                return false;
            // Not IsConsideredClothing(): it calls GameManager.GetSkillClothingRepair() and throws
            // when the game manager isn't ready yet. The component check below covers the same items.
            if (gi.GetComponent<ClothingItem>() != null)
                return false;
            if (gi.IsGearType(GearType.Clothing))
                return false;

            // Liquid, fuel and powder containers: their weight includes what's inside.
            if (gi.m_LiquidItem != null)
                return false;
            if (gi.m_WaterSupply != null)
                return false;
            if (gi.m_InsulatedFlask != null)
                return false;
            if (gi.m_KeroseneLampItem != null)
                return false;
            if (gi.m_PowderItem != null)
                return false;
            if (gi.m_SprayPaintCan != null)
                return false;
            if (gi.m_WhaleOilHeaterItem != null)
                return false;

            if (gi.GetComponent<DecorationItem>() != null)
                return false;

            return true;
        }

        // An item can have several GearType flags (for example Tool and Firestarting).
        // Only one category applies, in this order: Food, First Aid, Fire Starting, Tool, Material, Other.
        private static WeightCategory GetCategoryUncached(GearItem gi)
        {
            if (gi.IsGearType(GearType.Food))
                return WeightCategory.Food;
            if (gi.IsGearType(GearType.FirstAid))
                return WeightCategory.FirstAid;
            if (gi.IsGearType(GearType.Firestarting))
                return WeightCategory.Firestarting;
            if (gi.IsGearType(GearType.Tool))
                return WeightCategory.Tool;
            if (gi.IsGearType(GearType.Material))
                return WeightCategory.Material;
            return WeightCategory.Other;
        }

        internal static bool IsEligible(GearItem gi)
        {
            if (gi == null)
                return false;
            return GetInfo(gi).eligible;
        }

        internal static string GetKey(GearItem gi)
        {
            if (gi == null)
                return null;
            return GetInfo(gi).key;
        }

        internal static WeightCategory GetCategory(GearItem gi)
        {
            if (gi == null)
                return WeightCategory.None;
            return GetInfo(gi).category;
        }

        internal static int GetCategoryPercent(WeightCategory category)
        {
            if (category == WeightCategory.None)
                return MaxPercent;
            return s_categoryPercent[(int)category];
        }

        internal static string GetCategoryName(WeightCategory category)
        {
            switch (category)
            {
                case WeightCategory.Food: return "Food";
                case WeightCategory.FirstAid: return "First Aid";
                case WeightCategory.Firestarting: return "Fire Starting";
                case WeightCategory.Tool: return "Tools";
                case WeightCategory.Material: return "Materials";
                case WeightCategory.Other: return "Other";
                default: return "None";
            }
        }

        internal static int GetEffectivePercent(GearItem gi)
        {
            if (!s_enabled || gi == null)
                return MaxPercent;
            ItemInfo info = GetInfo(gi);
            if (!info.eligible)
                return MaxPercent;
            int percent;
            if (OverrideStore.TryGet(info.key, out percent))
                return ClampPercent(percent);
            return GetCategoryPercent(info.category);
        }

        internal static float GetFactor(GearItem gi)
        {
            float factor = GetEffectivePercent(gi) / 100f;
            return Mathf.Clamp(factor, MinPercent / 100f, MaxFactor);
        }

        internal static ItemWeight GetNormalWeight(GearItem gi)
        {
            bool old = t_bypass;
            t_bypass = true;
            try
            {
                return gi.GetItemWeightKG(false);
            }
            finally
            {
                t_bypass = old;
            }
        }

        internal static void Enter()
        {
            t_depth++;
        }

        internal static void Exit(GearItem gi, ref ItemWeight result)
        {
            t_depth--;
            if (t_depth > 0)
                return;
            t_depth = 0;
            if (t_bypass || !s_enabled || gi == null)
                return;
            try
            {
                float factor = GetFactor(gi);
                if (factor < 0.999f)
                    result = result * factor;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("scale", "Could not scale an item's weight: " + ex.Message);
            }
        }
    }

    internal static class WeightPatches
    {
        [HarmonyLib.HarmonyPatch(typeof(GearItem), nameof(GearItem.GetItemWeightKG), new Type[] { typeof(bool) })]
        internal static class GearItem_GetItemWeightKG_Bool
        {
            private static void Prefix()
            {
                WeightScaler.Enter();
            }

            private static void Postfix(GearItem __instance, ref ItemWeight __result)
            {
                WeightScaler.Exit(__instance, ref __result);
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(GearItem), nameof(GearItem.GetSingleItemWeightKG), new Type[] { typeof(bool) })]
        internal static class GearItem_GetSingleItemWeightKG
        {
            private static void Prefix()
            {
                WeightScaler.Enter();
            }

            private static void Postfix(GearItem __instance, ref ItemWeight __result)
            {
                WeightScaler.Exit(__instance, ref __result);
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(GearItem), nameof(GearItem.GetItemWeightKG), new Type[] { typeof(float), typeof(bool) })]
        internal static class GearItem_GetItemWeightKG_FloatBool
        {
            private static void Prefix()
            {
                WeightScaler.Enter();
            }

            private static void Postfix(GearItem __instance, ref ItemWeight __result)
            {
                WeightScaler.Exit(__instance, ref __result);
            }
        }
    }
}
