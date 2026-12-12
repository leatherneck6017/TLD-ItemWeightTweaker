using System;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTLD.IntBackedUnit;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ItemWeightTweaker
{
    // EDIT WEIGHT button and weight editor on the inventory screen, built from the game's own NGUI widgets.
    // Panel tracking follows Clothing Tweaker: Panel_Inventory.Enable and Update postfixes.
    internal static class InventoryUI
    {
        private const int StepPercent = 5;

        internal static Panel_Inventory Panel;

        private static GearItem s_selected;
        private static IntPtr s_selectedPtr = IntPtr.Zero;
        private static bool s_selectedEligible;
        private static bool s_popupOpen;

        // Rebuilt when the selection or value changes, never per frame.
        private static bool s_textDirty = true;
        private static string s_title = string.Empty;
        private static string s_normalText = string.Empty;
        private static string s_newText = string.Empty;
        private static string s_sourceText = string.Empty;
        private static string s_buttonText = "EDIT WEIGHT";
        private static int s_percent = 100;
        private static int s_categoryPercent = 100;
        private static bool s_hasOverride;
        private static bool s_foodScalingOff;
        private static string s_key;

        // NGUI widgets, created once per inventory panel and reused.
        private static GameObject s_root;
        private static IntPtr s_ownerPtr = IntPtr.Zero;
        private static GameObject s_popup;
        private static GameButton s_editButton;
        private static GameButton s_decreaseButton;
        private static GameButton s_increaseButton;
        private static GameButton s_categoryButton;
        private static GameButton s_fullButton;
        private static GameButton s_closeButton;
        private static UILabel s_titleLabel;
        private static UILabel s_sourceLabel;
        private static UILabel s_normalLabel;
        private static UILabel s_newLabel;
        private static UILabel s_minLabel;
        private static UILabel s_maxLabel;
        private static UISlider s_slider;
        private static BoxCollider s_sliderCollider;
        private static UIWidget s_sliderFill;
        private static bool s_suppressSlider;
        private static bool s_layoutDirty = true;
        private static float s_retryBuildAt;
        private static bool s_rootShown;
        private static bool s_popupShown;
        private static bool s_editShown;

        // Sizes in the inventory's NGUI units, picked at build time from the game's labels.
        private static int s_popupWidth;
        private static int s_popupHeight;
        private static int s_gap;

        private static Color s_bodyColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        private static Color s_highlightColor = new Color(0.45f, 0.8f, 0.75f, 1f);
        private static Color s_lighterColor = new Color(0.55f, 0.85f, 0.45f, 1f);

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
            DestroyUI();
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

            // Clothing, bottles, etc.: hide the editor but leave it "open" so it comes back
            // on the next eligible item.
            if (s_selected == null || !s_selectedEligible)
            {
                HideAll();
                return;
            }

            if (!EnsureBuilt())
                return;

            if (s_textDirty)
            {
                RebuildText();
                ApplyToWidgets();
            }
            if (s_layoutDirty)
                Layout();

            SetShown(true, s_popupOpen, !s_popupOpen);
        }

        private static void SetShown(bool root, bool popup, bool edit)
        {
            if (s_root == null)
            {
                s_rootShown = s_popupShown = s_editShown = false;
                return;
            }
            if (popup != s_popupShown && s_popup != null)
            {
                s_popup.SetActive(popup);
                s_popupShown = popup;
            }
            if (edit != s_editShown && s_editButton != null && s_editButton.Root != null)
            {
                s_editButton.Root.SetActive(edit);
                s_editShown = edit;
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
                SetShown(false, s_popupShown, s_editShown);
        }

        private static void ClosePopup()
        {
            if (!s_popupOpen)
                return;
            s_popupOpen = false;
            OverrideStore.SaveIfDirty();
            WeightRefresh.RefreshInventoryPanel(true);
        }

        private static void OpenPopup()
        {
            s_popupOpen = true;
            s_textDirty = true;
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
                string categoryName = WeightScaler.GetCategoryName(category).ToUpperInvariant();
                s_title = name.ToUpperInvariant();
                s_normalText = "NORMAL WEIGHT: " + IntBackedUnitExtensions.ToFormattedStringWithUnits(normal, 2u).ToUpperInvariant();
                s_newText = "NEW WEIGHT: " + IntBackedUnitExtensions.ToFormattedStringWithUnits(current, 2u).ToUpperInvariant() + "  (" + s_percent + "%)";
                if (s_foodScalingOff)
                    s_sourceText = "SCALE FOOD WEIGHT IS OFF (VANILLA WEIGHT)";
                else if (s_hasOverride)
                    s_sourceText = "ITEM SETTING (" + categoryName + " IS " + s_categoryPercent + "%)";
                else
                    s_sourceText = "USING " + categoryName + " CATEGORY SETTING";
                s_buttonText = s_percent < WeightScaler.MaxPercent ? "EDIT WEIGHT (" + s_percent + "%)" : "EDIT WEIGHT";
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

            s_editButton?.SetText(s_buttonText);
            SetLabel(s_titleLabel, s_title);
            SetLabel(s_sourceLabel, s_sourceText);
            if (s_sourceLabel != null)
                s_sourceLabel.color = s_hasOverride && !s_foodScalingOff ? s_highlightColor : s_bodyColor;
            SetLabel(s_normalLabel, s_normalText);
            SetLabel(s_newLabel, s_newText);
            if (s_newLabel != null)
                s_newLabel.color = s_percent < max ? s_lighterColor : s_bodyColor;
            SetLabel(s_minLabel, min + "%");
            SetLabel(s_maxLabel, max + "%");

            if (s_slider != null)
            {
                s_suppressSlider = true;
                try
                {
                    s_slider.numberOfSteps = (max - min) / StepPercent + 1;
                    s_slider.value = max > min ? Mathf.Clamp01((s_percent - min) / (float)(max - min)) : 1f;
                }
                finally
                {
                    s_suppressSlider = false;
                }
            }
            if (s_sliderCollider != null)
                s_sliderCollider.enabled = !s_foodScalingOff;
            if (s_sliderFill != null)
                s_sliderFill.alpha = s_foodScalingOff ? 0.35f : 1f;

            s_decreaseButton?.SetEnabled(!s_foodScalingOff && s_percent > min);
            s_increaseButton?.SetEnabled(!s_foodScalingOff && s_percent < max);
            s_categoryButton?.SetText("CATEGORY (" + s_categoryPercent + "%)");
            s_categoryButton?.SetEnabled(!s_foodScalingOff && s_hasOverride);
            s_fullButton?.SetText("SET TO " + max + "%");
            s_fullButton?.SetEnabled(!s_foodScalingOff);
            s_closeButton?.SetText("CLOSE");
        }

        private static void SetLabel(UILabel label, string text)
        {
            if (label != null)
                label.text = text;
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
            RebuildText();
            ApplyToWidgets();
        }

        private static void OnSliderChanged()
        {
            if (s_suppressSlider || s_slider == null || s_foodScalingOff)
                return;
            int min = WeightScaler.MinPercent;
            int steps = (WeightScaler.MaxPercent - min) / StepPercent;
            int snapped = WeightScaler.ClampPercent(min + Mathf.RoundToInt(s_slider.value * steps) * StepPercent);
            if (snapped == s_percent)
                return;
            GameAudioManager.PlayGUISlider();
            ChangePercent(snapped, false);
        }

        private static void Step(int direction)
        {
            int target = s_percent + direction * StepPercent;
            // land on the 5% grid even if a setting was saved off it
            target = Mathf.RoundToInt(target / (float)StepPercent) * StepPercent;
            ChangePercent(target, false);
        }

        // ---- building ----

        private static bool EnsureBuilt()
        {
            if (s_root != null && Panel != null && s_ownerPtr == Panel.Pointer)
                return true;
            if (s_root != null || s_ownerPtr != IntPtr.Zero)
                DestroyUI();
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
                ItemWeightTweakerMod.WarnOnce("ui-build", "Could not build the Edit Weight controls, retrying in a few seconds: " + ex);
                DestroyUI();
                s_retryBuildAt = Time.unscaledTime + 10f;
                return false;
            }
        }

        private static void DestroyUI()
        {
            if (s_root != null)
                Object.Destroy(s_root);
            s_root = null;
            s_ownerPtr = IntPtr.Zero;
            s_popup = null;
            s_editButton = s_decreaseButton = s_increaseButton = null;
            s_categoryButton = s_fullButton = s_closeButton = null;
            s_titleLabel = s_sourceLabel = s_normalLabel = s_newLabel = s_minLabel = s_maxLabel = null;
            s_slider = null;
            s_sliderCollider = null;
            s_sliderFill = null;
            s_rootShown = s_popupShown = s_editShown = false;
        }

        private static void Build()
        {
            Panel_Inventory panel = Panel;
            Transform parent = panel.transform;
            ItemDescriptionPage page = panel.m_ItemDescriptionPage;

            // Fonts and colors from the item description: name for the title, description text for the rest.
            UILabel nameSource = page != null ? page.m_ItemNameLabel : null;
            UILabel bodySource = page != null ? page.m_ItemDescLabel : null;
            UILabel anyFont = NguiKit.HasFont(bodySource) ? bodySource : NguiKit.FindFontSource(panel);
            if (!NguiKit.HasFont(bodySource))
                bodySource = anyFont;
            if (!NguiKit.HasFont(nameSource))
                nameSource = anyFont;

            int fs = bodySource != null ? Mathf.Clamp(bodySource.fontSize, 12, 28) : 18;
            int titleFs = nameSource != null ? Mathf.Clamp(nameSource.fontSize, fs, Mathf.RoundToInt(fs * 1.5f)) : fs + 4;
            if (bodySource != null)
                s_bodyColor = Opaque(bodySource.color);
            Color titleColor = nameSource != null ? Opaque(nameSource.color) : Color.white;
            if (page != null)
            {
                s_highlightColor = Opaque(page.m_BlueGreenColor);
                s_lighterColor = Opaque(page.m_CompareColorBetter);
            }

            int rowH = Mathf.RoundToInt(fs * 1.45f);
            int titleH = Mathf.RoundToInt(titleFs * 1.35f);
            int pad = Mathf.RoundToInt(fs * 0.9f);
            s_gap = Mathf.Max(4, Mathf.RoundToInt(fs * 0.5f));
            int sliderH = Mathf.RoundToInt(fs * 1.7f);

            Rect desc;
            Rect pic;
            bool haveDesc = TryGetDescRect(out desc);
            bool havePic = TryGetPictureRect(out pic);
            float colWidth = haveDesc ? desc.width : havePic ? pic.width : fs * 26f;
            s_popupWidth = Mathf.RoundToInt(Mathf.Clamp(colWidth, fs * 20f, fs * 34f));

            // Game sprites: the dark box behind the category weight for the background,
            // the carry capacity bar for the frame and the weight bar.
            UISprite bgSource = NguiKit.SpriteOn(panel.m_CategoryWeightBG);
            if (bgSource == null && page != null)
                bgSource = NguiKit.SpriteOn(page.m_BGNormal);
            UISprite outlineSource = NguiKit.IsUsable(panel.m_CapacityBarOutline) ? panel.m_CapacityBarOutline : null;
            UISprite fillSource = NguiKit.IsUsable(panel.m_CapacityBarSprite) ? panel.m_CapacityBarSprite : null;
            Color fillColor = Opaque(panel.m_CapacityNormalColor);
            if (fillColor.r + fillColor.g + fillColor.b < 0.1f)
                fillColor = Color.white;

            GameObject buttonTemplate = FindButtonTemplate(panel);
            int btnH = Mathf.RoundToInt(fs * 2.2f);
            if (buttonTemplate != null)
            {
                Bounds tb = NGUIMath.CalculateRelativeWidgetBounds(buttonTemplate.transform, buttonTemplate.transform, true);
                if (tb.size.y > 4f)
                    btnH = Mathf.RoundToInt(Mathf.Clamp(tb.size.y, fs * 1.6f, fs * 3f));
            }
            GameObject decreaseTemplate;
            GameObject increaseTemplate;
            FindArrowTemplates(out decreaseTemplate, out increaseTemplate);

            s_root = NguiKit.NewChild("ItemWeightTweakerUI", parent);
            s_ownerPtr = panel.Pointer;
            // own panel so it draws above the inventory's widgets, including the item picture
            UIPanel uiPanel = s_root.AddComponent<UIPanel>();
            uiPanel.depth = HighestPanelDepth(panel) + 5;

            // closed state: one game button
            int editW = Mathf.RoundToInt(fs * 11f);
            s_editButton = GameButton.Create("EditWeightButton", s_root.transform, buttonTemplate, anyFont, bgSource, editW, btnH, false, 20, OpenPopup);
            s_editButton.SetText(s_buttonText);

            // open state: the editor box
            s_popup = NguiKit.NewChild("WeightEditor", s_root.transform);
            int w = s_popupWidth;
            int h = pad + titleH + rowH * 3 + s_gap + sliderH + s_gap + btnH + pad;
            s_popupHeight = h;
            float left = -w * 0.5f + pad;
            float right = w * 0.5f - pad;
            int inner = w - pad * 2;

            Color bgColor = bgSource != null ? Opaque(bgSource.color) : new Color(0.1f, 0.11f, 0.12f, 1f);
            NguiKit.CopySprite("Background", s_popup.transform, bgSource, bgColor, w, h, 0);
            if (outlineSource != null && outlineSource.type == UIBasicSprite.Type.Sliced)
                NguiKit.CopySprite("Frame", s_popup.transform, outlineSource, Opaque(outlineSource.color), w, h, 1);

            float y = h * 0.5f - pad;
            s_titleLabel = NguiKit.CloneLabel("Title", s_popup.transform, nameSource, titleFs, titleColor, UIWidget.Pivot.Left, inner, 30);
            Place(s_titleLabel, left, y - titleH * 0.5f);
            y -= titleH;
            s_sourceLabel = NguiKit.CloneLabel("Source", s_popup.transform, bodySource, fs, s_bodyColor, UIWidget.Pivot.Left, inner, 30);
            Place(s_sourceLabel, left, y - rowH * 0.5f);
            y -= rowH;
            s_normalLabel = NguiKit.CloneLabel("NormalWeight", s_popup.transform, bodySource, fs, s_bodyColor, UIWidget.Pivot.Left, inner, 30);
            Place(s_normalLabel, left, y - rowH * 0.5f);
            y -= rowH;
            s_newLabel = NguiKit.CloneLabel("NewWeight", s_popup.transform, bodySource, fs, s_bodyColor, UIWidget.Pivot.Left, inner, 30);
            Place(s_newLabel, left, y - rowH * 0.5f);
            y -= rowH + s_gap;

            // slider row: 25%  <  ======  >  100%
            float rowY = y - sliderH * 0.5f;
            int endLabelW = Mathf.RoundToInt(fs * 3.2f);
            s_minLabel = NguiKit.CloneLabel("Min", s_popup.transform, bodySource, fs, s_bodyColor, UIWidget.Pivot.Left, endLabelW, 30);
            Place(s_minLabel, left, rowY);
            s_maxLabel = NguiKit.CloneLabel("Max", s_popup.transform, bodySource, fs, s_bodyColor, UIWidget.Pivot.Right, endLabelW, 30);
            Place(s_maxLabel, right, rowY);

            int arrowH = Mathf.RoundToInt(sliderH * 0.9f);
            s_decreaseButton = GameButton.Create("Decrease", s_popup.transform, decreaseTemplate, anyFont, bgSource, arrowH, arrowH, decreaseTemplate != null, 20, () => Step(-1));
            s_increaseButton = GameButton.Create("Increase", s_popup.transform, increaseTemplate, anyFont, bgSource, arrowH, arrowH, increaseTemplate != null, 20, () => Step(1));
            if (decreaseTemplate == null)
                s_decreaseButton.SetText("<");
            if (increaseTemplate == null)
                s_increaseButton.SetText(">");
            float decX = left + endLabelW + s_decreaseButton.Width * 0.5f;
            float incX = right - endLabelW - s_increaseButton.Width * 0.5f;
            s_decreaseButton.SetPosition(decX, rowY);
            s_increaseButton.SetPosition(incX, rowY);

            float barLeft = decX + s_decreaseButton.Width * 0.5f + s_gap;
            float barRight = incX - s_increaseButton.Width * 0.5f - s_gap;
            int barW = Mathf.Max(fs * 4, Mathf.RoundToInt(barRight - barLeft));
            int barH = Mathf.Max(6, Mathf.RoundToInt(fs * 0.6f));
            BuildSlider(outlineSource, fillSource, fillColor, (barLeft + barRight) * 0.5f, rowY, barW, barH, sliderH);
            y -= sliderH + s_gap;

            // buttons row
            int bw = (inner - s_gap * 2) / 3;
            float by = y - btnH * 0.5f;
            s_categoryButton = GameButton.Create("CategoryButton", s_popup.transform, buttonTemplate, anyFont, bgSource, bw, btnH, false, 20, () => ChangePercent(s_categoryPercent, true));
            s_fullButton = GameButton.Create("FullWeightButton", s_popup.transform, buttonTemplate, anyFont, bgSource, bw, btnH, false, 20, () => ChangePercent(WeightScaler.MaxPercent, false));
            s_closeButton = GameButton.Create("CloseButton", s_popup.transform, buttonTemplate, anyFont, bgSource, bw, btnH, false, 20, ClosePopup);
            s_categoryButton.SetPosition(left + bw * 0.5f, by);
            s_fullButton.SetPosition(left + bw * 1.5f + s_gap, by);
            s_closeButton.SetPosition(left + bw * 2.5f + s_gap * 2, by);

            s_popup.SetActive(false);
            s_editButton.Root.SetActive(false);
            s_root.SetActive(false);
            s_rootShown = s_popupShown = s_editShown = false;

            ItemWeightTweakerMod.DebugLog("Edit Weight controls built (button template: " + (buttonTemplate != null ? buttonTemplate.name : "none")
                + ", arrows: " + (decreaseTemplate != null ? decreaseTemplate.name : "none")
                + ", background: " + (bgSource != null ? bgSource.spriteName : "none") + ", font size " + fs + ").");
        }

        private static void BuildSlider(UISprite outlineSource, UISprite fillSource, Color fillColor, float x, float y, int barW, int barH, int hitH)
        {
            GameObject bar = NguiKit.NewChild("WeightBar", s_popup.transform);
            bar.transform.localPosition = new Vector3(Mathf.Round(x), Mathf.Round(y), 0f);
            Color track = outlineSource != null ? Opaque(outlineSource.color) : new Color(0.25f, 0.27f, 0.28f, 1f);
            NguiKit.CopySprite("Track", bar.transform, outlineSource, track, barW, barH, 10);
            int inset = outlineSource != null ? Mathf.Max(1, barH / 5) : 0;
            s_sliderFill = NguiKit.CopySprite("Fill", bar.transform, fillSource, fillColor, barW - inset * 2, barH - inset * 2, 11);

            s_sliderCollider = bar.AddComponent<BoxCollider>();
            s_sliderCollider.size = new Vector3(barW + barH * 2, Mathf.Max(hitH, barH * 3), 1f);

            s_slider = bar.AddComponent<UISlider>();
            s_slider.foregroundWidget = s_sliderFill;
            s_slider.fillDirection = UIProgressBar.FillDirection.LeftToRight;
            s_slider.numberOfSteps = (WeightScaler.MaxPercent - WeightScaler.MinPercent) / StepPercent + 1;
            EventDelegate.Add(s_slider.onChange, DelegateSupport.ConvertDelegate<EventDelegate.Callback>(new Action(OnSliderChanged)));
        }

        // A text button like ACTIONS, DROP or BACK: the object a GenericButtonMouseSpawner spawned, or its prefab.
        private static GameObject FindButtonTemplate(Panel_Inventory panel)
        {
            GameObject prefab = null;
            foreach (GenericButtonMouseSpawner spawner in panel.GetComponentsInChildren<GenericButtonMouseSpawner>(true))
            {
                if (spawner == null)
                    continue;
                GameObject spawned = spawner.m_SpawnedObject;
                if (spawned != null && spawned.GetComponentInChildren<UIButton>(true) != null && spawned.GetComponentInChildren<UILabel>(true) != null)
                    return spawned;
                if (prefab == null && spawner.m_Prefab != null)
                    prefab = spawner.m_Prefab;
            }
            return prefab;
        }

        // The arrow buttons from the game's quantity picker (drop / transfer some of a stack).
        private static void FindArrowTemplates(out GameObject decrease, out GameObject increase)
        {
            decrease = null;
            increase = null;
            try
            {
                if (!InterfaceManager.IsPanelLoaded<Panel_PickUnits>())
                    return;
                Panel_PickUnits pick = InterfaceManager.GetPanel<Panel_PickUnits>();
                if (pick == null || pick.m_ButtonDecrease == null || pick.m_ButtonIncrease == null)
                    return;
                if (pick.m_ButtonDecrease.GetComponentInChildren<UIWidget>(true) == null)
                    return;
                decrease = pick.m_ButtonDecrease;
                increase = pick.m_ButtonIncrease;
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("arrow-template", "Could not find the quantity picker arrows, using plain ones: " + ex.Message);
                decrease = null;
                increase = null;
            }
        }

        private static int HighestPanelDepth(Panel_Inventory panel)
        {
            int depth = 0;
            foreach (UIPanel p in panel.GetComponentsInParent<UIPanel>(true))
            {
                if (p != null)
                    depth = Mathf.Max(depth, p.depth);
            }
            foreach (UIPanel p in panel.GetComponentsInChildren<UIPanel>(true))
            {
                if (p != null)
                    depth = Mathf.Max(depth, p.depth);
            }
            return depth;
        }

        // ---- placement ----

        private static bool TryGetDescRect(out Rect rect)
        {
            rect = default;
            GameObject desc = Panel != null ? Panel.m_ItemDescriptionGameObject : null;
            return desc != null && NguiKit.TryGetLocalRect(Panel.transform, desc.transform, out rect);
        }

        private static bool TryGetPictureRect(out Rect rect)
        {
            rect = default;
            if (Panel == null)
                return false;
            GearItemCoverflow coverflow = Panel.m_GearItemCoverflow;
            if (coverflow == null || coverflow.m_Texture == null)
                return false;
            return NguiKit.TryGetLocalRect(Panel.transform, coverflow.m_Texture.transform, out rect);
        }

        // Both states sit at the bottom of the item picture, right above the condition and weight line,
        // so the weight the game shows there updates in view while you edit.
        private static void Layout()
        {
            s_layoutDirty = false;
            if (s_root == null || Panel == null)
                return;
            try
            {
                Rect desc;
                Rect pic;
                bool haveDesc = TryGetDescRect(out desc);
                bool havePic = TryGetPictureRect(out pic);

                float centerX;
                float rightX;
                if (haveDesc)
                {
                    centerX = desc.center.x;
                    rightX = desc.xMax;
                }
                else if (havePic)
                {
                    centerX = pic.center.x;
                    rightX = pic.xMax;
                }
                else
                {
                    // right-hand column of the inventory screen
                    centerX = s_popupWidth * 0.75f;
                    rightX = centerX + s_popupWidth * 0.5f;
                }

                float bottom;
                if (havePic)
                    bottom = pic.yMin;
                else if (haveDesc)
                    bottom = desc.yMin + desc.height * 0.3f;
                else
                    bottom = -s_popupHeight * 0.5f;

                if (s_popup != null)
                    s_popup.transform.localPosition = new Vector3(Mathf.Round(centerX), Mathf.Round(bottom + s_gap + s_popupHeight * 0.5f), 0f);
                if (s_editButton != null)
                    s_editButton.SetPosition(rightX - s_gap - s_editButton.Width * 0.5f, bottom + s_gap + s_editButton.Height * 0.5f);

                ItemWeightTweakerMod.DebugLog("Edit Weight layout: description " + (haveDesc ? desc.ToString() : "not found")
                    + ", picture " + (havePic ? pic.ToString() : "not found") + ".");
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("layout", "Could not place the Edit Weight controls: " + ex.Message);
            }
        }

        private static void Place(UIWidget widget, float x, float y)
        {
            if (widget != null)
                widget.transform.localPosition = new Vector3(Mathf.Round(x), Mathf.Round(y), 0f);
        }

        private static Color Opaque(Color c)
        {
            c.a = 1f;
            return c;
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
