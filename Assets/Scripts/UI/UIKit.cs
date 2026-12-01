using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Tiny helpers for building uGUI from code.</summary>
public static class UIKit
{
    public static readonly Vector2 C = new Vector2(0.5f, 0.5f);
    static Font font;
    static Sprite circle;

    public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

    public static Sprite Circle
    {
        get
        {
            if (circle) return circle;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return circle = Sprite.Create(tex, new Rect(0, 0, size, size), C, 100);
        }
    }

    public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Centered(Transform parent, string name, Vector2 pos, Vector2 size) =>
        Rect(parent, name, C, C, C, pos, size);

    public static Image Image(Transform parent, string name, Color c, Vector2 aMin, Vector2 aMax, Vector2 pivot,
        Vector2 pos, Vector2 size, Sprite sprite = null)
    {
        var img = Rect(parent, name, aMin, aMax, pivot, pos, size).gameObject.AddComponent<Image>();
        img.color = c; img.sprite = sprite;
        return img;
    }

    public static Image CImage(Transform parent, string name, Color c, Vector2 pos, Vector2 size, Sprite sprite = null) =>
        Image(parent, name, c, C, C, C, pos, size, sprite);

    public static Image Stretch(Transform parent, string name, Color c) =>
        Image(parent, name, c, Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero);

    public static Text Label(Transform parent, string text, int size, TextAnchor align, Color c,
        Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta, bool outline = false)
    {
        var t = Rect(parent, "Text", aMin, aMax, pivot, pos, sizeDelta).gameObject.AddComponent<Text>();
        t.font = Font; t.text = text; t.fontSize = size; t.alignment = align; t.color = c;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (outline)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.8f); o.effectDistance = new Vector2(2, -2);
        }
        return t;
    }

    public static Text CLabel(Transform parent, string text, int size, Color c, Vector2 pos, Vector2 sizeDelta, bool outline = false) =>
        Label(parent, text, size, TextAnchor.MiddleCenter, c, C, C, C, pos, sizeDelta, outline);

    public static Button Button(Transform parent, string label, int fontSize, Color bg, Vector2 aMin, Vector2 aMax,
        Vector2 pivot, Vector2 pos, Vector2 size, UnityAction onClick, Sprite sprite = null)
    {
        var img = Image(parent, label.Replace("\n", " ") + " Button", bg, aMin, aMax, pivot, pos, size, sprite);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.35f);
        b.colors = colors;
        if (onClick != null) b.onClick.AddListener(onClick);
        Label(img.transform, label, fontSize, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, C,
            Vector2.zero, Vector2.zero, true);
        return b;
    }

    public static Button CButton(Transform parent, string label, int fontSize, Color bg, Vector2 pos, Vector2 size,
        UnityAction onClick, Sprite sprite = null) =>
        Button(parent, label, fontSize, bg, C, C, C, pos, size, onClick, sprite);

    /// <summary>Forwards pointer events from a graphic to callbacks.</summary>
    public static PointerRelay Relay(GameObject go, Action<PointerEventData> down, Action<PointerEventData> drag,
        Action<PointerEventData> up = null)
    {
        var r = go.AddComponent<PointerRelay>();
        r.onDown = down; r.onDrag = drag; r.onUp = up;
        return r;
    }
}
