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
    public TMPro.TMP_Text nameLabel;

    /// <summary>Chores this character still has to finish (the Traitor gets fake ones).</summary>
    [HideInInspector] public List<TaskStation> tasks = new List<TaskStation>();

    // Match stats for the MVP / Victory Ceremony (MVP score = chores + correct votes + sabotages fixed + bodies reported).
    [HideInInspector] public int statChores, statCorrectVotes, statSabotagesFixed, statReports, statKnockouts;
    /// <summary>Seconds into the match when this knight finished all their chores (MVP tie-break).</summary>
    [HideInInspector] public float statChoresDoneAt = float.PositiveInfinity;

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

    // Doing a chore (KnightAnimator plays DoTask while this is set).
    bool working;
    public bool Working => working;
    public void SetWorking(bool on) => working = on;

    /// <summary>The Sallet Knight visual (colour + cosmetics), if this character has one.</summary>
    public CharacterCustomizer Customizer { get; private set; }
    public KnightAnimator Anim { get; private set; }

    void Awake()
    {
        Customizer = GetComponentInChildren<CharacterCustomizer>(true);
        Anim = GetComponentInChildren<KnightAnimator>(true);
        if (isPlayer && Customizer)
        {
            color = PlayerProfile.Color;          // the player's own knight (Home / Wardrobe)
            PlayerProfile.Apply(Customizer);
        }
        if (Customizer) Customizer.SetColor(color);
        SetTint(color);
        if (nameLabel) { nameLabel.text = isPlayer ? "You" : displayName; nameLabel.color = Color.Lerp(color, Color.white, 0.55f); }
    }

    /// <summary>Give this knight another player colour (used to avoid clashing with the player).</summary>
    public void Recolor(Color c)
    {
        color = c;
        if (Customizer) Customizer.SetColor(c);
        SetTint(c);
        if (nameLabel && IsAlive) nameLabel.color = Color.Lerp(color, Color.white, 0.55f);
    }

    void SetTint(Color c)
    {
        if (Customizer) Customizer.SetTint(c);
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
        // The KnockedOut clip lays the knight on its back with stars over the helmet (KnightAnimator).
        if (Customizer) SetTint(Color.Lerp(color, new Color(0.35f, 0.35f, 0.4f), 0.45f));
        else
        {
            transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f);
            transform.position += Vector3.up * 0.45f;
            SetTint(Color.Lerp(color, new Color(0.25f, 0.25f, 0.25f), 0.55f));
        }
        if (nameLabel)
        {
            nameLabel.text = displayName + "\n(knocked out)";
            nameLabel.color = new Color(1f, 0.55f, 0.55f);
            nameLabel.transform.position = transform.position + Vector3.up * 0.8f;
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
