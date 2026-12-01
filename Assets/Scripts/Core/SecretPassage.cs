using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public enum PassageKind { Bookshelf, HiddenDoor, Water }

/// <summary>
/// One end of a Traitor-only secret passage. Loyal knights get a flavour message instead.
/// Bookshelves swing open, hidden doors sink into the floor, water dives into the pond and
/// climbs out of the well (or the reverse).
/// </summary>
public class SecretPassage : MonoBehaviour
{
    public string passageName = "Secret passage";
    public PassageKind kind;
    public SecretPassage other;
    [TextArea] public string loyalMessage = "Just an old bookshelf.";
    [Tooltip("Where a character stands to use it / appears when arriving.")]
    public Transform exitPoint;
    [Tooltip("Bookshelf hinge or hidden door panel that animates.")]
    public Transform animated;
    [Tooltip("Water surface centre (pond) or shaft centre (well).")]
    public Transform waterCenter;
    public bool isWell;
    public float cooldown = 3f;
    public float wetSeconds = 10f;

    float readyAt;
    bool busy;
    Quaternion closedRot; Vector3 closedPos;

    public bool OnCooldown => Time.time < readyAt || busy || (other && (Time.time < other.readyAt || other.busy));
    public float CooldownLeft => Mathf.Max(0f, Mathf.Max(readyAt, other ? other.readyAt : 0f) - Time.time);
    public Vector3 UsePosition => exitPoint ? exitPoint.position : transform.position;

    void Awake()
    {
        if (animated) { closedRot = animated.localRotation; closedPos = animated.localPosition; }
    }

    /// <summary>Try to use the passage. Returns a message for the HUD when it cannot be used.</summary>
    public string TryUse(Character c)
    {
        if (!c.isTraitor) return loyalMessage;
        if (OnCooldown) return $"The passage is not safe yet ({Mathf.CeilToInt(CooldownLeft)}s)";
        StartCoroutine(Travel(c));
        return null;
    }

    IEnumerator Travel(Character c)
    {
        busy = true;
        c.InTransit = true;
        var agent = c.GetComponent<NavMeshAgent>();
        var cc = c.GetComponent<CharacterController>();
        if (agent) agent.enabled = false;
        if (cc) cc.enabled = false;

        // ---- Enter ----
        if (kind == PassageKind.Water)
        {
            Vector3 surface = waterCenter ? waterCenter.position : transform.position;
            yield return Move(c.transform, c.transform.position, surface + Vector3.up * 0.6f, 0.35f, true);
            FX.I?.Splash(surface);
            if (!isWell) FX.I?.Ripples(surface, 3f);
            yield return Move(c.transform, c.transform.position, surface + Vector3.down * 2.2f, 0.35f, false);
        }
        else
        {
            yield return OpenDoor(true);
            yield return Move(c.transform, c.transform.position, transform.position, 0.3f, false);
            SetVisible(c, false);
            StartCoroutine(CloseLater(0.4f));
        }
        SetVisible(c, false);
        yield return new WaitForSeconds(0.5f);

        // ---- Exit at the other end ----
        var o = other;
        Vector3 exit = o.UsePosition;
        if (NavMesh.SamplePosition(exit, out var hit, 2f, NavMesh.AllAreas)) exit = hit.position;
        if (o.kind == PassageKind.Water)
        {
            Vector3 surface = o.waterCenter ? o.waterCenter.position : o.transform.position;
            c.transform.position = surface + Vector3.down * 2f;
            SetVisible(c, true);
            FX.I?.Splash(surface + Vector3.up * 0.5f, 25);
            if (!o.isWell) FX.I?.Ripples(surface, 3f);
            // Climb up (out of the well shaft / pond) then hop onto dry ground.
            yield return Move(c.transform, c.transform.position, surface + Vector3.up * (o.isWell ? 1.3f : 0.4f), 0.6f, false);
            yield return Move(c.transform, c.transform.position, exit, 0.4f, true);
        }
        else
        {
            yield return o.OpenDoor(true);
            c.transform.position = o.transform.position;
            SetVisible(c, true);
            yield return Move(c.transform, c.transform.position, exit, 0.35f, false);
            o.StartCoroutine(o.CloseLater(0.3f));
        }

        c.transform.rotation = Quaternion.LookRotation(Flat(exit - o.transform.position).sqrMagnitude > 0.01f ? Flat(exit - o.transform.position) : Vector3.forward);
        if (agent) { agent.enabled = true; agent.Warp(exit); }
        if (cc) cc.enabled = true;
        c.InTransit = false;
        if (kind == PassageKind.Water || o.kind == PassageKind.Water) FX.I?.MakeWet(c, wetSeconds);

        readyAt = Time.time + cooldown;
        o.readyAt = Time.time + cooldown;
        busy = false;
        Debug.Log($"[Secret] {c.displayName} used {passageName} -> {o.passageName}");
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    static void SetVisible(Character c, bool on)
    {
        foreach (var r in c.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
    }

    static IEnumerator Move(Transform t, Vector3 from, Vector3 to, float time, bool arc)
    {
        for (float e = 0; e < time; e += Time.deltaTime)
        {
            float k = e / time;
            var p = Vector3.Lerp(from, to, k);
            if (arc) p.y += Mathf.Sin(k * Mathf.PI) * 0.8f;
            t.position = p;
            yield return null;
        }
        t.position = to;
    }

    IEnumerator OpenDoor(bool open)
    {
        if (!animated) yield break;
        Quaternion r0 = animated.localRotation, r1 = closedRot;
        Vector3 p0 = animated.localPosition, p1 = closedPos;
        if (open)
        {
            if (kind == PassageKind.Bookshelf) r1 = closedRot * Quaternion.Euler(0, -80f, 0);
            else p1 = closedPos + Vector3.down * 3.6f;
        }
        for (float e = 0; e < 0.45f; e += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0, 1, e / 0.45f);
            animated.localRotation = Quaternion.Slerp(r0, r1, k);
            animated.localPosition = Vector3.Lerp(p0, p1, k);
            yield return null;
        }
        animated.localRotation = r1; animated.localPosition = p1;
    }

    IEnumerator CloseLater(float delay)
    {
        yield return new WaitForSeconds(delay);
        yield return OpenDoor(false);
    }
}
