using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Builds and drives the whole HUD: joystick, task bar, action buttons, chores, meetings, end screen.</summary>
public class GameUI : MonoBehaviour
{
    public static GameUI I { get; private set; }

    static readonly Color Gold = new Color(0.85f, 0.65f, 0.2f);
    static readonly Color Parchment = new Color(0.88f, 0.81f, 0.64f);
    static readonly Color Ink = new Color(0.2f, 0.12f, 0.06f);
    static readonly Color Wood = new Color(0.25f, 0.16f, 0.1f, 0.97f);
    static readonly Color TraitorRed = new Color(0.95f, 0.3f, 0.25f);

    RectTransform root, safe;
    RectTransform taskFill;
    Text taskLabel, choresText, roomText, roleText, toastText, captionText, useLabel, killLabel;
    Button useBtn, reportBtn, bellBtn, killBtn;
    Image useGlow;
    float toastTimer;

    GameObject minigameWindow;
    public MiniGame ActiveMiniGame { get; private set; }

    GameObject meetingPanel;
    Text meetingTimer, meetingResult;
    readonly Dictionary<Character, Button> voteButtons = new Dictionary<Character, Button>();
    Button skipButton;
    public bool MeetingOpen => meetingPanel != null;
    public GameObject EndPanel { get; private set; }
    public GameObject LobbyPanel { get; private set; }
    TimeOfDayChoice lobbyChoice;
    readonly Dictionary<TimeOfDayChoice, Image> lobbyButtons = new Dictionary<TimeOfDayChoice, Image>();
    public bool UseGlowing => useGlow && useGlow.enabled;
    public string LastToast { get; private set; }

    void Awake()
    {
        I = this;
        EnsureEventSystem();
        Build();
    }

    void Start() => ShowLobby();

    // ---------------- Lobby ----------------

    void ShowLobby()
    {
        lobbyChoice = GameManager.SavedChoice;
        LobbyPanel = UIKit.Stretch(root, "Lobby", new Color(0.04f, 0.03f, 0.06f, 0.94f)).gameObject;
        var t = LobbyPanel.transform;
        UIKit.CLabel(t, "TRAITOR IN THE CASTLE", 110, Gold, new Vector2(0, 330), new Vector2(1800, 150), true);
        UIKit.CLabel(t, "One of the six knights is a Traitor. Do your chores, watch closely, ring the Great Bell.", 38, new Color(0.9f, 0.85f, 0.75f), new Vector2(0, 220), new Vector2(1700, 60));
        UIKit.CLabel(t, "Time of day", 52, Color.white, new Vector2(0, 110), new Vector2(800, 70), true);
        var opts = new[] { (TimeOfDayChoice.Day, "DAY", new Color(0.85f, 0.7f, 0.3f)), (TimeOfDayChoice.Night, "NIGHT", new Color(0.2f, 0.25f, 0.55f)), (TimeOfDayChoice.Random, "RANDOM", new Color(0.4f, 0.3f, 0.45f)) };
        for (int i = 0; i < opts.Length; i++)
        {
            var (choice, label, col) = opts[i];
            var b = UIKit.CButton(t, label, 46, col, new Vector2(-380 + i * 380, 0), new Vector2(330, 120), () => SelectTime(choice));
            lobbyButtons[choice] = b.GetComponent<Image>();
        }
        UIKit.CLabel(t, "Day: sunlit halls, see ~9 m.   Night: torchlight and shadows, see ~6 m.", 34, new Color(0.75f, 0.75f, 0.8f), new Vector2(0, -110), new Vector2(1700, 50));
        UIKit.CButton(t, "START", 64, new Color(0.25f, 0.55f, 0.25f), new Vector2(0, -260), new Vector2(480, 150), StartPressed);
        SelectTime(lobbyChoice);
    }

    void SelectTime(TimeOfDayChoice c)
    {
        lobbyChoice = c;
        foreach (var kv in lobbyButtons)
        {
            kv.Value.rectTransform.localScale = Vector3.one * (kv.Key == c ? 1.12f : 0.95f);
            if (!kv.Value.TryGetComponent<Outline>(out var o)) o = kv.Value.gameObject.AddComponent<Outline>();
            o.effectColor = kv.Key == c ? Color.white : Color.clear; o.effectDistance = new Vector2(6, -6);
        }
    }

    public TimeOfDayChoice LobbyChoice => lobbyChoice;

    public void StartPressed()
    {
        GameManager.I?.StartMatch(lobbyChoice);
        if (LobbyPanel) Destroy(LobbyPanel);
        LobbyPanel = null;
    }

    void OnDestroy() { if (I == this) I = null; }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        var module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    // ---------------- Build ----------------

    void Build()
    {
        var cgo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f; // landscape phones: scale by height
        root = (RectTransform)cgo.transform;

        // Everything interactive lives inside the safe area.
        safe = UIKit.Rect(root, "SafeArea", Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero);
        safe.gameObject.AddComponent<SafeArea>();

        // Task bar + chore list (top-left)
        var tl = new Vector2(0, 1);
        var barBg = UIKit.Image(safe, "TaskBar", new Color(0, 0, 0, 0.65f), tl, tl, tl, new Vector2(20, -20), new Vector2(640, 66));
        taskFill = UIKit.Image(barBg.transform, "Fill", new Color(0.35f, 0.75f, 0.3f), Vector2.zero, new Vector2(0, 1),
            new Vector2(0, 0.5f), Vector2.zero, Vector2.zero).rectTransform;
        taskLabel = UIKit.Label(barBg.transform, "Castle Chores", 40, TextAnchor.MiddleCenter, Color.white,
            Vector2.zero, Vector2.one, UIKit.C, Vector2.zero, Vector2.zero, true);
        var choresBg = UIKit.Image(safe, "ChoresBg", new Color(0, 0, 0, 0.45f), tl, tl, tl, new Vector2(20, -96), new Vector2(640, 210));
        choresBg.raycastTarget = false;
        choresText = UIKit.Label(choresBg.transform, "", 38, TextAnchor.UpperLeft, Color.white, Vector2.zero, Vector2.one, UIKit.C,
            Vector2.zero, new Vector2(-28, -20), true);

        // Room name (top-centre) and role (top-right)
        roomText = UIKit.Label(safe, "", 62, TextAnchor.UpperCenter, new Color(1f, 0.92f, 0.7f),
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(800, 80), true);
        var tr = new Vector2(1, 1);
        roleText = UIKit.Label(safe, "", 40, TextAnchor.UpperRight, new Color(0.75f, 0.9f, 1f), tr, tr, tr,
            new Vector2(-20, -20), new Vector2(720, 140), true);
        toastText = UIKit.Label(safe, "", 50, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.6f),
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(1300, 80), true);
        captionText = UIKit.Label(root, "", 64, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(1800, 160), true);

        BuildJoystick();

        // Action buttons (bottom-right, inside the safe area)
        var br = new Vector2(1, 0);
        useGlow = UIKit.Image(safe, "UseGlow", new Color(1f, 0.85f, 0.3f, 0.5f), br, br, UIKit.C, new Vector2(-175, 175), new Vector2(330, 330), UIKit.Circle);
        useGlow.raycastTarget = false;
        useBtn = UIKit.Button(safe, "USE", 56, Gold, br, br, br, new Vector2(-50, 50), new Vector2(250, 250), OnUse, UIKit.Circle);
        useLabel = useBtn.GetComponentInChildren<Text>();
        reportBtn = UIKit.Button(safe, "REPORT", 36, new Color(0.75f, 0.2f, 0.15f), br, br, br, new Vector2(-330, 40), new Vector2(190, 190), OnReport, UIKit.Circle);
        bellBtn = UIKit.Button(safe, "GREAT\nBELL", 34, new Color(0.55f, 0.35f, 0.15f), br, br, br, new Vector2(-70, 330), new Vector2(190, 190), OnBell, UIKit.Circle);
        killBtn = UIKit.Button(safe, "KNOCK\nOUT", 34, new Color(0.45f, 0.05f, 0.05f), br, br, br, new Vector2(-330, 260), new Vector2(190, 190), OnKill, UIKit.Circle);
        killLabel = killBtn.GetComponentInChildren<Text>();
        killBtn.gameObject.SetActive(false);
    }

    void BuildJoystick()
    {
        var bl = Vector2.zero;
        var bg = UIKit.Image(safe, "Joystick", new Color(1, 1, 1, 0.18f), bl, bl, bl, new Vector2(60, 60), new Vector2(340, 340), UIKit.Circle);
        bg.raycastTarget = false;
        var knobRt = UIKit.Rect(bg.transform, "Knob", UIKit.C, UIKit.C, UIKit.C, Vector2.zero, new Vector2(160, 160));
        knobRt.gameObject.SetActive(false); // configure before OnEnable
        var knob = knobRt.gameObject.AddComponent<Image>();
        knob.sprite = UIKit.Circle; knob.color = new Color(1, 1, 1, 0.65f);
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

        taskFill.anchorMax = new Vector2(gm.TaskProgress, 1);
        taskLabel.text = $"Castle Chores  {gm.DoneTasks}/{gm.TotalTasks}";
        if (gm.Player != null)
        {
            var p = gm.Player;
            if (p.isTraitor)
            {
                roleText.text = "You are the TRAITOR\nKnock out knights. Use secret passages.";
                roleText.color = TraitorRed;
                choresText.text = "Fake chores:\n" + (p.tasks.Count == 0 ? "(all faked)" : string.Join("\n", p.tasks.Select(t => "- " + t.Label)));
            }
            else
            {
                roleText.text = "You are a LOYAL KNIGHT\nDo your chores. Find the Traitor.";
                roleText.color = new Color(0.75f, 0.9f, 1f);
                choresText.text = "Your chores:\n" + (p.tasks.Count == 0 ? "All done!" : string.Join("\n", p.tasks.Select(t => "- " + t.Label)));
            }
            roomText.text = gm.RoomNameAt(p.transform.position);
        }

        // Hide the controls during the moat cutscene.
        if (safe.gameObject.activeSelf == gm.InCutscene) safe.gameObject.SetActive(!gm.InCutscene);

        bool free = gm.State == GameState.Playing && ActiveMiniGame == null && !gm.InCutscene;
        var use = free ? gm.CurrentUse(out _) : UseKind.None;
        useBtn.interactable = use != UseKind.None;
        useLabel.text = use switch { UseKind.Body => "REPORT", UseKind.Passage when gm.PlayerIsTraitor => "ENTER", _ => "USE" };
        useGlow.enabled = use != UseKind.None;
        if (useGlow.enabled)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            useGlow.rectTransform.localScale = Vector3.one * (0.95f + 0.12f * pulse);
            useGlow.color = new Color(1f, 0.85f, 0.3f, 0.35f + 0.35f * pulse);
        }
        reportBtn.interactable = free && gm.NearestReportableBody() != null;
        bellBtn.interactable = free && gm.CanRingBell();

        killBtn.gameObject.SetActive(gm.PlayerIsTraitor && gm.Player.IsAlive);
        if (killBtn.gameObject.activeSelf)
        {
            killBtn.interactable = free && gm.KnockOutTarget() != null;
            killLabel.text = gm.PlayerKillCooldown > 0f ? $"KNOCK\nOUT\n{Mathf.CeilToInt(gm.PlayerKillCooldown)}" : "KNOCK\nOUT";
        }

        // Desktop shortcuts for testing in the Editor.
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.eKey.wasPressedThisFrame && useBtn.interactable) OnUse();
            if (kb.rKey.wasPressedThisFrame && reportBtn.interactable) OnReport();
            if (kb.bKey.wasPressedThisFrame && bellBtn.interactable) OnBell();
            if (kb.qKey.wasPressedThisFrame && killBtn.gameObject.activeSelf && killBtn.interactable) OnKill();
            if (kb.escapeKey.wasPressedThisFrame) CloseMinigame();
        }

        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            toastText.color = new Color(toastText.color.r, toastText.color.g, toastText.color.b, Mathf.Clamp01(toastTimer));
        }
    }

    public void Toast(string msg, float seconds = 3f)
    {
        LastToast = msg;
        toastText.text = msg;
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
        minigameWindow = UIKit.Stretch(root, "ChoreWindow", new Color(0, 0, 0, 0.55f)).gameObject;
        var panel = UIKit.CImage(minigameWindow.transform, "Panel", Wood, Vector2.zero, new Vector2(1000, 760));
        UIKit.Label(panel.transform, station.choreName, 52, TextAnchor.MiddleCenter, Gold,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(0, 74), true);
        UIKit.Button(panel.transform, "X", 44, new Color(0.6f, 0.15f, 0.1f), Vector2.one, Vector2.one, Vector2.one,
            new Vector2(-15, -15), new Vector2(90, 90), CloseMinigame, UIKit.Circle);
        var content = UIKit.Rect(panel.transform, "Content", Vector2.zero, Vector2.one, UIKit.C, new Vector2(0, -45), new Vector2(-40, -130));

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
        meetingPanel = UIKit.Stretch(root, "Meeting", new Color(0, 0, 0, 0.75f)).gameObject;
        var panel = UIKit.CImage(meetingPanel.transform, "Parchment", Parchment, Vector2.zero, new Vector2(1500, 960));
        UIKit.CLabel(panel.transform, "THE GREAT BELL TOLLS", 64, new Color(0.45f, 0.1f, 0.05f), new Vector2(0, 410), new Vector2(1400, 90));
        UIKit.CLabel(panel.transform, title, 40, Ink, new Vector2(0, 340), new Vector2(1400, 56));
        UIKit.CLabel(panel.transform, "Who is the Traitor? Tap a name to cast your vote.", 36, Ink, new Vector2(0, 285), new Vector2(1400, 50));

        for (int i = 0; i < alive.Count; i++)
        {
            var c = alive[i];
            int col = i % 2, row = i / 2;
            var pos = new Vector2(col == 0 ? -360 : 360, 175 - row * 135);
            var b = UIKit.CButton(panel.transform, c.isPlayer ? "You" : c.displayName, 42, new Color(0.35f, 0.22f, 0.12f),
                pos, new Vector2(680, 115), () => Vote(c));
            var label = b.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(125, 0);
            UIKit.Image(b.transform, "Swatch", c.color, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(20, 0), new Vector2(85, 85), UIKit.Circle).raycastTarget = false;
            if (c.isPlayer) b.interactable = false;
            voteButtons[c] = b;
        }
        skipButton = UIKit.CButton(panel.transform, "SKIP VOTE", 40, new Color(0.4f, 0.4f, 0.45f), new Vector2(0, -255), new Vector2(400, 100), () => Vote(null));
        meetingTimer = UIKit.CLabel(panel.transform, "", 38, Ink, new Vector2(560, -255), new Vector2(300, 56));
        meetingResult = UIKit.CLabel(panel.transform, "", 46, new Color(0.45f, 0.1f, 0.05f), new Vector2(0, -380), new Vector2(1450, 120));
    }

    void Vote(Character c) => GameManager.I?.PlayerCastVote(c);

    public void SetMeetingTimer(float t) { if (meetingTimer) meetingTimer.text = $"{Mathf.CeilToInt(Mathf.Max(0, t))}s left"; }

    public void LockVoting()
    {
        foreach (var b in voteButtons.Values) if (b) b.interactable = false;
        if (skipButton) skipButton.interactable = false;
        if (meetingTimer) meetingTimer.text = "";
    }

    public void ShowVoteResults(Dictionary<Character, int> votes, int skips, string result)
    {
        foreach (var kv in voteButtons)
        {
            votes.TryGetValue(kv.Key, out var n);
            kv.Value.GetComponentInChildren<Text>().text = (kv.Key.isPlayer ? "You" : kv.Key.displayName) + $"   - {n} vote{(n == 1 ? "" : "s")}";
        }
        if (skipButton) skipButton.GetComponentInChildren<Text>().text = $"SKIPPED - {skips}";
        if (meetingResult) meetingResult.text = result;
    }

    public void HideMeeting()
    {
        if (meetingPanel) Destroy(meetingPanel);
        meetingPanel = null;
    }

    // ---------------- End screen ----------------

    public void ShowEnd(bool win, string reason, string traitorName)
    {
        CloseMinigame();
        HideMeeting();
        ShowCaption(null);
        SetPlayerLocked(true);
        EndPanel = UIKit.Stretch(root, "EndScreen", win ? new Color(0.05f, 0.12f, 0.05f, 0.9f) : new Color(0.15f, 0.02f, 0.02f, 0.92f)).gameObject;
        UIKit.CLabel(EndPanel.transform, win ? "VICTORY!" : "DEFEAT", 170, win ? Gold : new Color(0.9f, 0.2f, 0.15f), new Vector2(0, 230), new Vector2(1800, 220), true);
        UIKit.CLabel(EndPanel.transform, reason, 52, Color.white, new Vector2(0, 50), new Vector2(1700, 140), true);
        UIKit.CLabel(EndPanel.transform, $"The Traitor was {traitorName}.", 48, new Color(1f, 0.8f, 0.6f), new Vector2(0, -60), new Vector2(1700, 70), true);
        UIKit.CButton(EndPanel.transform, "PLAY AGAIN", 52, Gold, new Vector2(0, -240), new Vector2(460, 130), () => GameManager.I?.Restart());
    }
}
