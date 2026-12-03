using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Builds and drives the in-game UI in the candy style (see <see cref="Candy"/>): a minimal HUD at the screen
/// edges (chores, room, role, joystick, round action buttons), the chore window, the meeting / vote screen and
/// the results screen. Canvas: 2400×1080 "Expand"; everything interactive sits inside the safe area.
/// </summary>
public class GameUI : MonoBehaviour
{
    public static GameUI I { get; private set; }

    static readonly Color TraitorRed = Candy.H("ff5a64");
    static readonly Color LoyalBlue = Candy.H("8cc2ff");

    RectTransform root, safe;
    RectTransform taskFill;
    TMP_Text taskLabel, choresText, roomText, roleText, roleHint, toastText, captionText;
    CandyButton useBtn, reportBtn, bellBtn, killBtn;
    TMP_Text bellLabel, killLabel;
    Image useGlow, rolePortrait;
    float toastTimer;

    GameObject minigameWindow;
    public MiniGame ActiveMiniGame { get; private set; }

    GameObject meetingPanel;
    TMP_Text meetingTimer, meetingResult;
    readonly Dictionary<Character, CandyButton> voteButtons = new Dictionary<Character, CandyButton>();
    readonly Dictionary<Character, TMP_Text> voteCounts = new Dictionary<Character, TMP_Text>();
    CandyButton skipButton;
    TMP_Text skipLabel;
    public bool MeetingOpen => meetingPanel != null;
    public GameObject EndPanel { get; private set; }
    public GameObject LobbyPanel { get; private set; }
    TimeOfDayChoice lobbyChoice;
    readonly Dictionary<TimeOfDayChoice, CandyButton> lobbyButtons = new Dictionary<TimeOfDayChoice, CandyButton>();
    public bool UseGlowing => useGlow && useGlow.enabled;
    public MiniMap Map { get; private set; }
    public string LastToast { get; private set; }

    void Awake()
    {
        I = this;
        EnsureEventSystem();
        Build();
    }

    void Start()
    {
        lobbyChoice = GameManager.SavedChoice;
        if (MatchSettings.StartOnLoad)
        {
            // Came from the Lobby (or PLAY AGAIN): the rules are already set.
            MatchSettings.StartOnLoad = false;
            GameManager.I?.StartMatch(lobbyChoice);
        }
        else ShowLobby();
    }

    void OnDestroy() { if (I == this) I = null; }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        var module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    // ---------------- Quick lobby (only when the Castle scene is opened directly) ----------------

    void ShowLobby()
    {
        LobbyPanel = UIKit.Stretch(root, "Lobby", new Color(0.05f, 0.04f, 0.12f, 0.86f)).gameObject;
        var t = LobbyPanel.transform;
        var card = Candy.Card(t, "Card", Candy.PanelNavy, UIKit.C, new Vector2(0, -20), new Vector2(1300, 720));
        Candy.Ribbon(card.parent, "QUICK MATCH", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 10), new Vector2(720, 120), 64);
        Candy.TextAt(card, "Time of Day", 54, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(900, 70));
        var opts = new[] { (TimeOfDayChoice.Day, "DAY", "sun"), (TimeOfDayChoice.Night, "NIGHT", "moon"), (TimeOfDayChoice.Random, "RANDOM", "question") };
        for (int i = 0; i < opts.Length; i++)
        {
            var (choice, label, icon) = opts[i];
            lobbyButtons[choice] = Candy.Button(card, CandyStyle.Navy, label, icon, new Vector2(0.5f, 1), new Vector2(-400 + i * 400, -290),
                new Vector2(360, 120), () => SelectTime(choice), 48);
        }
        Candy.TextAt(card, "Day: sunlit halls, see ~9 m.   Night: torchlight and shadows, see ~6 m.", 32,
            new Vector2(0.5f, 1), new Vector2(0, -385), new Vector2(1200, 50), color: Candy.H("cfc8f5"));
        Candy.Button(card, CandyStyle.Gold, "START", "play", new Vector2(0.5f, 0), new Vector2(0, 100), new Vector2(560, 150), StartPressed, 80);
        SelectTime(lobbyChoice);
    }

    void SelectTime(TimeOfDayChoice c)
    {
        lobbyChoice = c;
        foreach (var kv in lobbyButtons) Candy.SetStyle(kv.Value, kv.Key == c ? CandyStyle.Gold : CandyStyle.Navy);
    }

    public TimeOfDayChoice LobbyChoice => lobbyChoice;

    public void StartPressed()
    {
        GameManager.I?.StartMatch(lobbyChoice);
        if (LobbyPanel) Destroy(LobbyPanel);
        LobbyPanel = null;
    }

    // ---------------- HUD ----------------

    void Build()
    {
        var canvas = Candy.MakeCanvas(transform, "HUD Canvas", 10);
        root = (RectTransform)canvas.transform;
        safe = UIKit.Rect(root, "SafeArea", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero);
        safe.gameObject.AddComponent<SafeArea>();

        // Chores: pill with progress (top-left) + compact list under it.
        var tl = new Vector2(0, 1);
        var pill = Candy.Rect(safe, "ChoresPill", tl, new Vector2(30, -26), new Vector2(600, 88));
        Candy.Img(pill, "Border", "RR", Candy.Navy);
        Candy.Img(pill, "Glass", "RR", Candy.NavyGlass, Candy.Fill(pill, "Glass", 6));
        Candy.IconAt(pill, "broom", new Vector2(0, 0.5f), new Vector2(48, 0), 104).rectTransform.pivot = new Vector2(0.5f, 0.5f);
        taskFill = Candy.Bar(pill, new Vector2(0, 0.5f), new Vector2(104, -16), new Vector2(470, 30), Candy.H("31c26b"), 0f, new Color(1, 1, 1, 0.2f));
        ((RectTransform)taskFill.parent.parent).pivot = new Vector2(0, 0.5f);
        taskLabel = Candy.TextAt(pill, "CHORES 0/0", 38, new Vector2(0, 0.5f), new Vector2(106, 16), new Vector2(470, 46),
            TextAlignmentOptions.Left);
        taskLabel.rectTransform.pivot = new Vector2(0, 0.5f);

        var list = Candy.Rect(safe, "ChoresList", tl, new Vector2(30, -128), new Vector2(560, 200));
        var listBg = Candy.Img(list, "Bg", "RR", new Color(0.078f, 0.067f, 0.165f, 0.45f));
        listBg.raycastTarget = false;
        choresText = Candy.Text(list, "", 32, Color.white, TextAlignmentOptions.TopLeft, true, Candy.Fill(list, "Text", 18));
        choresText.textWrappingMode = TextWrappingModes.Normal;

        // Room (top-centre), live map (top-right), role badge (left, under the chores list)
        roomText = Candy.TextAt(safe, "", 60, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(900, 80), TextAlignmentOptions.Top);
        Map = MiniMap.Create(safe);
        var role = Candy.Rect(safe, "Role", tl, new Vector2(30, -344), new Vector2(520, 88));
        Candy.Img(role, "Border", "RR", Candy.Navy);
        Candy.Img(role, "Glass", "RR", Candy.NavyGlass, Candy.Fill(role, "Glass", 6));
        var roleTextRt = Candy.Fill(role, "Text", 24); roleTextRt.offsetMin = new Vector2(236, 24);
        roleText = Candy.Text(role, "", 40, Color.white, TextAlignmentOptions.Left, true, roleTextRt);
        rolePortrait = Candy.Portrait(role, Color.white, new Vector2(0, 0.5f), new Vector2(56, 6), 120).Find("Helmet").GetComponent<Image>();
        roleHint = Candy.TextAt(safe, "", 28, tl, new Vector2(36, -442), new Vector2(560, 80), TextAlignmentOptions.TopLeft, Candy.H("e6e2ff"));
        roleHint.textWrappingMode = TextWrappingModes.Normal;

        toastText = Candy.TextAt(safe, "", 46, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(1500, 80));
        toastText.textWrappingMode = TextWrappingModes.Normal;
        captionText = Candy.TextAt(root, "", 64, new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(2000, 160));
        captionText.textWrappingMode = TextWrappingModes.Normal;

        BuildJoystick();

        // Action buttons (bottom-right): round candy buttons
        var br = new Vector2(1, 0);
        useGlow = Candy.Img(safe, "UseGlow", "Glow", Candy.H("ffd84a"), Candy.Rect(safe, "UseGlow", br, new Vector2(-190, 200), new Vector2(380, 380), new Vector2(0.5f, 0.5f)));
        useBtn = Candy.Button(safe, CandyStyle.Gold, "USE", "hand", br, new Vector2(-60, 60), new Vector2(260, 260), OnUse, 46, true, "USE");
        reportBtn = Candy.Button(safe, CandyStyle.Red, "REPORT", "chat", br, new Vector2(-350, 46), new Vector2(190, 190), OnReport, 30, true, "REPORT");
        bellBtn = Candy.Button(safe, CandyStyle.Navy, "GREAT BELL", "bell", br, new Vector2(-76, 350), new Vector2(190, 190), OnBell, 28, true, "GREAT BELL");
        bellLabel = bellBtn.transform.Find("Face/Content/Label").GetComponent<TMP_Text>();
        killBtn = Candy.Button(safe, CandyStyle.Red, "KNOCK OUT", "dagger", br, new Vector2(-350, 270), new Vector2(190, 190), OnKill, 28, true, "KNOCK OUT");
        killLabel = killBtn.transform.Find("Face/Content/Label").GetComponent<TMP_Text>();
        killBtn.gameObject.SetActive(false);
    }

    void BuildJoystick()
    {
        var bl = Vector2.zero;
        var bg = Candy.Rect(safe, "Joystick", bl, new Vector2(70, 70), new Vector2(340, 340));
        Candy.Img(bg, "Ring", "Circle", new Color(0.078f, 0.067f, 0.165f, 0.55f));
        Candy.Img(bg, "Inner", "Circle", new Color(1, 1, 1, 0.12f), Candy.Fill(bg, "Inner", 10));
        var knobRt = UIKit.Rect(bg, "Knob", UIKit.C, UIKit.C, UIKit.C, Vector2.zero, new Vector2(160, 160));
        knobRt.gameObject.SetActive(false); // configure before OnEnable
        var knob = knobRt.gameObject.AddComponent<Image>();
        knob.sprite = Candy.S("Circle"); knob.color = Candy.Navy;
        var face = Candy.Img(knobRt, "Face", "CircleFill", Color.white, Candy.Fill(knobRt, "Face", 7));
        face.gameObject.AddComponent<UIGradient>().Set(new[] { Color.white, Candy.H("d9d4f2") });
        var stick = knobRt.gameObject.AddComponent<OnScreenStick>();
        stick.controlPath = "<Gamepad>/leftStick";
        stick.movementRange = 120f;
        knobRt.gameObject.SetActive(true);
    }

    // ---------------- Per-frame ----------------

    void Update()
    {
        var gm = GameManager.I;
        if (gm == null) return;

        Candy.SetBar(taskFill, gm.TaskProgress);
        taskLabel.text = $"CHORES {gm.DoneTasks}/{gm.TotalTasks}";
        if (gm.Player != null)
        {
            var p = gm.Player;
            if (p.isTraitor)
            {
                roleText.text = "TRAITOR";
                roleText.color = TraitorRed;
                var mates = gm.Traitors.Where(t => t != p).Select(t => t.displayName).ToList();
                roleHint.text = mates.Count == 0 ? "Knock out knights. Use secret passages."
                    : $"Knock out knights. Fellow Traitor{(mates.Count > 1 ? "s" : "")}: <color=#ffb3b8>{string.Join(", ", mates)}</color>";
                choresText.text = "<color=#ffb3b8>Fake chores</color>\n" + (p.tasks.Count == 0 ? "(all faked)" : string.Join("\n", p.tasks.Select(t => "• " + t.Label)));
            }
            else
            {
                roleText.text = "LOYAL KNIGHT";
                roleText.color = LoyalBlue;
                roleHint.text = "Do your chores. Find the Traitor.";
                choresText.text = p.tasks.Count == 0 ? "All chores done!" : string.Join("\n", p.tasks.Select(t => "• " + t.Label));
            }
            roomText.text = gm.RoomNameAt(p.transform.position);
            rolePortrait.color = p.color;
        }

        // Hide the controls during the moat cutscene.
        bool hideHud = gm.InCutscene || EndPanel != null;      // moat cutscene / results screen
        if (safe.gameObject.activeSelf == hideHud) safe.gameObject.SetActive(!hideHud);

        bool free = gm.State == GameState.Playing && ActiveMiniGame == null && !gm.InCutscene;
        var use = free ? gm.CurrentUse(out _) : UseKind.None;
        useBtn.Button.interactable = use != UseKind.None;
        Candy.SetLabel(useBtn, use switch { UseKind.Body => "REPORT", UseKind.Passage when gm.PlayerIsTraitor => "ENTER", _ => "USE" });
        useGlow.enabled = use != UseKind.None;
        if (useGlow.enabled)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            useGlow.rectTransform.localScale = Vector3.one * (0.95f + 0.12f * pulse);
            useGlow.color = new Color(1f, 0.85f, 0.3f, 0.35f + 0.4f * pulse);
        }
        reportBtn.Button.interactable = free && gm.NearestReportableBody() != null;
        bellBtn.Button.interactable = free && gm.CanRingBell();
        bellLabel.text = gm.PlayerBellUsed ? "NO BELLS" : gm.BellCooldownLeft > 0f ? $"BELL {Mathf.CeilToInt(gm.BellCooldownLeft)}s" : "GREAT BELL";

        killBtn.gameObject.SetActive(gm.PlayerIsTraitor && gm.Player.IsAlive);
        if (killBtn.gameObject.activeSelf)
        {
            killBtn.Button.interactable = free && gm.KnockOutTarget() != null;
            killLabel.text = gm.PlayerKillCooldown > 0f ? $"WAIT {Mathf.CeilToInt(gm.PlayerKillCooldown)}s" : "KNOCK OUT";
        }

        // Desktop shortcuts for testing in the Editor.
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.eKey.wasPressedThisFrame && useBtn.Button.interactable) OnUse();
            if (kb.rKey.wasPressedThisFrame && reportBtn.Button.interactable) OnReport();
            if (kb.bKey.wasPressedThisFrame && bellBtn.Button.interactable) OnBell();
            if (kb.qKey.wasPressedThisFrame && killBtn.gameObject.activeSelf && killBtn.Button.interactable) OnKill();
            if (kb.escapeKey.wasPressedThisFrame) CloseMinigame();
        }

        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            toastText.alpha = Mathf.Clamp01(toastTimer);
        }
    }

    public void Toast(string msg, float seconds = 3f)
    {
        LastToast = msg;
        toastText.text = msg;
        toastText.alpha = 1f;
        toastTimer = seconds;
    }

    public void ShowCaption(string msg) => captionText.text = msg ?? "";

    void OnUse() => GameManager.I?.PlayerUse();
    void OnReport() => GameManager.I?.PlayerReport();
    void OnBell() => GameManager.I?.PlayerRingBell();
    void OnKill() => GameManager.I?.PlayerKnockOut();

    // ---------------- Chore window ----------------

    public void OpenMinigame(TaskStation station)
    {
        CloseMinigame();
        minigameWindow = UIKit.Stretch(root, "ChoreWindow", new Color(0.05f, 0.04f, 0.12f, 0.6f)).gameObject;
        var content0 = Candy.Card(minigameWindow.transform, "Panel", Candy.PanelNavy, UIKit.C, new Vector2(0, -30), new Vector2(1060, 840));
        var panel = (RectTransform)content0.parent;
        Candy.Ribbon(panel, station.choreName.ToUpperInvariant(), Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 30), new Vector2(760, 116), 54);
        Candy.Button(panel, CandyStyle.Red, "", "back", new Vector2(1, 1), new Vector2(26, 26), new Vector2(110, 110), CloseMinigame, 0, true, "X");
        var content = UIKit.Rect(panel, "Content", Vector2.zero, Vector2.one, UIKit.C, new Vector2(0, -45), new Vector2(-60, -150));

        var go = content.gameObject;
        MiniGame game = station.kind switch
        {
            MiniGameKind.StirStew => go.AddComponent<StirStewGame>(),
            MiniGameKind.SharpenSword => go.AddComponent<SharpenSwordGame>(),
            MiniGameKind.RingBells => go.AddComponent<RingBellsGame>(),
            MiniGameKind.Chandelier => go.AddComponent<ChandelierGame>(),
            MiniGameKind.CopyScroll => go.AddComponent<CopyScrollGame>(),
            MiniGameKind.CountCoins => go.AddComponent<CountCoinsGame>(),
            MiniGameKind.PumpBellows => go.AddComponent<PumpBellowsGame>(),
            MiniGameKind.OilChains => go.AddComponent<OilChainsGame>(),
            MiniGameKind.WaterHerbs => go.AddComponent<WaterHerbsGame>(),
            MiniGameKind.NailHorseshoe => go.AddComponent<NailHorseshoeGame>(),
            MiniGameKind.RaisePortcullis => go.AddComponent<RaisePortcullisGame>(),
            MiniGameKind.RaiseBanner => go.AddComponent<RaiseBannerGame>(),
            MiniGameKind.DrawWater => go.AddComponent<DrawWaterGame>(),
            _ => go.AddComponent<PlaceholderGame>(),
        };
        if (game is PlaceholderGame ph) ph.action = station.placeholderAction;
        if (station.IsVisual)
        {
            bool reportedDone = false;
            game.onProgress = p =>
            {
                if (reportedDone) return;
                GameManager.I?.PlayerTaskProgress(station, p);
                reportedDone = p >= 1f;
            };
        }
        ActiveMiniGame = game;
        game.Setup(content, () =>
        {
            GameManager.I?.CompleteTask(GameManager.I.Player, station);
            CloseMinigame();
        });
        SetPlayerLocked(true);
    }

    public void CloseMinigame()
    {
        var p = GameManager.I?.Player;
        if (p) p.SetWorking(false);
        if (minigameWindow) Destroy(minigameWindow);
        minigameWindow = null;
        ActiveMiniGame = null;
        SetPlayerLocked(false);
    }

    static void SetPlayerLocked(bool locked)
    {
        var p = GameManager.I?.Player;
        if (p && p.TryGetComponent<PlayerController>(out var pc)) pc.inputLocked = locked;
    }

    // ---------------- Meeting ----------------

    public void ShowMeeting(string title, List<Character> alive)
    {
        HideMeeting();
        voteButtons.Clear();
        voteCounts.Clear();
        meetingPanel = UIKit.Stretch(root, "Meeting", new Color(0.05f, 0.04f, 0.12f, 0.72f)).gameObject;
        var card = Candy.Card(meetingPanel.transform, "Card", Candy.PanelNavy, UIKit.C, new Vector2(0, -40), new Vector2(1720, 900));
        var panel = (RectTransform)card.parent;
        Candy.Ribbon(panel, "THE GREAT BELL TOLLS", Candy.H("e8343f"), new Vector2(0.5f, 1), new Vector2(0, 40), new Vector2(980, 130), 68);
        var sub = Candy.TextAt(card, title, 40, new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1560, 56));
        sub.textWrappingMode = TextWrappingModes.Normal;
        Candy.TextAt(card, "Who is the Traitor? Tap a knight to vote.", 34, new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(1500, 50),
            color: Candy.H("cfc8f5"));

        for (int i = 0; i < alive.Count; i++)
        {
            var c = alive[i];
            int col = i % 2, row = i / 2;
            var pos = new Vector2(col == 0 ? -400 : 400, -272 - row * 134);
            var b = Candy.Button(card, c.isPlayer ? CandyStyle.Blue : CandyStyle.Navy, "", null, new Vector2(0.5f, 1), pos, new Vector2(760, 124),
                () => Vote(c), 0, false, c.isPlayer ? "You" : c.displayName);
            var content = b.face.Find("Content");
            Candy.Portrait(content, c.color, new Vector2(0, 0.5f), new Vector2(54, 4), 112).pivot = new Vector2(0.5f, 0.5f);
            Candy.TextAt(content, c.isPlayer ? "You" : c.displayName, 46, new Vector2(0, 0.5f), new Vector2(124, 0), new Vector2(480, 80),
                TextAlignmentOptions.Left).rectTransform.pivot = new Vector2(0, 0.5f);
            var badge = Candy.Badge(content, "", CandyStyle.Gold, new Vector2(1, 0.5f), new Vector2(-50, 0), new Vector2(84, 84), 44);
            badge.gameObject.SetActive(false);
            voteCounts[c] = badge.GetComponentInChildren<TMP_Text>();
            if (c.isPlayer) b.Button.interactable = false;
            voteButtons[c] = b;
        }
        skipButton = Candy.Button(card, CandyStyle.Red, "SKIP VOTE", null, new Vector2(0.5f, 0), new Vector2(-150, 70), new Vector2(440, 110), () => Vote(null), 46);
        skipLabel = skipButton.GetComponentInChildren<TMP_Text>();
        var timer = Candy.Rect(card, "TimerPill", new Vector2(0.5f, 0), new Vector2(290, 74), new Vector2(300, 90));
        Candy.Img(timer, "Border", "RR", Candy.Navy);
        Candy.Img(timer, "Glass", "RR", Candy.NavyGlass, Candy.Fill(timer, "Glass", 6));
        Candy.IconAt(timer, "clock", new Vector2(0, 0.5f), new Vector2(10, 0), 100).rectTransform.pivot = new Vector2(0.5f, 0.5f);
        meetingTimer = Candy.Text(timer, "", 46, Color.white, TextAlignmentOptions.Center, true, Candy.Fill(timer, "Text"));
        meetingTimer.margin = new Vector4(60, 0, 0, 0);
        meetingResult = Candy.TextAt(card, "", 44, new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(1600, 70), color: Candy.GoldText);
        meetingResult.textWrappingMode = TextWrappingModes.Normal;
    }

    void Vote(Character c)
    {
        GameManager.I?.PlayerCastVote(c);
        foreach (var kv in voteButtons) if (kv.Key == c && kv.Value) Candy.SetStyle(kv.Value, CandyStyle.Gold);
        if (c == null && skipButton) Candy.SetStyle(skipButton, CandyStyle.Gold);
    }

    public void SetMeetingTimer(float t) { if (meetingTimer) meetingTimer.text = $"{Mathf.CeilToInt(Mathf.Max(0, t))}s"; }

    public void LockVoting()
    {
        foreach (var b in voteButtons.Values) if (b) b.Button.interactable = false;
        if (skipButton) skipButton.Button.interactable = false;
        if (meetingTimer) meetingTimer.text = "0s";
    }

    public void ShowVoteResults(Dictionary<Character, int> votes, int skips, string result)
    {
        foreach (var kv in voteCounts)
        {
            votes.TryGetValue(kv.Key, out var n);
            kv.Value.text = n.ToString();
            kv.Value.transform.parent.gameObject.SetActive(true);
        }
        if (skipLabel) skipLabel.text = $"SKIPPED: {skips}";
        if (meetingResult) meetingResult.text = result;
    }

    public void HideMeeting()
    {
        if (meetingPanel) Destroy(meetingPanel);
        meetingPanel = null;
    }

    // ---------------- Results ----------------

    /// <summary>Big VICTORY / DEFEAT banner over the castle for a moment before the Throne Room loads.</summary>
    public void ShowEndBanner(bool win, string reason)
    {
        CloseMinigame();
        HideMeeting();
        ShowCaption(null);
        SetPlayerLocked(true);
        safe.gameObject.SetActive(false);
        EndPanel = UIKit.Stretch(root, "EndBanner", win ? new Color(0.04f, 0.1f, 0.18f, 0.35f) : new Color(0.16f, 0.02f, 0.06f, 0.4f)).gameObject;
        var t = EndPanel.transform;
        Candy.TextAt(t, win ? "VICTORY!" : "DEFEAT", 190, new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1800, 230),
            color: win ? Candy.GoldText : Candy.H("ff5a64"));
        var r = Candy.TextAt(t, reason, 50, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1700, 120));
        r.textWrappingMode = TextWrappingModes.Normal;
        Candy.TextAt(t, "To the Throne Room...", 44, new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(1200, 70), color: Candy.H("cfc8f5"));
    }

    /// <summary>Results without the ceremony (Settings → Skip ceremony): MVP, XP, coins, PLAY AGAIN / LOBBY.</summary>
    public void ShowEnd(bool win, string reason, string traitorName)
    {
        CloseMinigame();
        HideMeeting();
        ShowCaption(null);
        SetPlayerLocked(true);
        safe.gameObject.SetActive(false);
        EndPanel = ResultsScreen.Build(root, () => GameManager.I?.Restart(), () => { MatchSettings.OpenLobbyOnLoad = true; GameManager.I?.GoHome(); }, traitorName);
    }
}
