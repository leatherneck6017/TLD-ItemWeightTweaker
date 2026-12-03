using System;
using Il2Cpp;
using Il2CppTLD.IntBackedUnit;
using UnityEngine;

namespace ItemWeightTweaker
{
    // Edit Weight button and popup on the inventory screen (IMGUI).
    // Panel tracking follows Clothing Tweaker: Panel_Inventory.Enable and Update postfixes.
    internal static class InventoryUI
    {
        private const float RefHeight = 1080f;

        internal static Panel_Inventory Panel;

        private static bool s_panelVisible;
        private static GearItem s_selected;
        private static IntPtr s_selectedPtr = IntPtr.Zero;
        private static bool s_selectedEligible;
        private static bool s_popupOpen;

        // Screen-space (IMGUI, top-left origin) rectangle of the item description area.
        private static Rect s_descRect;
        private static bool s_haveDescRect;

        // Rebuilt when the selection or value changes; OnGUI can run several times a frame.
        private static bool s_textDirty = true;
        private static string s_title = string.Empty;
        private static string s_normalText = string.Empty;
        private static string s_newText = string.Empty;
        private static string s_sourceText = string.Empty;
        private static string s_buttonText = "Edit Weight";
        private static int s_percent = 100;
        private static int s_categoryPercent = 100;
        private static bool s_hasOverride;
        private static bool s_foodScalingOff;
        private static string s_key;

        private static GUIStyle s_labelStyle;
        private static GUIStyle s_titleStyle;
        private static GUIStyle s_buttonStyle;
        private static int s_styleFontSize = -1;

        private static readonly Color PopupBackground = new Color(0.08f, 0.09f, 0.10f, 1f);
        private static readonly Color PopupBorder = new Color(0.45f, 0.47f, 0.50f, 1f);
        private static Texture2D s_backgroundTex;
        private static Texture2D s_borderTex;

        internal static void OnPanelEnable(Panel_Inventory panel, bool enable)
        {
            Panel = panel;
            if (!enable)
            {
                ClosePopup();
                s_panelVisible = false;
                SetSelected(null);
            }
        }

        internal static void OnPanelUpdate(Panel_Inventory panel)
        {
            Panel = panel;
            GearItem selected = null;
            InventoryGridDataItem data = panel.GetCurrentlySelectedItem();
            if (data != null)
                selected = data.m_GearItem;
            IntPtr ptr = selected == null ? IntPtr.Zero : selected.Pointer;
            if (ptr != s_selectedPtr)
                SetSelected(selected);
        }

        private static void SetSelected(GearItem gi)
        {
            // Popup stays open when you click another item; save the previous change first.
            if (s_popupOpen)
                OverrideStore.SaveIfDirty();
            s_selected = gi;
            s_selectedPtr = gi == null ? IntPtr.Zero : gi.Pointer;
            s_selectedEligible = gi != null && WeightScaler.IsEligible(gi);
            s_key = gi == null ? null : WeightScaler.GetKey(gi);
            s_textDirty = true;
        }

        internal static void MarkTextDirty()
        {
            s_textDirty = true;
        }

        internal static void OnSceneChange()
        {
            s_popupOpen = false;
            s_panelVisible = false;
            Panel = null;
            s_selected = null;
            s_selectedPtr = IntPtr.Zero;
            s_selectedEligible = false;
        }

        internal static void Tick()
        {
            if (Panel == null)
            {
                s_panelVisible = false;
                return;
            }

            bool visible = false;
            try
            {
                visible = Panel.IsEnabled() && !Panel.IsPausedAndHidden() && !Panel.IsInSelectMode;
            }
            catch (Exception)
            {
                visible = false;
            }

            if (!visible)
            {
                if (s_popupOpen)
                    ClosePopup();
                s_panelVisible = false;
                return;
            }

            s_panelVisible = true;
            if (!WeightScaler.Enabled)
            {
                if (s_popupOpen)
                    ClosePopup();
                return;
            }

            // Clothing, bottles, etc.: hide the popup but leave it "open" so it comes back
            // on the next eligible item.
            if (s_selected == null || !s_selectedEligible)
                return;

            UpdateDescriptionRect();
            if (s_textDirty)
                RebuildText();
        }

        private static void UpdateDescriptionRect()
        {
            s_haveDescRect = false;
            try
            {
                GameObject desc = Panel.m_ItemDescriptionGameObject;
                if (desc == null || !desc.activeInHierarchy)
                    return;
                Camera cam = NGUITools.FindCameraForLayer(desc.layer);
                if (cam == null)
                    return;
                Bounds b = NGUIMath.CalculateAbsoluteWidgetBounds(desc.transform);
                Vector3 min = cam.WorldToScreenPoint(b.min);
                Vector3 max = cam.WorldToScreenPoint(b.max);
                float xMin = Mathf.Min(min.x, max.x);
                float xMax = Mathf.Max(min.x, max.x);
                float yMinScreen = Mathf.Min(min.y, max.y);
                float yMaxScreen = Mathf.Max(min.y, max.y);
                if (xMax - xMin < 20f || yMaxScreen - yMinScreen < 20f)
                    return;
                // Screen space has a bottom-left origin, IMGUI a top-left one.
                s_descRect = new Rect(xMin, Screen.height - yMaxScreen, xMax - xMin, yMaxScreen - yMinScreen);
                s_haveDescRect = true;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("desc-rect", "Could not find the item description on screen, using a fixed position: " + ex.Message);
            }
        }

        private static Rect GetDescriptionRect()
        {
            if (s_haveDescRect)
                return s_descRect;
            // Fallback: the right-hand column of the inventory screen, below the item picture.
            float w = Screen.width;
            float h = Screen.height;
            float colWidth = h * 0.62f;
            return new Rect(w * 0.5f + h * 0.12f, h * 0.48f, Mathf.Min(colWidth, w * 0.45f), h * 0.32f);
        }

        private static void ClosePopup()
        {
            if (!s_popupOpen)
                return;
            s_popupOpen = false;
            OverrideStore.SaveIfDirty();
            WeightRefresh.RefreshInventoryPanel(true);
        }

        private static void RebuildText()
        {
            s_textDirty = false;
            GearItem gi = s_selected;
            if (gi == null)
                return;
            try
            {
                WeightCategory category = WeightScaler.GetCategory(gi);
                s_categoryPercent = WeightScaler.GetCategoryPercent(category);
                int overridePercent;
                s_hasOverride = OverrideStore.TryGet(s_key, out overridePercent);
                s_foodScalingOff = category == WeightCategory.Food && !WeightScaler.ScaleFoodWeight;
                s_percent = WeightScaler.GetEffectivePercent(gi);

                ItemWeight normal = WeightScaler.GetNormalWeight(gi);
                ItemWeight current = gi.GetItemWeightKG(false);

                string name = gi.DisplayName;
                if (string.IsNullOrEmpty(name))
                    name = s_key;
                s_title = name;
                s_normalText = "Normal weight: " + IntBackedUnitExtensions.ToFormattedStringWithUnits(normal, 2u);
                s_newText = "New weight: " + IntBackedUnitExtensions.ToFormattedStringWithUnits(current, 2u) + "  (" + s_percent + "%)";
                if (s_foodScalingOff)
                    s_sourceText = "SCALE FOOD WEIGHT is off (vanilla weight)";
                else if (s_hasOverride)
                    s_sourceText = "Item setting (" + WeightScaler.GetCategoryName(category) + " is " + s_categoryPercent + "%)";
                else
                    s_sourceText = "Using " + WeightScaler.GetCategoryName(category) + " category setting";
                s_buttonText = s_percent < WeightScaler.MaxPercent ? "Edit Weight (" + s_percent + "%)" : "Edit Weight";
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("rebuild-text", "Could not read the selected item's weight: " + ex.Message);
            }
        }

        private static void ChangePercent(int percent, bool removeOverride)
        {
            GearItem gi = s_selected;
            string key = s_key;
            if (gi == null || string.IsNullOrEmpty(key))
                return;
            if (WeightScaler.GetCategory(gi) == WeightCategory.Food && !WeightScaler.ScaleFoodWeight)
                return;
            percent = WeightScaler.ClampPercent(percent);

            if (removeOverride)
            {
                int unused;
                if (!OverrideStore.TryGet(key, out unused))
                    return;
                WeightRefresh.ApplyChange(() => OverrideStore.Remove(key), "reset " + key + " to category");
                ItemWeightTweakerMod.DebugLog(key + ": per-item setting removed, using the category setting.");
            }
            else
            {
                int existing;
                if (OverrideStore.TryGet(key, out existing) && existing == percent)
                    return;
                WeightRefresh.ApplyChange(() => OverrideStore.Set(key, percent), key + " set to " + percent + "%");
                ItemWeightTweakerMod.DebugLog(key + ": weight set to " + percent + "%.");
            }
            s_textDirty = true;
            RebuildText();
        }

        private static void EnsureStyles(float scale)
        {
            int fontSize = Mathf.Max(11, Mathf.RoundToInt(17f * scale));
            if (s_labelStyle != null && s_styleFontSize == fontSize)
                return;
            s_styleFontSize = fontSize;
            s_labelStyle = new GUIStyle(GUI.skin.label);
            s_labelStyle.fontSize = fontSize;
            s_labelStyle.wordWrap = false;
            s_labelStyle.normal.textColor = Color.white;
            s_titleStyle = new GUIStyle(s_labelStyle);
            s_titleStyle.fontSize = Mathf.RoundToInt(fontSize * 1.15f);
            s_titleStyle.fontStyle = FontStyle.Bold;
            s_buttonStyle = new GUIStyle(GUI.skin.button);
            s_buttonStyle.fontSize = fontSize;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            // Keep it across scene loads; IMGUI textures are otherwise unloaded as unused assets.
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        private static void DrawSolidBox(Rect box, float scale)
        {
            if (s_backgroundTex == null)
                s_backgroundTex = MakeSolidTexture(PopupBackground);
            if (s_borderTex == null)
                s_borderTex = MakeSolidTexture(PopupBorder);

            float border = Mathf.Max(1f, Mathf.Round(2f * scale));
            GUI.DrawTexture(box, s_borderTex);
            GUI.DrawTexture(new Rect(box.x + border, box.y + border, box.width - border * 2f, box.height - border * 2f), s_backgroundTex);
        }

        internal static void OnGUI()
        {
            if (!s_panelVisible || s_selected == null || !s_selectedEligible || !WeightScaler.Enabled)
                return;

            float scale = Screen.height / RefHeight;
            EnsureStyles(scale);
            Rect desc = GetDescriptionRect();

            if (!s_popupOpen)
            {
                float bw = 190f * scale;
                float bh = 34f * scale;
                Rect buttonRect = new Rect(desc.xMax - bw, desc.y - bh - 6f * scale, bw, bh);
                if (GUI.Button(buttonRect, s_buttonText, s_buttonStyle))
                {
                    s_popupOpen = true;
                    s_textDirty = true;
                }
                return;
            }

            DrawPopup(desc, scale);
        }

        private static void DrawPopup(Rect desc, float scale)
        {
            float pad = 14f * scale;
            float lineH = 26f * scale;
            float width = Mathf.Max(desc.width, 420f * scale);
            float height = pad * 2f + lineH * 4f + 4f * scale + 30f * scale + 8f * scale + 38f * scale;
            float x = desc.x + (desc.width - width) * 0.5f;
            float y = desc.y;
            x = Mathf.Clamp(x, 0f, Mathf.Max(0f, Screen.width - width));
            y = Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - height));
            Rect box = new Rect(x, y, width, height);

            DrawSolidBox(box, scale);

            float cx = box.x + pad;
            float cw = box.width - pad * 2f;
            float cy = box.y + pad;

            GUI.Label(new Rect(cx, cy, cw, lineH), s_title, s_titleStyle);
            cy += lineH;
            GUI.Label(new Rect(cx, cy, cw, lineH), s_sourceText, s_labelStyle);
            cy += lineH;
            GUI.Label(new Rect(cx, cy, cw, lineH), s_normalText, s_labelStyle);
            cy += lineH;
            GUI.Label(new Rect(cx, cy, cw, lineH), s_newText, s_labelStyle);
            cy += lineH + 4f * scale;

            float labelW = 64f * scale;
            GUI.Label(new Rect(cx, cy, labelW, lineH), WeightScaler.MinPercent + "%", s_labelStyle);
            GUI.Label(new Rect(cx + cw - labelW, cy, labelW, lineH), WeightScaler.MaxPercent + "%", s_labelStyle);
            Rect sliderRect = new Rect(cx + labelW, cy + 6f * scale, cw - labelW * 2f, 30f * scale);
            bool oldEnabled = GUI.enabled;
            GUI.enabled = !s_foodScalingOff;
            float raw = GUI.HorizontalSlider(sliderRect, s_percent, WeightScaler.MinPercent, WeightScaler.MaxPercent);
            int snapped = WeightScaler.ClampPercent(Mathf.RoundToInt(raw / 5f) * 5);
            if (snapped != s_percent)
                ChangePercent(snapped, false);
            cy += 30f * scale + 8f * scale;

            float gap = 8f * scale;
            float bh = 38f * scale;
            float bw = (cw - gap * 2f) / 3f;
            string categoryLabel = "Category (" + s_categoryPercent + "%)";
            GUI.enabled = !s_foodScalingOff && s_hasOverride;
            if (GUI.Button(new Rect(cx, cy, bw, bh), categoryLabel, s_buttonStyle))
                ChangePercent(s_categoryPercent, true);
            GUI.enabled = !s_foodScalingOff;
            if (GUI.Button(new Rect(cx + bw + gap, cy, bw, bh), "Set to 100%", s_buttonStyle))
                ChangePercent(WeightScaler.MaxPercent, false);
            GUI.enabled = oldEnabled;
            if (GUI.Button(new Rect(cx + (bw + gap) * 2f, cy, bw, bh), "Close", s_buttonStyle))
                ClosePopup();
        }
    }

    internal static class InventoryUIPatches
    {
        [HarmonyLib.HarmonyPatch(typeof(Panel_Inventory), nameof(Panel_Inventory.Enable), new Type[] { typeof(bool), typeof(bool) })]
        internal static class Panel_Inventory_Enable
        {
            private static void Postfix(Panel_Inventory __instance, bool enable)
            {
                try
                {
                    InventoryUI.OnPanelEnable(__instance, enable);
                }
                catch (Exception ex)
                {
                    ItemWeightTweakerMod.WarnOnce("panel-enable", "Panel_Inventory.Enable postfix failed: " + ex.Message);
                }
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(Panel_Inventory), nameof(Panel_Inventory.Update))]
        internal static class Panel_Inventory_Update
        {
            private static void Postfix(Panel_Inventory __instance)
            {
                try
                {
                    InventoryUI.OnPanelUpdate(__instance);
                }
                catch (Exception ex)
                {
                    ItemWeightTweakerMod.WarnOnce("panel-update", "Panel_Inventory.Update postfix failed: " + ex.Message);
                }
            }
        }
    }
}
