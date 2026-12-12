using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ItemWeightTweaker
{
    // Builds the uGUI pieces of the weight editor. Sprites, sizes and colors come from
    // Waltz's Clothing Tweaker 2 (CTUICanvas and SliderPreset prefabs), so both mods look the same.
    internal static class UguiKit
    {
        internal static readonly Color White = new Color(0.98f, 0.98f, 0.98f, 1f);
        internal static readonly Color Green = new Color(0.431f, 0.514f, 0.486f, 1f);
        internal static readonly Color LabelColor = new Color(0.98f, 0.98f, 0.98f, 0.93f);
        internal static readonly Color SmallLabelColor = new Color(0.68f, 0.74f, 0.72f, 0.9f);
        internal static readonly Color ResetRed = new Color(0.906f, 0.431f, 0.431f, 1f);

        private static readonly Dictionary<string, Sprite> s_sprites = new Dictionary<string, Sprite>();
        private static TMP_FontAsset s_font;

        // name: file in Resources without .png; border: left, bottom, right, top (Unity spriteBorder)
        internal static Sprite LoadSprite(string name, Vector4 border)
        {
            Sprite cached;
            if (s_sprites.TryGetValue(name, out cached) && cached != null)
                return cached;

            Sprite sprite = null;
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ItemWeightTweaker.Resources." + name + ".png"))
                {
                    if (stream != null)
                    {
                        byte[] bytes = new byte[stream.Length];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int n = stream.Read(bytes, read, bytes.Length - read);
                            if (n <= 0)
                                break;
                            read += n;
                        }
                        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (ImageConversion.LoadImage(tex, bytes))
                        {
                            tex.wrapMode = TextureWrapMode.Clamp;
                            tex.filterMode = FilterMode.Bilinear;
                            tex.hideFlags = HideFlags.HideAndDontSave;
                            sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
                            sprite.hideFlags = HideFlags.HideAndDontSave;
                            sprite.name = "IWT_" + name;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.WarnOnce("sprite-" + name, "Could not load the " + name + " sprite: " + ex.Message);
            }
            s_sprites[name] = sprite;
            return sprite;
        }

        internal static TMP_FontAsset GameFont()
        {
            if (s_font != null)
                return s_font;
            try
            {
                FontManager fm = GameManager.GetFontManager();
                if (fm != null)
                    s_font = fm.GetTMPFontForCharacterSet(Localization.GetCharacterSet());
            }
            catch (Exception ex)
            {
                ItemWeightTweakerMod.DebugWarnOnce("tmp-font", "Could not get the game's TMP font: " + ex.Message);
            }
            if (s_font == null)
            {
                // fallback, one search only
                foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (f != null)
                    {
                        s_font = f;
                        break;
                    }
                }
            }
            return s_font;
        }

        internal static RectTransform NewRect(string name, Transform parent, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.layer = parent != null ? parent.gameObject.layer : 5;
            RectTransform rt = go.AddComponent<RectTransform>();
            if (parent != null)
                rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        internal static void Stretch(RectTransform rt, Vector2 offset, Vector2 sizeDelta)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.anchoredPosition = offset;
            rt.sizeDelta = sizeDelta;
        }

        internal static Image AddImage(RectTransform rt, Sprite sprite, Image.Type type, Color color, bool raycast)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? type : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        internal static TextMeshProUGUI AddLabel(RectTransform rt, float fontSize, Color color, bool autoSize)
        {
            TextMeshProUGUI text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = GameFont();
            if (font != null)
                text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            if (autoSize)
            {
                text.enableAutoSizing = true;
                text.fontSizeMax = fontSize;
                text.fontSizeMin = Mathf.Max(8f, fontSize * 0.6f);
            }
            text.text = string.Empty;
            return text;
        }

        // Clothing Tweaker's MainButton (pencil) and ResetButton: sprite swap on hover and press.
        internal static Button IconButton(string name, Transform parent, string spriteBase, Color color, Vector3 scale, Action onClick)
        {
            RectTransform rt = NewRect(name, parent, new Vector2(47f, 52f));
            rt.localScale = scale;
            Image img = AddImage(rt, LoadSprite(spriteBase + "Off", Vector4.zero), Image.Type.Simple, color, true);
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.transition = Selectable.Transition.SpriteSwap;
            SpriteState state = new SpriteState();
            state.highlightedSprite = LoadSprite(spriteBase + "On", Vector4.zero);
            state.pressedSprite = LoadSprite(spriteBase + "Click", Vector4.zero);
            state.selectedSprite = null;
            state.disabledSprite = null;
            button.spriteState = state;
            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(onClick));
            return button;
        }

        // Clothing Tweaker's SliderPreset slider: a horizontal uGUI slider turned 90 degrees, so it fills bottom to top.
        internal static Slider VerticalSlider(string name, Transform parent, float length, bool isDefaultMarker)
        {
            RectTransform rt = NewRect(name, parent, new Vector2(length, 20f));
            rt.localRotation = Quaternion.Euler(0f, 0f, 90f);

            Slider slider = rt.gameObject.AddComponent<Slider>();
            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            slider.navigation = nav;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;

            if (!isDefaultMarker)
            {
                RectTransform bg = NewRect("Background", rt, new Vector2(length + 50f, 74f));
                AddImage(bg, LoadSprite("SliderBG", new Vector4(36f, 35f, 36f, 33f)), Image.Type.Sliced, new Color(0.98f, 0.98f, 0.98f, 0.384f), true);

                RectTransform fillArea = NewRect("Fill Area", rt, Vector2.zero);
                Stretch(fillArea, new Vector2(-5f, 1.8f), new Vector2(-20f, 0f));
                RectTransform fill = NewRect("Fill", fillArea, new Vector2(12f, -1f));
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.zero;
                fill.anchoredPosition = new Vector2(1f, 0.5f);
                AddImage(fill, LoadSprite("SliderFill", new Vector4(12f, 6f, 6f, 8f)), Image.Type.Tiled, Green, false);
                slider.fillRect = fill;
            }

            RectTransform slideArea = NewRect("Handle Slide Area", rt, Vector2.zero);
            Stretch(slideArea, Vector2.zero, new Vector2(-20f, 0f));
            RectTransform handle = NewRect("Handle", slideArea, isDefaultMarker ? new Vector2(22f, 70f) : new Vector2(35f, 70f));
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.zero;
            handle.anchoredPosition = new Vector2(0f, isDefaultMarker ? 1.3f : 1.2f);
            handle.localScale = new Vector3(0.46f, 0.46f, 0.46f);
            Image handleImg = isDefaultMarker
                ? AddImage(handle, LoadSprite("SliderDefaultMarker", Vector4.zero), Image.Type.Simple, Green, false)
                : AddImage(handle, LoadSprite("SliderHandle", new Vector4(5f, 5f, 5f, 5f)), Image.Type.Sliced, White, true);
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.transition = Selectable.Transition.ColorTint;
            slider.interactable = !isDefaultMarker;
            return slider;
        }

        // Clothing Tweaker colors the handle green while the value matches the default, white once it's changed;
        // hover and press always show white.
        internal static void SetHandleColor(Slider slider, bool atDefault)
        {
            if (slider == null)
                return;
            ColorBlock cb = slider.colors;
            Color normal = atDefault ? Green : White;
            cb.normalColor = normal;
            cb.highlightedColor = White;
            cb.pressedColor = White;
            cb.selectedColor = normal;
            cb.disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.5f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.1f;
            slider.colors = cb;
        }
    }
}
