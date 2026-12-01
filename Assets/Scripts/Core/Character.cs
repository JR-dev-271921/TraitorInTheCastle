using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Anyone walking the castle: the player or a bot.</summary>
public class Character : MonoBehaviour
{
    public string displayName = "Knight";
    public Color color = Color.white;
    public bool isPlayer;
    [HideInInspector] public bool isTraitor;
    public Renderer[] tintRenderers;
    public TextMesh nameLabel;

    /// <summary>Chores this character still has to finish (the Traitor gets fake ones).</summary>
    [HideInInspector] public List<TaskStation> tasks = new List<TaskStation>();

    public bool IsAlive { get; private set; } = true;
    public bool Ejected { get; private set; }
    /// <summary>Body has been found (or cleared away by a meeting).</summary>
    public bool BodyCleared { get; set; }
    /// <summary>Inside a secret passage: hidden and untouchable.</summary>
    public bool InTransit { get; set; }
    /// <summary>When and where this character was knocked out (for bot deduction).</summary>
    public float KnockedOutAt { get; private set; } = -1f;
    public Vector3 KnockedOutPos { get; private set; }
    /// <summary>Still dripping from the pond/well passage.</summary>
    public bool IsWet => TryGetComponent<WetEffect>(out var w) && w.IsWet;

    // Working animation (visible tasks): the body bobs as if hauling a rope.
    bool working;
    Transform[] bobParts;
    Vector3[] bobBase;
    public bool Working => working;

    public void SetWorking(bool on)
    {
        if (working == on) return;
        working = on;
        if (bobParts == null)
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in transform) if (t.name is "Body" or "Helmet" or "Visor" or "Plume") list.Add(t);
            bobParts = list.ToArray();
            bobBase = new Vector3[bobParts.Length];
            for (int i = 0; i < bobParts.Length; i++) bobBase[i] = bobParts[i].localPosition;
        }
        if (!on) for (int i = 0; i < bobParts.Length; i++) bobParts[i].localPosition = bobBase[i];
    }

    void Update()
    {
        if (!working || bobParts == null) return;
        float y = Mathf.Abs(Mathf.Sin(Time.time * 7f)) * 0.25f;
        for (int i = 0; i < bobParts.Length; i++) bobParts[i].localPosition = bobBase[i] + Vector3.up * y;
    }

    void Awake()
    {
        SetTint(color);
        if (nameLabel) { nameLabel.text = isPlayer ? "You" : displayName; nameLabel.color = Color.Lerp(color, Color.white, 0.55f); }
    }

    void SetTint(Color c)
    {
        if (tintRenderers == null) return;
        foreach (var r in tintRenderers)
            if (r) r.material.color = c;
    }

    public void KnockOut()
    {
        if (!IsAlive) return;
        SetWorking(false);
        IsAlive = false;
        KnockedOutAt = Time.time;
        KnockedOutPos = transform.position;
        var agent = GetComponent<NavMeshAgent>();
        if (agent) agent.enabled = false;
        var cc = GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        // Lie down on the floor.
        transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f);
        transform.position += Vector3.up * 0.45f;
        SetTint(Color.Lerp(color, new Color(0.25f, 0.25f, 0.25f), 0.55f));
        if (nameLabel)
        {
            nameLabel.text = displayName + "\n(knocked out)";
            nameLabel.color = new Color(1f, 0.55f, 0.55f);
            nameLabel.transform.position = transform.position + Vector3.up * 1.2f;
        }
    }

    /// <summary>Removed from play after being banished (the moat animation is done by the GameManager).</summary>
    public void Eject()
    {
        IsAlive = false;
        Ejected = true;
        gameObject.SetActive(false);
    }

    /// <summary>Take control away for a cutscene (moat throw).</summary>
    public void Freeze()
    {
        var agent = GetComponent<NavMeshAgent>();
        if (agent) agent.enabled = false;
        var cc = GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        InTransit = true;
    }

    /// <summary>Move instantly (used for meetings).</summary>
    public void Teleport(Vector3 pos, Vector3 lookAt)
    {
        var agent = GetComponent<NavMeshAgent>();
        var cc = GetComponent<CharacterController>();
        if (agent && agent.enabled) agent.Warp(pos);
        else
        {
            if (cc) cc.enabled = false;
            transform.position = pos;
            if (cc) cc.enabled = true;
        }
        var dir = lookAt - pos; dir.y = 0;
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }
}
