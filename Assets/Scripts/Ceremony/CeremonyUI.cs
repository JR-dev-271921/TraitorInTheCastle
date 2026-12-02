using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Victory Ceremony UI in the candy style (Docs/ArtStyle.md → UI): PASS JUDGMENT banner + 10 s timer ring +
/// punishment cards (tier borders: Free green, Paid blue + price + lock, Legendary gold + sparkles) + WHEEL OF FATE;
/// the losers' "THE KING IS DECIDING YOUR FATE..." screen with plead / blame / quick chat; speech bubbles and comic
/// words over the 3D knights; the judgment announcement; the results; and a development-only debug menu.
/// </summary>
public class CeremonyUI : MonoBehaviour
{
    public static readonly string[] QuickLines = { "It wasn't me!", "I was framed!", "Spare me, Your Majesty!", "I'll scrub the moat!", "Have you met my mum?" };
    public static readonly string[] PleadLines = { "Mercy! Please!", "Have mercy, Your Majesty!", "I'll do ALL the chores!", "Not the moat, please!", "I'm too cute for this!" };
    public static readonly string[] CheerLines = { "Long live the King!", "Show no mercy!", "Hooray!", "Justice!", "Do the funny one!" };

    CeremonyDirector S;
    RectTransform root, safe, bubbleLayer, comicLayer;
    GameObject judgePanel, waitPanel, wheelPanel, announcePanel, punishBanner, introPanel, resultsPanel, debugPanel;
    Image timerFill, flash;
    TMP_Text timerText, toastText;
    float toastTimer;
    readonly Dictionary<CeremonyActor, BubbleItem> bubbles = new Dictionary<CeremonyActor, BubbleItem>();
    readonly List<ComicItem> comics = new List<ComicItem>();
    static Dictionary<string, Sprite> icons;

    class BubbleItem { public RectTransform rt; public TMP_Text text; public float until, born; public CeremonyActor who; }
    class ComicItem { public RectTransform rt; public TMP_Text text; public float born, life, rot; public Vector3 world; public float size; }

    public static Sprite JIcon(string name)
    {
        if (icons == null)
        {
            icons = new Dictionary<string, Sprite>();
            foreach (var s in Resources.LoadAll<Sprite>("Ceremony/JudgmentIcons")) icons[s.name] = s;
        }
        return icons.TryGetValue(name, out var sp) ? sp : null;
    }

    public void Build(CeremonyDirector director)
    {
        S = director;
        if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        var canvas = Candy.MakeCanvas(transform, "Ceremony Canvas", 10);
        root = (RectTransform)canvas.transform;
        bubbleLayer = UIKit.Rect(root, "Bubbles", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero);
        comicLayer = UIKit.Rect(root, "Comics", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero);
        safe = UIKit.Rect(root, "SafeArea", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero);
        safe.gameObject.AddComponent<SafeArea>();
        flash = UIKit.Stretch(root, "Flash", new Color(1, 1, 1, 0));
        flash.raycastTarget = false;
        toastText = Candy.TextAt(root, "", 46, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1600, 80));
        for (int i = 0; i < 10; i++)
        {
            var t = Candy.TextAt(comicLayer, "", 90, UIKit.C, Vector2.zero, new Vector2(1400, 200));
            t.gameObject.SetActive(false);
            comics.Add(new ComicItem { rt = t.rectTransform, text = t });
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        BuildDebug();
#endif
    }

    // ------------------------------------------------------------------ per frame

    void LateUpdate()
    {
        var cam = Camera.main;
        foreach (var kv in bubbles.ToList())
        {
            var b = kv.Value;
            bool alive = Time.time < b.until && b.who.t && b.who.t.gameObject.activeInHierarchy && !b.who.pose.hidden;
            if (!alive) { b.rt.gameObject.SetActive(false); continue; }
            if (!Place(cam, b.rt, b.who.Head + Vector3.up * 0.35f)) { b.rt.gameObject.SetActive(false); continue; }
            b.rt.gameObject.SetActive(true);
            float age = Time.time - b.born;
            b.rt.localScale = Vector3.one * Mathf.Min(1f, 0.6f + age * 4f) * (age < 0.25f ? 1f + 0.12f * Mathf.Sin(age * 25f) : 1f);
        }
        foreach (var c in comics)
        {
            if (!c.rt.gameObject.activeSelf) continue;
            float age = Time.time - c.born;
            if (age > c.life || !Place(cam, c.rt, c.world + Vector3.up * age * 0.3f)) { c.rt.gameObject.SetActive(false); continue; }
            float pop = age < 0.22f ? OutBack(age / 0.22f) : 1f;
            c.rt.localScale = Vector3.one * pop;
            c.rt.localRotation = Quaternion.Euler(0, 0, c.rot + Mathf.Sin(age * 8f) * 2f);
            c.text.alpha = Mathf.Clamp01((c.life - age) / 0.3f);
        }
        if (flash.color.a > 0f) flash.color = new Color(flash.color.r, flash.color.g, flash.color.b, Mathf.Max(0f, flash.color.a - Time.deltaTime * 1.5f));
        if (toastTimer > 0f) { toastTimer -= Time.deltaTime; toastText.alpha = Mathf.Clamp01(toastTimer); }
    }

    bool Place(Camera cam, RectTransform rt, Vector3 world)
    {
        if (!cam) return false;
        var sp = cam.WorldToScreenPoint(world);
        if (sp.z < 0.2f) return false;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local);
        rt.anchoredPosition = local;
        return true;
    }

    static float OutBack(float k, float s = 2.2f) { k -= 1f; return k * k * ((s + 1f) * k + s) + 1f; }

    public void Toast(string msg, float secs = 2.5f) { toastText.text = msg; toastText.alpha = 1f; toastTimer = secs; }

    public void Flash(Color c) { flash.color = c; }

    // ------------------------------------------------------------------ bubbles + comic words

    public void Bubble(CeremonyActor a, string line)
    {
        if (!bubbles.TryGetValue(a, out var b))
        {
            var rt = Candy.Rect(bubbleLayer, "Bubble", UIKit.C, Vector2.zero, new Vector2(420, 110));
            rt.pivot = new Vector2(0.5f, 0f);
            var tail = Candy.Rect(rt, "Tail", new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(34, 34), new Vector2(0.5f, 0.5f));
            tail.localRotation = Quaternion.Euler(0, 0, 45);
            Candy.Img(tail, "TailBorder", "RR16", Candy.Navy);
            Candy.Img(tail, "TailFill", "RR16", Color.white, Candy.Fill(tail, "TailFill", 5));
            Candy.Img(rt, "Border", "RR", Candy.Navy);
            Candy.Img(rt, "Fill", "RR", Color.white, Candy.Fill(rt, "Fill", 6));
            var t = Candy.Text(rt, "", 32, Candy.Navy, TextAlignmentOptions.Center, false, Candy.Fill(rt, "Text", 14));
            t.textWrappingMode = TextWrappingModes.Normal;
            b = new BubbleItem { rt = rt, text = t, who = a };
            bubbles[a] = b;
        }
        b.text.text = line;
        float w = Mathf.Clamp(b.text.GetPreferredValues(line, 600, 200).x + 50, 180, 560);
        b.rt.sizeDelta = new Vector2(w, line.Length > 26 ? 120 : 84);
        b.born = Time.time; b.until = Time.time + 2.4f;
    }

    public void ClearBubbles() { foreach (var b in bubbles.Values) b.until = 0f; }

    public void Comic(string text, Vector3 world, Color color, float size)
    {
        var c = comics.OrderBy(x => x.rt.gameObject.activeSelf ? 1 : 0).ThenBy(x => x.born).First();
        c.text.text = text;
        c.text.color = color;
        c.text.fontSize = 84f * size;
        c.world = world; c.born = Time.time; c.life = 1.2f; c.size = size;
        c.rot = UnityEngine.Random.Range(-9f, 9f);
        c.rt.gameObject.SetActive(true);
        c.rt.SetAsLastSibling();
    }

    // ------------------------------------------------------------------ intro

    public void ShowIntro()
    {
        introPanel = UIKit.Rect(safe, "Intro", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero).gameObject;
        var rib = Candy.Ribbon(introPanel.transform, "VICTORY CEREMONY", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(1100, 140), 70);
        string who = CeremonyData.TraitorsWin ? (CeremonyData.Winners.Count() > 1 ? "THE TRAITORS WIN!" : "THE TRAITOR WINS!") : "THE LOYAL KNIGHTS WIN!";
        var sub = Candy.TextAt(introPanel.transform, who, 64, new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(1600, 90),
            color: CeremonyData.TraitorsWin ? Candy.H("ff5a64") : Candy.H("8cc2ff"));
        StartCoroutine(IntroAnim(rib, sub));
    }

    IEnumerator IntroAnim(RectTransform rib, TMP_Text sub)
    {
        for (float t = 0; t < 4.5f; t += Time.deltaTime)
        {
            if (!rib) yield break;
            rib.localScale = Vector3.one * (t < 0.35f ? OutBack(t / 0.35f) : 1f);
            float a = t < 3.6f ? 1f : 1f - (t - 3.6f) / 0.9f;
            foreach (var g in rib.GetComponentsInChildren<Graphic>()) { var c = g.color; c.a = a; g.color = c; }
            sub.alpha = t < 0.5f ? 0f : a;
            yield return null;
        }
        if (introPanel) Destroy(introPanel);
    }

    // ------------------------------------------------------------------ PASS JUDGMENT (player King)

    public void ShowJudgeMenu(List<JudgmentDefinition> options, List<JudgmentDefinition> owned, Action<JudgmentDefinition> pick, Action wheel)
    {
        HideJudgeMenu();
        judgePanel = UIKit.Rect(safe, "Judge", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero).gameObject;
        var t = judgePanel.transform;
        var shade = UIKit.Image(t, "Shade", new Color(0.05f, 0.04f, 0.12f, 0.55f), Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 600));
        shade.raycastTarget = false;
        Candy.Ribbon(t, "PASS JUDGMENT", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1000, 140), 74);
        Candy.TextAt(t, "Your Majesty, choose a punishment for the losers!", 36, new Vector2(0.5f, 1), new Vector2(0, -180), new Vector2(1500, 56), color: Candy.H("e6e2ff"));
        BuildTimer(t, new Vector2(1, 1), new Vector2(-130, -120));

        // horizontal card scroll
        var view = Candy.Rect(t, "Cards", new Vector2(0, 0), new Vector2(40, 30), new Vector2(1840, 560));
        view.pivot = new Vector2(0, 0);
        var viewImg = view.gameObject.AddComponent<Image>(); viewImg.color = new Color(0, 0, 0, 0.001f);
        view.gameObject.AddComponent<RectMask2D>();
        var content = UIKit.Rect(view, "Content", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
        var hl = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 26; hl.padding = new RectOffset(20, 20, 20, 30); hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.gameObject.AddComponent<ScrollRect>();
        sr.content = content; sr.viewport = view; sr.horizontal = true; sr.vertical = false;
        sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 40f;
        foreach (var j in options) Card(content, j, owned.Contains(j), pick);

        var w = Candy.Button(t, CandyStyle.Gold, "WHEEL\nOF FATE", null, new Vector2(1, 0), new Vector2(-40, 175), new Vector2(440, 330), () => wheel(), 58, false, "WheelOfFate");
        ((RectTransform)w.transform).pivot = new Vector2(1, 0);
        var wi = Candy.Img(w.face, "WheelIcon", "wheel", Color.white, Candy.Rect(w.face, "WheelIcon", new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(150, 150)));
        wi.sprite = JIcon("wheel"); wi.preserveAspect = true;
        var lbl = w.GetComponentInChildren<TMP_Text>();
        lbl.rectTransform.offsetMax = new Vector2(lbl.rectTransform.offsetMax.x, -130);
        lbl.lineSpacing = -18;
        StartCoroutine(Spin(wi.rectTransform));
        Candy.TextAt(t, "or let fate decide!", 30, new Vector2(1, 0), new Vector2(-40, 105), new Vector2(440, 50), color: Candy.H("e6e2ff"));
    }

    IEnumerator Spin(RectTransform r) { while (r) { r.Rotate(0, 0, -60f * Time.deltaTime); yield return null; } }

    void Card(RectTransform parent, JudgmentDefinition j, bool owned, Action<JudgmentDefinition> pick)
    {
        var size = new Vector2(300, 480);
        var rt = UIKit.Rect(parent, "Card " + j.id, UIKit.C, UIKit.C, UIKit.C, Vector2.zero, size);
        rt.gameObject.AddComponent<LayoutElement>().preferredWidth = size.x;
        var hit = rt.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var btn = rt.gameObject.AddComponent<Button>(); btn.transition = Selectable.Transition.None;
        var face = Candy.Fill(rt, "Face");
        var sh = Candy.Fill(face, "Shadow"); sh.offsetMin = sh.offsetMax = new Vector2(0, -10);
        Candy.Img(face, "Shadow", "RR", Candy.Navy, sh);
        Candy.Img(face, "Border", "RR", Candy.Navy);
        var style = j.tier == JudgmentTier.Free ? CandyStyle.Green : j.tier == JudgmentTier.Paid ? CandyStyle.Blue : CandyStyle.Gold;
        var fill = Candy.Img(face, "Fill", "RRFill", Color.white, Candy.Fill(face, "Fill", Candy.Border));
        fill.gameObject.AddComponent<UIGradient>().Set(Candy.Stops(style));
        var well = Candy.Rect(face, "Well", new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(250, 220));
        Candy.Img(well, "Glass", "RR", new Color(0.078f, 0.067f, 0.165f, 0.45f));
        var ic = Candy.Img(well, "Icon", "RR", Color.white, Candy.Fill(well, "Icon", 14));
        ic.sprite = j.icon; ic.type = Image.Type.Simple; ic.preserveAspect = true;
        var tierName = j.tier == JudgmentTier.Free ? "FREE" : j.tier == JudgmentTier.Paid ? "PAID" : "LEGENDARY";
        var pill = Candy.Rect(face, "Tier", new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(j.tier == JudgmentTier.Legendary ? 210 : 130, 44));
        Candy.Img(pill, "Border", "RR16", Candy.Navy);
        Candy.Img(pill, "Glass", "RR16", new Color(0.078f, 0.067f, 0.165f, 0.85f), Candy.Fill(pill, "Glass", 4));
        Candy.Text(pill, tierName, 26, j.tier == JudgmentTier.Legendary ? Candy.GoldText : Color.white);
        var name = Candy.TextAt(face, j.displayName.ToUpperInvariant(), 31, new Vector2(0.5f, 1), new Vector2(0, -310), new Vector2(276, 70));
        name.textWrappingMode = TextWrappingModes.Normal; name.lineSpacing = -14;
        var desc = Candy.TextAt(face, j.description, 21, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(262, 96), TextAlignmentOptions.Top, Candy.H("1d1840"), false);
        desc.textWrappingMode = TextWrappingModes.Normal;
        if (j.tier == JudgmentTier.Legendary)
            for (int s = 0; s < 4; s++)
            {
                var sp = Candy.Img(face, "Sparkle", "RR", Color.white, Candy.Rect(face, "Sparkle" + s, new Vector2(s % 2, s / 2), new Vector2(s % 2 == 0 ? 26 : -26, s / 2 == 0 ? 30 : -30), new Vector2(46, 46)));
                sp.sprite = JIcon("sparkle"); sp.type = Image.Type.Simple;
                StartCoroutine(Twinkle(sp.rectTransform, s * 0.4f));
            }
        if (!owned)
        {
            desc.gameObject.SetActive(false);
            var dim = Candy.Img(face, "Locked", "RR", new Color(0.078f, 0.067f, 0.165f, 0.55f), Candy.Fill(face, "Locked", Candy.Border));
            dim.raycastTarget = false;
            var lk = Candy.Img(face, "Lock", "RR", Color.white, Candy.Rect(face, "Lock", new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(110, 110)));
            lk.sprite = JIcon("lock"); lk.type = Image.Type.Simple;
            var price = Candy.Rect(face, "Price", new Vector2(0.5f, 1), new Vector2(0, -228), new Vector2(190, 58));
            Candy.Img(price, "Border", "RR16", Candy.Navy);
            Candy.Img(price, "Glass", "RR16", new Color(0.078f, 0.067f, 0.165f, 0.9f), Candy.Fill(price, "Glass", 4));
            Candy.IconAt(price, j.currency == ShopCurrency.Gems ? "gem" : "coin", new Vector2(0, 0.5f), new Vector2(8, 0), 58).rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var pt = Candy.Text(price, j.price.ToString("N0"), 32); pt.margin = new Vector4(40, 0, 0, 0);
            var shop = Candy.Button(face, CandyStyle.Blue, "Unlock in Shop", null, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(256, 66), () => Toast("The Shop is coming soon!"), 26);
            shop.shadowDepth = 5; shop.pressDepth = 4;
            btn.onClick.AddListener(() => { Toast($"{j.displayName} is locked. Unlock it in the Shop!"); Sfx.Play("locked"); StartCoroutine(Shake(rt)); });
        }
        else
        {
            btn.onClick.AddListener(() =>
            {
                Sfx.Play("card_pick");
                StartCoroutine(Pop(rt));
                pick(j);
            });
        }
    }

    IEnumerator Twinkle(RectTransform r, float off)
    {
        while (r) { float k = 0.5f + 0.5f * Mathf.Sin((Time.time + off) * 4f); r.localScale = Vector3.one * (0.5f + 0.6f * k); r.Rotate(0, 0, 90f * Time.deltaTime); yield return null; }
    }

    IEnumerator Pop(RectTransform r) { for (float t = 0; t < 0.25f && r; t += Time.deltaTime) { r.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t / 0.25f * Mathf.PI)); yield return null; } }
    IEnumerator Shake(RectTransform r) { var p = r.localPosition; for (float t = 0; t < 0.3f && r; t += Time.deltaTime) { r.localPosition = p + Vector3.right * Mathf.Sin(t * 60f) * 10f * (1 - t / 0.3f); yield return null; } if (r) r.localPosition = p; }

    void BuildTimer(Transform t, Vector2 anchor, Vector2 pos)
    {
        var ring = Candy.Rect(t, "Timer", anchor, pos, new Vector2(190, 190), new Vector2(0.5f, 0.5f));
        Candy.Img(ring, "Border", "Circle", Candy.Navy);
        Candy.Img(ring, "Track", "Circle", Candy.H("3a2f80"), Candy.Fill(ring, "Track", 10));
        timerFill = Candy.Img(ring, "Fill", "Circle", Candy.H("ffc83d"), Candy.Fill(ring, "Fill", 10));
        timerFill.type = Image.Type.Filled; timerFill.fillMethod = Image.FillMethod.Radial360;
        timerFill.fillOrigin = (int)Image.Origin360.Top; timerFill.fillClockwise = false;
        Candy.Img(ring, "Inner", "Circle", Candy.Navy, Candy.Fill(ring, "Inner", 34));
        timerText = Candy.Text(ring, "10", 70);
    }

    public void SetTimer(float frac, float secs)
    {
        if (!timerFill) return;
        timerFill.fillAmount = frac;
        timerFill.color = Color.Lerp(Candy.H("ff5a64"), Candy.H("ffc83d"), Mathf.Clamp01(frac * 1.6f));
        int s = Mathf.CeilToInt(secs);
        if (timerText.text != s.ToString())
        {
            timerText.text = s.ToString();
            if (s <= 3 && s > 0) Sfx.Play("tick", 0.8f, 1.2f);
            timerText.transform.localScale = Vector3.one * 1.25f;
        }
        timerText.transform.localScale = Vector3.Lerp(timerText.transform.localScale, Vector3.one, Time.deltaTime * 8f);
    }

    public void HideJudgeMenu()
    {
        if (judgePanel) Destroy(judgePanel);
        if (waitPanel) Destroy(waitPanel);
        judgePanel = waitPanel = null;
    }

    // ------------------------------------------------------------------ waiting (losers plead / winners cheer)

    public void ShowWaiting(CeremonyActor king)
    {
        HideJudgeMenu();
        waitPanel = UIKit.Rect(safe, "Waiting", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero).gameObject;
        var t = waitPanel.transform;
        var me = S.Actors.FirstOrDefault(a => a.data.isPlayer);
        bool loser = me != null && me.IsLoser;
        Candy.Ribbon(t, loser ? "THE KING IS DECIDING YOUR FATE..." : "THE KING IS CHOOSING A JUDGMENT...", Candy.H(loser ? "e8343f" : "8a5cf0"),
            new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1500, 140), 60);
        var who = Candy.Rect(t, "King", new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(700, 90));
        Candy.Portrait(who, king.data.color, new Vector2(0, 0.5f), new Vector2(40, 0), 90).pivot = new Vector2(0.5f, 0.5f);
        Candy.IconAt(who, "crown", new Vector2(0, 0.5f), new Vector2(40, 52), 60).rectTransform.pivot = new Vector2(0.5f, 0.5f);
        Candy.TextAt(who, $"King {king.data.DisplayName}", 44, new Vector2(0, 0.5f), new Vector2(100, 0), new Vector2(600, 70), TextAlignmentOptions.Left, Candy.GoldText).rectTransform.pivot = new Vector2(0, 0.5f);
        BuildTimer(t, new Vector2(1, 1), new Vector2(-130, -120));
        if (me == null) return;
        if (loser)
        {
            var plead = Candy.Button(t, CandyStyle.Blue, "PLEAD FOR MERCY", "hand", new Vector2(0.5f, 0), new Vector2(-330, 50), new Vector2(600, 150), () => Do(() => S.Plead(me)), 46);
            var blame = Candy.Button(t, CandyStyle.Red, "BLAME SOMEONE", "dagger", new Vector2(0.5f, 0), new Vector2(330, 50), new Vector2(600, 150), () => Do(() => S.Blame(me)), 46);
            _ = plead; _ = blame;
            Chips(t, QuickLines, me);
        }
        else Chips(t, CheerLines, me);
    }

    float nextChat;
    void Do(Action a) { if (Time.time < nextChat) return; nextChat = Time.time + 1.0f; a(); }

    void Chips(Transform t, string[] lines, CeremonyActor me)
    {
        var row = Candy.Rect(t, "QuickChat", new Vector2(0.5f, 0), new Vector2(0, 230), new Vector2(2200, 90));
        float x = 0; var widths = new List<float>();
        foreach (var l in lines) widths.Add(Mathf.Max(220, l.Length * 17f + 60));
        float total = widths.Sum() + (lines.Length - 1) * 20;
        x = -total / 2f;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            var b = Candy.Button(row, CandyStyle.Navy, line, null, UIKit.C, new Vector2(x + widths[i] / 2f, 0), new Vector2(widths[i], 84),
                () => Do(() => { S.Say(me, line); if (!me.IsLoser) me.Anim(KnightAnimator.Cheer, 1.2f); Sfx.Play("chat_pop", 0.6f); }), 30, false, "Chat " + i);
            b.shadowDepth = 6; b.pressDepth = 5;
            x += widths[i] + 20;
        }
    }

    // ------------------------------------------------------------------ Wheel of Fate

    public IEnumerator SpinWheel(List<JudgmentDefinition> owned, JudgmentDefinition pick)
    {
        wheelPanel = UIKit.Stretch(safe, "WheelOfFate", new Color(0.05f, 0.04f, 0.12f, 0.6f)).gameObject;
        var t = wheelPanel.transform;
        Candy.Ribbon(t, "WHEEL OF FATE", Candy.H("8a5cf0"), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(980, 130), 68);
        const float D = 700f;
        var holder = Candy.Rect(t, "Holder", UIKit.C, new Vector2(0, -60), new Vector2(D + 60, D + 60), new Vector2(0.5f, 0.5f));
        // legs + rim (wood)
        foreach (float sx in new[] { -1f, 1f })
        {
            var leg = Candy.Rect(holder, "Leg", new Vector2(0.5f, 0.5f), new Vector2(sx * 200, -330), new Vector2(60, 300), new Vector2(0.5f, 0.5f));
            leg.localRotation = Quaternion.Euler(0, 0, sx * 20f);
            Candy.Img(leg, "Border", "RR16", Candy.Navy);
            Candy.Img(leg, "Wood", "RR16", Candy.H("8c5a34"), Candy.Fill(leg, "Wood", 6));
        }
        Candy.Img(holder, "RimBorder", "Circle", Candy.Navy);
        Candy.Img(holder, "Rim", "Circle", Candy.H("b97a45"), Candy.Fill(holder, "Rim", 9));
        var wheel = Candy.Rect(holder, "Wheel", UIKit.C, Vector2.zero, new Vector2(D - 20, D - 20), new Vector2(0.5f, 0.5f));
        int n = owned.Count;
        float seg = 360f / n;
        Color[] cols = { Candy.H("e8343f"), Candy.H("ffc83d"), Candy.H("2e7bf0"), Candy.H("31c26b"), Candy.H("ff6fae"), Candy.H("8a5cf0") };
        for (int i = 0; i < n; i++)
        {
            var w = Candy.Img(wheel, "Wedge" + i, "Circle", cols[i % cols.Length], Candy.Fill(wheel, "Wedge" + i));
            w.type = Image.Type.Filled; w.fillMethod = Image.FillMethod.Radial360; w.fillOrigin = (int)Image.Origin360.Top; w.fillClockwise = true;
            w.fillAmount = 1f / n;
            w.rectTransform.localRotation = Quaternion.Euler(0, 0, -i * seg);
            // icon at the wedge centre
            float a = (i + 0.5f) * seg * Mathf.Deg2Rad;
            var ic = Candy.Img(wheel, "Icon" + i, "RR", Color.white, Candy.Rect(wheel, "Icon" + i, UIKit.C, new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (D * 0.33f), new Vector2(120, 120), new Vector2(0.5f, 0.5f)));
            ic.sprite = owned[i].icon; ic.type = Image.Type.Simple; ic.preserveAspect = true;
            ic.rectTransform.localRotation = Quaternion.Euler(0, 0, -(i + 0.5f) * seg);
            var spoke = Candy.Rect(wheel, "Spoke" + i, UIKit.C, Vector2.zero, new Vector2(10, D / 2f - 10), new Vector2(0.5f, 0f));
            spoke.localRotation = Quaternion.Euler(0, 0, -i * seg);
            Candy.Img(spoke, "Spoke", "RR16", Candy.Navy);
        }
        var hub = Candy.Rect(holder, "Hub", UIKit.C, Vector2.zero, new Vector2(150, 150), new Vector2(0.5f, 0.5f));
        Candy.Img(hub, "Border", "Circle", Candy.Navy);
        var hf = Candy.Img(hub, "Fill", "CircleFill", Color.white, Candy.Fill(hub, "Fill", 7));
        hf.gameObject.AddComponent<UIGradient>().Set(Candy.Stops(CandyStyle.Gold));
        Candy.IconAt(hub, "crown", UIKit.C, Vector2.zero, 96).rectTransform.pivot = new Vector2(0.5f, 0.5f);
        // pegs on the rim
        for (int i = 0; i < n; i++)
        {
            float a = i * seg * Mathf.Deg2Rad;
            var peg = Candy.Rect(wheel, "Peg" + i, UIKit.C, new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (D / 2f - 26), new Vector2(26, 26), new Vector2(0.5f, 0.5f));
            Candy.Img(peg, "Peg", "Circle", Candy.GoldText);
        }
        var pointer = Candy.Rect(holder, "Pointer", new Vector2(0.5f, 1), new Vector2(0, 10), new Vector2(110, 120), new Vector2(0.5f, 0.8f));
        var pimg = Candy.Img(pointer, "Arrow", "icon_play", Color.white);
        pimg.color = Candy.H("ff5a64");
        pointer.localRotation = Quaternion.Euler(0, 0, -90);
        var result = Candy.TextAt(t, "", 64, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1600, 100), color: Candy.GoldText);

        int idx = owned.IndexOf(pick);
        float target = 360f * 5f + (idx + 0.5f + UnityEngine.Random.Range(-0.32f, 0.32f)) * seg;
        float dur = 4.4f, last = 0f;
        Sfx.Play("wheel_start");
        for (float el = 0; el < dur; el += Time.deltaTime)
        {
            float k = el / dur;
            float ang = target * (1f - Mathf.Pow(1f - k, 3.2f));
            wheel.localRotation = Quaternion.Euler(0, 0, ang);
            if (Mathf.Floor(ang / seg) != Mathf.Floor(last / seg))
            {
                Sfx.Play("click", 0.7f, 1f + 0.2f * (1f - k));
                pointer.localRotation = Quaternion.Euler(0, 0, -90 + 14f);
            }
            pointer.localRotation = Quaternion.Slerp(pointer.localRotation, Quaternion.Euler(0, 0, -90), Time.deltaTime * 12f);
            last = ang;
            yield return null;
        }
        wheel.localRotation = Quaternion.Euler(0, 0, target);
        Sfx.Play("ding"); Sfx.Play("crowd_ooh", 0.7f);
        result.text = pick.displayName.ToUpperInvariant() + "!";
        for (float el = 0; el < 1.4f; el += Time.deltaTime)
        {
            result.transform.localScale = Vector3.one * (el < 0.3f ? OutBack(el / 0.3f) : 1f);
            holder.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(el * 20f) * (1f - el / 1.4f));
            yield return null;
        }
        Destroy(wheelPanel);
        wheelPanel = null;
    }

    // ------------------------------------------------------------------ announcement + banner during the punishment

    public void AnnounceJudgment(JudgmentDefinition j, CeremonyActor king)
    {
        announcePanel = UIKit.Rect(safe, "Announce", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero).gameObject;
        var t = announcePanel.transform;
        var rib = Candy.Ribbon(t, "THE KING HAS SPOKEN!", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1100, 140), 66);
        var style = j.tier == JudgmentTier.Free ? CandyStyle.Green : j.tier == JudgmentTier.Paid ? CandyStyle.Blue : CandyStyle.Gold;
        var card = Candy.Rect(t, "Card", UIKit.C, new Vector2(0, -40), new Vector2(560, 560), new Vector2(0.5f, 0.5f));
        Candy.Img(card, "Border", "RR", Candy.Navy);
        var f = Candy.Img(card, "Fill", "RRFill", Color.white, Candy.Fill(card, "Fill", Candy.Border));
        f.gameObject.AddComponent<UIGradient>().Set(Candy.Stops(style));
        var ic = Candy.Img(card, "Icon", "RR", Color.white, Candy.Rect(card, "Icon", new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(330, 330)));
        ic.sprite = j.icon; ic.type = Image.Type.Simple; ic.preserveAspect = true;
        var nm = Candy.TextAt(card, j.displayName.ToUpperInvariant(), 58, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(520, 140));
        nm.textWrappingMode = TextWrappingModes.Normal;
        if (j.tier == JudgmentTier.Legendary) { Candy.TextAt(card, "LEGENDARY", 34, new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(400, 50), color: Candy.GoldText); Flash(new Color(1f, 0.85f, 0.4f, 0.5f)); }
        S.Say(king, king.data.isPlayer ? "So be it!" : j.tier == JudgmentTier.Free ? "Hmm... this one!" : "I choose... THIS!");
        StartCoroutine(Stamp(card, rib));
    }

    IEnumerator Stamp(RectTransform card, RectTransform rib)
    {
        for (float t = 0; t < 0.45f && card; t += Time.deltaTime)
        {
            float k = t / 0.45f;
            card.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, OutBack(k, 1.4f));
            card.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-18f, -4f, k));
            rib.localScale = Vector3.one * OutBack(Mathf.Min(1f, k * 1.5f));
            yield return null;
        }
        S.Shake(0.4f);
    }

    public void HideAnnounce() { if (announcePanel) Destroy(announcePanel); announcePanel = null; }

    public void ShowPunishBanner(JudgmentDefinition j)
    {
        HidePunishBanner();
        punishBanner = Candy.Rect(safe, "PunishBanner", new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(760, 100)).gameObject;
        var t = (RectTransform)punishBanner.transform;
        Candy.Img(t, "Border", "RR", Candy.Navy);
        var g = Candy.Img(t, "Fill", "RRFill", Color.white, Candy.Fill(t, "Fill", 6));
        g.gameObject.AddComponent<UIGradient>().Set(j.tier == JudgmentTier.Legendary ? Candy.Stops(CandyStyle.Gold) : Candy.Stops(CandyStyle.Navy));
        var ic = Candy.Img(t, "Icon", "RR", Color.white, Candy.Rect(t, "Icon", new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(120, 120), new Vector2(0, 0.5f)));
        ic.sprite = j.icon; ic.type = Image.Type.Simple; ic.preserveAspect = true;
        var tx = Candy.Text(t, j.displayName.ToUpperInvariant(), 48);
        tx.margin = new Vector4(110, 0, 10, 0);
    }

    public void HidePunishBanner() { if (punishBanner) Destroy(punishBanner); punishBanner = null; }

    // ------------------------------------------------------------------ results

    public void ShowResults()
    {
        HideAll();
        resultsPanel = ResultsScreen.Build(safe, S.PlayAgain, S.GoLobby);
    }

    public void HideAll()
    {
        HideJudgeMenu(); HideAnnounce(); HidePunishBanner(); ClearBubbles();
        if (wheelPanel) Destroy(wheelPanel);
        if (introPanel) Destroy(introPanel);
        if (resultsPanel) Destroy(resultsPanel);
        wheelPanel = introPanel = resultsPanel = null;
    }

    // ------------------------------------------------------------------ debug menu (development builds only)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    void BuildDebug()
    {
        var b = Candy.Button(safe, CandyStyle.Navy, "DEBUG", null, new Vector2(0, 1), new Vector2(24, -24), new Vector2(170, 76), ToggleDebug, 30, false, "DebugToggle");
        b.shadowDepth = 5; b.pressDepth = 4;
    }

    void ToggleDebug()
    {
        if (debugPanel) { Destroy(debugPanel); return; }
        debugPanel = Candy.Rect(safe, "DebugPanel", new Vector2(0, 1), new Vector2(24, -112), new Vector2(980, 830)).gameObject;
        var t = (RectTransform)debugPanel.transform;
        Candy.Img(t, "Border", "RR", Candy.Navy);
        Candy.Img(t, "Glass", "RR", new Color(0.078f, 0.067f, 0.165f, 0.93f), Candy.Fill(t, "Glass", 6));
        Candy.TextAt(t, "CEREMONY DEBUG (dev builds only)", 32, new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(940, 44), color: Candy.GoldText);
        int i = 0;
        void Btn(string label, CandyStyle st, Action a, int col, int row, int cols = 3)
        {
            float w = 940f / cols;
            var bb = Candy.Button(t, st, label, null, new Vector2(0, 1), new Vector2(20 + col * w, -70 - row * 70), new Vector2(w - 12, 60), () => a(), 24, false, "Dbg " + label);
            bb.shadowDepth = 4; bb.pressDepth = 3;
            i++;
        }
        for (int n = 1; n <= 3; n++) { int nn = n; Btn($"Traitors win ({n})", CandyStyle.Red, () => S.DebugScenario(true, nn, 0), n - 1, 0); }
        for (int n = 1; n <= 3; n++) { int nn = n; Btn($"Loyal win ({n})", CandyStyle.Blue, () => S.DebugScenario(false, nn, 0), n - 1, 1); }
        Btn("Bot King (you lose)", CandyStyle.Navy, () => S.DebugScenario(UnityEngine.Random.value < 0.5f, 2, 2), 0, 2);
        Btn("Bot King (you win)", CandyStyle.Navy, () => S.DebugScenario(UnityEngine.Random.value < 0.5f, 2, 1), 1, 2);
        Btn("Skip intro", CandyStyle.Green, () => { S.DebugSkipIntro(); Destroy(debugPanel); }, 2, 2);
        Btn(JudgmentOwnership.UnlockAll ? "Lock paid" : "Unlock all", CandyStyle.Gold, () => { JudgmentOwnership.UnlockAll = !JudgmentOwnership.UnlockAll; Destroy(debugPanel); }, 0, 3);
        Candy.TextAt(t, "Play a judgment now:", 26, new Vector2(0, 1), new Vector2(330, -300), new Vector2(600, 40), TextAlignmentOptions.Left, Candy.H("cfc8f5"));
        var all = S.library.judgments;
        for (int k = 0; k < all.Count; k++)
        {
            var j = all[k];
            var st = j.tier == JudgmentTier.Free ? CandyStyle.Green : j.tier == JudgmentTier.Paid ? CandyStyle.Blue : CandyStyle.Gold;
            Btn(j.displayName, st, () => { Destroy(debugPanel); S.DebugPlay(j); }, k % 3, 5 + k / 3);
        }
    }
#endif
}

/// <summary>The results screen (shared by the ceremony and the "Skip ceremony" path): MVP, XP, coins, PLAY AGAIN / LOBBY.</summary>
public static class ResultsScreen
{
    public static GameObject Build(Transform parent, Action playAgain, Action lobby, string traitorNames = null)
    {
        var me = CeremonyData.Player;
        bool win = CeremonyData.PlayerWon;
        var panel = UIKit.Stretch(parent, "Results", win ? new Color(0.04f, 0.1f, 0.18f, 0.5f) : new Color(0.16f, 0.02f, 0.06f, 0.55f)).gameObject;
        var t = panel.transform;
        Candy.TextAt(t, me == null ? "THE END" : win ? "VICTORY!" : "DEFEAT", 150, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(1800, 190),
            color: win || me == null ? Candy.GoldText : Candy.H("ff5a64"));
        var reason = Candy.TextAt(t, CeremonyData.Reason, 38, new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(1800, 60));
        reason.textWrappingMode = TextWrappingModes.Normal;

        // MVP card
        var mvp = CeremonyData.MatchMvp;
        var mc = Candy.Card(t, "MVP", Candy.QuestCard, new Vector2(0.5f, 0.5f), new Vector2(-430, -40), new Vector2(760, 400));
        Candy.Ribbon(mc.parent, "MVP", Candy.H("f2a922"), new Vector2(0.5f, 1), new Vector2(0, 40), new Vector2(360, 100), 54);
        if (mvp != null)
        {
            var por = Candy.Portrait(mc, mvp.color, new Vector2(0, 0.5f), new Vector2(40, 10), 200);
            por.pivot = new Vector2(0, 0.5f);
            Candy.IconAt(por, "crown", new Vector2(0.5f, 1), new Vector2(0, 20), 110).rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Candy.TextAt(mc, mvp.DisplayName, 56, new Vector2(0, 1), new Vector2(270, -80), new Vector2(460, 70), TextAlignmentOptions.Left, Candy.GoldText).rectTransform.pivot = new Vector2(0, 0.5f);
            string stats = mvp.isTraitor
                ? $"Traitor\nKnockouts: {mvp.knockouts}"
                : $"Score {mvp.MvpScore}\nChores {mvp.tasksDone} • Correct votes {mvp.correctVotes}\nReports {mvp.bodiesReported} • Sabotages fixed {mvp.sabotagesFixed}";
            var st = Candy.TextAt(mc, stats, 30, new Vector2(0, 1), new Vector2(270, -200), new Vector2(470, 160), TextAlignmentOptions.TopLeft, Color.white);
            st.rectTransform.pivot = new Vector2(0, 0.5f);
            st.textWrappingMode = TextWrappingModes.Normal;
        }

        // rewards + who the traitors were
        var rc = Candy.Card(t, "Rewards", Candy.PanelNavy, new Vector2(0.5f, 0.5f), new Vector2(430, -40), new Vector2(760, 400));
        Candy.Ribbon(rc.parent, "REWARDS", Candy.H("31c26b"), new Vector2(0.5f, 1), new Vector2(0, 40), new Vector2(420, 100), 50);
        int xp = CeremonyData.XpFor(me), coins = CeremonyData.CoinsFor(me);
        if (me != null && !CeremonyData.RewardsGiven) { PlayerProfile.AddXp(xp); PlayerProfile.AddCoins(coins); CeremonyData.RewardsGiven = true; }
        Candy.Pill(rc, "star", $"+{xp} XP", new Vector2(0.5f, 1), new Vector2(-170, -92), 300, null, 84);
        Candy.Pill(rc, "coin", $"+{coins}", new Vector2(0.5f, 1), new Vector2(170, -92), 300, null, 84);
        var traitors = CeremonyData.Knights.Where(k => k.isTraitor).ToList();
        string names = traitorNames ?? string.Join(" & ", traitors.Select(k => k.DisplayName));
        var tl = Candy.TextAt(rc, $"The Traitor{(traitors.Count > 1 ? "s were" : " was")}:", 32, new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(700, 50), color: Candy.H("ffb3b8"));
        _ = tl;
        var tn = Candy.TextAt(rc, names, 40, new Vector2(0.5f, 0), new Vector2(0, 86), new Vector2(700, 60));
        tn.textWrappingMode = TextWrappingModes.Normal;
        for (int i = 0; i < traitors.Count; i++)
            Candy.Portrait(rc, traitors[i].color, new Vector2(0.5f, 0), new Vector2((i - (traitors.Count - 1) / 2f) * 70, 24), 58).pivot = new Vector2(0.5f, 0.5f);

        Candy.Button(t, CandyStyle.Gold, "PLAY AGAIN", "play", new Vector2(0.5f, 0), new Vector2(230, 60), new Vector2(560, 150), () => playAgain?.Invoke(), 64, false, "PLAY AGAIN");
        Candy.Button(t, CandyStyle.Blue, "LOBBY", "home", new Vector2(0.5f, 0), new Vector2(-250, 60), new Vector2(400, 150), () => lobby?.Invoke(), 60, false, "LOBBY");
        return panel;
    }
}
