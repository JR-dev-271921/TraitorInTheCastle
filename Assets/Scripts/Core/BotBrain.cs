using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Bot knight. Loyal bots walk between rooms doing chores, watch who is around (within the
/// day/night sight range and line of sight), remember who they saw near a body, who was dripping
/// wet from the secret water passage, and who they watched do a VISIBLE task (trusted). The Traitor
/// fakes chores, only strikes when it can see a victim with no one else watching, then escapes
/// through a secret passage.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class BotBrain : MonoBehaviour
{
    enum State { Idle, GoingToTask, DoingTask, Wandering, Hunting, Escaping, InPassage }

    public float walkSpeed = 3.6f;
    public float huntSpeed = 4.8f;
    public float huntStartRadius = 16f;
    public float knockOutRange = 1.7f;
    public float escapeSearchRadius = 45f;
    [Range(0, 1)] public float mistakeChance = 0.12f;

    /// <summary>How suspicious this bot is of each other character.</summary>
    public readonly Dictionary<Character, float> suspicion = new Dictionary<Character, float>();
    /// <summary>Characters this bot watched complete a visible task: proven loyal.</summary>
    public readonly HashSet<Character> trusted = new HashSet<Character>();

    struct Sighting { public Vector3 pos; public float time; }
    readonly Dictionary<Character, List<Sighting>> seen = new Dictionary<Character, List<Sighting>>();
    readonly Dictionary<Character, float> wetNoticedAt = new Dictionary<Character, float>();
    readonly HashSet<Character> bodiesAnalysed = new HashSet<Character>();

    Character me;
    NavMeshAgent agent;
    State state;
    float timer, taskDuration, thinkTimer, observeTimer;
    TaskStation targetStation;
    Character prey;
    SecretPassage escapeVia;
    float killCooldown;

    public string DebugState => state + (prey ? " -> " + prey.displayName : "") + (targetStation ? " @" + targetStation.roomName : "");
    public float KillCooldown => killCooldown;

    void Awake()
    {
        me = GetComponent<Character>();
        agent = GetComponent<NavMeshAgent>();
        agent.speed = walkSpeed;
    }

    void Start()
    {
        if (GameManager.I) killCooldown = GameManager.I.firstKillCooldown;
        state = State.Idle; timer = Random.Range(0.2f, 1.5f);
    }

    void Update()
    {
        var gm = GameManager.I;
        if (!me.IsAlive) return;
        if (state == State.InPassage)
        {
            if (!me.InTransit && agent.enabled) { agent.speed = walkSpeed; WanderToRandomRoom(); }
            return;
        }
        if (me.InTransit || !agent.enabled || !agent.isOnNavMesh) return;
        if (gm != null && gm.State != GameState.Playing) { agent.isStopped = true; return; }
        agent.isStopped = false;

        thinkTimer -= Time.deltaTime;
        bool think = thinkTimer <= 0f;
        if (think) thinkTimer = 0.25f;

        if (gm != null)
        {
            observeTimer -= Time.deltaTime;
            if (observeTimer <= 0f) { observeTimer = 0.5f; Observe(gm); }
            if (me.isTraitor) { killCooldown -= Time.deltaTime; if (think) TraitorThink(gm); }
            else if (think && LookForBodies(gm)) return;
        }

        switch (state)
        {
            case State.Idle:
                timer -= Time.deltaTime;
                if (timer <= 0f) ChooseNext();
                break;
            case State.GoingToTask:
                if (Arrived())
                {
                    state = State.DoingTask;
                    taskDuration = timer = Random.Range(5f, 8f);
                    if (targetStation) FaceTowards(targetStation.transform.position);
                }
                break;
            case State.DoingTask:
                timer -= Time.deltaTime;
                bool visual = targetStation && targetStation.IsVisual && !me.isTraitor;
                if (visual)
                {
                    me.SetWorking(true);
                    targetStation.visual.SetProgress(1f - timer / taskDuration);
                }
                if (timer <= 0f)
                {
                    me.SetWorking(false);
                    if (!me.isTraitor && gm != null && targetStation)
                    {
                        gm.CompleteTask(me, targetStation);
                        if (visual) gm.OnVisibleTaskDone(me, targetStation);
                    }
                    else if (me.isTraitor && targetStation) me.tasks.Remove(targetStation); // faked
                    targetStation = null;
                    state = State.Idle; timer = Random.Range(0.5f, 2f);
                }
                break;
            case State.Wandering:
                if (Arrived()) { state = State.Idle; timer = Random.Range(1f, 3f); }
                break;
            case State.Escaping:
                if (escapeVia == null) { WanderToRandomRoom(); break; }
                if (Vector3.Distance(Flat(transform.position), Flat(escapeVia.UsePosition)) < 1.4f || Arrived())
                {
                    var msg = escapeVia.TryUse(me);
                    if (msg == null) state = State.InPassage;
                    else WanderToRandomRoom();
                    escapeVia = null;
                }
                break;
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    bool Arrived() => !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f;

    void FaceTowards(Vector3 p)
    {
        var d = p - transform.position; d.y = 0;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }

    void ChooseNext()
    {
        var gm = GameManager.I;
        agent.speed = walkSpeed;
        prey = null;
        me.SetWorking(false);
        if (gm != null && me.tasks.Count > 0 && Random.value < 0.75f)
        {
            targetStation = me.tasks[Random.Range(0, me.tasks.Count)];
            var p = targetStation.StandPosition + new Vector3(Random.Range(-0.8f, 0.8f), 0, Random.Range(-0.8f, 0.8f));
            if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) p = hit.position;
            agent.SetDestination(p);
            state = State.GoingToTask;
            return;
        }
        WanderToRandomRoom();
    }

    void WanderToRandomRoom()
    {
        var gm = GameManager.I;
        var rooms = gm != null ? gm.rooms.Where(r => r.isMainRoom).ToList() : FindObjectsByType<Room>(FindObjectsSortMode.None).ToList();
        if (rooms.Count > 0 && rooms[Random.Range(0, rooms.Count)].RandomPoint(out var p))
        {
            agent.SetDestination(p);
            state = State.Wandering;
        }
        else { state = State.Idle; timer = 1f; }
    }

    // ---------------- Perception & memory ----------------

    public bool CanSee(GameManager gm, Character c) =>
        c && c.IsAlive && !c.InTransit &&
        Vector3.Distance(c.transform.position, transform.position) <= gm.SightRange &&
        gm.HasLineOfSight(transform.position, c.transform.position);

    void Observe(GameManager gm)
    {
        foreach (var c in gm.characters)
        {
            if (c == me || !CanSee(gm, c)) continue;
            if (!seen.TryGetValue(c, out var list)) seen[c] = list = new List<Sighting>();
            list.Add(new Sighting { pos = c.transform.position, time = Time.time });
            if (list.Count > 120) list.RemoveAt(0);
            // Dripping wet = just came out of the pond or the well.
            if (!me.isTraitor && c.IsWet && (!wetNoticedAt.TryGetValue(c, out var t) || Time.time - t > 12f))
            {
                wetNoticedAt[c] = Time.time;
                AddSuspicion(c, 2.5f);
                Debug.Log($"[Bot] {me.displayName} saw {c.displayName} dripping wet");
            }
        }
    }

    /// <summary>Before a vote: who did I see near each body around the time it happened?</summary>
    public void Deduce(GameManager gm)
    {
        if (me.isTraitor) return;
        foreach (var body in gm.characters)
        {
            if (body.KnockedOutAt < 0f || body.Ejected || bodiesAnalysed.Contains(body)) continue;
            bodiesAnalysed.Add(body);
            foreach (var kv in seen)
            {
                if (kv.Key == body) continue;
                bool near = kv.Value.Any(s => Mathf.Abs(s.time - body.KnockedOutAt) < 20f && Vector3.Distance(s.pos, body.KnockedOutPos) < 8f);
                if (near) { AddSuspicion(kv.Key, 2.5f); Debug.Log($"[Bot] {me.displayName} remembers {kv.Key.displayName} near {body.displayName}"); }
            }
        }
    }

    bool LookForBodies(GameManager gm)
    {
        foreach (var c in gm.characters)
        {
            if (c.IsAlive || c.Ejected || c.BodyCleared) continue;
            if (Vector3.Distance(c.transform.position, transform.position) > gm.SightRange) continue;
            if (!gm.HasLineOfSight(transform.position, c.transform.position)) continue;
            gm.ReportBody(me, c);
            return true;
        }
        return false;
    }

    public void AddSuspicion(Character c, float amount)
    {
        if (c == null || c == me) return;
        suspicion.TryGetValue(c, out var s);
        suspicion[c] = s + amount;
    }

    public void Trust(Character c)
    {
        if (c == null || c == me || me.isTraitor) return;
        if (trusted.Add(c)) Debug.Log($"[Bot] {me.displayName} now trusts {c.displayName} (saw a visible task)");
        suspicion[c] = -5f;
    }

    // ---------------- Traitor ----------------

    void TraitorThink(GameManager gm)
    {
        if (state == State.Escaping || state == State.InPassage) return;
        if (state == State.Hunting)
        {
            if (prey == null || !prey.IsAlive || prey.InTransit || !IsAlone(gm, prey))
            {
                ChooseNext();
                return;
            }
            float d = Vector3.Distance(transform.position, prey.transform.position);
            // Strike only when the victim is in reach AND actually visible (not through a wall).
            if (d <= knockOutRange && gm.HasLineOfSight(transform.position, prey.transform.position))
            {
                var victim = prey;
                killCooldown = gm.killCooldown;
                prey = null;
                gm.KnockOut(me, victim);
                if (gm.State == GameState.Playing) Escape(gm);
                return;
            }
            agent.SetDestination(prey.transform.position);
            return;
        }

        if (killCooldown > 0f) return;
        Character best = null; float bestD = Mathf.Min(huntStartRadius, gm.SightRange * 1.6f);
        foreach (var c in gm.characters)
        {
            if (c == me || !c.IsAlive || c.isTraitor || c.InTransit) continue;
            float d = Vector3.Distance(transform.position, c.transform.position);
            if (d < bestD && gm.HasLineOfSight(transform.position, c.transform.position) && IsAlone(gm, c)) { best = c; bestD = d; }
        }
        if (best != null)
        {
            prey = best;
            state = State.Hunting;
            agent.speed = huntSpeed;
            agent.SetDestination(prey.transform.position);
        }
    }

    /// <summary>After a knockout: run to the nearest secret passage, else slip off to another room.</summary>
    void Escape(GameManager gm)
    {
        agent.speed = huntSpeed;
        SecretPassage best = null; float bestLen = escapeSearchRadius;
        var path = new NavMeshPath();
        foreach (var p in gm.passages)
        {
            if (p.OnCooldown) continue;
            if (!NavMesh.CalculatePath(transform.position, p.UsePosition, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            float len = 0f;
            for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            if (len < bestLen) { best = p; bestLen = len; }
        }
        if (best != null)
        {
            escapeVia = best;
            agent.SetDestination(best.UsePosition);
            state = State.Escaping;
            Debug.Log($"[Traitor] {me.displayName} escaping via {best.passageName} ({bestLen:F0}m)");
        }
        else WanderToRandomRoom();
    }

    /// <summary>
    /// True when nobody but the Traitor could witness: no other living character who can see the
    /// victim or the Traitor (within sight range with clear line of sight).
    /// </summary>
    bool IsAlone(GameManager gm, Character target)
    {
        float r = gm.SightRange;
        foreach (var c in gm.characters)
        {
            if (c == me || c == target || !c.IsAlive || c.InTransit) continue;
            var p = c.transform.position;
            if (Vector3.Distance(p, target.transform.position) < r && gm.HasLineOfSight(p, target.transform.position)) return false;
            if (Vector3.Distance(p, transform.position) < r && gm.HasLineOfSight(p, transform.position)) return false;
        }
        return true;
    }

    // ---------------- Meetings ----------------

    public Character ChooseVote(List<Character> alive, Character playerVote)
    {
        var others = alive.Where(c => c != me).ToList();
        if (others.Count == 0) return null;
        if (me.isTraitor)
        {
            // Pile onto whoever the player accuses, otherwise cause confusion.
            if (playerVote != null && playerVote != me) return playerVote;
            var crew = others.Where(c => !c.isTraitor).ToList();
            return Random.value < 0.35f || crew.Count == 0 ? null : crew[Random.Range(0, crew.Count)];
        }

        // Bots are not perfect.
        if (Random.value < mistakeChance)
            return Random.value < 0.5f ? null : others[Random.Range(0, others.Count)];

        var candidates = others.Where(c => !trusted.Contains(c)).ToList();
        Character best = null; float bestS = 0f;
        foreach (var c in candidates)
            if (suspicion.TryGetValue(c, out var s) && s > bestS) { best = c; bestS = s; }
        if (best != null && bestS >= 1.5f && Random.value < 0.85f) return best;
        if (playerVote != null && playerVote != me && !trusted.Contains(playerVote) && Random.value < 0.4f) return playerVote;
        if (Random.value < 0.6f || candidates.Count == 0) return null;
        return candidates[Random.Range(0, candidates.Count)];
    }

    public void OnMeetingEnded()
    {
        if (!me.IsAlive || !agent.enabled) return;
        if (me.isTraitor) killCooldown = GameManager.I.killCooldown;
        me.SetWorking(false);
        agent.isStopped = false;
        state = State.Idle;
        escapeVia = null;
        targetStation = null;
        timer = Random.Range(0.2f, 1.5f);
    }
}
