using UnityEngine;

/// <summary>
/// Picks the Sallet Knight's animation state from what its Character is doing (walking, chores, knocked
/// out) or from an explicit override set by the game (meeting wave, banished tremble, win/lose cheer).
/// Works without a Character too (Home / Lobby display knights): then it plays <see cref="idleState"/>.
/// States are plain Animator states named after the clips; we crossfade by name (no parameters).
/// </summary>
public class KnightAnimator : MonoBehaviour
{
    public const string Idle = "Idle", Walk = "Walk", Run = "Run", DoTask = "DoTask", KnockedOut = "KnockedOut",
        Wave = "Wave", Cheer = "Cheer", Tremble = "Tremble", SitOnThrone = "SitOnThrone";

    public Animator animator;
    public GameObject stars;
    public string idleState = Idle;
    [Tooltip("Above this speed (m/s) the knight runs instead of walking.")]
    public float runSpeed = 4.6f;
    public float crossFade = 0.12f;

    Character character;
    Vector3 lastPos;
    float speed;
    string current;
    string overrideState;
    float overrideUntil;

    public string Current => current;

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
        if (animator) animator.Play(idleState, 0, Random.value);
    }

    /// <summary>Play a state for a while (or until cleared if seconds &lt;= 0), ignoring the automatic choice.</summary>
    public void PlayOverride(string state, float seconds = 0f)
    {
        overrideState = state;
        overrideUntil = seconds > 0f ? Time.time + seconds : float.MaxValue;
    }

    public void ClearOverride() => overrideState = null;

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

        string want;
        float animSpeed = 1f;
        if (overrideState != null && Time.time < overrideUntil) want = overrideState;
        else
        {
            overrideState = null;
            if (character == null) want = idleState;
            else if (!character.IsAlive) want = KnockedOut;
            else if (character.Working) want = DoTask;
            else if (speed > 0.35f)
            {
                bool run = speed > runSpeed;
                want = run ? Run : Walk;
                animSpeed = run ? Mathf.Clamp(speed / 5.5f, 0.8f, 1.5f) : Mathf.Clamp(speed / 2.6f, 0.7f, 1.6f);
            }
            else want = idleState;
        }
        animator.speed = animSpeed;
        if (want != current)
        {
            animator.CrossFadeInFixedTime(want, current == null ? 0f : crossFade);
            current = want;
        }
        if (stars && stars.activeSelf != (want == KnockedOut)) stars.SetActive(want == KnockedOut);
    }
}
