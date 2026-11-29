using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fargolar
{
    /// <summary>
    /// Koddan arayüz kurmak için küçük yardımcılar. Görsel stil belirlenmediği için
    /// arayüz geçici; stil belirlenince prefab tabanlı arayüze geçilecek.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color PanelColor = new Color(0.11f, 0.10f, 0.09f, 0.90f);
        public static readonly Color ButtonColor = new Color(0.33f, 0.27f, 0.19f, 1f);
        public static readonly Color ButtonActiveColor = new Color(0.72f, 0.52f, 0.20f, 1f);
        public static readonly Color TextColor = new Color(0.96f, 0.93f, 0.86f, 1f);
        public static readonly Color MutedTextColor = new Color(0.78f, 0.74f, 0.66f, 1f);

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Panel(string name, Transform parent, Color color, bool raycast = true)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return rt;
        }

        public static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, FontStyles style = FontStyles.Normal)
        {
            var rt = Rect("Metin", parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = TextColor;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string label, UnityAction onClick, float height = 52f, float width = -1f)
        {
            var rt = Panel("Buton: " + label, parent, ButtonColor);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = rt.GetComponent<Image>();
            btn.colors = ColorBlock.defaultColorBlock;
            btn.onClick.AddListener(onClick);

            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            if (width > 0f)
            {
                le.minWidth = width;
                le.preferredWidth = width;
            }
            else
            {
                le.flexibleWidth = 1f;
            }

            var t = Text(rt, label, 24f, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, 8f, 4f);
            return btn;
        }

        public static TextMeshProUGUI LabelOf(Button button) => button.GetComponentInChildren<TextMeshProUGUI>();

        public static void SetActiveLook(Button button, bool active)
        {
            if (button.targetGraphic is Image img) img.color = active ? ButtonActiveColor : ButtonColor;
        }

        public static VerticalLayoutGroup VLayout(GameObject go, int padding, float spacing, TextAnchor align = TextAnchor.UpperLeft)
        {
            var l = go.AddComponent<VerticalLayoutGroup>();
            l.padding = new RectOffset(padding, padding, padding, padding);
            l.spacing = spacing;
            l.childAlignment = align;
            l.childControlWidth = true;
            l.childControlHeight = true;
            l.childForceExpandWidth = true;
            l.childForceExpandHeight = false;
            return l;
        }

        public static HorizontalLayoutGroup HLayout(GameObject go, int padding, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var l = go.AddComponent<HorizontalLayoutGroup>();
            l.padding = new RectOffset(padding, padding, padding, padding);
            l.spacing = spacing;
            l.childAlignment = align;
            l.childControlWidth = true;
            l.childControlHeight = true;
            l.childForceExpandWidth = false;
            l.childForceExpandHeight = false;
            return l;
        }

        public static void FitHeight(GameObject go)
        {
            var f = go.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
