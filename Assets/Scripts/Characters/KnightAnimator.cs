using UnityEngine;

/// <summary>
/// Picks the Sallet Knight's animation state from what its Character is doing (walking, chores, knocked
/// out) or from an explicit override set by the game (meeting wave, banished tremble, win/lose cheer, attack).
/// Works without a Character too (Home / Lobby knights): walks when moved, otherwise plays <see cref="idleState"/>.
/// A knock-out plays one of three one-shot deaths (fall back, spin, flop face-down) and then the matching
/// lying loop with the cartoon stars. States are plain Animator states named after the clips (crossfade by name).
/// </summary>
public class KnightAnimator : MonoBehaviour
{
    public const string Idle = "Idle", Walk = "Walk", Run = "Run", DoTask = "DoTask", KnockedOut = "KnockedOut",
        KnockedOutFront = "KnockedOutFront", Wave = "Wave", Cheer = "Cheer", Tremble = "Tremble",
        SitOnThrone = "SitOnThrone", Attack = "Attack", DeathBack = "DeathBack", DeathSpin = "DeathSpin", DeathFlop = "DeathFlop";

    static readonly string[] Deaths = { DeathBack, DeathSpin, DeathFlop };
    static readonly float[] DeathLength = { 28 / 24f, 36 / 24f, 30 / 24f };
    /// <summary>Length of the Attack clip; the blow lands about 0.42 s in.</summary>
    public const float AttackLength = 26 / 24f, AttackHit = 10 / 24f, AttackPull = 20 / 24f;

    public Animator animator;
    public GameObject stars;
    public string idleState = Idle;
    [Tooltip("Above this speed (m/s) the knight runs instead of walking.")]
    public float runSpeed = 4.6f;
    public float crossFade = 0.12f;
    [Tooltip("Scales the animation speed (slow motion in the Victory Ceremony).")]
    public float speedMultiplier = 1f;

    Character character;
    Vector3 lastPos;
    float speed;
    string current;
    string overrideState;
    float overrideUntil;
    int deathVariant = -1;
    float deathEnd;
    float dieAt = -1f;

    public string Current => current;
    public bool IsDead => deathVariant >= 0;

    void Awake()
    {
        character = GetComponentInParent<Character>();
        if (!animator) animator = GetComponentInChildren<Animator>();
        lastPos = transform.position;
        if (stars) stars.SetActive(false);
    }

    void OnEnable()
    {
        lastPos = transform.position;
        current = null;
        // Desynchronise identical knights standing side by side.
        if (animator && deathVariant < 0) animator.Play(idleState, 0, Random.value);
    }

    /// <summary>Play a state for a while (or until cleared if seconds &lt;= 0), ignoring the automatic choice.</summary>
    public void PlayOverride(string state, float seconds = 0f)
    {
        overrideState = state;
        overrideUntil = seconds > 0f ? Time.time + seconds : float.MaxValue;
    }

    public void ClearOverride() => overrideState = null;

    /// <summary>Knocked out: one of the death animations (random if variant &lt; 0), then lying with stars.</summary>
    /// <summary>Stabbed: tremble with the blade in, then fall when it is pulled out (after <paramref name="delay"/> s).</summary>
    public void DieAfter(float delay) => dieAt = Time.time + delay;

    public void Die(int variant = -1)
    {
        if (deathVariant >= 0) return;
        dieAt = -1f;
        deathVariant = variant >= 0 ? variant % Deaths.Length : Random.Range(0, Deaths.Length);
        deathEnd = Time.time + DeathLength[deathVariant];
        overrideState = null;
    }

    /// <summary>Back on its feet (lobby reset).</summary>
    public void Revive()
    {
        deathVariant = -1;
        dieAt = -1f;
        overrideState = null;
        current = null;
        if (stars) stars.SetActive(false);
        if (animator) animator.Play(idleState, 0, Random.value);
    }

    void Update()
    {
        if (!animator) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        var p = transform.position;
        var d = p - lastPos; d.y = 0;
        lastPos = p;
        float inst = d.magnitude / dt;
        if (d.magnitude > 2f) inst = 0f;                     // teleport (meeting, passage)
        speed = Mathf.Lerp(speed, inst, 1f - Mathf.Exp(-12f * dt));

        if (dieAt > 0f && Time.time >= dieAt) Die();
        if (character != null && !character.IsAlive && deathVariant < 0 && !character.Ejected && dieAt < 0f) Die();

        string want;
        float animSpeed = 1f;
        if (dieAt > 0f) want = Tremble;                          // blade still in: shudder
        else if (deathVariant >= 0)
            want = Time.time < deathEnd ? Deaths[deathVariant] : (deathVariant == 2 ? KnockedOutFront : KnockedOut);
        else if (overrideState != null && Time.time < overrideUntil) want = overrideState;
        else
        {
            overrideState = null;
            if (character != null && character.Working) want = DoTask;
            else if (speed > 0.35f)
            {
                bool run = speed > runSpeed;
                want = run ? Run : Walk;
                animSpeed = run ? Mathf.Clamp(speed / 5.5f, 0.8f, 1.5f) : Mathf.Clamp(speed / 2.6f, 0.7f, 1.6f);
            }
            else want = idleState;
        }
        animator.speed = animSpeed * speedMultiplier;
        if (want != current)
        {
            bool oneShot = want == Attack || System.Array.IndexOf(Deaths, want) >= 0;
            if (oneShot) animator.CrossFadeInFixedTime(want, 0.06f, 0, 0f);
            else animator.CrossFadeInFixedTime(want, current == null ? 0f : crossFade);
            current = want;
        }
        bool lying = want == KnockedOut || want == KnockedOutFront;
        if (stars && stars.activeSelf != lying) stars.SetActive(lying);
    }
}
