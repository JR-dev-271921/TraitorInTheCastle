using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A code-animated piece of the ceremony, evaluated from its Timeline clip's local time (so it follows Timeline:
/// scrubbing and pausing work, nothing depends on Update order). <see cref="Shots"/> is the act's camera plan: the
/// scene builder turns it into the Timeline's CinemachineTrack (CamA / CamB / CamC), and the act poses those cameras
/// every frame, so whichever one Timeline makes live is framed correctly.
/// </summary>
public abstract class CeremonyAct
{
    protected CeremonyDirector S;
    protected float t, dur;
    float lastT = -1f;

    public abstract string Id { get; }
    public abstract float Length { get; }
    /// <summary>Camera cuts: (time, "CamA" | "CamB" | "CamC").</summary>
    public abstract (float at, string cam)[] Shots { get; }

    protected List<CeremonyActor> V => S.Losers;
    protected int N => S.Losers.Count;

    public void Begin(CeremonyDirector s)
    {
        S = s;
        lastT = -1f;
        OnBegin();
    }

    public void Tick(float time, float duration)
    {
        t = time; dur = duration;
        OnTick();
        lastT = t;
    }

    public void End() => OnEnd();

    protected virtual void OnBegin() { }
    protected abstract void OnTick();
    protected virtual void OnEnd() { }

    // ------------------------------------------------------------------ timing helpers
    /// <summary>True on the frame the act's time crosses <paramref name="x"/>.</summary>
    protected bool At(float x) => lastT < x && t >= x;
    /// <summary>0..1 progress between a and b.</summary>
    protected float K(float a, float b) => Mathf.Clamp01((t - a) / Mathf.Max(1e-4f, b - a));
    protected static float Smooth(float k) => k * k * (3f - 2f * k);
    protected static float OutQuad(float k) => 1f - (1f - k) * (1f - k);
    protected static float InQuad(float k) => k * k;
    /// <summary>Overshooting ease (cartoon pop).</summary>
    protected static float OutBack(float k, float s = 1.7f) { k -= 1f; return k * k * ((s + 1f) * k + s) + 1f; }
    /// <summary>Damped spring 1 → 0 (squash-and-stretch wobble).</summary>
    protected static float Wobble(float tau, float freq = 18f, float damp = 5f) => Mathf.Cos(tau * freq) * Mathf.Exp(-tau * damp);
    protected float Wob(CeremonyActor a, float freq, float amp) => Mathf.Sin((t + a.seed) * freq) * amp;

    /// <summary>Fires for every crossing of start + k·period (k = 0, 1, ...) until <paramref name="until"/>.</summary>
    protected void Every(float period, float start, float until, Action<int> f)
    {
        if (t < start || lastT >= until) return;
        int a = lastT < start ? -1 : Mathf.FloorToInt((lastT - start) / period);
        int b = Mathf.FloorToInt((Mathf.Min(t, until) - start) / period);
        for (int k = a + 1; k <= b; k++) f(k);
    }

    // ------------------------------------------------------------------ staging helpers
    /// <summary>n positions centred on <paramref name="anchor"/>, spread along its right axis.</summary>
    protected static Vector3[] Line(Transform anchor, int n, float spacing)
    {
        var p = new Vector3[n];
        for (int i = 0; i < n; i++) p[i] = anchor.position + anchor.right * ((i - (n - 1) / 2f) * spacing);
        return p;
    }

    protected float HalfWidth(float spacing) => (N - 1) / 2f * spacing;

    protected void Reset(CeremonyActor a)
    {
        a.pose.ResetPose();
        a.t.localScale = Vector3.one;
        if (a.anim) { a.anim.ClearOverride(); a.anim.speedMultiplier = 1f; }
        if (a.cust) { a.cust.SetTint(a.data.color); }
    }

    protected void ResetAll() { foreach (var a in V) Reset(a); }
}

/// <summary>Creates acts by id (Timeline clip → code).</summary>
public static class CeremonyActs
{
    /// <summary>All judgment act ids, in menu order.</summary>
    public static readonly string[] JudgmentIds =
    {
        "dungeon", "stocks", "catapult", "croc_moat", "gallows", "executioner", "rack", "iron_maiden",
        "bear_pit", "dunking_chair", "feathers", "barrel_falls", "dragon_swoop", "walk_plank",
    };

    public static CeremonyAct Create(string id) => id switch
    {
        "doors" => new DoorsAct(),
        "walk" => new WalkOfDoomAct(),
        "crown" => new CrownAct(),
        "dungeon" => new DungeonAct(),
        "stocks" => new StocksAct(),
        "catapult" => new CatapultAct(),
        "croc_moat" => new CrocMoatAct(),
        "gallows" => new GallowsAct(),
        "executioner" => new ExecutionerAct(),
        "rack" => new RackAct(),
        "iron_maiden" => new IronMaidenAct(),
        "bear_pit" => new BearPitAct(),
        "dunking_chair" => new DunkingChairAct(),
        "feathers" => new FeatherAct(),
        "barrel_falls" => new BarrelFallsAct(),
        "dragon_swoop" => new DragonSwoopAct(),
        "walk_plank" => new WalkPlankAct(),
        _ => null,
    };
}
