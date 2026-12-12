using System;
using Il2Cpp;
using Il2CppInterop.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ItemWeightTweaker
{
    // Helpers for building NGUI widgets out of copies of the game's own widgets.
    // Same approach as Search Everything: clone a real widget, strip gameplay scripts, keep the look.
    internal static class NguiKit
    {
        internal static bool HasFont(UILabel label)
        {
            return label != null && (label.bitmapFont != null || label.trueTypeFont != null);
        }

        internal static bool IsUsable(UISprite sprite)
        {
            return sprite != null && sprite.atlas != null && !string.IsNullOrEmpty(sprite.spriteName);
        }

        internal static UILabel FindFontSource(Component searchRoot)
        {
            if (searchRoot != null)
            {
                foreach (UILabel label in searchRoot.GetComponentsInChildren<UILabel>(true))
                {
                    if (HasFont(label))
                        return label;
                }
            }
            foreach (UILabel label in Resources.FindObjectsOfTypeAll<UILabel>())
            {
                if (HasFont(label))
                    return label;
            }
            return null;
        }

        internal static GameObject NewChild(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        // Clones the label's GameObject (font, color, effects), drops its children and scripts.
        internal static UILabel CloneLabel(string name, Transform parent, UILabel source, int fontSize, Color color, UIWidget.Pivot pivot, int width, int depth)
        {
            UILabel label = null;
            if (HasFont(source))
            {
                GameObject go = Object.Instantiate(source.gameObject, parent);
                go.name = name;
                for (int i = go.transform.childCount - 1; i >= 0; i--)
                    Object.Destroy(go.transform.GetChild(i).gameObject);
                StripNonUiMonoBehaviours(go, "UILabel");
                SetLayerRecursively(go, parent.gameObject.layer);
                label = go.GetComponent<UILabel>();
            }
            if (label == null)
            {
                GameObject go = NewChild(name, parent);
                label = go.AddComponent<UILabel>();
                UILabel any = FindFontSource(null);
                if (any != null)
                {
                    label.bitmapFont = any.bitmapFont;
                    label.trueTypeFont = any.trueTypeFont;
                }
            }

            GameObject lgo = label.gameObject;
            lgo.SetActive(true);
            lgo.transform.localScale = Vector3.one;
            lgo.transform.localRotation = Quaternion.identity;
            label.SetAnchor((Transform)null);
            label.enabled = true;
            label.alpha = 1f;
            label.color = color;
            label.pivot = pivot;
            label.alignment = pivot == UIWidget.Pivot.Left ? NGUIText.Alignment.Left
                : pivot == UIWidget.Pivot.Right ? NGUIText.Alignment.Right : NGUIText.Alignment.Center;
            label.overflowMethod = UILabel.Overflow.ShrinkContent;
            label.maxLineCount = 1;
            label.fontSize = fontSize;
            label.width = Mathf.Max(8, width);
            label.height = Mathf.RoundToInt(fontSize * 1.3f);
            label.depth = depth;
            label.text = string.Empty;
            return label;
        }

        // A new sprite that uses another sprite's atlas, sprite name and type.
        internal static UIWidget CopySprite(string name, Transform parent, UISprite source, Color color, int width, int height, int depth)
        {
            GameObject go = NewChild(name, parent);
            UIWidget widget;
            if (IsUsable(source))
            {
                UISprite sprite = go.AddComponent<UISprite>();
                sprite.atlas = source.atlas;
                sprite.spriteName = source.spriteName;
                sprite.type = source.type == UIBasicSprite.Type.Filled ? UIBasicSprite.Type.Sliced : source.type;
                widget = sprite;
            }
            else
            {
                // last resort so the widget is still visible if the game sprite is missing
                UITexture tex = go.AddComponent<UITexture>();
                tex.mainTexture = Texture2D.whiteTexture;
                widget = tex;
            }
            widget.pivot = UIWidget.Pivot.Center;
            widget.color = color;
            widget.width = Mathf.Max(2, width);
            widget.height = Mathf.Max(2, height);
            widget.depth = depth;
            return widget;
        }

        internal static UISprite SpriteOn(GameObject go)
        {
            if (go == null)
                return null;
            UISprite sprite = go.GetComponent<UISprite>();
            if (IsUsable(sprite))
                return sprite;
            foreach (UISprite child in go.GetComponentsInChildren<UISprite>(true))
            {
                if (IsUsable(child))
                    return child;
            }
            return null;
        }

        internal static void StripNonUiMonoBehaviours(GameObject root, params string[] allowedTypeNames)
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null)
                    continue;
                string typeName = behaviour.GetIl2CppType().Name;
                bool allowed = false;
                for (int i = 0; i < allowedTypeNames.Length; i++)
                {
                    if (typeName == allowedTypeNames[i])
                    {
                        allowed = true;
                        break;
                    }
                }
                if (!allowed)
                    Object.DestroyImmediate(behaviour);
            }
        }

        internal static void SetLayerRecursively(GameObject obj, int layer)
        {
            obj.layer = layer;
            int childCount = obj.transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = obj.transform.GetChild(i);
                if (child != null)
                    SetLayerRecursively(child.gameObject, layer);
            }
        }

        internal static void SetClick(GameObject go, Action onClick)
        {
            UIEventListener listener = go.GetComponent<UIEventListener>() ?? go.AddComponent<UIEventListener>();
            listener.onClick = DelegateSupport.ConvertDelegate<UIEventListener.VoidDelegate>(new Action<GameObject>(_ => onClick()));
        }

        // Rect (center x/y, width, height) of the widgets under content, in relativeTo's local space.
        internal static bool TryGetLocalRect(Transform relativeTo, Transform content, out Rect rect)
        {
            rect = default;
            if (relativeTo == null || content == null || !content.gameObject.activeInHierarchy)
                return false;
            Bounds b = NGUIMath.CalculateRelativeWidgetBounds(relativeTo, content);
            if (b.size.x < 10f || b.size.y < 10f)
                return false;
            rect = new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
            return true;
        }
    }

    // A clickable game-style button: a clone of a real game button, or a plain sprite and label if none was found.
    internal sealed class GameButton
    {
        internal GameObject Root;
        internal int Width;
        internal int Height;
        private UILabel[] m_Labels;
        private UIButton[] m_Buttons;
        private Collider[] m_Colliders;
        private bool m_Enabled = true;
        private string m_Text;

        private static readonly Color FallbackBack = new Color(0.16f, 0.18f, 0.19f, 1f);

        // template: a game button GameObject to clone, or null for the fallback look.
        internal static GameButton Create(string name, Transform parent, GameObject template, UILabel fontSource, UISprite fallbackSprite, int width, int height, bool keepTemplateSize, int depthBase, Action onClick)
        {
            GameButton b = new GameButton();
            GameObject go = null;
            if (template != null)
            {
                try
                {
                    go = Object.Instantiate(template, parent);
                    NguiKit.StripNonUiMonoBehaviours(go, "UIButton", "UIButtonColor", "UISprite", "UILabel", "UIWidget", "UITexture", "UIButtonScale", "UIButtonOffset");
                    if (go.GetComponentsInChildren<UIWidget>(true).Length == 0)
                    {
                        Object.Destroy(go);
                        go = null;
                    }
                }
                catch (Exception ex)
                {
                    ItemWeightTweakerMod.DebugWarnOnce("clone-" + name, "Could not copy a game button for " + name + ": " + ex.Message);
                    if (go != null)
                        Object.Destroy(go);
                    go = null;
                }
            }

            if (go != null)
            {
                go.name = name;
                NguiKit.SetLayerRecursively(go, parent.gameObject.layer);
                go.SetActive(true);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;

                int minDepth = int.MaxValue;
                foreach (UIWidget w in go.GetComponentsInChildren<UIWidget>(true))
                {
                    w.gameObject.SetActive(true);
                    w.alpha = 1f;
                    w.SetAnchor((Transform)null);
                    minDepth = Mathf.Min(minDepth, w.depth);
                }
                if (minDepth == int.MaxValue)
                    minDepth = 0;

                Bounds tb = NGUIMath.CalculateRelativeWidgetBounds(go.transform, go.transform, true);
                int tw = Mathf.Max(8, Mathf.RoundToInt(tb.size.x));
                int th = Mathf.Max(8, Mathf.RoundToInt(tb.size.y));
                Vector3 tc = tb.center;

                if (keepTemplateSize)
                {
                    // icon buttons (arrows): scale the whole clone to the wanted height
                    float s = height / (float)th;
                    go.transform.localScale = new Vector3(s, s, 1f);
                    width = Mathf.RoundToInt(tw * s);
                }
                int dw = width - tw;
                int dh = height - th;
                if (!keepTemplateSize)
                {
                    foreach (UIWidget w in go.GetComponentsInChildren<UIWidget>(true))
                    {
                        if (w.TryCast<UILabel>() != null)
                            continue;
                        w.width = Mathf.Max(2, w.width + dw);
                        w.height = Mathf.Max(2, w.height + dh);
                    }
                }

                foreach (UIWidget w in go.GetComponentsInChildren<UIWidget>(true))
                    w.depth = depthBase + (w.depth - minDepth);

                foreach (UIButton button in go.GetComponentsInChildren<UIButton>(true))
                {
                    if (button.onClick != null)
                        button.onClick.Clear();
                }

                b.m_Labels = go.GetComponentsInChildren<UILabel>(true);
                foreach (UILabel label in b.m_Labels)
                {
                    label.overflowMethod = UILabel.Overflow.ShrinkContent;
                    label.maxLineCount = 1;
                    if (!keepTemplateSize)
                        label.width = Mathf.Max(8, width - Mathf.RoundToInt(height * 0.5f));
                }

                // keep the game's own collider setup so hover and press colors work, resized with the button
                Collider[] existing = go.GetComponentsInChildren<Collider>(true);
                if (existing.Length == 0)
                {
                    BoxCollider box = go.AddComponent<BoxCollider>();
                    box.center = new Vector3(tc.x, tc.y, 0f);
                    box.size = keepTemplateSize ? new Vector3(tw, th, 1f) : new Vector3(width, height, 1f);
                    if (go.GetComponent<UIButton>() == null)
                    {
                        UIButton rootButton = go.AddComponent<UIButton>();
                        UIWidget first = go.GetComponentInChildren<UISprite>(true);
                        rootButton.tweenTarget = first != null ? first.gameObject : null;
                    }
                }
                else if (!keepTemplateSize)
                {
                    foreach (Collider c in existing)
                    {
                        BoxCollider box = c.TryCast<BoxCollider>();
                        if (box != null)
                            box.size = new Vector3(Mathf.Max(4f, box.size.x + dw), Mathf.Max(4f, box.size.y + dh), box.size.z);
                    }
                }
            }
            else
            {
                go = NguiKit.NewChild(name, parent);
                UIWidget bg = NguiKit.CopySprite("BG", go.transform, fallbackSprite, FallbackBack, width, height, depthBase);
                UILabel label = NguiKit.CloneLabel("Label", go.transform, fontSource, Mathf.Max(10, Mathf.RoundToInt(height * 0.45f)), Color.white, UIWidget.Pivot.Center, width - 8, depthBase + 2);
                b.m_Labels = new UILabel[] { label };
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(width, height, 1f);
                UIButton button = go.AddComponent<UIButton>();
                button.tweenTarget = bg.gameObject;
                button.hover = new Color(0.30f, 0.33f, 0.35f, 1f);
                button.pressed = new Color(0.40f, 0.43f, 0.45f, 1f);
                button.disabledColor = new Color(0.12f, 0.13f, 0.14f, 0.6f);
            }

            b.Root = go;
            b.Width = width;
            b.Height = height;
            b.m_Buttons = go.GetComponentsInChildren<UIButton>(true);
            b.m_Colliders = go.GetComponentsInChildren<Collider>(true);
            Action click = () =>
            {
                if (!b.m_Enabled)
                    return;
                GameAudioManager.PlayGUIButtonClick();
                onClick();
            };
            for (int i = 0; i < b.m_Colliders.Length; i++)
                NguiKit.SetClick(b.m_Colliders[i].gameObject, click);
            // start from the normal look, whatever state the copied button was in
            b.m_Enabled = false;
            b.SetEnabled(true);
            return b;
        }

        internal void SetText(string text)
        {
            if (m_Labels == null || text == m_Text)
                return;
            m_Text = text;
            for (int i = 0; i < m_Labels.Length; i++)
            {
                if (m_Labels[i] != null)
                    m_Labels[i].text = text;
            }
        }

        internal void SetEnabled(bool enabled)
        {
            if (enabled == m_Enabled)
                return;
            m_Enabled = enabled;
            if (m_Colliders != null)
            {
                for (int i = 0; i < m_Colliders.Length; i++)
                {
                    if (m_Colliders[i] != null)
                        m_Colliders[i].enabled = enabled;
                }
            }
            if (m_Buttons != null)
            {
                for (int i = 0; i < m_Buttons.Length; i++)
                {
                    if (m_Buttons[i] != null)
                        m_Buttons[i].SetState(enabled ? UIButtonColor.State.Normal : UIButtonColor.State.Disabled, true);
                }
            }
            if (m_Labels != null)
            {
                for (int i = 0; i < m_Labels.Length; i++)
                {
                    if (m_Labels[i] != null)
                        m_Labels[i].alpha = enabled ? 1f : 0.4f;
                }
            }
        }

        internal void SetPosition(float x, float y)
        {
            if (Root != null)
                Root.transform.localPosition = new Vector3(Mathf.Round(x), Mathf.Round(y), 0f);
        }
    }
}
