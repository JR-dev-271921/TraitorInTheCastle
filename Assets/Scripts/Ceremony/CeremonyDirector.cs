using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

public enum CeremonyPhase { Setup, Intro, Judging, Wheel, Announce, Punish, Results }

/// <summary>A knight on the ceremony stage.</summary>
public class CeremonyActor
{
    public CeremonyKnight data;
    public Transform t;
    public KnightAnimator anim;
    public KnightPose pose;
    public CharacterCustomizer cust;
    public string role;               // King, Advisor, Guard, Loser
    public Vector3 spot;              // kneel / stand spot
    public Quaternion spotRot;
    public Vector3 chainAnchor;
    public LineRenderer chain;
    public float seed;
    public float nextSweat, nextLine;

    public bool IsLoser => role == "Loser";
    public float Scale => t.localScale.y;
    public Vector3 Head => t.position + t.up * 2.05f * Scale;
    public Vector3 Chest => t.position + t.up * 1.05f * Scale;
    public Vector3 Hands => t.position + t.up * 0.95f * Scale + t.forward * 0.35f * Scale;
    public void Anim(string state, float seconds = 0f) { if (anim) anim.PlayOverride(state, seconds); }

    public void Place(Vector3 p, Vector3 face)
    {
        t.position = p;
        face.y = 0;
        if (face.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(face);
    }
}

/// <summary>
/// Runs the Victory Ceremony in the Throne Room (Docs/ArtStyle.md → Victory Ceremony):
/// doors burst open → Walk of Doom → crown (Timeline) → PASS JUDGMENT (10 s, cards or Wheel of Fate; bots pick after
/// 2-4 s) while the losers plead → the judgment (its own Timeline) → results. Timelines drive code-animated acts
/// through <see cref="CeremonyActClip"/>, and Cinemachine shots through the CinemachineTrack (cameras CamA/B/C).
/// </summary>
[DefaultExecutionOrder(-50)]
public class CeremonyDirector : MonoBehaviour
{
    public static CeremonyDirector I { get; private set; }

    [Header("Assets")]
    public JudgmentLibrary library;
    public GameObject knightPrefab;
    public Material propMaterial, unlitMaterial, chainMaterial;

    [Header("Cameras / Timeline")]
    public PlayableDirector playable;
    public CinemachineBrain brain;
    public CinemachineCamera camA, camB, camC, camMenu;

    [Header("Throne Room")]
    public Transform doorLeft, doorRight;
    public Light[] torchLights;
    public Transform[] torchFires;
    public Transform throne, throneSeat, walkStart, walkEnd;
    public Transform[] kneelSpots, advisorSlots, guardSlots;
    public Transform hallStage, shadowWall, darkStage;

    [Header("Outdoor sets")]
    public Transform wallStage, moat, courtyard, riverStage, fallsBase, dunkStage, pitStage, galleonStage;
    public Light sun;
    public Transform propsRoot;

    public CeremonyPhase Phase { get; private set; } = CeremonyPhase.Setup;
    public readonly List<CeremonyActor> Actors = new List<CeremonyActor>();
    public CeremonyActor King { get; private set; }
    public List<CeremonyActor> Losers { get; private set; } = new List<CeremonyActor>();
    public List<CeremonyActor> Winners { get; private set; } = new List<CeremonyActor>();
    public JudgmentDefinition Chosen { get; private set; }
    public bool UsedWheel { get; private set; }
    public CeremonyUI UI { get; private set; }
    public CeremonyAct CurrentAct { get; private set; }
    string currentActId;
    float trauma;
    float judgeTimeLeft;
    public float JudgeTimeLeft => judgeTimeLeft;
    public const float JudgeTime = 10f;
    readonly Dictionary<string, Transform> propCache = new Dictionary<string, Transform>();
    Color sunColor; float sunIntensity; Color ambientSky, ambientEq, ambientGround;

    void Awake()
    {
        I = this;
        Props.Init(propMaterial, unlitMaterial);
        if (sun) { sunColor = sun.color; sunIntensity = sun.intensity; }
        ambientSky = RenderSettings.ambientSkyColor; ambientEq = RenderSettings.ambientEquatorColor; ambientGround = RenderSettings.ambientGroundColor;
        QualityTier.Apply();                       // frame-rate cap + quality level per tier
        QualitySettings.vSyncCount = 0;
    }

    void OnDestroy() { if (I == this) I = null; }

    void Start()
    {
        if (!CeremonyData.HasMatch) CeremonyData.Sample(true, 1, 6, 0);   // opened directly: a sample match
        if (Sfx.I && library) Sfx.I.common = library.commonSounds;
        UI = gameObject.AddComponent<CeremonyUI>();
        UI.Build(this);
        SetupCast();
        StartCoroutine(Run());
    }

    // ------------------------------------------------------------------ cast

    void SetupCast()
    {
        foreach (var a in Actors) if (a.t) Destroy(a.t.gameObject);
        Actors.Clear();
        foreach (var k in CeremonyData.Knights.Take(10)) Actors.Add(Spawn(k));
        var kingData = CeremonyData.King;
        King = Actors.FirstOrDefault(a => a.data == kingData) ?? Actors[0];
        Winners = Actors.Where(a => a.data.isTraitor == CeremonyData.TraitorsWin).ToList();
        Losers = Actors.Where(a => a.data.isTraitor != CeremonyData.TraitorsWin).ToList();
        King.role = "King";
        int ai = 0, gi = 0;
        foreach (var w in Winners)
        {
            if (w == King) continue;
            if (CeremonyData.TraitorsWin && ai < advisorSlots.Length) { w.role = "Advisor"; SetSpot(w, advisorSlots[ai++]); }
            else { w.role = "Guard"; SetSpot(w, guardSlots[Mathf.Min(gi++, guardSlots.Length - 1)]); }
            w.t.SetPositionAndRotation(w.spot, w.spotRot);
            w.Anim(w.role == "Guard" ? KnightAnimator.Cheer : KnightAnimator.Idle);
        }
        // losers kneel along the carpet, nearest the throne first (the player's own knight among the first)
        var order = Losers.OrderBy(l => l.data.isPlayer ? 0 : 1).ToList();
        for (int i = 0; i < order.Count; i++)
        {
            var l = order[i];
            l.role = "Loser";
            SetSpot(l, kneelSpots[Mathf.Min(i, kneelSpots.Length - 1)]);
            l.t.SetPositionAndRotation(l.spot, l.spotRot);
            Kneel(l, true);
        }
        King.t.SetPositionAndRotation(walkStart.position, walkStart.rotation);
        King.Anim(KnightAnimator.Idle);
    }

    static void SetSpot(CeremonyActor a, Transform s) { a.spot = s.position; a.spotRot = s.rotation; }

    CeremonyActor Spawn(CeremonyKnight k)
    {
        var go = Instantiate(knightPrefab, propsRoot ? propsRoot.parent : null);
        go.name = "Knight " + k.name;
        KnightSize.Enlarge(go);                               // the ceremony is staged around the old 1.92 m knight
        var a = new CeremonyActor { data = k, t = go.transform, seed = Random.value * 100f };
        a.cust = go.GetComponent<CharacterCustomizer>();
        a.anim = go.GetComponentInChildren<KnightAnimator>();
        a.pose = go.AddComponent<KnightPose>();
        if (a.cust)
        {
            a.cust.helmet = k.helmet; a.cust.top = k.top; a.cust.bottom = k.bottom; a.cust.item = k.item;
            a.cust.SetColor(k.color);
            a.cust.Apply();
        }
        foreach (var an in go.GetComponentsInChildren<Animator>()) an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var tag = Candy.NameTag(go.transform, k.isPlayer ? "You" : k.name, Color.Lerp(k.color, Color.white, 0.55f), new Vector3(0, 2.55f, 0), 3.2f);
        tag.gameObject.SetActive(false);
        return a;
    }

    /// <summary>Kneel in chains at the actor's spot (or stand up and drop the chains).</summary>
    public void Kneel(CeremonyActor a, bool on)
    {
        a.pose.kneel = on ? 1f : 0f;
        if (on)
        {
            a.Anim(KnightAnimator.Tremble);
            a.chainAnchor = a.spot - a.t.forward * 0.2f + a.t.right * (a.seed > 50 ? 0.9f : -0.9f);
            if (!a.chain)
            {
                var go = new GameObject("Chain");
                go.transform.SetParent(a.t.parent, false);
                a.chain = go.AddComponent<LineRenderer>();
                a.chain.sharedMaterial = chainMaterial;
                a.chain.textureMode = LineTextureMode.Tile;
                a.chain.widthMultiplier = 0.09f;
                a.chain.positionCount = 6;
                a.chain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            a.chain.gameObject.SetActive(true);
        }
        else
        {
            if (a.chain) a.chain.gameObject.SetActive(false);
        }
    }

    public void ReleaseChains() { foreach (var l in Losers) Kneel(l, false); }

    // ------------------------------------------------------------------ flow

    IEnumerator Run()
    {
        Phase = CeremonyPhase.Intro;
        UI.ShowIntro();
        yield return PlayTimeline(library ? library.ceremonyTimeline : null);
        yield return Judging();
        yield return Announce();
        yield return Punish(Chosen);
        ShowResults();
    }

    IEnumerator Judging()
    {
        Phase = CeremonyPhase.Judging;
        Chosen = null; UsedWheel = false;
        King.t.SetPositionAndRotation(throneSeat.position, throneSeat.rotation);
        King.Anim(KnightAnimator.SitOnThrone);
        var options = library.ForMap(CeremonyData.MapId).ToList();
        var owned = options.Where(j => JudgmentOwnership.Owns(King.data, j)).ToList();
        Sfx.Loop("drumroll", 0.45f);
        judgeTimeLeft = JudgeTime;
        bool wantWheel = false;
        if (King.data.isPlayer) UI.ShowJudgeMenu(options, owned, j => Chosen = j, () => wantWheel = true);
        else UI.ShowWaiting(King);
        float botPickAt = Random.Range(2f, 4f);
        bool botWheel = Random.value < 0.3f;
        float t = 0f;
        while (Chosen == null && !wantWheel && judgeTimeLeft > 0f)
        {
            t += Time.deltaTime;
            judgeTimeLeft = Mathf.Max(0f, JudgeTime - t);
            UI.SetTimer(judgeTimeLeft / JudgeTime, judgeTimeLeft);
            if (!King.data.isPlayer && t >= botPickAt)
            {
                if (botWheel) wantWheel = true;
                else Chosen = owned[Random.Range(0, owned.Count)];
            }
            BotChatter();
            yield return null;
        }
        UI.HideJudgeMenu();
        if (Chosen == null)
        {
            // timer ran out (or the WHEEL OF FATE button): spin it
            Phase = CeremonyPhase.Wheel;
            UsedWheel = true;
            var pick = owned[Random.Range(0, owned.Count)];
            yield return UI.SpinWheel(owned, pick);
            Chosen = pick;
        }
        Debug.Log($"[Ceremony] {(King.data.isPlayer ? "You" : King.data.name)} passed judgment: {Chosen.displayName}{(UsedWheel ? " (Wheel of Fate)" : "")}");
    }

    void BotChatter()
    {
        foreach (var l in Losers)
        {
            if (l.data.isPlayer || Time.time < l.nextLine) continue;
            if (l.nextLine == 0f) { l.nextLine = Time.time + Random.Range(0.3f, 2.5f); continue; }
            l.nextLine = Time.time + Random.Range(2.2f, 4.5f);
            float r = Random.value;
            if (r < 0.35f) Plead(l);
            else if (r < 0.6f) Blame(l);
            else Say(l, CeremonyUI.QuickLines[Random.Range(0, CeremonyUI.QuickLines.Length)]);
        }
        foreach (var w in Winners)
        {
            if (w == King || w.data.isPlayer || Time.time < w.nextLine) continue;
            if (w.nextLine == 0f) { w.nextLine = Time.time + Random.Range(1f, 4f); continue; }
            w.nextLine = Time.time + Random.Range(3.5f, 6f);
            Say(w, CeremonyUI.CheerLines[Random.Range(0, CeremonyUI.CheerLines.Length)]);
            w.Anim(KnightAnimator.Cheer, 1.2f);
        }
    }

    public void Plead(CeremonyActor a)
    {
        Say(a, CeremonyUI.PleadLines[Random.Range(0, CeremonyUI.PleadLines.Length)]);
        StartCoroutine(BegRoutine(a));
        Sfx.Play("plead", 0.6f, a.data.isPlayer ? 1f : Random.Range(0.9f, 1.25f));
    }

    public void Blame(CeremonyActor a)
    {
        var others = Losers.Where(l => l != a).ToList();
        string who = others.Count == 0 ? "the cat" : (others[Random.Range(0, others.Count)].data.DisplayName);
        Say(a, who == "You" ? "It was YOU!" : $"It was {who}!");
        a.Anim(KnightAnimator.Wave, 1.2f);
        Sfx.Play("blame", 0.6f);
    }

    public void Say(CeremonyActor a, string line)
    {
        UI.Bubble(a, line);
    }

    IEnumerator BegRoutine(CeremonyActor a)
    {
        for (float t = 0; t < 1.6f; t += Time.deltaTime)
        {
            a.pose.beg = Mathf.Clamp01(Mathf.Min(t / 0.2f, (1.6f - t) / 0.3f));
            yield return null;
        }
        a.pose.beg = 0f;
    }

    IEnumerator Announce()
    {
        Phase = CeremonyPhase.Announce;
        Sfx.StopLoop("drumroll");
        Sfx.Play("gong");
        UI.AnnounceJudgment(Chosen, King);
        King.Anim(KnightAnimator.SitOnThrone);
        yield return new WaitForSeconds(2.2f);
        UI.HideAnnounce();
    }

    IEnumerator Punish(JudgmentDefinition j)
    {
        Phase = CeremonyPhase.Punish;
        UI.ClearBubbles();
        UI.ShowPunishBanner(j);
        if (Sfx.I) Sfx.I.current = j.sounds;
        ReleaseChains();
        foreach (var l in Losers) { l.pose.ResetPose(); l.anim?.ClearOverride(); }
        yield return PlayTimeline(j.timeline);
        if (Sfx.I) Sfx.I.current = null;
        Sfx.StopAllLoops();
        UI.HidePunishBanner();
    }

    void ShowResults()
    {
        Phase = CeremonyPhase.Results;
        RestoreLighting();
        // back in the hall: the King on the throne, winners cheering under confetti, losers dizzy
        King.t.SetPositionAndRotation(throneSeat.position, throneSeat.rotation);
        King.pose.ResetPose();
        King.Anim(KnightAnimator.SitOnThrone);
        for (int i = 0; i < Losers.Count; i++)
        {
            var l = Losers[i];
            l.pose.ResetPose();
            l.pose.hidden = false;
            l.t.localScale = Vector3.one;
            l.t.SetPositionAndRotation(l.spot, l.spotRot);
            l.pose.dizzy = true;
            l.Anim(KnightAnimator.Idle);
        }
        foreach (var w in Winners) if (w != King) w.Anim(KnightAnimator.Cheer);
        CeremonyFX.ConfettiRain(throne.position + new Vector3(0, 7, -5), 60f);
        Sfx.Play("cheer");
        UI.ShowResults();
    }

    // ------------------------------------------------------------------ timeline

    IEnumerator PlayTimeline(TimelineAsset tl)
    {
        if (!tl) yield break;
        playable.Stop();
        playable.playableAsset = tl;
        playable.extrapolationMode = DirectorWrapMode.None;
        foreach (var track in tl.GetOutputTracks())
            if (track is CinemachineTrack) playable.SetGenericBinding(track, brain);
        playable.SetReferenceValue("CamA", camA);
        playable.SetReferenceValue("CamB", camB);
        playable.SetReferenceValue("CamC", camC);
        playable.SetReferenceValue("CamMenu", camMenu);
        playable.time = 0;
        playable.RebuildGraph();
        playable.Play();
        float end = Time.time + (float)tl.duration + 1.5f;
        yield return null;
        while (playable.state == PlayState.Playing && Time.time < end) yield return null;
        EndCurrentAct();
    }

    /// <summary>Called every frame by the playing <see cref="CeremonyActClip"/>.</summary>
    public void EvaluateAct(string id, float time, float duration)
    {
        if (currentActId != id)
        {
            EndCurrentAct();
            CurrentAct = CeremonyActs.Create(id);
            currentActId = id;
            if (CurrentAct == null) { Debug.LogWarning($"[Ceremony] No act '{id}'"); return; }
            CurrentAct.Begin(this);
        }
        CurrentAct?.Tick(time, duration);
    }

    public void EndAct(string id) { if (currentActId == id) EndCurrentAct(); }

    void EndCurrentAct()
    {
        var a = CurrentAct;
        CurrentAct = null;
        currentActId = null;
        a?.End();
    }

    /// <summary>A cached prop group for an act (built once, hidden between uses).</summary>
    public Transform PropGroup(string key, out bool fresh)
    {
        fresh = false;
        if (!propCache.TryGetValue(key, out var t) || !t)
        {
            t = new GameObject(key).transform;
            t.SetParent(propsRoot, false);
            propCache[key] = t;
            fresh = true;
        }
        t.gameObject.SetActive(true);
        return t;
    }

    public void HideProps(string key) { if (propCache.TryGetValue(key, out var t) && t) t.gameObject.SetActive(false); }

    // ------------------------------------------------------------------ extras (peasants, jesters, executioner) + budget

    readonly Dictionary<string, CeremonyActor> extras = new Dictionary<string, CeremonyActor>();
    readonly List<CeremonyActor> hiddenForBudget = new List<CeremonyActor>();
    public const int MaxAnimatedKnights = 10;

    /// <summary>An extra knight for a judgment (cached: reused every time).</summary>
    public CeremonyActor Extra(string key, Color color, string helmet, string top, string item, float scale = 1f)
    {
        if (!extras.TryGetValue(key, out var a) || !a.t)
        {
            a = Spawn(new CeremonyKnight { name = key, color = color, helmet = helmet, top = top, item = item });
            a.role = "Extra";
            extras[key] = a;
        }
        a.t.gameObject.SetActive(true);
        a.t.localScale = Vector3.one * scale;
        a.pose.ResetPose();
        a.anim?.ClearOverride();
        return a;
    }

    public void HideExtra(string key) { if (extras.TryGetValue(key, out var a) && a.t) a.t.gameObject.SetActive(false); }

    /// <summary>Keep at most ~10 animated knights: hide guards / advisors while a judgment brings extras on stage.</summary>
    public void Budget(int extraCount)
    {
        int active = Actors.Count(a => a.t.gameObject.activeSelf) + extraCount;
        foreach (var w in Winners.AsEnumerable().Reverse())
        {
            if (active <= MaxAnimatedKnights) break;
            if (w == King || !w.t.gameObject.activeSelf) continue;
            w.t.gameObject.SetActive(false);
            hiddenForBudget.Add(w);
            active--;
        }
    }

    public void RestoreBudget()
    {
        foreach (var w in hiddenForBudget) if (w.t) w.t.gameObject.SetActive(true);
        hiddenForBudget.Clear();
    }

    float[] torchBase;
    Vector3[] fireBase;

    /// <summary>Torch flare (0 = normal, 1 = big whoomp).</summary>
    public void SetTorchFlare(float k)
    {
        if (torchBase == null)
        {
            torchBase = torchLights.Select(l => l ? l.intensity : 0f).ToArray();
            fireBase = torchFires.Select(f => f ? f.localScale : Vector3.one).ToArray();
        }
        for (int i = 0; i < torchLights.Length; i++) if (torchLights[i]) torchLights[i].intensity = torchBase[i] * (1f + 2.2f * k);
        for (int i = 0; i < torchFires.Length; i++) if (torchFires[i]) torchFires[i].localScale = fireBase[i] * (1f + 0.9f * k);
    }

    // ------------------------------------------------------------------ camera + juice

    public void Pose(CinemachineCamera cam, Vector3 pos, Vector3 look, float fov = 40f, float rollDeg = 0f)
    {
        if (!cam) return;
        var shake = Vector3.zero;
        if (trauma > 0f)
        {
            float k = trauma * trauma * 0.35f;
            float tt = Time.time * 25f;
            shake = new Vector3(Mathf.PerlinNoise(tt, 1.3f) - 0.5f, Mathf.PerlinNoise(2.1f, tt) - 0.5f, Mathf.PerlinNoise(tt, 3.7f) - 0.5f) * 2f * k;
        }
        cam.transform.position = pos + shake;
        var dir = look - pos;
        if (dir.sqrMagnitude > 1e-5f) cam.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, rollDeg);
        var lens = cam.Lens; lens.FieldOfView = fov; cam.Lens = lens;
    }

    /// <summary>Camera shake (0..1, decays).</summary>
    public void Shake(float amount) => trauma = Mathf.Clamp01(Mathf.Max(trauma, amount));

    public void Comic(string text, Vector3 world, Color? color = null, float size = 1f) => UI.Comic(text, world, color ?? Candy.GoldText, size);

    /// <summary>Darken / restore the sky and light (Dragon Swoop).</summary>
    public void SetGloom(float k)
    {
        if (sun) { sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * 0.25f, k); sun.color = Color.Lerp(sunColor, Candy.H("7a6cc0"), k); }
        RenderSettings.ambientSkyColor = Color.Lerp(ambientSky, ambientSky * 0.35f, k);
        RenderSettings.ambientEquatorColor = Color.Lerp(ambientEq, ambientEq * 0.35f, k);
        RenderSettings.ambientGroundColor = Color.Lerp(ambientGround, ambientGround * 0.35f, k);
        var cam = brain ? brain.GetComponent<Camera>() : null;
        if (cam) cam.backgroundColor = Color.Lerp(Candy.H("6fb6f2"), Candy.H("2a2550"), k);
    }

    void RestoreLighting() => SetGloom(0f);

    void Update()
    {
        trauma = Mathf.Max(0f, trauma - Time.deltaTime * 1.6f);
        bool waiting = Phase == CeremonyPhase.Intro || Phase == CeremonyPhase.Judging || Phase == CeremonyPhase.Wheel || Phase == CeremonyPhase.Announce;
        foreach (var l in Losers)
        {
            if (l.chain && l.chain.gameObject.activeSelf)
            {
                // wrists → sagging chain → iron ring in the floor
                var a = l.Hands; var b = l.chainAnchor;
                for (int i = 0; i < l.chain.positionCount; i++)
                {
                    float k = i / (float)(l.chain.positionCount - 1);
                    l.chain.SetPosition(i, Vector3.Lerp(a, b, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * 0.18f);
                }
            }
            if (waiting && l.pose.kneel > 0.5f && Time.time > l.nextSweat)
            {
                l.nextSweat = Time.time + Random.Range(0.35f, 0.8f);
                CeremonyFX.Sweat(l.Head + l.t.right * Random.Range(-0.3f, 0.3f));
            }
        }
        if (Phase == CeremonyPhase.Judging || Phase == CeremonyPhase.Wheel || Phase == CeremonyPhase.Announce || Phase == CeremonyPhase.Results)
        {
            // slow push-in on the throne with the kneeling losers in front
            float s = Mathf.Sin(Time.time * 0.25f);
            var tp = throne.position;
            Pose(camMenu, tp + new Vector3(4.2f + s * 0.6f, 4.2f, -16.5f), tp + new Vector3(0, 1.4f, -6.5f), 40f);
        }
    }

    // ------------------------------------------------------------------ debug (development builds / Editor)

    /// <summary>Restart the ceremony with a sample match (debug menu).</summary>
    public void DebugScenario(bool traitorsWin, int traitors, int playerSide)
    {
        int knights = MatchSettings.KnightsFor(traitors);
        CeremonyData.Sample(traitorsWin, traitors, knights, playerSide, Random.Range(1, 999));
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Play one judgment straight away (debug menu).</summary>
    public void DebugPlay(JudgmentDefinition j)
    {
        StopAllCoroutines();
        playable.Stop();
        EndCurrentAct();
        Sfx.StopAllLoops();
        UI.HideAll();
        RestoreLighting();
        StartCoroutine(DebugRun(j));
    }

    IEnumerator DebugRun(JudgmentDefinition j)
    {
        King.t.SetPositionAndRotation(throneSeat.position, throneSeat.rotation);
        King.pose.ResetPose();
        King.Anim(KnightAnimator.SitOnThrone);
        foreach (var l in Losers) { l.pose.ResetPose(); l.t.localScale = Vector3.one; l.t.SetPositionAndRotation(l.spot, l.spotRot); Kneel(l, true); }
        Chosen = j;
        yield return Announce();
        yield return Punish(j);
        ShowResults();
    }

    /// <summary>Skip straight to the judgment menu (tests).</summary>
    public void DebugSkipIntro()
    {
        if (Phase != CeremonyPhase.Intro) return;
        StopAllCoroutines();
        playable.Stop();
        EndCurrentAct();
        UI.HideAll();
        foreach (var l in Losers) { l.t.SetPositionAndRotation(l.spot, l.spotRot); Kneel(l, true); }
        StartCoroutine(AfterIntro());
    }

    IEnumerator AfterIntro()
    {
        yield return Judging();
        yield return Announce();
        yield return Punish(Chosen);
        ShowResults();
    }

    public void PlayAgain()
    {
        CeremonyData.HasMatch = false;
        MatchSettings.StartOnLoad = true;
        SceneManager.LoadScene(MatchSettings.CastleScene);
    }

    public void GoLobby()
    {
        CeremonyData.HasMatch = false;
        MatchSettings.OpenLobbyOnLoad = true;
        if (Application.CanStreamedLevelBeLoaded(MatchSettings.HomeScene)) SceneManager.LoadScene(MatchSettings.HomeScene);
        else PlayAgain();
    }
}
