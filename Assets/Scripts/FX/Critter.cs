using UnityEngine;

/// <summary>
/// Cheap "living detail" animation for the art-pass animals (no Animator, no skinning): transform-only motion of the
/// prop and its joint-pivoted parts (Head, Tail, WingL/R). Chickens wander and peck, horses idle (head nod, tail
/// swish), ducks paddle in circles and bob, birds perch and flap, cats/dogs breathe and wag.
/// Low quality tier: only every other critter runs (<see cref="QualityTier.CritterDensity"/>); off-screen ones sleep.
/// </summary>
public class Critter : MonoBehaviour
{
    public enum Mode { Wander, Idle, Paddle, Perch }
    public Mode mode = Mode.Idle;
    [Tooltip("Wander / paddle radius around the start point (m).")]
    public float radius = 3f;
    public float speed = 0.8f;

    Transform head, tail, wingL, wingR;
    Quaternion headRot, tailRot, wingLRot, wingRRot;
    Vector3 home, target;
    float seed, nextPick, pause;
    Renderer anyRenderer;

    void Awake()
    {
        head = transform.Find("Head"); tail = transform.Find("Tail"); wingL = transform.Find("WingL"); wingR = transform.Find("WingR");
        if (head) headRot = head.localRotation;
        if (tail) tailRot = tail.localRotation;
        if (wingL) wingLRot = wingL.localRotation;
        if (wingR) wingRRot = wingR.localRotation;
        home = transform.position; target = home;
        seed = Random.value * 100f;
        anyRenderer = GetComponentInChildren<Renderer>();
        // Low tier: drop every other critter to save draw calls and CPU.
        if (Random.value > QualityTier.CritterDensity) gameObject.SetActive(false);
    }

    void Update()
    {
        if (anyRenderer && !anyRenderer.isVisible) return;          // off-screen: sleep
        float t = Time.time + seed;
        switch (mode)
        {
            case Mode.Wander:
                if (Time.time > nextPick)
                {
                    var r = Random.insideUnitCircle * radius;
                    target = home + new Vector3(r.x, 0, r.y);
                    nextPick = Time.time + Random.Range(2.5f, 5f);
                    pause = Random.Range(0.6f, 1.6f);
                }
                var d = target - transform.position; d.y = 0;
                if (d.magnitude > 0.1f && pause <= 0f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-d), Time.deltaTime * 6f);   // models face -Z
                    transform.position += d.normalized * speed * Time.deltaTime;
                    transform.position = new Vector3(transform.position.x, home.y + Mathf.Abs(Mathf.Sin(t * 14f)) * 0.04f, transform.position.z);
                }
                else
                {
                    pause -= Time.deltaTime;
                    if (head) head.localRotation = headRot * Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(t * 6f)) * 40f, 0, 0);   // peck
                }
                break;
            case Mode.Paddle:
            {
                float a = t * speed / Mathf.Max(radius, 0.5f);
                var p = home + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(t * 2f) * 0.03f, Mathf.Sin(a) * radius);
                var dir = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                transform.SetPositionAndRotation(p, Quaternion.LookRotation(-dir) * Quaternion.Euler(0, 0, Mathf.Sin(t * 3f) * 4f));
                if (head) head.localRotation = headRot * Quaternion.Euler(Mathf.Sin(t * 1.3f) * 10f, 0, 0);
                break;
            }
            case Mode.Perch:
            {
                float flap = Mathf.Repeat(t, 6f) < 0.6f ? Mathf.Sin(t * 40f) * 50f : 0f;
                if (wingL) wingL.localRotation = wingLRot * Quaternion.Euler(0, 0, flap);
                if (wingR) wingR.localRotation = wingRRot * Quaternion.Euler(0, 0, -flap);
                transform.position = home + Vector3.up * (Mathf.Repeat(t, 6f) < 0.6f ? Mathf.Abs(Mathf.Sin(t * 10f)) * 0.08f : 0f);
                break;
            }
            default:
                if (head) head.localRotation = headRot * Quaternion.Euler(Mathf.Sin(t * 0.7f) * 8f + Mathf.Max(0, Mathf.Sin(t * 0.23f)) * 14f, Mathf.Sin(t * 0.4f) * 6f, 0);
                transform.localScale = Vector3.one * (1f + Mathf.Sin(t * 1.6f) * 0.012f);
                break;
        }
        if (tail) tail.localRotation = tailRot * Quaternion.Euler(0, Mathf.Sin(t * (mode == Mode.Idle ? 2.5f : 6f)) * 18f, 0);
    }
}
