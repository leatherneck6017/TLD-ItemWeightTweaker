using System;
using Il2Cpp;
using Il2CppTLD.IntBackedUnit;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ItemWeightTweaker
{
    // Pencil button and weight editor on the inventory screen, in the style of Waltz's Clothing Tweaker:
    // a uGUI overlay canvas with a pencil next to the item's stats box, a red reset icon under it while editing,
    // and one vertical weight slider above them.
    // Panel tracking follows Clothing Tweaker: Panel_Inventory.Enable and Update postfixes.
    internal static class InventoryUI
    {
        private const int StepPercent = 5;
        private const float RefHeight = 1080f;
        private const float ButtonSpacing = 59f;

        internal static Panel_Inventory Panel;

        private static GearItem s_selected;
        private static IntPtr s_selectedPtr = IntPtr.Zero;
        private static bool s_selectedEligible;
        private static bool s_popupOpen;

        // Rebuilt when the selection or value changes, never per frame.
        private static bool s_textDirty = true;
        private static string s_valueText = string.Empty;
        private static string s_percentText = string.Empty;
        private static string s_sourceText = string.Empty;
        private static string s_normalText = string.Empty;
        private static int s_percent = 100;
        private static int s_categoryPercent = 100;
        private static bool s_hasOverride;
        private static bool s_foodScalingOff;
        private static string s_key;

        // uGUI objects, created once per session and reused.
        private static GameObject s_root;
        private static RectTransform s_rootRect;
        private static Button s_pencil;
        private static Button s_reset;
        private static RectTransform s_editor;
        private static Image s_icon;
        private static Slider s_slider;
        private static Slider s_defaultMarker;
        private static TextMeshProUGUI s_valueLabel;
        private static TextMeshProUGUI s_percentLabel;
        private static TextMeshProUGUI s_sourceLabel;
        private static TextMeshProUGUI s_normalLabel;
        private static TextMeshProUGUI s_badge;
        private static bool s_badgeShown;
        private static bool s_suppressSlider;
        private static bool s_layoutDirty = true;
        private static float s_retryBuildAt;
        private static bool s_rootShown;
        private static bool s_editorShown;
        private static int s_screenW;
        private static int s_screenH;

        internal static void OnPanelEnable(Panel_Inventory panel, bool enable)
        {
            Panel = panel;
            if (!enable)
            {
                ClosePopup();
                SetSelected(null);
                HideAll();
            }
            s_layoutDirty = true;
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
            // The editor stays open when you click another item; save the previous change first.
            if (s_popupOpen)
                OverrideStore.SaveIfDirty();
            s_selected = gi;
            s_selectedPtr = gi == null ? IntPtr.Zero : gi.Pointer;
            s_selectedEligible = gi != null && WeightScaler.IsEligible(gi);
            s_key = gi == null ? null : WeightScaler.GetKey(gi);
            s_textDirty = true;
            s_layoutDirty = true;
        }

        internal static void MarkTextDirty()
        {
            s_textDirty = true;
        }

        internal static void OnSceneChange()
        {
            s_popupOpen = false;
            Panel = null;
            s_selected = null;
            s_selectedPtr = IntPtr.Zero;
            s_selectedEligible = false;
            HideAll();
        }

        internal static void Tick()
        {
            if (Panel == null)
            {
                HideAll();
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
                HideAll();
                return;
            }

            if (!WeightScaler.Enabled)
            {
                if (s_popupOpen)
                    ClosePopup();
                HideAll();
                return;
            }

            // Clothing, bottles, etc.: hide everything but leave the editor "open" so it comes back
            // on the next eligible item.
            if (s_selected == null || !s_selectedEligible)
            {
                HideAll();
                return;
            }

            if (!EnsureBuilt())
                return;

            if (Screen.width != s_screenW || Screen.height != s_screenH)
            {
                s_screenW = Screen.width;
                s_screenH = Screen.height;
                s_layoutDirty = true;
            }
            if (s_textDirty)
            {
                RebuildText();
                ApplyToWidgets();
            }
            if (s_layoutDirty)
                Layout();

            SetShown(true, s_popupOpen);
            ReleaseFocusAfterClick();
        }

        // uGUI keeps the last clicked control selected and would move the slider with A/D or the arrow keys.
        private static void ReleaseFocusAfterClick()
        {
            // only on the frame the mouse is released, so this costs nothing the rest of the time
            if (!Input.GetMouseButtonUp(0))
                return;
            EventSystem es = EventSystem.current;
            if (es == null)
                return;
            GameObject selected = es.currentSelectedGameObject;
            if (selected == null)
                return;
            if ((s_slider != null && selected == s_slider.gameObject)
                || (s_pencil != null && selected == s_pencil.gameObject)
                || (s_reset != null && selected == s_reset.gameObject))
                es.SetSelectedGameObject(null);
        }

        private static void SetShown(bool root, bool editor)
        {
            if (s_root == null)
            {
                s_rootShown = s_editorShown = false;
                return;
            }
            if (editor != s_editorShown)
            {
                if (s_editor != null)
                    s_editor.gameObject.SetActive(editor);
                if (s_reset != null)
                    s_reset.gameObject.SetActive(editor);
                s_editorShown = editor;
            }
            bool badge = !editor && s_percent < WeightScaler.MaxPercent;
            if (badge != s_badgeShown && s_badge != null)
            {
                s_badge.gameObject.SetActive(badge);
                s_badgeShown = badge;
            }
            if (root != s_rootShown)
            {
                s_root.SetActive(root);
                s_rootShown = root;
            }
        }

        private static void HideAll()
        {
            if (s_rootShown)
                SetShown(false, s_editorShown);
        }

        private static void ClosePopup()
        {
            if (!s_popupOpen)
                return;
            s_popupOpen = false;
            OverrideStore.SaveIfDirty();
            WeightRefresh.RefreshInventoryPanel(true);
        }

        private static void OnPencil()
        {
            GameAudioManager.PlayGUIButtonClick();
            if (s_popupOpen)
            {
                ClosePopup();
            }
            else
            {
                s_popupOpen = true;
                s_textDirty = true;
                s_layoutDirty = true;
            }
        }

        // Back to 100% (normal weight). On an item whose category is already 100% this just clears its own setting.
        private static void OnReset()
        {
            if (s_foodScalingOff)
                return;
            GameAudioManager.PlayGUIButtonClick();
            ChangePercent(WeightScaler.MaxPercent);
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

                s_valueText = IntBackedUnitExtensions.ToFormattedStringWithUnits(current, 2u);
                s_percentText = s_percent + "%";
                if (s_foodScalingOff)
                    s_sourceText = "SCALE FOOD WEIGHT IS OFF";
                else if (s_hasOverride)
                    s_sourceText = "ITEM SETTING";
                else
                    s_sourceText = "USING " + WeightScaler.GetCategoryName(category).ToUpperInvariant() + " CATEGORY SETTING";
                s_normalText = "NORMAL " + IntBackedUnitExtensions.ToFormattedStringWithUnits(normal, 2u).ToUpperInvariant();
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("rebuild-text", "Could not read the selected item's weight: " + ex.Message);
            }
        }

        private static void ApplyToWidgets()
        {
            if (s_root == null)
                return;
            int min = WeightScaler.MinPercent;
            int max = WeightScaler.MaxPercent;
            int steps = Mathf.Max(1, (max - min) / StepPercent);

            if (s_valueLabel != null)
                s_valueLabel.text = s_valueText;
            if (s_percentLabel != null)
                s_percentLabel.text = s_percentText;
            if (s_sourceLabel != null)
                s_sourceLabel.text = s_sourceText;
            if (s_normalLabel != null)
                s_normalLabel.text = s_normalText;
            if (s_badge != null)
                s_badge.text = s_percentText;

            s_suppressSlider = true;
            try
            {
                if (s_slider != null)
                {
                    s_slider.minValue = 0f;
                    s_slider.maxValue = steps;
                    s_slider.SetValueWithoutNotify(ToStep(s_percent, min));
                    s_slider.interactable = !s_foodScalingOff;
                    UguiKit.SetHandleColor(s_slider, !s_hasOverride || s_foodScalingOff);
                }
                if (s_defaultMarker != null)
                {
                    s_defaultMarker.minValue = 0f;
                    s_defaultMarker.maxValue = steps;
                    s_defaultMarker.SetValueWithoutNotify(ToStep(s_foodScalingOff ? max : s_categoryPercent, min));
                }
            }
            finally
            {
                s_suppressSlider = false;
            }
            if (s_icon != null)
                s_icon.color = s_foodScalingOff ? new Color(UguiKit.Green.r, UguiKit.Green.g, UguiKit.Green.b, 0.4f) : UguiKit.Green;
            if (s_reset != null)
                s_reset.interactable = !s_foodScalingOff;
        }

        private static float ToStep(int percent, int min)
        {
            return Mathf.Max(0, Mathf.RoundToInt((percent - min) / (float)StepPercent));
        }

        // Like Clothing Tweaker, a value equal to the default (here the category percentage) means "no tweak":
        // the per-item setting is removed instead of saved.
        private static void ChangePercent(int percent)
        {
            GearItem gi = s_selected;
            string key = s_key;
            if (gi == null || string.IsNullOrEmpty(key))
                return;
            if (WeightScaler.GetCategory(gi) == WeightCategory.Food && !WeightScaler.ScaleFoodWeight)
                return;
            percent = WeightScaler.ClampPercent(percent);
            int categoryPercent = WeightScaler.GetCategoryPercent(WeightScaler.GetCategory(gi));
            int existing;
            bool hasOverride = OverrideStore.TryGet(key, out existing);

            if (percent == categoryPercent)
            {
                if (!hasOverride)
                {
                    RebuildText();
                    ApplyToWidgets();
                    return;
                }
                WeightRefresh.ApplyChange(() => OverrideStore.Remove(key), "reset " + key + " to category");
                ItemWeightTweakerMod.DebugLog(key + ": per-item setting removed, using the category setting.");
            }
            else
            {
                if (hasOverride && existing == percent)
                    return;
                WeightRefresh.ApplyChange(() => OverrideStore.Set(key, percent), key + " set to " + percent + "%");
                ItemWeightTweakerMod.DebugLog(key + ": weight set to " + percent + "%.");
            }
            RebuildText();
            ApplyToWidgets();
        }

        private static void OnSliderChanged(float value)
        {
            if (s_suppressSlider || s_slider == null || s_foodScalingOff)
                return;
            int percent = WeightScaler.ClampPercent(WeightScaler.MinPercent + Mathf.RoundToInt(value) * StepPercent);
            if (percent == s_percent)
                return;
            GameAudioManager.PlayGUISlider();
            ChangePercent(percent);
        }

        // ---- building ----

        private static bool EnsureBuilt()
        {
            if (s_root != null)
                return true;
            if (Time.unscaledTime < s_retryBuildAt)
                return false;
            try
            {
                Build();
                s_textDirty = true;
                s_layoutDirty = true;
                return true;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.WarnOnce("ui-build", "Could not build the weight editor, retrying in a few seconds: " + ex);
                if (s_root != null)
                    Object.Destroy(s_root);
                s_root = null;
                s_rootShown = s_editorShown = false;
                s_retryBuildAt = Time.unscaledTime + 10f;
                return false;
            }
        }

        private static void Build()
        {
            EnsureEventSystem();

            // Same canvas setup as Clothing Tweaker's CTUICanvas, matched to height so 32:9 keeps the same size.
            s_root = new GameObject("ItemWeightTweakerCanvas");
            s_root.layer = 5;
            Object.DontDestroyOnLoad(s_root);
            Canvas canvas = s_root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -2;
            CanvasScaler scaler = s_root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, RefHeight);
            scaler.matchWidthOrHeight = 1f;
            s_root.AddComponent<GraphicRaycaster>();
            s_rootRect = s_root.GetComponent<RectTransform>();

            s_pencil = UguiKit.IconButton("PencilButton", s_root.transform, "MainButton", UguiKit.White, new Vector3(1.1f, 1f, 1f), OnPencil);
            s_reset = UguiKit.IconButton("ResetButton", s_root.transform, "ResetButton", UguiKit.ResetRed, new Vector3(1f, 0.909f, 0.909f), OnReset);

            s_editor = UguiKit.NewRect("WeightEditor", s_root.transform, new Vector2(220f, 500f));

            RectTransform icon = UguiKit.NewRect("Icon", s_editor, new Vector2(128f, 128f));
            icon.localScale = new Vector3(0.75f, 0.75f, 0.75f);
            s_icon = UguiKit.AddImage(icon, UguiKit.LoadSprite("Weight", Vector4.zero), Image.Type.Simple, UguiKit.Green, false);

            // default marker first so the real slider draws and clicks on top of it
            s_defaultMarker = UguiKit.VerticalSlider("CategoryMarker", s_editor, 260f, true);
            s_slider = UguiKit.VerticalSlider("WeightSlider", s_editor, 260f, false);
            s_slider.onValueChanged.AddListener(Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction<float>>(new Action<float>(OnSliderChanged)));

            s_valueLabel = UguiKit.AddLabel(UguiKit.NewRect("Value", s_editor, new Vector2(200f, 34f)), 28f, UguiKit.LabelColor, true);
            s_percentLabel = UguiKit.AddLabel(UguiKit.NewRect("Percent", s_editor, new Vector2(200f, 24f)), 20f, UguiKit.LabelColor, true);
            s_sourceLabel = UguiKit.AddLabel(UguiKit.NewRect("Source", s_editor, new Vector2(210f, 20f)), 15f, UguiKit.SmallLabelColor, true);
            s_normalLabel = UguiKit.AddLabel(UguiKit.NewRect("Normal", s_editor, new Vector2(210f, 20f)), 15f, UguiKit.SmallLabelColor, true);

            // the item's percentage under the pencil while the editor is closed, like the old EDIT WEIGHT (60%) button
            s_badge = UguiKit.AddLabel(UguiKit.NewRect("PercentBadge", s_root.transform, new Vector2(60f, 22f)), 16f, UguiKit.SmallLabelColor, true);
            s_badge.gameObject.SetActive(false);
            s_badgeShown = false;

            s_editor.gameObject.SetActive(false);
            s_reset.gameObject.SetActive(false);
            s_root.SetActive(false);
            s_rootShown = s_editorShown = false;
            ItemWeightTweakerMod.DebugLog("Weight editor built (font: " + (UguiKit.GameFont() != null ? UguiKit.GameFont().name : "none") + ").");
        }

        // Clothing Tweaker adds these to the main camera for its uGUI canvas; only add them if nothing else has.
        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;
            Camera cam = GameManager.GetMainCamera();
            if (cam == null)
                cam = Camera.main;
            GameObject host = cam != null ? cam.gameObject : null;
            if (host == null)
            {
                host = new GameObject("ItemWeightTweakerEventSystem");
                Object.DontDestroyOnLoad(host);
            }
            if (host.GetComponent<EventSystem>() == null)
                host.AddComponent<EventSystem>();
            if (host.GetComponent<StandaloneInputModule>() == null)
                host.AddComponent<StandaloneInputModule>();
        }

        // ---- placement ----

        // Pencil just right of the item's stats box (condition and weight), top-aligned with it, reset icon under it,
        // and the editor column directly above the pencil.
        private static void Layout()
        {
            s_layoutDirty = false;
            if (s_root == null)
                return;
            EnsureEventSystem();

            float scale = RefHeight / Mathf.Max(1, Screen.height);
            Vector2 pencil;
            Rect box;
            if (TryGetStatsBoxScreenRect(out box))
            {
                Vector2 topRight = ToCanvas(new Vector2(box.xMax, box.yMax), scale);
                pencil = new Vector2(topRight.x + 8f + 26f, topRight.y - 26f);
            }
            else
            {
                // Clothing Tweaker's fixed spot in the 16:9 area: 121.5 left of the right edge, 239 below center
                pencil = new Vector2(960f - 121.5f, -239f);
            }
            Place(s_pencil.transform, pencil);
            Place(s_reset.transform, new Vector2(pencil.x, pencil.y - ButtonSpacing));
            if (s_badge != null)
                Place(s_badge.transform, new Vector2(pencil.x, pencil.y - 26f - 12f));

            // Stack the column upward from just above the pencil.
            float bottom = pencil.y + 26f + 10f;
            float normalY = bottom + 10f;
            float sourceY = normalY + 20f;
            float percentY = sourceY + 26f;
            float valueY = percentY + 28f;
            float sliderBottom = valueY + 17f + 26f;

            float length = 260f;
            float descBottom;
            if (TryGetDescriptionBottom(pencil.x, scale, out descBottom))
            {
                // keep the icon below the item description text
                float room = descBottom - 12f - sliderBottom - 20f - 96f;
                length = Mathf.Clamp(room, 140f, 260f);
            }
            float sliderCenter = sliderBottom + length * 0.5f;
            float iconY = sliderBottom + length + 20f + 48f;

            s_editor.anchoredPosition = new Vector2(Mathf.Round(pencil.x), 0f);
            SetLocalY(s_normalLabel != null ? s_normalLabel.rectTransform : null, normalY);
            SetLocalY(s_sourceLabel != null ? s_sourceLabel.rectTransform : null, sourceY);
            SetLocalY(s_percentLabel != null ? s_percentLabel.rectTransform : null, percentY);
            SetLocalY(s_valueLabel != null ? s_valueLabel.rectTransform : null, valueY);
            SetSliderLength(s_slider, length, sliderCenter);
            SetSliderLength(s_defaultMarker, length, sliderCenter);
            SetLocalY(s_icon != null ? s_icon.rectTransform : null, iconY);

            ItemWeightTweakerMod.DebugLog("Weight editor layout: pencil " + pencil + ", slider length " + length + " (" + Screen.width + "x" + Screen.height + ").");
        }

        private static void SetSliderLength(Slider slider, float length, float centerY)
        {
            if (slider == null)
                return;
            RectTransform rt = slider.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(length, 20f);
            rt.anchoredPosition = new Vector2(0f, Mathf.Round(centerY));
            Transform bg = rt.Find("Background");
            if (bg != null)
                bg.GetComponent<RectTransform>().sizeDelta = new Vector2(length + 50f, 74f);
        }

        private static void SetLocalY(RectTransform rt, float y)
        {
            if (rt != null)
                rt.anchoredPosition = new Vector2(0f, Mathf.Round(y));
        }

        private static void Place(Transform t, Vector2 pos)
        {
            RectTransform rt = t.GetComponent<RectTransform>();
            if (rt != null)
                rt.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
        }

        private static Vector2 ToCanvas(Vector2 screen, float scale)
        {
            return new Vector2((screen.x - Screen.width * 0.5f) * scale, (screen.y - Screen.height * 0.5f) * scale);
        }

        // The dark rounded box with the item's condition and weight: the smallest sprite in the item description
        // that contains the weight label and is clearly wider than it.
        private static bool TryGetStatsBoxScreenRect(out Rect rect)
        {
            rect = default;
            try
            {
                ItemDescriptionPage page = Panel != null ? Panel.m_ItemDescriptionPage : null;
                if (page == null)
                    return false;
                UIWidget label = page.m_ItemWeightLabel;
                if (label == null || !label.gameObject.activeInHierarchy)
                    label = page.m_ItemConditionLabel;
                if (label == null || !label.gameObject.activeInHierarchy)
                    return false;
                Camera cam = NGUITools.FindCameraForLayer(label.gameObject.layer);
                if (cam == null)
                    return false;
                Rect labelRect;
                if (!TryGetScreenRect(label, cam, out labelRect))
                    return false;

                Rect best = default;
                float bestArea = float.MaxValue;
                foreach (UISprite sprite in page.GetComponentsInChildren<UISprite>(false))
                {
                    if (sprite == null || !sprite.enabled || sprite.alpha <= 0.01f)
                        continue;
                    Rect r;
                    if (!TryGetScreenRect(sprite, cam, out r))
                        continue;
                    if (!r.Contains(labelRect.center) || r.width < labelRect.width * 2f || r.height > Screen.height * 0.3f)
                        continue;
                    float area = r.width * r.height;
                    if (area < bestArea)
                    {
                        bestArea = area;
                        best = r;
                    }
                }
                if (bestArea < float.MaxValue)
                {
                    rect = best;
                    return true;
                }

                // no box sprite found: use the condition and weight labels themselves
                Rect other;
                UIWidget condition = page.m_ItemConditionLabel;
                if (condition != null && condition.gameObject.activeInHierarchy && TryGetScreenRect(condition, cam, out other))
                    labelRect = Rect.MinMaxRect(Mathf.Min(labelRect.xMin, other.xMin), Mathf.Min(labelRect.yMin, other.yMin), Mathf.Max(labelRect.xMax, other.xMax), Mathf.Max(labelRect.yMax, other.yMax));
                float pad = labelRect.height * 0.5f;
                rect = Rect.MinMaxRect(labelRect.xMin - pad, labelRect.yMin - pad, labelRect.xMax + pad, labelRect.yMax + pad);
                return true;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("stats-box", "Could not find the item's stats box, using a fixed spot: " + ex.Message);
                return false;
            }
        }

        // Bottom of the item description text, if it reaches over the editor column.
        private static bool TryGetDescriptionBottom(float columnX, float scale, out float bottom)
        {
            bottom = 0f;
            try
            {
                ItemDescriptionPage page = Panel != null ? Panel.m_ItemDescriptionPage : null;
                UILabel desc = page != null ? page.m_ItemDescLabel : null;
                if (desc == null || !desc.gameObject.activeInHierarchy)
                    return false;
                Camera cam = NGUITools.FindCameraForLayer(desc.gameObject.layer);
                Rect r;
                if (cam == null || !TryGetScreenRect(desc, cam, out r))
                    return false;
                Vector2 min = ToCanvas(r.min, scale);
                Vector2 max = ToCanvas(r.max, scale);
                if (max.x < columnX - 110f || min.x > columnX + 110f)
                    return false;
                bottom = min.y;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool TryGetScreenRect(UIWidget widget, Camera cam, out Rect rect)
        {
            rect = default;
            Vector3[] corners = widget.worldCorners;
            if (corners == null || corners.Length < 4)
                return false;
            Vector3 a = cam.WorldToScreenPoint(corners[0]);
            Vector3 b = cam.WorldToScreenPoint(corners[2]);
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return rect.width > 2f && rect.height > 2f;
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
