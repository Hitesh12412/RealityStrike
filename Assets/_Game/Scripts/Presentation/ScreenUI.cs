using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RealityStrike.Presentation
{
    // Positions are in 720p reference units. The canvas expands on wider phones.
    internal sealed class ScreenUI
    {
        internal static readonly Color Ink = new Color32(5, 18, 30, 255);
        internal static readonly Color Plate = new Color32(7, 24, 38, 235);
        internal static readonly Color IceText = new Color32(222, 238, 248, 255);
        internal static readonly Color Cyan = new Color32(67, 245, 223, 255);
        internal static readonly Color Orange = new Color32(255, 132, 52, 255);
        internal static readonly Color Red = new Color32(255, 103, 88, 255);
        internal static readonly Vector2 Middle = new Vector2(.5f, .5f);
        internal static readonly Vector2 Left = new Vector2(0, .5f);
        internal static readonly Vector2 TL = new Vector2(0, 1);
        internal static readonly Vector2 TR = Vector2.one;
        internal static readonly Vector2 BR = new Vector2(1, 0);
        internal static readonly Vector2 BL = Vector2.zero;
        internal static readonly Vector2 Top = new Vector2(.5f, 1);
        internal static readonly Vector2 Bottom = new Vector2(.5f, 0);

        readonly Font body, title;
        internal ScreenUI(Font body, Font title)
        {
            this.body = body;
            this.title = title;
        }

        internal static RectTransform Rect(Transform parent, string name, Vector2 anchor,
            float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(x,y);
            return r;
        }

        internal static RectTransform Fill(Transform parent, string name)
        {
            var rt = Rect(parent, name, Middle, 0, 0, 0, 0);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            return rt;
        }

        internal static PanelShape Panel(Transform parent, string name, Vector2 anchor,
            float x, float y, float w, float h, Color color, float cut = 0, float ring = 0)
        {
            var p = Rect(parent, name, anchor, x,y,w,h).gameObject.AddComponent<PanelShape>();
            p.color = color;
            p.Cut = cut;
            p.RingWidth = ring;
            p.raycastTarget = false;
            return p;
        }

        internal Text Label(Transform parent, string text, Vector2 anchor, float x, float y,
            float w, float h, int size, Color color, bool display = false,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = Rect(parent, text.Length > 0 ? text : "Readout", anchor, x,y,w,h)
                .gameObject.AddComponent<Text>();
            t.raycastTarget = false;
            t.font = display ? title : body;
            t.fontSize = size;
            t.alignment = align;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = size;
            t.resizeTextMinSize = Mathf.Min(16,size);
            t.supportRichText = false;
            t.color = color;
            t.text = text;
            return t;
        }

        internal static Button Clickable(PanelShape p, UnityAction action)
        {
            p.raycastTarget = true;
            var b = p.gameObject.AddComponent<Button>();
            b.targetGraphic = p;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = ColorBlock.defaultColorBlock;
            colors.pressedColor = new Color(.65f, .8f, .85f);
            colors.fadeDuration = .07f;
            b.colors = colors;
            if (action != null) b.onClick.AddListener(action);
            return b;
        }

        internal Button Button(Transform parent, string text, Vector2 anchor, float x, float y,
            float w, float h, Color bg, Color fg, UnityAction action, int size = 25)
        {
            var p = Panel(parent, text, anchor, x, y, w, h, bg, 13);
            Label(p.transform, text, Middle, 0, 0, w-24, h-6, size, fg);
            return Clickable(p, action);
        }

        internal static void Dim(Transform parent)
        {
            var shade = Fill(parent, "Shade").gameObject.AddComponent<Image>();
            shade.color = new Color32(2, 12, 22, 215);
            shade.raycastTarget = true;
        }
    }
}
