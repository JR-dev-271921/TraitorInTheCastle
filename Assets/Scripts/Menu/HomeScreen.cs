using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Home + Lobby screens (Home.unity). The 3D stages are built by AgentScripts/BuildHome.cs; this script spawns the
/// knights and builds both UIs in the candy style (Doc/Reference/Home.png, Lobby.png). START loads the Castle and
/// starts the match with the host rules (<see cref="MatchSettings"/>).
/// </summary>
public class HomeScreen : MonoBehaviour
{
    public static HomeScreen I { get; private set; }

    [Header("Scene")]
    public GameObject knightPrefab;
    public Camera cam;
    public Transform homeCamPose, lobbyCamPose;
    public Transform[] homeSlots;
    public Transform[] lobbySlots;
    public Transform previewSlot;
    public Camera previewCam;
    public RectTransform roomCodeRoot;     // world-space canvas on the lobby table

    static readonly (string name, string hex)[] Bots =
        { ("Sir Roland", "e8343f"), ("Lady Mira", "8a5cf0"), ("Brother Tuck", "21b5b0"), ("Squire Ned", "31c26b"), ("Dame Elsa", "ff8a24") };

    RectTransform root, safe, homeUI, lobbyUI, rowsArea;
    Image fade;
    TMP_Text toast;
    float toastTimer;
    CharacterCustomizer playerHome, playerLobby, prankster;
    readonly List<CandyButton> tabs = new List<CandyButton>();
    int tab;
    RenderTexture previewRT;
    TMP_Text roomCodePill;

    [Header("Lobby")]
    public Transform doorLeft, doorRight;
    public GameObject doorGlow;
    public Transform[] guardSlots;
    public Transform doorPoint;
    public Transform copyFlag;
    [Tooltip("Seconds to gather at least 3 knights before the guards close the lobby.")]
    public float lobbyTimeout = 30f;
    public const int MinKnights = 3;

    class LobbyKnight
    {
        public string name; public bool host; public Transform t; public KnightAnimator a; public Transform slot;
        public GameObject tag; public bool joined; public float joinAt;
    }

    readonly List<LobbyKnight> lobbyKnights = new List<LobbyKnight>();
    readonly List<KnightAnimator> guards = new List<KnightAnimator>();
    bool lobbyBusy;
    CanvasGroup lobbyGroup;
    TMP_Text countText, timerText;
    RectTransform timerPill, closedCard, askCard;
    CandyButton startButton;

    /// <summary>Knights currently in the lobby (the host counts).</summary>
    public int LobbyCount { get { int n = 0; foreach (var k in lobbyKnights) if (k.joined) n++; return n; } }

    public bool InLobby => lobbyUI && lobbyUI.gameObject.activeSelf;

    void Awake()
    {
        I = this;
        QualityTier.Apply();                       // frame-rate cap + quality level per tier
        QualitySettings.vSyncCount = 0;
        if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        if (previewRT) previewRT.Release();
    }

    void Start()
    {
        DynamicGI.UpdateEnvironment();
        SpawnKnights();
        var canvas = Candy.MakeCanvas(transform, "Menu Canvas", 10);
        root = (RectTransform)canvas.transform;
        safe = UIKit.Rect(root, "SafeArea", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero);
        safe.gameObject.AddComponent<SafeArea>();
        BuildHome();
        BuildLobby();
        toast = Candy.TextAt(root, "", 50, new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(1600, 80));
        fade = UIKit.Stretch(root, "Fade", Candy.Navy);
        fade.raycastTarget = false;
        ShowHome(false);
        if (MatchSettings.OpenLobbyOnLoad) { MatchSettings.OpenLobbyOnLoad = false; ShowLobby(); }
        StartCoroutine(FadeIn());
        // runs on the prankster itself, so switching menus (StopAllCoroutines here) doesn't cancel it
        if (prankster && playerHome) prankster.StartCoroutine(Pranks(prankster, playerHome));
    }

    void Update()
    {
        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            toast.alpha = Mathf.Clamp01(toastTimer * 2f);
        }
    }

    void Toast(string s)
    {
        toast.text = s;
        toast.alpha = 1f;
        toastTimer = 2.2f;
    }

    // ------------------------------------------------------------------ knights

    CharacterCustomizer Spawn(Transform slot, Color color, string helmet, string top, string bottom, string item, string idleState = KnightAnimator.Idle)
    {
        var k = Instantiate(knightPrefab, slot.position, slot.rotation, slot);
        KnightSize.Enlarge(k);                                // menus are staged around the old 1.92 m knight
        k.transform.localScale = Vector3.one;
        var c = k.GetComponent<CharacterCustomizer>();
        c.helmet = helmet; c.top = top; c.bottom = bottom; c.item = item;
        c.SetColor(color);
        c.Apply();
        var a = k.GetComponent<KnightAnimator>();
        a.idleState = idleState;
        return c;
    }

    void SpawnKnights()
    {
        // Home: party lineup, player's knight biggest in the middle.
        if (homeSlots.Length >= 5)
        {
            playerHome = Spawn(homeSlots[0], PlayerProfile.Color, PlayerProfile.Helmet, PlayerProfile.Top, PlayerProfile.Bottom, PlayerProfile.Item);
            prankster = Spawn(homeSlots[1], Candy.H("e8343f"), "Helmet_Horns", "Top_RoyalCape", "", "Item_WoodenSword");
            Spawn(homeSlots[2], Candy.H("ff6fae"), "Helmet_TriplePlume", "Top_CrestTabard", "Bottom_GoldGreaves", "");
            Spawn(homeSlots[3], Candy.H("e9edf5"), "Helmet_KettleHat", "Top_Chainmail", "Bottom_LeatherBoots", "Item_RoundShield");
            Spawn(homeSlots[4], Candy.H("31c26b"), "", "", "Bottom_LeatherBoots", "Item_Lantern", KnightAnimator.Wave);
        }
        // Lobby: the host + the five castle knights (they arrive over time through the big door) and two door guards.
        var rng = new System.Random(7);
        var lib = knightPrefab.GetComponent<CharacterCustomizer>().library;
        for (int i = 0; i < lobbySlots.Length && i < 6; i++)
        {
            CharacterCustomizer c;
            string name;
            Color col;
            if (i == 0)
            {
                col = PlayerProfile.Color;
                c = playerLobby = Spawn(lobbySlots[0], col, PlayerProfile.Helmet, PlayerProfile.Top, PlayerProfile.Bottom, PlayerProfile.Item);
                name = PlayerProfile.Name;
            }
            else
            {
                var b = Bots[i - 1];
                col = Candy.H(b.hex);
                string Pick(CosmeticSlot s) { var l = lib.InSlot(s); return rng.NextDouble() < 0.6 ? l[rng.Next(l.Count)].id : ""; }
                c = Spawn(lobbySlots[i], col, Pick(CosmeticSlot.Helmet), Pick(CosmeticSlot.Top), Pick(CosmeticSlot.Bottom), Pick(CosmeticSlot.Item));
                name = b.name;
            }
            lobbyKnights.Add(new LobbyKnight
            {
                name = name, host = i == 0, t = c.transform, a = c.GetComponent<KnightAnimator>(), slot = lobbySlots[i],
                tag = NameTag(c.transform, name, col, i == 0),
            });
        }
        if (guardSlots != null)
            foreach (var g in guardSlots)
            {
                var gc = Spawn(g, Candy.H("a9b2c4"), "Helmet_KettleHat", "Top_Chainmail", "Bottom_LeatherBoots", "Item_Pike");
                guards.Add(gc.GetComponent<KnightAnimator>());
            }
        // Season pass preview knight (rendered into the Season card).
        if (previewSlot && previewCam)
        {
            Spawn(previewSlot, Candy.H("8a5cf0"), "Helmet_TriplePlume", "Top_RoyalCape", "", "");
            previewRT = new RenderTexture(512, 512, 16) { name = "SeasonPreview" };
            previewCam.targetTexture = previewRT;
        }
    }

    /// <summary>Compact name tag above a lobby knight: navy pill with the knight's colour dot (a crown for the host) and the name.</summary>
    GameObject NameTag(Transform knight, string name, Color color, bool host)
    {
        var go = new GameObject("Tag", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(knight, false);
        go.transform.localPosition = new Vector3(0, 2.45f, 0);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.AddComponent<Billboard>();
        var rt = (RectTransform)go.transform;
        rt.localScale = Vector3.one * 0.0042f;
        const float h = 74f, dot = 42f;
        var probe = Candy.Text(rt, name, 44);
        float w = probe.GetPreferredValues(name, 2000, 200).x;
        Destroy(probe.gameObject);
        rt.sizeDelta = new Vector2(w + dot + 64, h);
        Candy.Img(rt, "Border", "RR", Candy.Navy);
        Candy.Img(rt, "Glass", "RR", new Color(0.078f, 0.067f, 0.165f, 0.72f), Candy.Fill(rt, "Glass", 4));
        if (host)
            Candy.IconAt(rt, "crown", new Vector2(0, 0.5f), new Vector2(12, 3), dot + 12).rectTransform.pivot = new Vector2(0, 0.5f);
        else
        {
            var d = Candy.Rect(rt, "Dot", new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(dot, dot), new Vector2(0, 0.5f));
            Candy.Img(d, "Border", "Circle", Candy.Navy);
            Candy.Img(d, "Fill", "Circle", color, Candy.Fill(d, "Fill", 5));
        }
        var t = Candy.Text(rt, name, 44, host ? Candy.GoldText : Color.white, TextAlignmentOptions.Left);
        t.margin = new Vector4(dot + 30, 0, 16, 0);
        return go;
    }

    // ------------------------------------------------------------------ Home prank
    /// <summary>The horned knight tiptoes behind the player's knight and pokes it in the backside with his wooden sword.</summary>
    static IEnumerator Pranks(CharacterCustomizer prank, CharacterCustomizer victim)
    {
        var pt = prank.transform; var vt = victim.transform;
        var pa = prank.GetComponent<KnightAnimator>(); var va = victim.GetComponent<KnightAnimator>();
        Vector3 home = pt.position; var homeRot = pt.rotation; var vRot = vt.rotation;
        yield return new WaitForSeconds(3.5f);
        while (true)
        {
            var behind = vt.position + vt.forward * -1.15f + vt.right * 0.25f;      // just behind the player's knight
            yield return Walk(pt, behind, 1.1f);                                    // tiptoe
            var d = vt.position - pt.position; d.y = 0;
            pt.rotation = Quaternion.LookRotation(d);
            yield return new WaitForSeconds(0.4f);                                  // sneaky pause...
            pa.PlayOverride(KnightAnimator.Attack, KnightAnimator.AttackLength);    // poke!
            yield return new WaitForSeconds(KnightAnimator.AttackHit);
            prank.StartCoroutine(Yelp(vt, va, vRot));
            yield return new WaitForSeconds(KnightAnimator.AttackLength - KnightAnimator.AttackHit);
            yield return Walk(pt, home, 5.2f);                                      // run for it
            pt.rotation = homeRot;
            pa.PlayOverride(KnightAnimator.Wave, 1.6f);                             // who, me?
            yield return new WaitForSeconds(Random.Range(7f, 11f));
        }
    }

    static IEnumerator Yelp(Transform vt, KnightAnimator va, Quaternion faceRot)
    {
        var mark = Candy.NameTag(vt, "<color=#ff5a64>!?</color>", Color.white, new Vector3(0, 2.6f, 0), 11f);
        va.PlayOverride(KnightAnimator.Cheer, 0.6f);                                // arms flung up
        var p0 = vt.position;
        var back = faceRot * Quaternion.Euler(0, 180, 0);
        for (float t = 0; t < 0.5f; t += Time.deltaTime)
        {
            float k = t / 0.5f;
            vt.position = p0 + Vector3.up * Mathf.Sin(Mathf.PI * k) * 0.6f;
            vt.rotation = Quaternion.Slerp(faceRot, back, Mathf.SmoothStep(0, 1, k));   // spins round to see who did it
            yield return null;
        }
        vt.position = p0;
        va.PlayOverride(KnightAnimator.Tremble, 0.9f);                              // fuming
        yield return new WaitForSeconds(0.9f);
        Object.Destroy(mark.gameObject);
        for (float t = 0; t < 0.35f; t += Time.deltaTime) { vt.rotation = Quaternion.Slerp(back, faceRot, t / 0.35f); yield return null; }
        vt.rotation = faceRot;
    }

    // ------------------------------------------------------------------ Home UI

    static void Center(CandyButton b, Vector2 pos)
    {
        var rt = (RectTransform)b.transform;
        rt.pivot = UIKit.C;
        rt.anchoredPosition = pos;
    }

    void BuildHome()
    {
        homeUI = Candy.Fill(safe, "Home");
        var t = homeUI;
        var tl = new Vector2(0, 1); var tr = new Vector2(1, 1);

        // Player avatar + level (top-left)
        var av = Candy.Badge(t, "", CandyStyle.Gold, tl, new Vector2(60, -24), new Vector2(120, 120), 10);
        Candy.Portrait(av, PlayerProfile.Color, UIKit.C, new Vector2(0, 4), 104).pivot = UIKit.C;
        Candy.TextAt(t, PlayerProfile.Name, 54, tl, new Vector2(196, -30), new Vector2(500, 64), TextAlignmentOptions.Left);
        Candy.TextAt(t, "LV " + PlayerProfile.Level, 40, tl, new Vector2(198, -92), new Vector2(300, 50), TextAlignmentOptions.Left, Candy.GoldText);

        // Currencies (top-right)
        Candy.Pill(t, "gem", PlayerProfile.Gems.ToString(), tr, new Vector2(-64, -36), 270, () => Toast("The shop opens soon!"));
        Candy.Pill(t, "coin", PlayerProfile.Coins.ToString("N0"), tr, new Vector2(-370, -36), 330, () => Toast("The shop opens soon!"));

        // Logo (top-centre)
        Candy.IconAt(t, "crown", new Vector2(0.5f, 1), new Vector2(0, -6), 130).rectTransform.pivot = new Vector2(0.5f, 1);
        var logo = Candy.TextAt(t, "TRAITOR", 176, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(1000, 190),
            TextAlignmentOptions.Center, Candy.GoldText);
        logo.rectTransform.pivot = new Vector2(0.5f, 1);
        logo.characterSpacing = -2;
        Candy.Ribbon(t, "IN THE CASTLE", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, -278), new Vector2(480, 90), 54)
            .pivot = new Vector2(0.5f, 1);

        // Season pass card (left)
        var season = Candy.Card(t, "SeasonCard", Candy.SeasonCard, tl, new Vector2(60, -200), new Vector2(330, 580));
        Candy.TextAt(season, "SEASON 1", 52, new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(300, 64), color: Candy.GoldText);
        if (previewRT)
        {
            var raw = Candy.Rect(season, "Preview", new Vector2(0.5f, 1), new Vector2(0, -78), new Vector2(290, 290)).gameObject.AddComponent<RawImage>();
            raw.texture = previewRT;
            raw.raycastTarget = false;
        }
        Candy.TextAt(season, PlayerProfile.SeasonXp.ToString(), 40, new Vector2(0, 0), new Vector2(18, 150), new Vector2(60, 50), TextAlignmentOptions.Left);
        Candy.Bar(season, new Vector2(0.5f, 0), new Vector2(0, 156), new Vector2(170, 36), Candy.H("ffc83d"), PlayerProfile.SeasonXp / (float)PlayerProfile.SeasonXpMax);
        Candy.TextAt(season, PlayerProfile.SeasonXpMax.ToString(), 40, new Vector2(1, 0), new Vector2(-18, 150), new Vector2(60, 50), TextAlignmentOptions.Right);
        Candy.Button(season, CandyStyle.Gold, "PASS", null, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(262, 96), () => Toast("Season Pass coming soon!"), 50);

        // Quests card (right)
        var quests = Candy.Card(t, "QuestsCard", Candy.QuestCard, tr, new Vector2(-60, -200), new Vector2(330, 580));
        Candy.TextAt(quests, "QUESTS", 52, new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(300, 64), color: Candy.GoldText);
        var qs = new[] { ("broom", CandyStyle.Gold, 3, 5, "b7743f"), ("bell", CandyStyle.Blue, 1, 1, "2e7bf0"), ("dagger", CandyStyle.Red, 0, 2, "e8343f") };
        for (int i = 0; i < qs.Length; i++)
        {
            var (icon, style, done, total, col) = qs[i];
            float y = -120 - i * 140;
            var tile = Candy.Badge(quests, "", style, new Vector2(0, 1), new Vector2(18, y), new Vector2(92, 92), 10);
            tile.GetChild(1).GetComponent<UIGradient>().Set(new[] { Color.Lerp(Candy.H(col), Color.white, 0.3f), Candy.H(col) });
            foreach (var img in tile.GetComponentsInChildren<Image>()) if (img.sprite == Candy.S("Circle")) img.sprite = Candy.S("RR");
            foreach (var img in tile.GetComponentsInChildren<Image>()) img.type = Image.Type.Sliced;
            Candy.IconAt(tile, icon, UIKit.C, Vector2.zero, 74).rectTransform.pivot = UIKit.C;
            Candy.TextAt(quests, $"{done}/{total}", 44, new Vector2(0, 1), new Vector2(124, y - 2), new Vector2(160, 50), TextAlignmentOptions.Left);
            Candy.Bar(quests, new Vector2(0, 1), new Vector2(124, y - 58), new Vector2(180, 30), Candy.H("31c26b"), done / (float)total);
        }

        // Bottom row
        var bl = new Vector2(0, 0); var bc = new Vector2(0.5f, 0); var brt = new Vector2(1, 0);
        var shop = Candy.Button(t, CandyStyle.Gold, "", "bag", bl, Vector2.zero, new Vector2(140, 140), () => Toast("The shop opens soon!"), 0, false, "Shop");
        Center(shop, new Vector2(150, 118));
        Candy.Badge(shop.face, "NEW", CandyStyle.Red, new Vector2(0.5f, 1), new Vector2(0, 26), new Vector2(118, 52), 34);
        var wardrobe = Candy.Button(t, CandyStyle.Blue, "", "shirt", bl, Vector2.zero, new Vector2(140, 140), Wardrobe, 0, false, "Wardrobe");
        Center(wardrobe, new Vector2(320, 118));
        Center(Candy.Button(t, CandyStyle.Green, "CREATE", "crown", bl, Vector2.zero, new Vector2(300, 124), () => OpenLobby("Room created!"), 52), new Vector2(580, 112));
        var glow = Candy.Img(t, "PlayGlow", "Glow", Candy.H("ffd84a"), Candy.Rect(t, "PlayGlow", bc, new Vector2(0, 122), new Vector2(880, 330), UIKit.C));
        var play = Candy.Button(t, CandyStyle.Gold, "PLAY", "play", bc, Vector2.zero, new Vector2(720, 184), () => OpenLobby(null), 128);
        Center(play, new Vector2(0, 124));
        play.glow = glow;
        play.shadowDepth = 12f;
        Center(Candy.Button(t, CandyStyle.Blue, "JOIN", "key", brt, Vector2.zero, new Vector2(300, 124), () => OpenLobby("Online rooms are coming soon: here is a local room."), 52), new Vector2(-580, 112));
        var friends = Candy.Button(t, CandyStyle.Green, "", "friends", brt, Vector2.zero, new Vector2(140, 140), () => Toast("Friends list coming soon!"), 0, false, "Friends");
        Center(friends, new Vector2(-320, 118));
        Candy.Badge(friends.face, "3", CandyStyle.Green, new Vector2(1, 1), new Vector2(26, 26), new Vector2(62, 62), 38);
        Center(Candy.Button(t, CandyStyle.Navy, "", "gear", brt, Vector2.zero, new Vector2(140, 140), OpenSettings, 0, false, "Settings"), new Vector2(-150, 118));
    }

    GameObject settingsPanel;

    /// <summary>Settings popup: Skip Victory Ceremony, sound effects.</summary>
    void OpenSettings()
    {
        if (settingsPanel) { Destroy(settingsPanel); return; }
        settingsPanel = UIKit.Stretch(root, "Settings", new Color(0.05f, 0.04f, 0.12f, 0.7f)).gameObject;
        var dim = settingsPanel.AddComponent<Button>();
        dim.transition = Selectable.Transition.None;
        dim.onClick.AddListener(() => { Destroy(settingsPanel); settingsPanel = null; });
        var card = Candy.Card(settingsPanel.transform, "Card", Candy.PanelNavy, UIKit.C, new Vector2(0, -20), new Vector2(1100, 690));
        var panel = (RectTransform)card.parent;
        Candy.Ribbon(panel, "SETTINGS", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 40), new Vector2(620, 116), 60);
        Candy.Button(panel, CandyStyle.Red, "", "back", new Vector2(1, 1), new Vector2(26, 26), new Vector2(110, 110),
            () => { Destroy(settingsPanel); settingsPanel = null; }, 0, false, "Close");
        void Row(float y, string icon, CandyStyle style, string label, string hint, bool on, System.Action<bool> set)
        {
            var r = Candy.Rect(card, label, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(960, 130));
            Candy.Img(r, "Bg", "RR", new Color(0.078f, 0.067f, 0.165f, 0.45f));
            var b = Candy.Button(r, style, "", icon, new Vector2(0, 0.5f), new Vector2(20, 3), new Vector2(96, 92), null, 0, false, label + " icon");
            b.Button.interactable = false;
            Candy.TextAt(r, label, 46, new Vector2(0, 0.5f), new Vector2(140, 18), new Vector2(600, 60), TextAlignmentOptions.Left);
            Candy.TextAt(r, hint, 28, new Vector2(0, 0.5f), new Vector2(140, -30), new Vector2(620, 44), TextAlignmentOptions.Left, Candy.H("cfc8f5"));
            Candy.Switch(r, new Vector2(1, 0.5f), new Vector2(-24, 0), on, v => set(v)).Invoke(on);
            r.Find("Switch").GetComponent<RectTransform>().pivot = new Vector2(1, 0.5f);
        }
        Row(-120, "crown", CandyStyle.Gold, "Skip Victory Ceremony", "Go straight to the results after a match.", GameSettings.SkipCeremony, v => GameSettings.SkipCeremony = v);
        Row(-280, "bell", CandyStyle.Blue, "Sound Effects", "Drums, trumpets, boings and splats.", GameSettings.SfxVolume > 0.5f, v => GameSettings.SfxVolume = v ? 1f : 0f);
        // graphics tier (auto-picked from the device on first launch)
        var gr = Candy.Rect(card, "Graphics", new Vector2(0.5f, 1), new Vector2(0, -440), new Vector2(960, 130));
        Candy.Img(gr, "Bg", "RR", new Color(0.078f, 0.067f, 0.165f, 0.45f));
        var gi = Candy.Button(gr, CandyStyle.Green, "", "gear", new Vector2(0, 0.5f), new Vector2(20, 3), new Vector2(96, 92), null, 0, false, "Graphics icon");
        gi.Button.interactable = false;
        Candy.TextAt(gr, "Graphics", 46, new Vector2(0, 0.5f), new Vector2(140, 18), new Vector2(400, 60), TextAlignmentOptions.Left);
        Candy.TextAt(gr, "Low saves battery on older phones.", 28, new Vector2(0, 0.5f), new Vector2(140, -30), new Vector2(460, 44), TextAlignmentOptions.Left, Candy.H("cfc8f5"));
        var tierButtons = new List<CandyButton>();
        foreach (GraphicsTier tier in System.Enum.GetValues(typeof(GraphicsTier)))
        {
            var tt = tier;
            var b = Candy.Button(gr, QualityTier.Current == tier ? CandyStyle.Gold : CandyStyle.Navy, tier.ToString().ToUpperInvariant(), null, new Vector2(1, 0.5f),
                new Vector2(-24 - (2 - (int)tier) * 150, 3), new Vector2(140, 80), null, 30, false, "Graphics " + tier);
            b.transform.GetComponent<RectTransform>().pivot = new Vector2(1, 0.5f);
            tierButtons.Add(b);
            b.Button.onClick.AddListener(() =>
            {
                QualityTier.Set(tt);
                for (int j = 0; j < tierButtons.Count; j++) Candy.SetStyle(tierButtons[j], j == (int)tt ? CandyStyle.Gold : CandyStyle.Navy);
            });
        }
    }

    /// <summary>Wardrobe (for now): roll a new colour + outfit for the player's knight and remember it.</summary>
    void Wardrobe()
    {
        var lib = knightPrefab.GetComponent<CharacterCustomizer>().library;
        string Pick(CosmeticSlot s) { var l = lib.InSlot(s); return Random.value < 0.65f ? l[Random.Range(0, l.Count)].id : ""; }
        PlayerProfile.Color = PlayerProfile.Palette[Random.Range(0, PlayerProfile.Palette.Length)];
        PlayerProfile.Helmet = Pick(CosmeticSlot.Helmet); PlayerProfile.Top = Pick(CosmeticSlot.Top);
        PlayerProfile.Bottom = Pick(CosmeticSlot.Bottom); PlayerProfile.Item = Pick(CosmeticSlot.Item);
        PlayerProfile.Apply(playerHome);
        PlayerProfile.Apply(playerLobby);
        var av = homeUI.Find("Badge/Portrait/Helmet");
        if (av) av.GetComponent<Image>().color = PlayerProfile.Color;
        playerHome.GetComponent<KnightAnimator>().PlayOverride(KnightAnimator.Cheer, 1.2f);
        Toast("New look!");
    }

    // ------------------------------------------------------------------ Lobby UI

    void BuildLobby()
    {
        lobbyUI = Candy.Fill(safe, "Lobby");
        lobbyGroup = lobbyUI.gameObject.AddComponent<CanvasGroup>();
        var t = lobbyUI;
        var tl = new Vector2(0, 1);

        // Compact header: back | knights n/10 | INVITE | chat | room code + copy
        var back = Candy.Button(t, CandyStyle.Red, "", "back", tl, new Vector2(36, -24), new Vector2(88, 88), () => ShowHome(true), 0, false, "Back");
        back.shadowDepth = 8f;
        countText = Candy.Pill(t, "helmet_fill", "1/10", tl, new Vector2(178, -30), 196, null, 76);
        var countPill = countText.transform.parent;
        var oldIcon = countPill.Find("Icon helmet_fill");
        if (oldIcon) Destroy(oldIcon.gameObject);
        Candy.Portrait(countPill, Candy.H("ffc83d"), new Vector2(0, 0.5f), new Vector2(16, 4), 92).pivot = UIKit.C;
        countText.margin = new Vector4(64, 0, 14, 0);
        var invite = Candy.Button(t, CandyStyle.Green, "INVITE", "whatsapp", tl, new Vector2(392, -24), new Vector2(236, 88), Invite, 40);
        invite.shadowDepth = 8f;
        var chat = Candy.Button(t, CandyStyle.Navy, "", "chat", tl, new Vector2(646, -24), new Vector2(88, 88), () => Toast("Chat coming soon!"), 0, false, "Chat");
        chat.shadowDepth = 8f;
        var cp = Candy.Rect(t, "RoomCodePill", tl, new Vector2(752, -30), new Vector2(300, 76));
        Candy.Img(cp, "Border", "RR", Candy.Navy);
        Candy.Img(cp, "Glass", "RR", Candy.NavyGlass, Candy.Fill(cp, "Glass", 6));
        roomCodePill = Candy.Text(cp, MatchSettings.RoomCode, 40, Color.white, TextAlignmentOptions.Center, true, Candy.Fill(cp, "Text"));
        roomCodePill.margin = new Vector4(16, 0, 76, 0);
        var copy = Candy.Button(cp, CandyStyle.Navy, "", "copy", new Vector2(1, 0.5f), new Vector2(-7, 3), new Vector2(66, 62), CopyCode, 0, false, "Copy Code");
        copy.shadowDepth = 5f; copy.pressDepth = 4f;

        // Countdown until the guards close the lobby
        timerText = Candy.Pill(t, "clock", "", tl, new Vector2(48, -138), 600, null, 70);
        timerPill = (RectTransform)timerText.transform.parent;

        // Host rules panel (right), compact
        var tr = new Vector2(1, 1);
        var card = Candy.Card(t, "HostRules", Candy.PanelNavy, tr, new Vector2(-44, -54), new Vector2(600, 640));
        Candy.Ribbon((RectTransform)card.parent, "HOST RULES", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 40), new Vector2(500, 104), 54);
        string[] names = { "GAME", "ROLES", "CHORES" };
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            tabs.Add(Candy.Button(card, i == 0 ? CandyStyle.Gold : CandyStyle.Navy, names[i], null, new Vector2(0.5f, 1),
                new Vector2(-186 + i * 186, -86), new Vector2(176, 74), () => SelectTab(k), 36));
            var rt = (RectTransform)tabs[i].transform; rt.pivot = UIKit.C;
            tabs[i].shadowDepth = 7f;
        }
        var scroll = Candy.Rect(card, "Rows", new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(566, 478), new Vector2(0.5f, 1));
        scroll.gameObject.AddComponent<RectMask2D>();
        var sr = scroll.gameObject.AddComponent<ScrollRect>();
        var bg = scroll.gameObject.AddComponent<Image>(); bg.color = Color.clear;
        rowsArea = UIKit.Rect(scroll, "Content", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 600));
        sr.content = rowsArea; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30;

        startButton = Candy.Button(t, CandyStyle.Gold, "START", null, new Vector2(1, 0), new Vector2(-44, 32), new Vector2(600, 128), StartMatch, 96);
        startButton.shadowDepth = 12f;

        // "Lobby closed" card (guards cleared the hall)
        closedCard = (RectTransform)Candy.Card(root, "LobbyClosed", Candy.PanelNavy, UIKit.C, new Vector2(0, -40), new Vector2(1120, 360)).parent;
        Candy.Ribbon(closedCard, "LOBBY CLOSED", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 50), new Vector2(640, 120), 64);
        var msg = Candy.TextAt(closedCard, "Nobody else came... the guards decided you were spies!\nThe lobby is closed. Back to the castle gates...",
            40, UIKit.C, new Vector2(0, -20), new Vector2(1040, 200));
        msg.textWrappingMode = TextWrappingModes.Normal;
        closedCard.gameObject.SetActive(false);

        // the guards' question (first timeout)
        askCard = (RectTransform)Candy.Card(root, "GuardsAsk", Candy.PanelNavy, new Vector2(0.5f, 0), new Vector2(-240, 70), new Vector2(1180, 400)).parent;
        Candy.Ribbon(askCard, "THE GUARDS ASK", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 50), new Vector2(620, 116), 60);
        var q = Candy.TextAt(askCard, $"\"Sir {PlayerProfile.Name}, your companions are late.\nWill they come?\"", 46, new Vector2(0.5f, 1), new Vector2(0, -78), new Vector2(1100, 130));
        q.textWrappingMode = TextWrappingModes.Normal;
        Candy.TextAt(askCard, "If nobody comes, the guards will grow suspicious...", 30, new Vector2(0.5f, 1), new Vector2(0, -214), new Vector2(1100, 44), color: Candy.H("ffb3b8"));
        Candy.Button(askCard, CandyStyle.Green, "YES, WAIT 30s", "clock", new Vector2(0.5f, 0), new Vector2(-250, 30), new Vector2(460, 104), () => AnswerGuards(true), 44, false, "Guards Yes");
        Candy.Button(askCard, CandyStyle.Red, "LEAVE", "back", new Vector2(0.5f, 0), new Vector2(250, 30), new Vector2(360, 104), () => AnswerGuards(false), 44, false, "Guards Leave");
        askCard.gameObject.SetActive(false);
        SelectTab(0);
    }

    void SelectTab(int k)
    {
        tab = k;
        for (int i = 0; i < tabs.Count; i++) Candy.SetStyle(tabs[i], i == k ? CandyStyle.Gold : CandyStyle.Navy);
        for (int i = rowsArea.childCount - 1; i >= 0; i--) Destroy(rowsArea.GetChild(i).gameObject);
        int row = 0;
        const float rowH = 84, rowStep = 92;
        RectTransform Row(string icon, CandyStyle iconStyle, string label)
        {
            var r = Candy.Rect(rowsArea, label, new Vector2(0.5f, 1), new Vector2(0, -6 - row * rowStep), new Vector2(554, rowH), new Vector2(0.5f, 1));
            Candy.Img(r, "Border", "RR", Candy.Navy);
            Candy.Img(r, "Bg", "RR", Candy.H("2b2470"), Candy.Fill(r, "Bg", 5));
            var tile = Candy.Badge(r, "", iconStyle, new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(62, 62), 10);
            tile.pivot = new Vector2(0, 0.5f);
            Candy.IconAt(tile, icon, UIKit.C, Vector2.zero, 48).rectTransform.pivot = UIKit.C;
            Candy.TextAt(r, label, 34, new Vector2(0, 0.5f), new Vector2(86, 0), new Vector2(250, 50), TextAlignmentOptions.Left).rectTransform.pivot = new Vector2(0, 0.5f);
            row++;
            rowsArea.sizeDelta = new Vector2(0, 12 + row * rowStep);
            return r;
        }
        void Segment(RectTransform r, string[] labels, string[] icons, int selected, System.Action<int> set, bool[] enabled = null)
        {
            var btns = new List<CandyButton>();
            for (int i = 0; i < labels.Length; i++)
            {
                int k2 = i;
                var b = Candy.Button(r, i == selected ? CandyStyle.Gold : CandyStyle.Navy, labels[i], icons?[i], new Vector2(1, 0.5f),
                    new Vector2(-12 - (labels.Length - 1 - i) * 72, 3), new Vector2(66, 62), null, 34, false, $"{r.name} {i}");
                b.shadowDepth = 5; b.pressDepth = 4;
                if (enabled != null && !enabled[i]) b.Button.interactable = false;
                btns.Add(b);
                b.Button.onClick.AddListener(() =>
                {
                    set(k2);
                    for (int j = 0; j < btns.Count; j++) Candy.SetStyle(btns[j], j == k2 ? CandyStyle.Gold : CandyStyle.Navy);
                });
            }
        }
        void Stepper(RectTransform r, System.Func<int> get, System.Action<int> set, int step, string suffix)
        {
            TMP_Text val = null;
            var minus = Candy.Button(r, CandyStyle.Navy, "", "minus", new Vector2(1, 0.5f), new Vector2(-170, 3), new Vector2(60, 60), () => { set(get() - step); val.text = get() + suffix; }, 0, false, r.name + " -");
            var box = Candy.Rect(r, "Value", new Vector2(1, 0.5f), new Vector2(-78, 0), new Vector2(88, 56));
            Candy.Img(box, "Border", "RR16", Candy.Navy);
            Candy.Img(box, "Bg", "RR16", Candy.H("f6e7c1"), Candy.Fill(box, "Bg", 5));
            val = Candy.Text(box, get() + suffix, 34, Candy.H("4a2c14"), TextAlignmentOptions.Center, false);
            var plus = Candy.Button(r, CandyStyle.Navy, "", "plus", new Vector2(1, 0.5f), new Vector2(-12, 3), new Vector2(60, 60), () => { set(get() + step); val.text = get() + suffix; }, 0, false, r.name + " +");
            minus.shadowDepth = plus.shadowDepth = 5; minus.pressDepth = plus.pressDepth = 4;
        }
        void Switch(RectTransform r, bool on, System.Action<bool> set)
        {
            Candy.Switch(r, new Vector2(1, 0.5f), new Vector2(-12, 0), on, v => set(v));
            r.Find("Switch").localScale = Vector3.one * 0.82f;
        }

        if (k == 0)
        {
            Segment(Row("dagger", CandyStyle.Red, "Traitors"), new[] { "1", "2", "3" }, null, MatchSettings.Traitors - 1, v => MatchSettings.Traitors = v + 1);
            Segment(Row("clock", CandyStyle.Blue, "Time of Day"), new[] { "", "", "" }, new[] { "sun", "moon", "question" },
                (int)MatchSettings.TimeOfDay switch { 0 => 0, 1 => 1, _ => 2 },
                v => MatchSettings.TimeOfDay = v == 0 ? TimeOfDayChoice.Day : v == 1 ? TimeOfDayChoice.Night : TimeOfDayChoice.Random);
            Stepper(Row("friends", CandyStyle.Green, "Knight Speed"), () => MatchSettings.KnightSpeed, v => MatchSettings.KnightSpeed = v, 5, "%");
            Switch(Row("shieldcheck", CandyStyle.Green, "Confirm Ejects"), MatchSettings.ConfirmEjects, v => MatchSettings.ConfirmEjects = v);
            Switch(Row("mask", CandyStyle.Navy, "Anonymous Votes"), MatchSettings.AnonymousVotes, v => MatchSettings.AnonymousVotes = v);
            Stepper(Row("bell", CandyStyle.Blue, "Great Bells"), () => MatchSettings.GreatBells, v => MatchSettings.GreatBells = v, 1, "");
            Stepper(Row("clock", CandyStyle.Navy, "Bell Cooldown"), () => MatchSettings.BellCooldown, v => MatchSettings.BellCooldown = v, 5, "s");
            Stepper(Row("vote", CandyStyle.Gold, "Vote Timer"), () => MatchSettings.VoteTime, v => MatchSettings.VoteTime = v, 15, "s");
        }
        else if (k == 1)
        {
            Stepper(Row("dagger", CandyStyle.Red, "Knock-out Wait"), () => MatchSettings.KillCooldown, v => MatchSettings.KillCooldown = v, 5, "s");
            Segment(Row("question", CandyStyle.Navy, "Traitors"), new[] { "1", "2", "3" }, null, MatchSettings.Traitors - 1, v => MatchSettings.Traitors = v + 1);
        }
        else
        {
            Stepper(Row("broom", CandyStyle.Gold, "Chores Each"), () => MatchSettings.ChoresPerKnight, v => MatchSettings.ChoresPerKnight = v, 1, "");
        }
        ((RectTransform)rowsArea).anchoredPosition = Vector2.zero;
    }

    void Invite()
    {
        string msg = $"Join my castle in Traitor in the Castle! Room code: {MatchSettings.RoomCode}";
        Application.OpenURL("https://wa.me/?text=" + System.Uri.EscapeDataString(msg));
        Toast("Invite opened in WhatsApp");
    }

    /// <summary>Copies the room code (copy button in the header or the red flag on the table map).</summary>
    public void CopyCode()
    {
        GUIUtility.systemCopyBuffer = MatchSettings.RoomCode;
        Toast($"Room code {MatchSettings.RoomCode} copied!");
        if (copyFlag) StartCoroutine(Wiggle(copyFlag));
    }

    IEnumerator Wiggle(Transform t)
    {
        var r0 = t.localRotation;
        for (float k = 0; k < 0.45f; k += Time.deltaTime)
        {
            t.localRotation = r0 * Quaternion.Euler(0, 0, 12f * Mathf.Sin(k * 40f) * (1f - k / 0.45f));
            yield return null;
        }
        t.localRotation = r0;
    }

    void LateUpdate()
    {
        // Tap the red flag pinned on the table map to copy the room code.
        if (!InLobby || lobbyBusy || !copyFlag || !cam) return;
        var p = UnityEngine.InputSystem.Pointer.current;
        if (p == null || !p.press.wasPressedThisFrame) return;
        if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;
        var ray = cam.ScreenPointToRay(p.position.ReadValue());
        if (Physics.Raycast(ray, out var hit, 200f) && hit.transform == copyFlag) CopyCode();
    }

    // ------------------------------------------------------------------ flow

    void OpenLobby(string message)
    {
        ShowLobby();
        if (message != null) Toast(message);
    }

    public void ShowHome(bool animate)
    {
        StopAllCoroutines();
        homeUI.gameObject.SetActive(true);
        lobbyUI.gameObject.SetActive(false);
        closedCard.gameObject.SetActive(false);
        askCard.gameObject.SetActive(false);
        lobbyBusy = false;
        SetCam(homeCamPose);
        if (animate) StartCoroutine(FadeIn());
        else if (fade) fade.gameObject.SetActive(false);
    }

    public void ShowLobby()
    {
        StopAllCoroutines();
        homeUI.gameObject.SetActive(false);
        lobbyUI.gameObject.SetActive(true);
        SetCam(lobbyCamPose);
        if (roomCodeRoot)
        {
            var code = roomCodeRoot.Find("Code")?.GetComponent<TMP_Text>();
            if (code) code.text = MatchSettings.RoomCode;
        }
        if (roomCodePill) roomCodePill.text = MatchSettings.RoomCode;
        ResetLobby();
        StartCoroutine(LobbyRoutine());
        StartCoroutine(FadeIn());
    }

    /// <summary>Host alone at the table, everyone else still on the way, guards at the closed door.</summary>
    void ResetLobby()
    {
        lobbyBusy = false;
        lobbyGroup.interactable = true;
        lobbyGroup.alpha = 1f;
        closedCard.gameObject.SetActive(false);
        askCard.gameObject.SetActive(false);
        timerPill.gameObject.SetActive(true);
        foreach (var k in lobbyKnights)
        {
            k.a.Revive();
            k.joined = k.host;
            k.t.gameObject.SetActive(k.host);
            k.t.SetPositionAndRotation(k.slot.position, k.slot.rotation);
            k.tag.SetActive(true);
        }
        for (int i = 0; i < guards.Count; i++)
        {
            guards[i].ClearOverride();
            guards[i].transform.SetPositionAndRotation(guardSlots[i].position, guardSlots[i].rotation);
        }
        if (doorLeft) doorLeft.localRotation = Quaternion.identity;
        if (doorRight) doorRight.localRotation = Quaternion.identity;
        if (doorGlow) doorGlow.SetActive(false);
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (sr.name == "BloodSplat") Destroy(sr.gameObject);
        UpdateCount();
    }

    void UpdateCount()
    {
        countText.text = $"{LobbyCount}/10";
        startButton.Button.interactable = LobbyCount >= MinKnights && !lobbyBusy;
    }

    IEnumerator LobbyRoutine()
    {
        float t0 = Time.time, acc = 0f;
        foreach (var k in lobbyKnights)
            if (!k.host) { acc += Random.Range(3f, 20f); k.joinAt = acc; }     // some lobbies won't fill in time
        StartCoroutine(Arrivals(t0));
        int chance = 0;
        float deadline = Time.time + lobbyTimeout;
        bool ready = false;
        while (true)
        {
            UpdateCount();
            if (!ready && LobbyCount >= MinKnights)
            {
                ready = true;
                timerPill.gameObject.SetActive(false);
                Toast("The party is ready! Press START.");
            }
            if (!ready)
            {
                int left = Mathf.Max(0, Mathf.CeilToInt(deadline - Time.time));
                timerText.text = (chance == 0 ? "Waiting for knights: " : "Last chance: ") + $"{LobbyCount}/{MinKnights}   {left}s";
                if (Time.time >= deadline)
                {
                    timerPill.gameObject.SetActive(false);
                    if (chance == 0)
                    {
                        chance = 1;
                        yield return GuardsAsk();
                        if (LobbyCount >= MinKnights) continue;
                        if (!askedWait) { ShowHome(true); yield break; }
                        deadline = Time.time + lobbyTimeout;
                        timerPill.gameObject.SetActive(true);
                    }
                    else
                    {
                        yield return GuardsCloseLobby();
                        yield break;
                    }
                }
            }
            yield return null;
        }
    }

    IEnumerator Arrivals(float t0)
    {
        while (true)
        {
            float el = Time.time - t0;
            foreach (var k in lobbyKnights)
                if (!k.joined && el >= k.joinAt) { k.joined = true; StartCoroutine(Join(k)); }
            yield return null;
        }
    }

    bool askedWait, askAnswered;
    readonly List<Coroutine> guardReturns = new List<Coroutine>();

    void StopGuardReturns()
    {
        foreach (var c in guardReturns) if (c != null) StopCoroutine(c);
        guardReturns.Clear();
    }

    /// <summary>First timeout: the guards come over and ask the host whether the others are coming.</summary>
    IEnumerator GuardsAsk()
    {
        lobbyGroup.interactable = false;
        askAnswered = false;                                  // before walking over: an early tap still counts
        var host = lobbyKnights.Find(k => k.host);
        Toast("The guards approach...");
        var walks = new List<Coroutine>();
        for (int i = 0; i < guards.Count; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var spot = host.t.position + new Vector3(side * 1.9f, 0, 0.6f);
            walks.Add(StartCoroutine(WalkAndFace(guards[i].transform, spot, host.t.position)));
        }
        foreach (var w in walks) yield return w;

        askCard.gameObject.SetActive(true);
        while (!askAnswered && LobbyCount < MinKnights) yield return null;
        if (!askAnswered) { askedWait = true; Toast("A knight arrives just in time!"); }
        askCard.gameObject.SetActive(false);
        lobbyGroup.interactable = true;
        StopGuardReturns();
        for (int i = 0; i < guards.Count; i++)
            guardReturns.Add(StartCoroutine(WalkAndFace(guards[i].transform, guardSlots[i].position, guardSlots[i].position + Vector3.back)));
        if (askedWait && askAnswered) Toast("\"Very well. 30 more seconds... then we grow suspicious.\"");
    }

    IEnumerator WalkAndFace(Transform t, Vector3 spot, Vector3 look)
    {
        yield return WalkAround(t, spot, 3.4f);
        var d = look - t.position; d.y = 0;
        if (d.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(d);
    }

    /// <summary>Answer the guards (buttons, and a test hook): true = wait 30 s more, false = leave the lobby.</summary>
    public void AnswerGuards(bool wait)
    {
        askedWait = wait;
        askAnswered = true;
    }

    /// <summary>Test hook: nobody else will turn up (forces the guards to close the lobby).</summary>
    public void SimulateEmptyLobby()
    {
        foreach (var k in lobbyKnights) if (!k.joined) k.joinAt = float.MaxValue;
    }

    IEnumerator Join(LobbyKnight k)
    {
        k.t.gameObject.SetActive(true);
        k.tag.SetActive(false);
        k.t.position = doorPoint ? doorPoint.position : k.slot.position;
        yield return WalkAround(k.t, k.slot.position, 2.8f);
        k.t.rotation = k.slot.rotation;
        k.tag.SetActive(true);
        Toast($"{k.name} joined the castle!");
    }

    static IEnumerator Walk(Transform t, Vector3 target, float speed)
    {
        while (true)
        {
            var d = target - t.position; d.y = 0;
            if (d.magnitude < 0.05f) break;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(d), 720f * Time.deltaTime);
            t.position = Vector3.MoveTowards(t.position, new Vector3(target.x, t.position.y, target.z), speed * Time.deltaTime);
            yield return null;
        }
    }

    // ---- walking around the round table (centre 7.8 m in front of the door, top radius 3.5 m)
    const float TableBlock = 3.95f, TablePath = 4.6f;
    Vector3 TableCenter => doorPoint ? doorPoint.position + new Vector3(0, 0, -7.8f) : Vector3.zero;

    static bool SegmentHitsCircle(Vector2 a, Vector2 b, float r)
    {
        var ab = b - a;
        float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(-a, ab) / ab.sqrMagnitude);
        return (a + ab * t).magnitude < r;
    }

    /// <summary>Walk to target; if the straight line crosses the table, follow an arc around it instead.</summary>
    IEnumerator WalkAround(Transform t, Vector3 target, float speed)
    {
        var c = TableCenter;
        var a = new Vector2(t.position.x - c.x, t.position.z - c.z);
        var b = new Vector2(target.x - c.x, target.z - c.z);
        if (doorPoint && SegmentHitsCircle(a, b, TableBlock))
        {
            float aa = Mathf.Atan2(a.y, a.x), ab = Mathf.Atan2(b.y, b.x);
            float d = Mathf.DeltaAngle(aa * Mathf.Rad2Deg, ab * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(d) / (Mathf.PI / 8f)));
            for (int i = 0; i <= steps; i++)
            {
                float ang = aa + d * i / steps;
                yield return Walk(t, c + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * TablePath, speed);
            }
        }
        yield return Walk(t, target, speed);
    }

    /// <summary>Too few knights: the two guards march over and run whoever is there through, then the lobby closes.</summary>
    IEnumerator GuardsCloseLobby()
    {
        lobbyBusy = true;
        lobbyGroup.interactable = false;
        UpdateCount();
        Toast("\"Nobody came... SPIES!\" The guards grow suspicious!");
        StopGuardReturns();                                    // a guard still walking back to his post turns round
        var victims = lobbyKnights.FindAll(k => k.joined);
        var strikes = new List<Coroutine>();
        // one guard per knight (two at most); with a lone knight the other guard keeps watch at the door
        for (int i = 0; i < guards.Count && i < victims.Count; i++)
            strikes.Add(StartCoroutine(GuardStrike(guards[i], victims[i], i * 0.6f, victims[i].t.position.x <= TableCenter.x ? -1f : 1f)));
        foreach (var s in strikes) yield return s;
        yield return new WaitForSeconds(1.4f);
        closedCard.gameObject.SetActive(true);
        yield return new WaitForSeconds(3.6f);
        ShowHome(true);
    }

    static Transform FindDeep(Transform r, string n)
    {
        if (r.name == n) return r;
        foreach (Transform c in r) { var x = FindDeep(c, n); if (x) return x; }
        return null;
    }

    /// <summary>
    /// Pike kill: walk up, lower the pike at the victim's chest, drive it in (the victim shudders, a little blood),
    /// hold, pull it out (blood bursts, the victim falls), raise the pike again.
    /// </summary>
    IEnumerator GuardStrike(KnightAnimator g, LobbyKnight v, float delay, float side)
    {
        yield return new WaitForSeconds(delay);
        var gt = g.transform;
        const float stand = 2.6f;
        var spot = v.t.position + new Vector3(side * stand, 0, 0.5f);
        var c = TableCenter;
        var rel = new Vector2(spot.x - c.x, spot.z - c.z);                    // keep clear of the table
        if (rel.magnitude < TableBlock + 0.8f) { rel = rel.normalized * (TableBlock + 0.8f); spot = new Vector3(c.x + rel.x, spot.y, c.z + rel.y); }
        yield return WalkAround(gt, spot, 3.4f);
        var dir = v.t.position - gt.position; dir.y = 0; dir.Normalize();
        gt.rotation = Quaternion.LookRotation(dir);
        v.t.rotation = Quaternion.LookRotation(-dir);

        var pike = FindDeep(gt, "COS_Item_Pike");
        var mf = pike ? pike.GetComponent<MeshFilter>() : null;
        var chest = v.t.position + Vector3.up * 0.9f;
        if (!pike || !mf)
        {   // no pike: plain stab with the hand
            g.PlayOverride(KnightAnimator.Attack, KnightAnimator.AttackLength);
            v.a.DieAfter(KnightAnimator.AttackPull);
            yield return new WaitForSeconds(KnightAnimator.AttackPull);
            v.tag.SetActive(false);
            Blood.Spawn(v.t.position, -dir, v.slot.position.y, 1.4f);
            yield break;
        }

        var gp0 = gt.position;
        var aimer = g.GetComponent<PikeAimer>();
        if (!aimer) aimer = g.gameObject.AddComponent<PikeAimer>();
        aimer.Setup(pike);
        aimer.target = chest; aimer.dir = dir;
        // tip `pen` metres past the chest (negative = still outside), through the animated hand; applied in LateUpdate
        void Aim(float pen, float blend) { aimer.pen = pen; aimer.blend = blend; aimer.active = true; }

        // synced to the Attack clip: wind-up (0-0.42 s) lifts the hand, thrust in at 0.42 s, held, pulled out at 0.83 s
        g.PlayOverride(KnightAnimator.Attack, KnightAnimator.AttackLength);
        const float pen0 = -1.0f, pen1 = 0.65f;                       // tip 1 m short of the chest -> out of the back
        float t0 = Time.time;
        float T() => Time.time - t0;
        while (T() < 0.28f) { Aim(pen0, Mathf.SmoothStep(0, 1, T() / 0.28f)); yield return null; }
        while (T() < 0.42f)                                            // thrust
        {
            float k = (T() - 0.28f) / 0.14f;
            gt.position = gp0 + dir * 0.4f * k;
            Aim(Mathf.Lerp(pen0, pen1, k), 1f);
            yield return null;
        }
        v.a.DieAfter(KnightAnimator.AttackPull - 0.42f + 0.25f);        // shudders while run through, falls once it is out
        Blood.Spray(chest, -dir, 0.7f);
        while (T() < KnightAnimator.AttackPull) { gt.position = gp0 + dir * 0.4f; Aim(pen1, 1f); yield return null; }
        v.tag.SetActive(false);
        Blood.Spawn(v.t.position, -dir, v.slot.position.y, 1.5f);           // pulled out
        float tp = T();
        while (T() < tp + 0.25f)
        {
            float k = (T() - tp) / 0.25f;
            gt.position = gp0 + dir * 0.4f * (1 - k);
            Aim(Mathf.Lerp(pen1, pen0, k), 1f);
            yield return null;
        }
        float tr = T();
        while (T() < tr + 0.35f) { Aim(pen0, 1f - Mathf.SmoothStep(0, 1, (T() - tr) / 0.35f)); yield return null; }
        aimer.Release();
    }

    public void StartMatch()
    {
        if (lobbyBusy || LobbyCount < MinKnights) return;
        StopAllCoroutines();
        StartCoroutine(OpenGateAndGo());
    }

    /// <summary>
    /// The UI fades, the guards haul the great door open and the camera pushes in to the throne room;
    /// the party walks around the table and out through the gate; load the castle.
    /// </summary>
    IEnumerator OpenGateAndGo()
    {
        lobbyBusy = true;
        lobbyGroup.interactable = false;
        timerPill.gameObject.SetActive(false);
        MatchSettings.StartOnLoad = true;
        foreach (var k in lobbyKnights)      // anyone still walking in arrives at once
            if (k.joined) { k.t.gameObject.SetActive(true); k.t.SetPositionAndRotation(k.slot.position, k.slot.rotation); k.tag.SetActive(true); }
        foreach (var g in guards)
        {
            g.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            g.PlayOverride(KnightAnimator.DoTask, 1.8f);                   // haul the doors
        }
        if (doorGlow) doorGlow.SetActive(true);
        var c0 = cam.transform.position; var q0 = cam.transform.rotation; float f0 = cam.fieldOfView;
        var c1 = TableCenter + new Vector3(0, 4.0f, -5.2f);                  // behind the table, the gate framed ahead
        var q1 = Quaternion.LookRotation((doorPoint.position + new Vector3(0, 1.6f, 6f)) - c1);
        for (float t = 0; t < 2.0f; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t / 2.0f);
            float d = Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 1.6f);
            lobbyGroup.alpha = 1f - Mathf.Clamp01(t / 0.35f);
            if (doorLeft) doorLeft.localRotation = Quaternion.Euler(0, 100f * d, 0);
            if (doorRight) doorRight.localRotation = Quaternion.Euler(0, -100f * d, 0);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(c0, c1, e), Quaternion.Slerp(q0, q1, e));
            cam.fieldOfView = Mathf.Lerp(f0, 44f, e);
            yield return null;
        }
        Toast("The gate is open: to the castle!");
        foreach (var g in guards) g.transform.rotation = Quaternion.LookRotation(Vector3.back);
        int n = 0;
        foreach (var k in lobbyKnights)
            if (k.joined && doorPoint)
            {
                k.tag.SetActive(false);
                StartCoroutine(MarchOut(k.t, n++ * 0.3f));
            }
        yield return new WaitForSeconds(3.4f);
        yield return LoadCastle();
    }

    IEnumerator MarchOut(Transform t, float delay)
    {
        yield return new WaitForSeconds(delay);
        yield return WalkAround(t, doorPoint.position, 4.2f);
        yield return Walk(t, doorPoint.position + Vector3.forward * 4f, 4.2f);
    }

    void SetCam(Transform pose)
    {
        if (!cam || !pose) return;
        cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
        var pc = pose.GetComponent<Camera>();
        if (pc) { cam.fieldOfView = pc.fieldOfView; cam.backgroundColor = pc.backgroundColor; }
    }

    IEnumerator FadeIn()
    {
        if (!fade) yield break;
        fade.gameObject.SetActive(true);
        for (float t = 0; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            fade.color = new Color(Candy.Navy.r, Candy.Navy.g, Candy.Navy.b, 1f - t / 0.35f);
            yield return null;
        }
        fade.gameObject.SetActive(false);
    }

    IEnumerator LoadCastle()
    {
        fade.gameObject.SetActive(true);
        for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            fade.color = new Color(Candy.Navy.r, Candy.Navy.g, Candy.Navy.b, t / 0.3f);
            yield return null;
        }
        SceneManager.LoadScene(MatchSettings.CastleScene);
    }
}
