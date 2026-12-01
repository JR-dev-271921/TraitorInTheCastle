using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public enum CandyStyle { Gold, Blue, Green, Red, Navy }

/// <summary>
/// The game's UI style (Docs/ArtStyle.md → UI): Lilita One text (white, navy stroke + drop shadow), chunky candy
/// buttons (7 px navy border, ~38 px corners, vertical gradient, darker inner bottom edge, gloss on the top third,
/// 10 px solid navy shadow, press = move down 8 px), translucent navy pills, gradient cards and ribbons.
/// Everything uses one sprite atlas (Resources/UI/UIAtlas) so screens batch well.
/// Layout units: CanvasScaler 2400×1080 "Expand" (the reference mock-ups × 1.2).
/// </summary>
public static class Candy
{
    public static readonly Color Navy = H("14112a");
    public static readonly Color NavyGlass = new Color(0.078f, 0.067f, 0.165f, 0.62f);
    public static readonly Color GoldText = H("ffd84a");
    public static readonly Color[] SeasonCard = { H("9a6cff"), H("6b3fe0") };
    public static readonly Color[] QuestCard = { H("40368f"), H("251d61") };
    public static readonly Color[] PanelNavy = { H("3a3190"), H("2a2270") };
    public static readonly Vector2 RefResolution = new Vector2(2400, 1080);
    public const float Border = 7f, ShadowDepth = 10f;

    public static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

    public static Color[] Stops(CandyStyle s) => s switch
    {
        CandyStyle.Gold => new[] { H("FFE88E"), H("FFC83D"), H("F2A922") },
        CandyStyle.Blue => new[] { H("7AB3FF"), H("2E7BF0") },
        CandyStyle.Green => new[] { H("7AF0A6"), H("31C26B") },
        CandyStyle.Red => new[] { H("FF7A85"), H("E8343F") },
        _ => new[] { H("6A5FB8"), H("3A2F80") },
    };

    // ------------------------------------------------------------------ resources
    static TMP_FontAsset font;
    static Material outlineMat, plainMat;
    static Dictionary<string, Sprite> sprites;

    public static TMP_FontAsset Font => font ? font : (font = Resources.Load<TMP_FontAsset>("UI/LilitaOne SDF"));
    public static Material OutlineMat => outlineMat ? outlineMat : (outlineMat = Resources.Load<Material>("UI/LilitaOne Outline"));
    public static Material PlainMat => plainMat ? plainMat : (plainMat = Resources.Load<Material>("UI/LilitaOne Plain"));

    public static Sprite S(string name)
    {
        if (sprites == null)
        {
            sprites = new Dictionary<string, Sprite>();
            foreach (var s in Resources.LoadAll<Sprite>("UI/UIAtlas")) sprites[s.name] = s;
        }
        return sprites.TryGetValue(name, out var sp) ? sp : null;
    }

    public static Sprite Icon(string name) => S("icon_" + name);

    // ------------------------------------------------------------------ canvas
    public static Canvas MakeCanvas(Transform parent, string name, int order)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (parent) go.transform.SetParent(parent, false);
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = RefResolution;
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return c;
    }

    // ------------------------------------------------------------------ basics
    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var rt = UIKit.Rect(parent, name, anchor, anchor, pivot ?? anchor, pos, size);
        return rt;
    }

    public static RectTransform Fill(Transform parent, string name, float inset = 0)
    {
        var rt = UIKit.Rect(parent, name, Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    public static Image Img(Transform parent, string name, string sprite, Color color, RectTransform rt = null)
    {
        rt ??= Fill(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = S(sprite) ?? Icon(sprite);
        img.color = color;
        img.raycastTarget = false;
        if (img.sprite && img.sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
        return img;
    }

    public static Image IconAt(Transform parent, string icon, Vector2 anchor, Vector2 pos, float size)
    {
        var img = Img(parent, "Icon " + icon, "icon_" + icon, Color.white, Rect(parent, "Icon " + icon, anchor, pos, new Vector2(size, size)));
        img.preserveAspect = true;
        return img;
    }

    /// <summary>Lilita One text filling its parent (white with navy stroke + shadow unless outline=false).</summary>
    public static TextMeshProUGUI Text(Transform parent, string s, float size, Color? color = null,
        TextAlignmentOptions align = TextAlignmentOptions.Center, bool outline = true, RectTransform rt = null)
    {
        rt ??= Fill(parent, "Text");
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = Font;
        t.fontSharedMaterial = outline ? OutlineMat : PlainMat;
        t.text = s;
        t.fontSize = size;
        t.color = color ?? Color.white;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.extraPadding = true;
        return t;
    }

    public static TextMeshProUGUI TextAt(Transform parent, string s, float size, Vector2 anchor, Vector2 pos, Vector2 box,
        TextAlignmentOptions align = TextAlignmentOptions.Center, Color? color = null, bool outline = true) =>
        Text(parent, s, size, color, align, outline, Rect(parent, "Text", anchor, pos, box));

    // ------------------------------------------------------------------ candy button
    /// <summary>
    /// Candy button. icon may be null; label may be empty. round = circle (HUD action buttons).
    /// Returns the CandyButton (its .Button for onClick/interactable).
    /// </summary>
    public static CandyButton Button(Transform parent, CandyStyle style, string label, string icon, Vector2 anchor,
        Vector2 pos, Vector2 size, UnityAction onClick, float fontSize = 0, bool round = false, string name = null)
    {
        var root = Rect(parent, (name ?? (string.IsNullOrEmpty(label) ? icon : label.Replace("\n", " "))) + " Button", anchor, pos, size);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;                    // raycast target covering the face + shadow
        var btn = root.gameObject.AddComponent<UnityEngine.UI.Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = hit;
        if (onClick != null) btn.onClick.AddListener(onClick);

        string shape = round ? "Circle" : "RR";
        var shadow = Fill(root, "Shadow");
        Img(root, "Shadow", shape, Navy, shadow);
        var face = Fill(root, "Face");
        var group = face.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        Img(face, "Border", shape, Navy);
        var fill = Img(face, "Fill", round ? "CircleFill" : "RRFill", Color.white, Fill(face, "Fill", Border));
        fill.gameObject.AddComponent<UIGradient>().Set(Stops(style));
        // gloss across the top third
        var glossRt = UIKit.Rect(face, "Gloss", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
        float gh = Mathf.Max(18f, (size.y - 2 * Border) * 0.34f);
        glossRt.offsetMin = new Vector2(round ? size.x * 0.2f : 18f, -Border - 5f - gh);
        glossRt.offsetMax = new Vector2(round ? -size.x * 0.2f : -18f, -Border - 5f);
        Img(face, "Gloss", round ? "GlossRound" : "Gloss", new Color(1, 1, 1, 0.9f), glossRt);

        var content = Fill(face, "Content", Border + 6f);
        float fs = fontSize > 0 ? fontSize : Mathf.Clamp(size.y * 0.42f, 26f, 120f);
        bool hasLabel = !string.IsNullOrEmpty(label);
        if (!string.IsNullOrEmpty(icon) && hasLabel && round)
        {
            // round HUD button: icon on top, small label underneath
            float isz = size.y * 0.46f;
            IconAt(content, icon, new Vector2(0.5f, 0.5f), new Vector2(0, size.y * 0.1f), isz);
            var t = Text(content, label, fontSize > 0 ? fontSize : size.y * 0.15f, Color.white, TextAlignmentOptions.Center,
                true, UIKit.Rect(content, "Label", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, size.y * 0.1f), new Vector2(0, size.y * 0.24f)));
            t.textWrappingMode = TextWrappingModes.Normal;
            t.lineSpacing = -20;
        }
        else if (!string.IsNullOrEmpty(icon))
        {
            float isz = hasLabel ? Mathf.Min(size.y * 0.55f, fs * 1.25f) : Mathf.Min(size.x, size.y) * 0.62f;
            if (hasLabel)
            {
                var t = Text(content, label, fs, Color.white, TextAlignmentOptions.Center);
                float gap = isz * 0.18f;
                float textW = t.GetPreferredValues(label, 4000, 400).x;
                t.margin = new Vector4(isz + gap, 0, 0, 0);    // centred text shifts right by half of this
                var ic = IconAt(content, icon, new Vector2(0.5f, 0.5f), new Vector2(-(isz + gap + textW) / 2f + isz / 2f, 0), isz);
                ic.raycastTarget = false;
            }
            else IconAt(content, icon, UIKit.C, new Vector2(0, 2), isz);
        }
        else if (hasLabel) Text(content, label, fs);

        var cb = root.gameObject.AddComponent<CandyButton>();
        cb.face = face;
        cb.shadow = shadow;
        cb.group = group;
        return cb;
    }

    /// <summary>Changes the label of a candy button.</summary>
    public static void SetLabel(CandyButton b, string s)
    {
        var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
        if (t) t.text = s;
    }

    public static void SetStyle(CandyButton b, CandyStyle style)
    {
        var g = b.face.Find("Fill")?.GetComponent<UIGradient>();
        if (g) g.Set(Stops(style));
    }

    // ------------------------------------------------------------------ panels
    /// <summary>Card: thick navy outline, rounded corners, solid shadow, vertical gradient. Returns the content rect.</summary>
    public static RectTransform Card(Transform parent, string name, Color[] gradient, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var root = Rect(parent, name, anchor, pos, size);
        var sh = Fill(root, "Shadow"); sh.offsetMin = sh.offsetMax = new Vector2(0, -ShadowDepth);
        Img(root, "Shadow", "RR", Navy, sh);
        Img(root, "Border", "RR", Navy);
        var fill = Img(root, "Fill", "RR", Color.white, Fill(root, "Fill", Border));
        fill.gameObject.AddComponent<UIGradient>().Set(gradient);
        fill.raycastTarget = true;                 // cards block clicks to the 3D scene
        return Fill(root, "Content", Border + 4f);
    }

    /// <summary>Currency/info pill: dark translucent navy, thick outline, big icon on the left, optional green "+" on the right.</summary>
    public static TextMeshProUGUI Pill(Transform parent, string icon, string text, Vector2 anchor, Vector2 pos, float width,
        UnityAction plus, float height = 82f)
    {
        var root = Rect(parent, "Pill " + icon, anchor, pos, new Vector2(width, height));
        Img(root, "Border", "RR", Navy);
        Img(root, "Glass", "RR", NavyGlass, Fill(root, "Glass", Border - 1));
        float ic = height * 1.22f;
        var iconImg = IconAt(root, icon, new Vector2(0, 0.5f), new Vector2(ic * 0.18f, 0), ic);
        iconImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        float right = plus != null ? height * 0.95f : 18f;
        var t = Text(root, text, height * 0.5f, Color.white, TextAlignmentOptions.Center);
        t.margin = new Vector4(ic * 0.62f, 0, right, 0);
        if (plus != null)
        {
            var b = Button(root, CandyStyle.Green, "", "plus", new Vector2(1, 0.5f), new Vector2(-height * 0.47f, 3f),
                new Vector2(height * 0.82f, height * 0.78f), plus, 0, false, "Plus " + icon);
            b.shadowDepth = 5f; b.pressDepth = 4f;
        }
        return t;
    }

    /// <summary>Red (or any colour) ribbon banner with a navy outline and a centred title.</summary>
    public static RectTransform Ribbon(Transform parent, string text, Color color, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
    {
        var root = Rect(parent, "Ribbon", anchor, pos, size);
        var sh = Fill(root, "Shadow"); sh.offsetMin = sh.offsetMax = new Vector2(0, -8);
        Img(root, "Shadow", "Ribbon", Navy, sh);
        var border = Fill(root, "Border", -Border);
        Img(root, "Border", "Ribbon", Navy, border);
        var fill = Img(root, "Fill", "Ribbon", Color.white);
        fill.gameObject.AddComponent<UIGradient>().Set(new[] { Color.Lerp(color, Color.white, 0.25f), color });
        Text(root, text, fontSize);
        return root;
    }

    /// <summary>Progress bar (navy track, coloured fill). Returns the fill image (set fillAmount 0..1 via anchorMax).</summary>
    public static RectTransform Bar(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fillColor, float value, Color? track = null)
    {
        var root = Rect(parent, "Bar", anchor, pos, size);
        Img(root, "Track", "RR16", track ?? Navy);
        var area = Fill(root, "Area", 5f);
        var fill = UIKit.Rect(area, "Fill", Vector2.zero, new Vector2(Mathf.Clamp01(value), 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
        var img = Img(area, "Fill", "RR16", Color.white, fill);
        img.gameObject.AddComponent<UIGradient>().Set(new[] { Color.Lerp(fillColor, Color.white, 0.35f), fillColor });
        return fill;
    }

    public static void SetBar(RectTransform fill, float v) => fill.anchorMax = new Vector2(Mathf.Clamp01(v), 1);

    /// <summary>Small round badge (e.g. friends online count, NEW tag uses a pill).</summary>
    public static RectTransform Badge(Transform parent, string text, CandyStyle style, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
    {
        var root = Rect(parent, "Badge", anchor, pos, size);
        bool round = Mathf.Abs(size.x - size.y) < 1f;
        Img(root, "Border", round ? "Circle" : "RR", Navy);
        var f = Img(root, "Fill", round ? "Circle" : "RR", Color.white, Fill(root, "Fill", 5f));
        f.gameObject.AddComponent<UIGradient>().Set(Stops(style));
        Text(root, text, fontSize);
        return root;
    }

    /// <summary>Knight portrait: helmet in the player colour with the dark slit and glowing eyes.</summary>
    public static RectTransform Portrait(Transform parent, Color color, Vector2 anchor, Vector2 pos, float size)
    {
        var root = Rect(parent, "Portrait", anchor, pos, new Vector2(size, size));
        Img(root, "Helmet", "icon_helmet_fill", color);
        Img(root, "Face", "icon_helmet_face", Color.white);
        return root;
    }

    /// <summary>World-space name tag above a knight (Lilita One, navy stroke, always faces the camera).</summary>
    public static TextMeshPro NameTag(Transform parent, string text, Color color, Vector3 localPos, float size = 5f)
    {
        var go = new GameObject("NameLabel");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var t = go.AddComponent<TextMeshPro>();
        t.font = Font;
        t.fontSharedMaterial = OutlineMat;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(8f, 2f);
        t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.AddComponent<Billboard>();
        return t;
    }

    /// <summary>Pill toggle switch (green when on). Returns a setter.</summary>
    public static System.Action<bool> Switch(Transform parent, Vector2 anchor, Vector2 pos, bool on, UnityAction<bool> changed)
    {
        var root = Rect(parent, "Switch", anchor, pos, new Vector2(170, 76));
        Img(root, "Border", "RR", Navy);
        var track = Img(root, "Track", "RR", Color.white, Fill(root, "Track", 6f));
        var grad = track.gameObject.AddComponent<UIGradient>();
        var knob = Rect(root, "Knob", new Vector2(0, 0.5f), Vector2.zero, new Vector2(64, 64), new Vector2(0.5f, 0.5f));
        Img(knob, "KnobBorder", "Circle", Navy);
        Img(knob, "Knob", "Circle", Color.white, Fill(knob, "Knob", 5f));
        bool state = on;
        void Show()
        {
            grad.Set(state ? Stops(CandyStyle.Green) : new[] { H("3d3570"), H("2a2356") });
            knob.anchoredPosition = new Vector2(state ? 170 - 42 : 42, 0);
        }
        var hit = root.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var b = root.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { state = !state; Show(); changed?.Invoke(state); });
        Show();
        return v => { state = v; Show(); };
    }
}
