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

        // Food counts as ineligible while SCALE FOOD WEIGHT is off, so it gets no pencil or editor, like liquids.
        private static bool IsShownFor(GearItem gi)
        {
            if (gi == null || !WeightScaler.IsEligible(gi))
                return false;
            return WeightScaler.ScaleFoodWeight || WeightScaler.GetCategory(gi) != WeightCategory.Food;
        }

        private static void SetSelected(GearItem gi)
        {
            // The editor stays open when you click another item; save the previous change first.
            if (s_popupOpen)
                OverrideStore.SaveIfDirty();
            s_selected = gi;
            s_selectedPtr = gi == null ? IntPtr.Zero : gi.Pointer;
            s_selectedEligible = IsShownFor(gi);
            s_key = gi == null ? null : WeightScaler.GetKey(gi);
            s_textDirty = true;
            s_layoutDirty = true;
        }

        internal static void MarkTextDirty()
        {
            s_textDirty = true;
        }

        internal static void OnSceneChange(string sceneName)
        {
            s_popupOpen = false;
            s_prebuildPending = IsGameplayScene(sceneName);
            Panel = null;
            s_selected = null;
            s_selectedPtr = IntPtr.Zero;
            s_selectedEligible = false;
            HideAll();
        }

        internal static void Tick()
        {
            if (s_prebuildPending)
                TryPrebuild();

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

            // Settings can change while the inventory is open, for example SCALE FOOD WEIGHT.
            if (s_selected != null && s_textDirty)
                s_selectedEligible = IsShownFor(s_selected);

            // Clothing, bottles, food with SCALE FOOD WEIGHT off, etc.: hide everything but leave the editor
            // "open" so it comes back on the next eligible item.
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
                s_percent = WeightScaler.GetEffectivePercent(gi);

                ItemWeight normal = WeightScaler.GetNormalWeight(gi);
                ItemWeight current = gi.GetItemWeightKG(false);

                s_valueText = IntBackedUnitExtensions.ToFormattedStringWithUnits(current, 2u);
                s_percentText = s_percent + "%";
                if (s_hasOverride)
                    s_sourceText = "ITEM SETTING";
                else
                    s_sourceText = WeightScaler.GetCategoryName(category).ToUpperInvariant() + "\nCATEGORY";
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
                    UguiKit.SetHandleColor(s_slider, !s_hasOverride);
                }
                if (s_defaultMarker != null)
                {
                    s_defaultMarker.minValue = 0f;
                    s_defaultMarker.maxValue = steps;
                    s_defaultMarker.SetValueWithoutNotify(ToStep(s_categoryPercent, min));
                }
            }
            finally
            {
                s_suppressSlider = false;
            }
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
            if (s_suppressSlider || s_slider == null)
                return;
            int percent = WeightScaler.ClampPercent(WeightScaler.MinPercent + Mathf.RoundToInt(value) * StepPercent);
            if (percent == s_percent)
                return;
            GameAudioManager.PlayGUISlider();
            ChangePercent(percent);
        }

        // ---- building ----

        // The canvas is DontDestroyOnLoad, so once it's built it survives scene changes.
        private static bool s_prebuildPending;
        private static float s_nextFontCheckAt;

        private static bool IsGameplayScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || sceneName == "Boot" || sceneName == "Empty")
                return false;
            return !sceneName.StartsWith("MainMenu", StringComparison.OrdinalIgnoreCase);
        }

        // Builds the hidden editor once the gameplay scene's inventory panel and font are ready,
        // so the first inventory open doesn't pay for it.
        private static void TryPrebuild()
        {
            if (s_root != null)
            {
                s_prebuildPending = false;
                return;
            }
            try
            {
                if (GameManager.IsMainMenuActive() || InterfaceManager.IsPanelLoadingEnabledOrLoading())
                    return;
                Panel_Inventory panel;
                if (!InterfaceManager.TryGetPanel<Panel_Inventory>(out panel) || panel == null)
                    return;
                // Without the game font the labels would keep TMP's default, so wait for it. The lookup can
                // fall back to scanning loaded fonts, so only retry it now and then.
                if (Time.unscaledTime < s_nextFontCheckAt)
                    return;
                if (UguiKit.GameFont() == null)
                {
                    s_nextFontCheckAt = Time.unscaledTime + 1f;
                    return;
                }
            }
            catch (Exception)
            {
                return;
            }
            if (EnsureBuilt())
            {
                s_prebuildPending = false;
                HideAll();
                ItemWeightTweakerMod.DebugLog("Weight editor prebuilt after scene load.");
            }
        }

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
            s_sourceLabel = UguiKit.AddLabel(UguiKit.NewRect("Source", s_editor, new Vector2(ColumnWidth, 36f)), 15f, UguiKit.SmallLabelColor, true);
            s_sourceLabel.enableWordWrapping = true;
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

        // Fixed column on the right side of the item area, same for every item:
        // pencil, reset icon under it, weight icon, fixed-height slider, weight, %, source, normal weight.
        // Horizontally it's right of the description label's full wrap width (and the stats box), never on the text.
        // Vertically it runs from just under the item title down to above the ADD TO RADIAL row.
        private const float ColumnWidth = 120f;
        private const float SliderLength = 170f;

        private static void Layout()
        {
            if (s_root == null)
                return;
            EnsureEventSystem();

            float scale = RefHeight / Mathf.Max(1, Screen.height);
            Rect desc;
            Rect title;
            Rect area;
            bool haveDesc = TryGetWidgetRect(GetPage() != null ? GetPage().m_ItemDescLabel : null, scale, out desc);
            bool haveTitle = TryGetWidgetRect(GetPage() != null ? GetPage().m_ItemNameLabel : null, scale, out title);
            bool haveArea = TryGetObjectRect(Panel != null ? Panel.m_ItemDescriptionGameObject : null, scale, out area);
            if (!haveDesc || !haveTitle)
            {
                // widgets not ready yet, try again next frame
                return;
            }
            s_layoutDirty = false;

            // horizontal: past the description's max width and the stats box, inside the item area
            float leftBound = desc.xMax;
            Rect box;
            bool haveBox = TryGetStatsBoxRect(scale, out box);
            if (haveBox)
                leftBound = Mathf.Max(leftBound, box.xMax);
            float areaRight = haveArea ? area.xMax : leftBound + ColumnWidth + 40f;
            float columnLeft = leftBound + 10f;
            float width = ColumnWidth;
            if (columnLeft + width > areaRight - 4f)
            {
                // narrow column squeezed into the right margin
                columnLeft = Mathf.Max(leftBound + 4f, areaRight - 4f - ColumnWidth);
                width = Mathf.Max(70f, areaRight - 4f - columnLeft);
            }
            float x = columnLeft + width * 0.5f;

            // vertical: start under the title, end above ADD TO RADIAL (worst case: just above the stats box)
            float top = title.yMin - 14f;
            float bottom;
            Rect radial;
            if (TryGetRadialRowRect(scale, out radial))
                bottom = radial.yMax + 16f;
            else if (haveBox)
                bottom = box.yMax + 20f;
            else
                bottom = top - 470f;

            float pencilY = top - 26f;
            float resetY = pencilY - ButtonSpacing;
            float iconY = resetY - 26f - 8f - 48f;
            float sliderTop = iconY - 48f - 8f;

            // fixed slider length, only shortened if this screen's fixed space really can't fit it
            float fixedBelow = 8f + 30f + 22f + 36f + 20f;
            float length = Mathf.Min(SliderLength, Mathf.Max(90f, sliderTop - fixedBelow - bottom));
            float sliderCenter = sliderTop - length * 0.5f;
            float valueY = sliderTop - length - 8f - 15f;
            float percentY = valueY - 15f - 11f;
            float sourceY = percentY - 11f - 18f;
            float normalY = sourceY - 18f - 10f;

            Place(s_pencil.transform, new Vector2(x, pencilY));
            Place(s_reset.transform, new Vector2(x, resetY));
            if (s_badge != null)
                Place(s_badge.transform, new Vector2(x, pencilY - 26f - 12f));

            s_editor.anchoredPosition = new Vector2(Mathf.Round(x), 0f);
            SetLocalY(s_icon != null ? s_icon.rectTransform : null, iconY);
            SetSliderLength(s_slider, length, sliderCenter);
            SetSliderLength(s_defaultMarker, length, sliderCenter);
            SetLocalY(s_valueLabel != null ? s_valueLabel.rectTransform : null, valueY);
            SetLocalY(s_percentLabel != null ? s_percentLabel.rectTransform : null, percentY);
            SetLocalY(s_sourceLabel != null ? s_sourceLabel.rectTransform : null, sourceY);
            SetLocalY(s_normalLabel != null ? s_normalLabel.rectTransform : null, normalY);
            SetLabelWidth(s_sourceLabel, width);
            SetLabelWidth(s_normalLabel, width);
            SetLabelWidth(s_valueLabel, width + 20f);
            SetLabelWidth(s_percentLabel, width);

            ItemWeightTweakerMod.DebugLog("Weight editor layout: column x " + x + " width " + width + ", top " + top + ", bottom " + bottom
                + ", slider " + length + ", desc " + desc + ", title " + title + ", area " + (haveArea ? area.ToString() : "none")
                + ", stats box " + (haveBox ? box.ToString() : "none") + " (" + Screen.width + "x" + Screen.height + ").");
        }

        private static ItemDescriptionPage GetPage()
        {
            return Panel != null ? Panel.m_ItemDescriptionPage : null;
        }

        private static void SetLabelWidth(TextMeshProUGUI label, float width)
        {
            if (label != null)
                label.rectTransform.sizeDelta = new Vector2(Mathf.Round(width), label.rectTransform.sizeDelta.y);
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

        private static bool TryGetWidgetRect(UIWidget widget, float scale, out Rect rect)
        {
            rect = default;
            try
            {
                if (widget == null)
                    return false;
                Camera cam = NGUITools.FindCameraForLayer(widget.gameObject.layer);
                Rect screen;
                if (cam == null || !TryGetScreenRect(widget, cam, out screen))
                    return false;
                Vector2 min = ToCanvas(screen.min, scale);
                Vector2 max = ToCanvas(screen.max, scale);
                rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                return true;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("widget-rect", "Could not measure an inventory label: " + ex.Message);
                return false;
            }
        }

        private static bool TryGetObjectRect(GameObject go, float scale, out Rect rect)
        {
            rect = default;
            try
            {
                if (go == null || !go.activeInHierarchy)
                    return false;
                Camera cam = NGUITools.FindCameraForLayer(go.layer);
                if (cam == null)
                    return false;
                Bounds b = NGUIMath.CalculateAbsoluteWidgetBounds(go.transform);
                Vector3 a = cam.WorldToScreenPoint(b.min);
                Vector3 c = cam.WorldToScreenPoint(b.max);
                Vector2 min = ToCanvas(new Vector2(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y)), scale);
                Vector2 max = ToCanvas(new Vector2(Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y)), scale);
                rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                return rect.width > 20f && rect.height > 20f;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ADD TO RADIAL row, only when it's shown for this item; its position is the same whenever it's shown.
        private static bool TryGetRadialRowRect(float scale, out Rect rect)
        {
            rect = default;
            ItemDescriptionPage page = GetPage();
            if (page == null)
                return false;
            // include it while hidden so tools without the row get the same bottom as items that show it
            GameObject fav = page.m_FavoriteObject;
            if (fav != null && TryGetWidgetRect(fav.GetComponent<UIWidget>(), scale, out rect))
                return true;
            if (fav != null)
            {
                foreach (UIWidget w in fav.GetComponentsInChildren<UIWidget>(true))
                {
                    if (TryGetWidgetRect(w, scale, out rect))
                        return true;
                }
            }
            return TryGetWidgetRect(page.m_FavoriteLabel, scale, out rect);
        }

        // The dark rounded box with the item's condition and weight: the smallest sprite in the item description
        // that contains the weight label and is clearly wider than it.
        private static bool TryGetStatsBoxRect(float scale, out Rect rect)
        {
            rect = default;
            try
            {
                ItemDescriptionPage page = GetPage();
                if (page == null)
                    return false;
                UIWidget label = page.m_ItemWeightLabel;
                if (label == null || !label.gameObject.activeInHierarchy)
                    label = page.m_ItemConditionLabel;
                Rect labelRect;
                if (!TryGetWidgetRect(label, scale, out labelRect))
                    return false;

                Rect best = default;
                float bestArea = float.MaxValue;
                foreach (UISprite sprite in page.GetComponentsInChildren<UISprite>(false))
                {
                    if (sprite == null || !sprite.enabled || sprite.alpha <= 0.01f)
                        continue;
                    Rect r;
                    if (!TryGetWidgetRect(sprite, scale, out r))
                        continue;
                    if (!r.Contains(labelRect.center) || r.width < labelRect.width * 2f || r.height > 1080f * 0.3f)
                        continue;
                    float a = r.width * r.height;
                    if (a < bestArea)
                    {
                        bestArea = a;
                        best = r;
                    }
                }
                if (bestArea == float.MaxValue)
                    return false;
                rect = best;
                return true;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("stats-box", "Could not find the item's stats box: " + ex.Message);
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
