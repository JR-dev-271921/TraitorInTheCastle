using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public enum GameState { Lobby, Playing, Meeting, Ended }

/// <summary>Lobby choice for the match lighting.</summary>
public enum TimeOfDayChoice { Day, Night, Random }

/// <summary>What the USE button would do right now.</summary>
public enum UseKind { None, Task, Passage, Body }

/// <summary>Owns the round: roles, chores, knockouts, secret passages, meetings, moat banishment and the result.</summary>
[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }
#if UNITY_EDITOR
    /// <summary>Editor-only test hook: EditorPrefs key holding "Player", a bot name, or empty for random.</summary>
    public const string ForceTraitorPref = "TITC.ForceTraitor";
#endif

    [Header("Rules")]
    public int choresPerPlayer = 3;
    public float firstKillCooldown = 20f;
    public float killCooldown = 25f;
    public float playerKillRange = 2.2f;
    public float meetingVoteTime = 30f;
    public float scuffleHearingRadius = 18f;
    public float interactRange = 2.8f;
    public LayerMask wallMask;

    [Header("Day / Night")]
    public float daySight = 9f;
    public float nightSight = 6f;
    public const string TimeOfDayPref = "TITC.TimeOfDay";

    [Header("Scene refs")]
    public Transform greatBell;
    public Transform meetingCenter;
    public float meetingRadius = 7f;
    public Transform moatThrowPoint;
    public Transform moatLandingPoint;
    public CinemachineCamera moatCamera;

    [HideInInspector] public List<Character> characters = new List<Character>();
    [HideInInspector] public List<TaskStation> stations = new List<TaskStation>();
    [HideInInspector] public List<Room> rooms = new List<Room>();
    [HideInInspector] public List<SecretPassage> passages = new List<SecretPassage>();

    public GameState State { get; private set; } = GameState.Lobby;
    public TimeOfDay TimeOfDay { get; private set; } = TimeOfDay.Day;
    /// <summary>How far anyone (player vision and bot eyesight) can see: ~9 m by day, ~6 m by night.</summary>
    public float SightRange => TimeOfDay == TimeOfDay.Night ? nightSight : daySight;
    public Character Player { get; private set; }
    /// <summary>The first Traitor (the forced one in the Editor). See <see cref="Traitors"/> for all of them.</summary>
    public Character Traitor { get; private set; }
    /// <summary>All Traitors this match (host rule: 1-3).</summary>
    public readonly List<Character> Traitors = new List<Character>();
    public bool PlayerIsTraitor => Player != null && Player.isTraitor;
    public int TotalTasks { get; private set; }
    public int DoneTasks { get; private set; }
    int bellsUsed;
    float bellReadyAt;
    /// <summary>Great Bell uses left for the player this match (host rule).</summary>
    public int BellsLeft => Mathf.Max(0, MatchSettings.GreatBells - bellsUsed);
    public bool PlayerBellUsed => BellsLeft <= 0;
    /// <summary>Seconds until the Great Bell can be rung again (host rule "Bell Cooldown").</summary>
    public float BellCooldownLeft => Mathf.Max(0f, bellReadyAt - Time.time);
    public bool PlayerWon { get; private set; }
    public string EndReason { get; private set; }
    public string LastMeetingResult { get; private set; }
    public bool InCutscene { get; private set; }
    public float PlayerKillCooldown { get; private set; }

    public float TaskProgress => TotalTasks == 0 ? 0f : (float)DoneTasks / TotalTasks;

    bool playerVoted;
    Character playerVote;

    void Awake()
    {
        I = this;
        // Host rules from the Lobby.
        float speedK = MatchSettings.KnightSpeed / 100f;
        foreach (var pc in FindObjectsByType<PlayerController>(FindObjectsSortMode.None)) pc.speed *= speedK;
        foreach (var b in FindObjectsByType<BotBrain>(FindObjectsSortMode.None)) { b.walkSpeed *= speedK; b.huntSpeed *= speedK; }
        choresPerPlayer = MatchSettings.ChoresPerKnight;
        killCooldown = MatchSettings.KillCooldown;
        meetingVoteTime = MatchSettings.VoteTime;
        QualityTier.Apply();                       // frame-rate cap + quality level per tier
        QualitySettings.vSyncCount = 0;
        AddExtraKnights(MatchSettings.KnightsFor(MatchSettings.Traitors));
        characters = FindObjectsByType<Character>(FindObjectsSortMode.None)
            .OrderBy(c => c.isPlayer ? 0 : 1).ThenBy(c => c.displayName).ToList();
        stations = FindObjectsByType<TaskStation>(FindObjectsSortMode.None).OrderBy(s => s.roomName).ToList();
        rooms = FindObjectsByType<Room>(FindObjectsSortMode.None).ToList();
        passages = FindObjectsByType<SecretPassage>(FindObjectsSortMode.None).ToList();
        Player = characters.FirstOrDefault(c => c.isPlayer);

        // Anyone, including the player, can be the Traitor.
        string forced = "";
#if UNITY_EDITOR
        forced = UnityEditor.EditorPrefs.GetString(ForceTraitorPref, "");
#endif
        if (characters.Count > 1)
        {
            // 1-3 Traitors (host rule); always fewer than the loyal knights.
            int n = Mathf.Clamp(MatchSettings.Traitors, 1, Mathf.Max(1, (characters.Count - 1) / 2));
            Traitor = forced == "Player" ? Player : characters.FirstOrDefault(c => !c.isPlayer && c.displayName == forced);
            if (Traitor == null) Traitor = characters[Random.Range(0, characters.Count)];
            Traitors.Add(Traitor);
            foreach (var c in characters.Where(c => c != Traitor).OrderBy(_ => Random.value))
            {
                if (Traitors.Count >= n) break;
                Traitors.Add(c);
            }
            foreach (var t in Traitors) t.isTraitor = true;
        }

        // Three random chores each. The Traitor's are fake (they do not count) and never visible ones.
        foreach (var c in characters)
        {
            var pool = c.isTraitor ? stations.Where(st => !st.IsVisual) : stations;
            c.tasks = pool.OrderBy(_ => Random.value).Take(choresPerPlayer).ToList();
            if (!c.isTraitor) TotalTasks += c.tasks.Count;
        }
        PlayerKillCooldown = Mathf.Min(firstKillCooldown, killCooldown);
        Debug.Log($"[Game] {characters.Count} knights. Traitor(s): {(Traitors.Count > 0 ? string.Join(", ", Traitors.Select(t => t.displayName)) : "nobody")}. Player chores: {string.Join(", ", Player ? Player.tasks.Select(t => t.choreName) : new string[0])}");
    }

    void Start()
    {
        // The player wears their own colour + outfit; bots that would clash get another palette colour.
        if (Player == null) return;
        var used = new List<Color> { Player.color };
        foreach (var c in characters)
        {
            if (c == Player) continue;
            if (used.Any(u => Similar(u, c.color)))
            {
                var free = PlayerProfile.Palette.FirstOrDefault(p => !used.Any(u => Similar(u, p)) && characters.All(o => o == c || !Similar(o.color, p)));
                if (free.a > 0) c.Recolor(free);
            }
            used.Add(c.color);
        }
    }

    static readonly string[] ExtraNames = { "Sir Percival", "Dame Wren", "Sir Hugo", "Lady Ivy", "Sir Gareth", "Dame Rosa" };

    /// <summary>2-3 Traitors need more knights: clone bots (new name, outfit and colour) until there are <paramref name="total"/>.</summary>
    void AddExtraKnights(int total)
    {
        var all = FindObjectsByType<Character>(FindObjectsSortMode.None);
        var bots = all.Where(c => !c.isPlayer && c.GetComponent<BotBrain>()).ToList();
        if (bots.Count == 0) return;
        var rng = new System.Random();
        for (int i = all.Length; i < total; i++)
        {
            var src = bots[(i - all.Length) % bots.Count];
            bool was = src.gameObject.activeSelf;
            src.gameObject.SetActive(false);            // clone inactive so its Awake sees the new name/colour
            var pos = src.transform.position + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f));
            if (NavMesh.SamplePosition(pos, out var hit, 2f, NavMesh.AllAreas)) pos = hit.position;
            var go = Instantiate(src.gameObject, pos, src.transform.rotation, src.transform.parent);
            src.gameObject.SetActive(was);
            var c = go.GetComponent<Character>();
            c.displayName = ExtraNames[(i - all.Length) % ExtraNames.Length];
            go.name = c.displayName;
            c.color = PlayerProfile.Palette[(i * 3 + 1) % PlayerProfile.Palette.Length];
            go.SetActive(true);
            if (c.Customizer) c.Customizer.Randomize(rng);
            c.Recolor(c.color);
            if (c.nameLabel) c.nameLabel.text = c.displayName;
        }
    }

    static bool Similar(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.15f;

    void OnDestroy() { if (I == this) I = null; }

    public static TimeOfDayChoice SavedChoice
    {
        get => (TimeOfDayChoice)PlayerPrefs.GetInt(TimeOfDayPref, (int)TimeOfDayChoice.Random);
        set { PlayerPrefs.SetInt(TimeOfDayPref, (int)value); PlayerPrefs.Save(); }
    }

    /// <summary>Called from the lobby: picks Day/Night, applies the baked lighting scenario and starts the round.</summary>
    public void StartMatch(TimeOfDayChoice choice)
    {
        if (State != GameState.Lobby) return;
        SavedChoice = choice;
        TimeOfDay = choice == TimeOfDayChoice.Day ? TimeOfDay.Day
                  : choice == TimeOfDayChoice.Night ? TimeOfDay.Night
                  : (Random.value < 0.5f ? TimeOfDay.Day : TimeOfDay.Night);
        LightingScenarios.I?.Apply(TimeOfDay, Player ? Player.transform : null);
        if (VisionMask.I)
        {
            VisionMask.I.clearRadius = SightRange - 1.5f;
            VisionMask.I.darkRadius = SightRange + 1.5f;
        }
        State = GameState.Playing;
        bellReadyAt = Time.time + MatchSettings.BellCooldown;
        Debug.Log($"[Game] Match started at {TimeOfDay} (sight {SightRange} m)");
    }

    void Update()
    {
        if (State == GameState.Playing && PlayerIsTraitor) PlayerKillCooldown -= Time.deltaTime;
    }

    // ---------------- Queries ----------------

    public string RoomNameAt(Vector3 p)
    {
        foreach (var r in rooms) if (r.isMainRoom && r.ContainsXZ(p)) return r.roomName;
        foreach (var r in rooms) if (!r.isMainRoom && r.ContainsXZ(p)) return r.roomName;
        return "Corridor";
    }

    static float FlatDist(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

    public bool HasLineOfSight(Vector3 a, Vector3 b)
    {
        a.y = 1.2f; b.y = 0.8f;
        return !Physics.Linecast(a, b, wallMask, QueryTriggerInteraction.Ignore);
    }

    bool PlayerFree => Player != null && Player.IsAlive && !Player.InTransit && State == GameState.Playing;

    public TaskStation NearestUsableStation()
    {
        if (!PlayerFree) return null;
        TaskStation best = null; float bestD = interactRange;
        foreach (var s in Player.tasks)
        {
            float d = FlatDist(s.transform.position, Player.transform.position);
            if (d < bestD) { best = s; bestD = d; }
        }
        return best;
    }

    public SecretPassage NearestPassage()
    {
        if (!PlayerFree) return null;
        SecretPassage best = null; float bestD = interactRange;
        foreach (var p in passages)
        {
            float d = FlatDist(p.UsePosition, Player.transform.position);
            if (d < bestD) { best = p; bestD = d; }
        }
        return best;
    }

    public Character NearestReportableBody()
    {
        if (!PlayerFree) return null;
        Character best = null; float bestD = interactRange + 0.7f;
        foreach (var c in characters)
        {
            if (c.IsAlive || c.Ejected || c.BodyCleared) continue;
            float d = FlatDist(c.transform.position, Player.transform.position);
            if (d < bestD) { best = c; bestD = d; }
        }
        return best;
    }

    public UseKind CurrentUse(out Component target)
    {
        target = NearestReportableBody();
        if (target) return UseKind.Body;
        target = NearestPassage();
        if (target) return UseKind.Passage;
        target = NearestUsableStation();
        if (target) return UseKind.Task;
        return UseKind.None;
    }

    public bool CanRingBell() => PlayerFree && !PlayerBellUsed && BellCooldownLeft <= 0f && greatBell != null &&
                                 FlatDist(greatBell.position, Player.transform.position) < interactRange + 1.2f;

    public Character KnockOutTarget()
    {
        if (!PlayerFree || !PlayerIsTraitor || PlayerKillCooldown > 0f) return null;
        Character best = null; float bestD = playerKillRange;
        foreach (var c in characters)
        {
            if (c == Player || !c.IsAlive || c.InTransit || c.isTraitor) continue;
            float d = FlatDist(c.transform.position, Player.transform.position);
            if (d < bestD) { best = c; bestD = d; }
        }
        return best;
    }

    // ---------------- Player actions ----------------

    public void PlayerUse()
    {
        switch (CurrentUse(out var t))
        {
            case UseKind.Body: ReportBody(Player, (Character)t); break;
            case UseKind.Passage:
                var msg = ((SecretPassage)t).TryUse(Player);
                if (msg != null) GameUI.I?.Toast(msg);
                break;
            case UseKind.Task: GameUI.I?.OpenMinigame((TaskStation)t); break;
        }
    }

    public void PlayerReport()
    {
        var body = NearestReportableBody();
        if (body) ReportBody(Player, body);
    }

    public void PlayerRingBell()
    {
        if (!CanRingBell()) return;
        bellsUsed++;
        StartMeeting(Player, "You rang the Great Bell!");
    }

    public void PlayerKnockOut()
    {
        var t = KnockOutTarget();
        if (!t) return;
        PlayerKillCooldown = killCooldown;
        KnockOut(Player, t);
    }

    // ---------------- Chores ----------------

    /// <summary>The player's live progress on a chore (drives VISIBLE tasks in the world).</summary>
    public void PlayerTaskProgress(TaskStation s, float p)
    {
        if (Player == null || Player.isTraitor || !s.IsVisual) return;
        Player.SetWorking(p < 1f);
        s.visual.SetProgress(p);
        if (p >= 1f) OnVisibleTaskDone(Player, s);
    }

    /// <summary>Someone finished a visible task: everyone who watched it now knows they are loyal.</summary>
    public void OnVisibleTaskDone(Character doer, TaskStation s)
    {
        foreach (var c in characters)
        {
            if (c == doer || !c.IsAlive) continue;
            bool sees = Vector3.Distance(c.transform.position, doer.transform.position) <= SightRange + 2f &&
                        HasLineOfSight(c.transform.position, doer.transform.position);
            if (!sees) continue;
            if (c.TryGetComponent<BotBrain>(out var bot)) bot.Trust(doer);
            else if (c.isPlayer) GameUI.I?.Toast($"You watched {doer.displayName} {(s.visual.kind == VisualTask.Kind.Banner ? "raise the banner" : "ring the bells")}. Only the loyal can!", 4f);
        }
        Debug.Log($"[Visible] {doer.displayName} completed {s.choreName}");
    }

    public void CompleteTask(Character c, TaskStation s)
    {
        if (State == GameState.Ended || c == null || !c.tasks.Remove(s)) return;
        if (c.isTraitor) { if (c.isPlayer) GameUI.I?.Toast("Chore faked. Nobody suspects a thing..."); return; }
        DoneTasks++;
        c.statChores++;
        if (c.tasks.Count == 0) c.statChoresDoneAt = Time.timeSinceLevelLoad;
        if (c.isPlayer) GameUI.I?.Toast($"Chore done: {s.choreName}");
        CheckTaskWin();
    }

    void RemoveRemainingTasks(Character c)
    {
        if (!c.isTraitor) TotalTasks -= c.tasks.Count;
        c.tasks.Clear();
    }

    bool CheckTaskWin()
    {
        if (State == GameState.Ended || TotalTasks <= 0 || DoneTasks < TotalTasks) return false;
        EndGame(false, "Every chore is done. The castle is ready for the feast!");
        return true;
    }

    // ---------------- Knockouts ----------------

    public void KnockOut(Character killer, Character victim)
    {
        if (State != GameState.Playing || !victim.IsAlive || victim.InTransit) return;
        // The killer steps in and stabs; the victim shudders with the blade in and falls when it is pulled out.
        var dir = victim.transform.position - killer.transform.position; dir.y = 0;
        if (dir.sqrMagnitude < 0.01f) dir = killer.transform.forward;
        dir.Normalize();
        if (killer.Anim && !killer.InTransit)
        {
            killer.Teleport(victim.transform.position - dir * 0.95f, victim.transform.position);
            victim.transform.rotation = Quaternion.LookRotation(-dir);
            killer.Anim.PlayOverride(KnightAnimator.Attack, KnightAnimator.AttackLength);
            StartCoroutine(StabFX(killer, victim, dir));
        }
        else Blood.Spawn(victim.transform.position, dir, victim.transform.position.y);
        if (victim.Anim) victim.Anim.DieAfter(KnightAnimator.AttackPull + 0.05f);
        victim.KnockOut();
        killer.statKnockouts++;
        RemoveRemainingTasks(victim);
        Debug.Log($"[Traitor] {killer.displayName} knocked out {victim.displayName}");

        foreach (var c in characters)
        {
            if (!c.IsAlive || c == killer || !c.TryGetComponent<BotBrain>(out var bot)) continue;
            float d = Vector3.Distance(c.transform.position, killer.transform.position);
            if (d < SightRange && HasLineOfSight(c.transform.position, killer.transform.position)) bot.AddSuspicion(killer, 4f); // saw it
            else if (d < scuffleHearingRadius) bot.AddSuspicion(killer, 1.5f);                                           // heard it
        }

        if (victim.isPlayer)
        {
            EndGame(true, $"You were knocked out by the Traitor, {killer.displayName}!");
            return;
        }
        if (!CheckTraitorWin()) CheckTaskWin();
    }

    /// <summary>Blade in (small spray), blade out (burst + splat). Lends the killer a wooden sword if they hold no blade.</summary>
    IEnumerator StabFX(Character killer, Character victim, Vector3 dir)
    {
        var cust = killer.Customizer;
        string oldItem = cust ? cust.item : null;
        bool lend = cust && oldItem != "Item_WoodenSword";
        if (lend) cust.Set(CosmeticSlot.Item, "Item_WoodenSword");
        var chest = victim.transform.position + Vector3.up * 0.7f;
        yield return new WaitForSeconds(KnightAnimator.AttackHit);
        Blood.Spray(chest, -dir, 0.5f);
        yield return new WaitForSeconds(KnightAnimator.AttackPull - KnightAnimator.AttackHit);
        Blood.Spawn(victim.transform.position, -dir, victim.transform.position.y);
        yield return new WaitForSeconds(KnightAnimator.AttackLength - KnightAnimator.AttackPull);
        if (lend && cust) cust.Set(CosmeticSlot.Item, oldItem);
    }

    bool CheckTraitorWin()
    {
        if (State == GameState.Ended || Traitors.Count == 0) return false;
        int crewAlive = characters.Count(c => c.IsAlive && !c.isTraitor);
        int traitorsAlive = characters.Count(c => c.IsAlive && c.isTraitor);
        if (traitorsAlive == 0 || crewAlive > traitorsAlive) return false;
        EndGame(true, Traitors.Count > 1 ? "Too few loyal knights remain. The Traitors have taken the castle!"
                                         : "Too few loyal knights remain. The Traitor has taken the castle!");
        return true;
    }

    // ---------------- Meetings ----------------

    public void ReportBody(Character reporter, Character body)
    {
        if (State != GameState.Playing) return;
        reporter.statReports++;
        if (reporter.TryGetComponent<BotBrain>(out var bot))
        {
            Character nearest = null; float nd = 12f;
            foreach (var c in characters)
            {
                if (!c.IsAlive || c == reporter) continue;
                float d = Vector3.Distance(c.transform.position, body.transform.position);
                if (d < nd) { nearest = c; nd = d; }
            }
            bot.AddSuspicion(nearest, 1f);
        }
        string who = reporter.isPlayer ? "You" : reporter.displayName;
        StartMeeting(reporter, $"{who} found {body.displayName} knocked out in the {RoomNameAt(body.transform.position)}!");
    }

    public void StartMeeting(Character caller, string title)
    {
        if (State != GameState.Playing) return;
        State = GameState.Meeting;
        GameUI.I?.CloseMinigame();
        foreach (var c in characters) { c.SetWorking(false); if (c.IsAlive && c.TryGetComponent<BotBrain>(out var b)) b.Deduce(this); }

        // Clear away bodies and gather everyone round the Great Hall.
        foreach (var c in characters) if (!c.IsAlive && !c.Ejected) { c.BodyCleared = true; c.gameObject.SetActive(false); }
        var alive = characters.Where(c => c.IsAlive).ToList();
        Vector3 center = meetingCenter ? meetingCenter.position : Vector3.zero;
        for (int i = 0; i < alive.Count; i++)
        {
            float a = (i / (float)alive.Count) * Mathf.PI * 2f;
            var p = center + new Vector3(Mathf.Cos(a) * meetingRadius, 0, Mathf.Sin(a) * meetingRadius * 0.7f);
            if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) p = hit.position;
            alive[i].Teleport(p, center);
        }
        if (caller != null && caller.IsAlive && caller.Anim) caller.Anim.PlayOverride(KnightAnimator.Wave, 2.5f);
        Debug.Log($"[Meeting] {title}");
        StartCoroutine(MeetingRoutine(title, alive));
    }

    public void PlayerCastVote(Character target)
    {
        if (State != GameState.Meeting || playerVoted) return;
        playerVote = target;
        playerVoted = true;
        if (Player && Player.Anim) Player.Anim.PlayOverride(KnightAnimator.Wave, 1.5f);
    }

    IEnumerator MeetingRoutine(string title, List<Character> alive)
    {
        playerVoted = false; playerVote = null;
        GameUI.I?.ShowMeeting(title, alive);
        float t = meetingVoteTime;
        while (t > 0f && !playerVoted)
        {
            t -= Time.deltaTime;
            GameUI.I?.SetMeetingTimer(t);
            yield return null;
        }
        GameUI.I?.LockVoting();

        var votes = new Dictionary<Character, int>();
        int skips = 0;
        void Add(Character voter, Character c)
        {
            if (c == null) { skips++; return; }
            votes[c] = votes.TryGetValue(c, out var n) ? n + 1 : 1;
            if (c.isTraitor && !voter.isTraitor) voter.statCorrectVotes++;   // MVP: voted for a Traitor
        }
        if (Player != null && Player.IsAlive) Add(Player, playerVote);
        foreach (var c in alive)
            if (!c.isPlayer && c.TryGetComponent<BotBrain>(out var bot)) Add(c, bot.ChooseVote(alive, playerVote));

        int max = skips; Character ejected = null; int atMax = 1;
        foreach (var kv in votes)
        {
            if (kv.Value > max) { max = kv.Value; ejected = kv.Key; atMax = 1; }
            else if (kv.Value == max) atMax++;
        }
        if (atMax > 1) ejected = null; // tie (or tie with skip): nobody leaves

        string verdict = ejected == null ? "The vote is split. No one is banished."
            : (ejected.isPlayer ? "You are" : ejected.displayName + " is") + " banished from the castle!";
        GameUI.I?.ShowVoteResults(votes, skips, verdict);
        if (ejected != null && ejected.Anim) ejected.Anim.PlayOverride(KnightAnimator.Tremble);
        yield return new WaitForSeconds(3.5f);
        GameUI.I?.HideMeeting();

        if (ejected != null)
        {
            string reveal = ejected.isTraitor ? $"{(ejected.isPlayer ? "You were" : ejected.displayName + " was")} the Traitor!"
                                              : $"{(ejected.isPlayer ? "You were" : ejected.displayName + " was")} NOT the Traitor.";
            if (!MatchSettings.ConfirmEjects && !ejected.isTraitor && !ejected.isPlayer)
                reveal = $"Was {ejected.displayName} the Traitor? Nobody knows...";   // host rule: Confirm Ejects off
            LastMeetingResult = $"{ejected.displayName} thrown into the moat. {reveal}";
            Debug.Log($"[Meeting] {LastMeetingResult}");
            yield return MoatThrow(ejected, reveal);
            ejected.Eject();
            if (ejected.isTraitor)
            {
                int left = characters.Count(c => c.IsAlive && c.isTraitor);
                if (left == 0)
                {
                    EndGame(false, Traitors.Count > 1 ? $"{ejected.displayName}, the last Traitor, was thrown into the moat. The castle is safe!"
                                                      : $"{ejected.displayName} the Traitor was thrown into the moat. The castle is safe!");
                    yield break;
                }
                RemoveRemainingTasks(ejected);
                GameUI.I?.Toast(left == 1 ? "One Traitor still hides among you..." : $"{left} Traitors still hide among you...", 4f);
            }
            if (ejected.isPlayer && !ejected.isTraitor) { EndGame(true, "The court threw you into the moat. Wrong knight!"); yield break; }
            if (ejected.isPlayer) { EndGame(false, "You were thrown into the moat. Your fellow Traitors fight on without you... but the castle holds!"); yield break; }
            if (!ejected.isTraitor) RemoveRemainingTasks(ejected);
        }
        else
        {
            LastMeetingResult = verdict;
            Debug.Log($"[Meeting] {verdict}");
        }
        if (CheckTraitorWin() || CheckTaskWin()) yield break;

        State = GameState.Playing;
        bellReadyAt = Time.time + MatchSettings.BellCooldown;
        foreach (var c in characters)
        {
            if (c.Anim) c.Anim.ClearOverride();
            if (c.TryGetComponent<BotBrain>(out var b)) b.OnMeetingEnded();
        }
    }

    /// <summary>Short cutscene: the banished knight is hurled from the battlements into the moat.</summary>
    IEnumerator MoatThrow(Character c, string reveal)
    {
        InCutscene = true;
        VisionMask.I?.SetVisible(false);
        if (moatCamera) moatCamera.Priority = 100;
        c.Freeze();
        Vector3 from = moatThrowPoint ? moatThrowPoint.position : c.transform.position;
        Vector3 to = moatLandingPoint ? moatLandingPoint.position : from + Vector3.forward * 8f;
        c.transform.SetPositionAndRotation(from, Quaternion.LookRotation(Vector3.ProjectOnPlane(to - from, Vector3.up)));
        GameUI.I?.ShowCaption($"{(c.isPlayer ? "You are" : c.displayName + " is")} thrown into the moat...");
        yield return new WaitForSeconds(1.0f);

        float dur = 1.3f;
        Vector3 start = c.transform.position;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            var p = Vector3.Lerp(start, to, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 5f;
            c.transform.position = p;
            c.transform.Rotate(Vector3.right, 540f * Time.deltaTime, Space.Self);
            yield return null;
        }
        FX.I?.Splash(to, 60);
        FX.I?.Ripples(to, 2.5f, 3.5f);
        for (float t = 0; t < 0.8f; t += Time.deltaTime)
        {
            c.transform.position = to + Vector3.down * (t * 3f);
            yield return null;
        }
        foreach (var r in c.GetComponentsInChildren<Renderer>()) r.enabled = false;
        GameUI.I?.ShowCaption(reveal);
        yield return new WaitForSeconds(2.5f);
        GameUI.I?.ShowCaption(null);
        if (moatCamera) moatCamera.Priority = -1;
        VisionMask.I?.SetVisible(true);
        InCutscene = false;
    }

    // ---------------- End ----------------

    /// <summary>Ends the round. <paramref name="traitorWins"/> decides the winner; the player's result depends on their role.</summary>
    public void EndGame(bool traitorWins, string reason)
    {
        if (State == GameState.Ended) return;
        State = GameState.Ended;
        PlayerWon = Player != null && (Player.isTraitor == traitorWins);
        EndReason = reason;
        foreach (var c in characters)   // winners cheer, losers tremble (seen behind the results screen)
            if (c.IsAlive && c.Anim) c.Anim.PlayOverride(c.isTraitor == traitorWins ? KnightAnimator.Cheer : KnightAnimator.Tremble);
        Debug.Log($"[GameOver] {(traitorWins ? "Traitor" : "Loyal knights")} win. Player {(PlayerWon ? "VICTORY" : "DEFEAT")}: {reason}");
        FillCeremonyData(traitorWins, reason);
        bool ceremony = !GameSettings.SkipCeremony && Application.CanStreamedLevelBeLoaded(CeremonyData.ThroneScene);
        if (ceremony) StartCoroutine(ToCeremony());
        else GameUI.I?.ShowEnd(PlayerWon, reason, TraitorNames());
    }

    string TraitorNames() => Traitors.Count == 0 ? "nobody"
        : string.Join(" & ", Traitors.Select(t => t.isPlayer ? "you" : t.displayName));

    /// <summary>Hand the result over to the Throne Room: every knight's look, side and MVP stats.</summary>
    void FillCeremonyData(bool traitorWins, string reason)
    {
        CeremonyData.Knights = characters.Select(c => new CeremonyKnight
        {
            name = c.isPlayer ? PlayerProfile.Name : c.displayName,
            color = c.color,
            helmet = c.Customizer ? c.Customizer.helmet : "", top = c.Customizer ? c.Customizer.top : "",
            bottom = c.Customizer ? c.Customizer.bottom : "", item = c.Customizer ? c.Customizer.item : "",
            isPlayer = c.isPlayer, isTraitor = c.isTraitor,
            tasksDone = c.statChores, correctVotes = c.statCorrectVotes, sabotagesFixed = c.statSabotagesFixed,
            bodiesReported = c.statReports, knockouts = c.statKnockouts, tasksFinishedAt = c.statChoresDoneAt,
        }).Take(10).ToList();
        CeremonyData.TraitorsWin = traitorWins;
        CeremonyData.Reason = reason;
        CeremonyData.MapId = "Castle";
        CeremonyData.HasMatch = true;
        CeremonyData.RewardsGiven = false;
    }

    /// <summary>A beat on the "VICTORY / DEFEAT" banner, then off to the Throne Room for the Victory Ceremony.</summary>
    IEnumerator ToCeremony()
    {
        GameUI.I?.ShowEndBanner(PlayerWon, EndReason);
        yield return new WaitForSeconds(2.6f);
        SceneManager.LoadScene(CeremonyData.ThroneScene);
    }

    /// <summary>PLAY AGAIN: reload the castle and start straight away with the same rules.</summary>
    public void Restart()
    {
        MatchSettings.StartOnLoad = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Back to the Home screen (if it is in the build), otherwise restart.</summary>
    public void GoHome()
    {
        if (Application.CanStreamedLevelBeLoaded(MatchSettings.HomeScene)) SceneManager.LoadScene(MatchSettings.HomeScene);
        else Restart();
    }
}
