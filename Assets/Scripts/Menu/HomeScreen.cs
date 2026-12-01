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
    CharacterCustomizer playerHome, playerLobby;
    readonly List<CandyButton> tabs = new List<CandyButton>();
    int tab;
    RenderTexture previewRT;
    TMP_Text roomCodePill;

    public bool InLobby => lobbyUI && lobbyUI.gameObject.activeSelf;

    void Awake()
    {
        I = this;
        Application.targetFrameRate = 60;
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
        StartCoroutine(FadeIn());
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
            Spawn(homeSlots[1], Candy.H("e8343f"), "Helmet_Horns", "Top_RoyalCape", "", "Item_WoodenSword");
            Spawn(homeSlots[2], Candy.H("ff6fae"), "Helmet_TriplePlume", "Top_CrestTabard", "Bottom_GoldGreaves", "");
            Spawn(homeSlots[3], Candy.H("e9edf5"), "Helmet_KettleHat", "Top_Chainmail", "Bottom_LeatherBoots", "Item_RoundShield");
            Spawn(homeSlots[4], Candy.H("31c26b"), "", "", "Bottom_LeatherBoots", "Item_Lantern", KnightAnimator.Wave);
        }
        // Lobby: the player + the five castle knights around the round table.
        var rng = new System.Random(7);
        var lib = knightPrefab.GetComponent<CharacterCustomizer>().library;
        for (int i = 0; i < lobbySlots.Length && i < 6; i++)
        {
            CharacterCustomizer c;
            string name;
            if (i == 0)
            {
                c = playerLobby = Spawn(lobbySlots[0], PlayerProfile.Color, PlayerProfile.Helmet, PlayerProfile.Top, PlayerProfile.Bottom, PlayerProfile.Item);
                name = PlayerProfile.Name;
            }
            else
            {
                var b = Bots[i - 1];
                string Pick(CosmeticSlot s) { var l = lib.InSlot(s); return rng.NextDouble() < 0.6 ? l[rng.Next(l.Count)].id : ""; }
                c = Spawn(lobbySlots[i], Candy.H(b.hex), Pick(CosmeticSlot.Helmet), Pick(CosmeticSlot.Top), Pick(CosmeticSlot.Bottom), Pick(CosmeticSlot.Item));
                name = b.name;
            }
            NameTag(c.transform, name, i == 0);
        }
        // Season pass preview knight (rendered into the Season card).
        if (previewSlot && previewCam)
        {
            Spawn(previewSlot, Candy.H("8a5cf0"), "Helmet_TriplePlume", "Top_RoyalCape", "", "");
            previewRT = new RenderTexture(512, 512, 16) { name = "SeasonPreview" };
            previewCam.targetTexture = previewRT;
        }
    }

    void NameTag(Transform knight, string name, bool host)
    {
        var tag = new GameObject("Tag");
        tag.transform.SetParent(knight, false);
        tag.transform.localPosition = new Vector3(0, 2.55f, 0);
        tag.AddComponent<Billboard>();
        var t = Candy.NameTag(tag.transform, (host ? "<color=#ffd84a>" : "") + name, Color.white, Vector3.zero, 4.2f);
        Destroy(t.GetComponent<Billboard>());
        float w = t.GetPreferredValues().x;
        var check = new GameObject("Ready");
        check.transform.SetParent(tag.transform, false);
        check.transform.localPosition = new Vector3(w / 2f + 0.22f, 0.02f, 0);
        check.transform.localScale = Vector3.one * 0.3f;
        var sr = check.AddComponent<SpriteRenderer>();
        sr.sprite = Candy.Icon("check");
        sr.sortingOrder = 5;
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
        Center(Candy.Button(t, CandyStyle.Navy, "", "gear", brt, Vector2.zero, new Vector2(140, 140), () => Toast("Settings coming soon!"), 0, false, "Settings"), new Vector2(-150, 118));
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
        var t = lobbyUI;
        var tl = new Vector2(0, 1);
        Candy.Button(t, CandyStyle.Red, "", "back", tl, new Vector2(60, -30), new Vector2(110, 110), () => ShowHome(true), 0, false, "Back");
        var count = Candy.Pill(t, "helmet_fill", $"{lobbySlots.Length}/10", tl, new Vector2(196, -36), 230, null, 96);
        count.margin = new Vector4(90, 0, 20, 0);
        Candy.Button(t, CandyStyle.Green, "INVITE", "whatsapp", tl, new Vector2(450, -30), new Vector2(300, 110), Invite, 50);
        Candy.Button(t, CandyStyle.Navy, "", "chat", tl, new Vector2(774, -30), new Vector2(110, 110), () => Toast("Chat coming soon!"), 0, false, "Chat");
        // Room code, always readable (the scroll on the table is decoration)
        roomCodePill = Candy.Pill(t, "castle", MatchSettings.RoomCode, tl, new Vector2(912, -36), 330, null, 96);
        roomCodePill.margin = new Vector4(96, 0, 18, 0);

        // Host rules panel (right)
        var tr = new Vector2(1, 1);
        var card = Candy.Card(t, "HostRules", Candy.PanelNavy, tr, new Vector2(-60, -64), new Vector2(720, 790));
        Candy.Ribbon((RectTransform)card.parent, "HOST RULES", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 46), new Vector2(600, 124), 66);
        string[] names = { "GAME", "ROLES", "CHORES" };
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            tabs.Add(Candy.Button(card, i == 0 ? CandyStyle.Gold : CandyStyle.Navy, names[i], null, new Vector2(0.5f, 1),
                new Vector2(-226 + i * 226, -102), new Vector2(212, 92), () => SelectTab(k), 44));
            var rt = (RectTransform)tabs[i].transform; rt.pivot = UIKit.C;
        }
        var scroll = Candy.Rect(card, "Rows", new Vector2(0.5f, 1), new Vector2(0, -164), new Vector2(680, 590), new Vector2(0.5f, 1));
        scroll.gameObject.AddComponent<RectMask2D>();
        var sr = scroll.gameObject.AddComponent<ScrollRect>();
        var bg = scroll.gameObject.AddComponent<Image>(); bg.color = Color.clear;
        rowsArea = UIKit.Rect(scroll, "Content", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 600));
        sr.content = rowsArea; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30;

        var start = Candy.Button(t, CandyStyle.Gold, "START", null, new Vector2(1, 0), new Vector2(-60, 40), new Vector2(720, 160), StartMatch, 120);
        start.shadowDepth = 12f;
        SelectTab(0);
    }

    void SelectTab(int k)
    {
        tab = k;
        for (int i = 0; i < tabs.Count; i++) Candy.SetStyle(tabs[i], i == k ? CandyStyle.Gold : CandyStyle.Navy);
        for (int i = rowsArea.childCount - 1; i >= 0; i--) Destroy(rowsArea.GetChild(i).gameObject);
        int row = 0;
        RectTransform Row(string icon, CandyStyle iconStyle, string label)
        {
            var r = Candy.Rect(rowsArea, label, new Vector2(0.5f, 1), new Vector2(0, -8 - row * 112), new Vector2(660, 100), new Vector2(0.5f, 1));
            Candy.Img(r, "Border", "RR", Candy.Navy);
            Candy.Img(r, "Bg", "RR", Candy.H("2b2470"), Candy.Fill(r, "Bg", 5));
            var tile = Candy.Badge(r, "", iconStyle, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(76, 76), 10);
            tile.pivot = new Vector2(0, 0.5f);
            Candy.IconAt(tile, icon, UIKit.C, Vector2.zero, 60).rectTransform.pivot = UIKit.C;
            Candy.TextAt(r, label, 40, new Vector2(0, 0.5f), new Vector2(104, 0), new Vector2(330, 60), TextAlignmentOptions.Left).rectTransform.pivot = new Vector2(0, 0.5f);
            row++;
            rowsArea.sizeDelta = new Vector2(0, 16 + row * 112);
            return r;
        }
        void Segment(RectTransform r, string[] labels, string[] icons, int selected, System.Action<int> set, bool[] enabled = null)
        {
            var btns = new List<CandyButton>();
            for (int i = 0; i < labels.Length; i++)
            {
                int k2 = i;
                var b = Candy.Button(r, i == selected ? CandyStyle.Gold : CandyStyle.Navy, labels[i], icons?[i], new Vector2(1, 0.5f),
                    new Vector2(-16 - (labels.Length - 1 - i) * 88, 4), new Vector2(80, 76), null, 40, false, $"{r.name} {i}");
                b.shadowDepth = 6; b.pressDepth = 4;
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
            var minus = Candy.Button(r, CandyStyle.Navy, "", "minus", new Vector2(1, 0.5f), new Vector2(-196, 4), new Vector2(72, 72), () => { set(get() - step); val.text = get() + suffix; }, 0, false, r.name + " -");
            var box = Candy.Rect(r, "Value", new Vector2(1, 0.5f), new Vector2(-96, 0), new Vector2(116, 70));
            Candy.Img(box, "Border", "RR16", Candy.Navy);
            Candy.Img(box, "Bg", "RR16", Candy.H("f6e7c1"), Candy.Fill(box, "Bg", 5));
            val = Candy.Text(box, get() + suffix, 44, Candy.H("4a2c14"), TextAlignmentOptions.Center, false);
            var plus = Candy.Button(r, CandyStyle.Navy, "", "plus", new Vector2(1, 0.5f), new Vector2(-14, 4), new Vector2(72, 72), () => { set(get() + step); val.text = get() + suffix; }, 0, false, r.name + " +");
            minus.shadowDepth = plus.shadowDepth = 6; minus.pressDepth = plus.pressDepth = 4;
        }
        void Switch(RectTransform r, bool on, System.Action<bool> set) =>
            Candy.Switch(r, new Vector2(1, 0.5f), new Vector2(-16, 0), on, v => set(v));

        if (k == 0)
        {
            Segment(Row("dagger", CandyStyle.Red, "Traitors"), new[] { "1", "2", "3" }, null, MatchSettings.Traitors - 1, _ => { },
                new[] { true, false, false });
            Segment(Row("clock", CandyStyle.Blue, "Time of Day"), new[] { "", "", "" }, new[] { "sun", "moon", "question" },
                (int)MatchSettings.TimeOfDay switch { 0 => 0, 1 => 1, _ => 2 },
                v => MatchSettings.TimeOfDay = v == 0 ? TimeOfDayChoice.Day : v == 1 ? TimeOfDayChoice.Night : TimeOfDayChoice.Random);
            Switch(Row("shieldcheck", CandyStyle.Green, "Confirm Ejects"), MatchSettings.ConfirmEjects, v => MatchSettings.ConfirmEjects = v);
            Switch(Row("mask", CandyStyle.Navy, "Anonymous Votes"), MatchSettings.AnonymousVotes, v => MatchSettings.AnonymousVotes = v);
            Stepper(Row("bell", CandyStyle.Blue, "Great Bells"), () => MatchSettings.GreatBells, v => MatchSettings.GreatBells = v, 1, "");
            Stepper(Row("clock", CandyStyle.Navy, "Bell Cooldown"), () => MatchSettings.BellCooldown, v => MatchSettings.BellCooldown = v, 5, "s");
            Stepper(Row("vote", CandyStyle.Gold, "Vote Timer"), () => MatchSettings.VoteTime, v => MatchSettings.VoteTime = v, 15, "s");
        }
        else if (k == 1)
        {
            Stepper(Row("dagger", CandyStyle.Red, "Knock-out Wait"), () => MatchSettings.KillCooldown, v => MatchSettings.KillCooldown = v, 5, "s");
            Segment(Row("question", CandyStyle.Navy, "Traitors"), new[] { "1", "2", "3" }, null, 0, _ => { }, new[] { true, false, false });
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

    // ------------------------------------------------------------------ flow

    void OpenLobby(string message)
    {
        ShowLobby();
        if (message != null) Toast(message);
    }

    public void ShowHome(bool animate)
    {
        homeUI.gameObject.SetActive(true);
        lobbyUI.gameObject.SetActive(false);
        SetCam(homeCamPose);
        if (animate) StartCoroutine(FadeIn());
    }

    public void ShowLobby()
    {
        homeUI.gameObject.SetActive(false);
        lobbyUI.gameObject.SetActive(true);
        SetCam(lobbyCamPose);
        if (roomCodeRoot)
        {
            var code = roomCodeRoot.Find("Code")?.GetComponent<TMP_Text>();
            if (code) code.text = MatchSettings.RoomCode;
        }
        if (roomCodePill) roomCodePill.text = MatchSettings.RoomCode;
        StartCoroutine(FadeIn());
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

    public void StartMatch()
    {
        MatchSettings.StartOnLoad = true;
        StartCoroutine(LoadCastle());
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
