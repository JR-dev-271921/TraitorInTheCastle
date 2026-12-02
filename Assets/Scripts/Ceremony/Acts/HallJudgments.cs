using System.Collections.Generic;
using UnityEngine;

// Judgments staged in the throne room, in front of the dais (anchor: CeremonyDirector.hallStage, victims face its
// forward axis = towards the doors). All slapstick: no blood, no gore, cut-aways instead of anything graphic.

static class Hall
{
    public static Vector3 Wide(CeremonyDirector s, float dist = 10f, float h = 2.0f) => s.hallStage.position + s.hallStage.forward * dist + Vector3.up * h;
    public static Vector3 Look(CeremonyDirector s, float h = 1.25f) => s.hallStage.position + Vector3.up * h;
}

/// <summary>Free 1. The Dungeon: trapdoors open, they fall screaming into the dark; rats squeak; only blinking eyes.</summary>
public class DungeonAct : CeremonyAct
{
    public override string Id => "dungeon";
    public override float Length => 6.5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.05f, "CamB"), (2.75f, "CamC") };

    Vector3[] pos;
    readonly List<Transform> leaves = new List<Transform>();
    readonly List<Transform> eyes = new List<Transform>();
    readonly List<Transform> rats = new List<Transform>();

    protected override void OnBegin()
    {
        pos = Line(S.hallStage, N, 1.5f);
        var g = S.PropGroup("Dungeon" + N, out bool fresh);
        if (fresh)
        {
            for (int i = 0; i < N; i++) Props.Trapdoor(g, Vector3.zero, 1.35f).name = "Trapdoor" + i;
            var d = S.darkStage;
            var eg = Props.Group(g, "Eyes");
            for (int i = 0; i < N; i++)
            {
                var pair = Props.Group(eg, "Pair" + i);
                Props.Eye(pair, new Vector3(-0.12f, 0, 0), 0.13f, Candy.H("ffe88e"));
                Props.Eye(pair, new Vector3(0.12f, 0, 0), 0.13f, Candy.H("ffe88e"));
            }
            for (int r = 0; r < 3; r++)
            {
                var rat = Props.Group(eg, "Rat" + r);
                Props.Eye(rat, new Vector3(-0.04f, 0, 0), 0.05f, Candy.H("ff4a4a"));
                Props.Eye(rat, new Vector3(0.04f, 0, 0), 0.05f, Candy.H("ff4a4a"));
            }
        }
        leaves.Clear(); eyes.Clear(); rats.Clear();
        for (int i = 0; i < N; i++)
        {
            var td = g.Find("Trapdoor" + i);
            td.SetPositionAndRotation(pos[i], S.hallStage.rotation * Quaternion.Euler(0, 180, 0));
            leaves.Add(td.Find("Leaf"));
            eyes.Add(g.Find("Eyes/Pair" + i));
            V[i].Place(pos[i], S.hallStage.forward);
            V[i].Anim(KnightAnimator.Tremble);
        }
        for (int r = 0; r < 3; r++) rats.Add(g.Find("Eyes/Rat" + r));
        foreach (var e in eyes) e.gameObject.SetActive(false);
        foreach (var r in rats) r.gameObject.SetActive(false);
    }

    static float Blink(float x) { float p = Mathf.Repeat(x, 2.1f); return p < 0.14f ? Mathf.Abs(p - 0.07f) / 0.07f : 1f; }

    protected override void OnTick()
    {
        var d = S.darkStage;
        float open = t < 1.1f ? 0f : 100f * OutBack(K(1.1f, 1.3f), 2f);
        foreach (var l in leaves) l.localRotation = Quaternion.Euler(open, 0, 0);
        if (At(0.75f)) { S.King.Anim(KnightAnimator.Wave, 1.2f); S.Say(S.King, "Down you go!"); }
        if (At(1.05f)) Sfx.Play("lever");
        if (At(1.1f)) { Sfx.Play("trapdoor"); S.Shake(0.3f); }
        if (At(1.2f)) S.Comic("uh-oh...", Hall.Look(S, 2.6f), Candy.H("e6e2ff"), 0.8f);
        if (At(1.5f)) Sfx.Play("scream");
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            if (t > 1.1f && t < 1.5f) { a.pose.lean = 8f * K(1.1f, 1.25f); a.pose.armsUp = 0.6f + 0.4f * Mathf.Sin(t * 30f + i); }
            float tf = t - 1.5f - i * 0.04f;
            if (tf > 0f)
            {
                a.t.position = pos[i] + Vector3.down * (7f * tf * tf);
                a.pose.stretch = new Vector3(0.85f, 1.25f, 0.85f);
                a.pose.hidden = tf > 0.75f;
            }
            // two blinking eyes in the darkness, glancing about
            var e = eyes[i];
            bool show = t > 3.0f + i * 0.18f;
            e.gameObject.SetActive(show);
            if (show)
            {
                float lx = Mathf.Sin((t + a.seed) * 1.3f) * 0.1f;
                e.position = d.position + d.right * ((i - (N - 1) / 2f) * 0.85f + lx) + Vector3.up * (0.7f + 0.55f * Mathf.Sin(a.seed));
                e.rotation = d.rotation;
                e.localScale = new Vector3(1f, Blink(t * 1.1f + a.seed), 1f);
            }
        }
        if (At(2.85f)) for (int i = 0; i < Mathf.Min(N, 4); i++) Sfx.Play("thud", 0.7f, 0.8f + 0.1f * i);
        for (int r = 0; r < rats.Count; r++)
        {
            float rt = K(3.6f + r * 0.7f, 5.2f + r * 0.7f);
            rats[r].gameObject.SetActive(rt > 0f && rt < 1f);
            rats[r].position = d.position + d.right * Mathf.Lerp(-5f, 5f, rt) * (r % 2 == 0 ? 1 : -1) + Vector3.up * 0.12f + d.forward * (0.6f + r * 0.4f);
            rats[r].rotation = d.rotation;
        }
        Every(0.8f, 3.7f, 6.2f, k => { Sfx.Play("squeak", 0.8f, 1f + 0.15f * (k % 3)); if (k == 1) S.Comic("squeak!", d.position + d.forward * 1.2f + Vector3.up * 0.4f, Candy.H("ffb3b8"), 0.6f); });

        S.Pose(S.camA, Hall.Wide(S), Hall.Look(S), 46f);
        S.Pose(S.camB, S.hallStage.position + S.hallStage.forward * 5.5f + Vector3.up * 1.15f, Hall.Look(S, 0.7f), 50f);
        S.Pose(S.camC, d.position + d.forward * 5f + Vector3.up * 0.9f, d.position + Vector3.up * 0.8f, 38f);
    }

    protected override void OnEnd()
    {
        foreach (var l in leaves) if (l) l.localRotation = Quaternion.identity;
        S.HideProps("Dungeon" + N);
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}

/// <summary>Free 2. The Stocks: locked in wooden stocks, cartoon peasants pelt them with tomatoes and cabbages.</summary>
public class StocksAct : CeremonyAct
{
    public override string Id => "stocks";
    public override float Length => 7f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (2.9f, "CamB"), (5.2f, "CamA") };

    Vector3[] pos;
    CeremonyActor pa, pb;
    readonly List<Transform> balls = new List<Transform>();
    struct Throw { public float at; public Vector3 from; public int target; public int ball; public bool hit; public bool cabbage; }
    readonly List<Throw> throws = new List<Throw>();
    float[] hitAt; int[] hits;

    protected override void OnBegin()
    {
        pos = Line(S.hallStage, N, 1.7f);
        var g = S.PropGroup("Stocks" + N, out bool fresh);
        if (fresh)
        {
            for (int i = 0; i < N; i++)
            {
                var s = Props.Group(g, "Stocks" + i);
                foreach (float x in new[] { -0.8f, 0.8f }) Props.Box(s, new Vector3(x, 0.68f, 0), new Vector3(0.18f, 1.36f, 0.18f), Props.WoodDark);
                Props.Box(s, new Vector3(0, 1.16f, 0), new Vector3(1.9f, 0.36f, 0.2f), Props.Wood);
                Props.Box(s, new Vector3(0, 1.16f, 0.0f), new Vector3(1.95f, 0.04f, 0.24f), Props.Iron);
                Props.Cyl(s, new Vector3(0, 1.16f, -0.11f), new Vector3(0.52f, 0.02f, 0.52f), Props.Black, new Vector3(90, 0, 0));
                foreach (float x in new[] { -0.52f, 0.52f }) Props.Cyl(s, new Vector3(x, 1.16f, -0.11f), new Vector3(0.2f, 0.02f, 0.2f), Props.Black, new Vector3(90, 0, 0));
                Props.Box(s, new Vector3(0.9f, 1.42f, -0.1f), new Vector3(0.14f, 0.18f, 0.1f), Props.Iron);
            }
            var bg = Props.Group(g, "Ammo");
            for (int b = 0; b < 12; b++)
            {
                bool cab = b % 3 == 2;
                var ball = Props.Group(bg, cab ? "Cabbage" : "Tomato");
                Props.Ball(ball, Vector3.zero, Vector3.one * (cab ? 0.46f : 0.32f), cab ? Candy.H("8fd45a") : Candy.H("e8343f"));
                Props.Box(ball, new Vector3(0, cab ? 0.2f : 0.15f, 0), new Vector3(0.12f, 0.06f, 0.12f), Candy.H("3f9a3a"), new Vector3(0, 45, 0));
            }
        }
        for (int i = 0; i < N; i++)
        {
            var s = g.Find("Stocks" + i);
            s.SetPositionAndRotation(pos[i], S.hallStage.rotation);
            var a = V[i];
            a.Place(pos[i] - S.hallStage.forward * 0.62f, S.hallStage.forward);
            a.Anim(KnightAnimator.Tremble);
            a.pose.lean = 6f; a.pose.beg = 0.45f; a.pose.kneel = 0.35f;
        }
        balls.Clear();
        foreach (Transform b in g.Find("Ammo")) { balls.Add(b); b.gameObject.SetActive(false); }
        S.Budget(2);
        var f = S.hallStage.forward; var r = S.hallStage.right; float hw = HalfWidth(1.7f) + 1.3f;
        pa = S.Extra("Peasant A", Candy.H("b98a4a"), "Helmet_KettleHat", "", "");
        pb = S.Extra("Peasant B", Candy.H("7fa64a"), "", "Top_CrestTabard", "");
        pa.Place(S.hallStage.position + f * 3.8f - r * hw, -f + r * 0.6f);
        pb.Place(S.hallStage.position + f * 3.8f + r * hw, -f - r * 0.6f);
        throws.Clear();
        var rng = new System.Random(5);
        for (int k = 0; k < 20; k++)
            throws.Add(new Throw { at = 1.0f + k * 0.26f, target = rng.Next(N), ball = k % 12, cabbage = k % 3 == 2, from = (k % 2 == 0 ? pa : pb).t.position + Vector3.up * 1.4f });
        hitAt = new float[N]; hits = new int[N];
        for (int i = 0; i < N; i++) hitAt[i] = -9f;
    }

    protected override void OnTick()
    {
        for (int k = 0; k < throws.Count; k++)
        {
            var th = throws[k];
            if (At(th.at)) { (k % 2 == 0 ? pa : pb).Anim(KnightAnimator.Wave, 0.4f); Sfx.Play("throw", 0.5f); }
            float tau = (t - th.at) / 0.55f;
            var ball = balls[th.ball];
            var target = V[th.target].Head + Vector3.down * 0.35f + S.hallStage.forward * 0.25f;
            if (tau >= 0f && tau < 1f && !th.hit)
            {
                ball.gameObject.SetActive(true);
                ball.position = Vector3.Lerp(th.from, target, tau) + Vector3.up * Mathf.Sin(tau * Mathf.PI) * 1.4f;
                ball.Rotate(Vector3.right, 720f * Time.deltaTime);
            }
            else if (tau >= 1f && !th.hit)
            {
                th.hit = true; throws[k] = th;
                ball.gameObject.SetActive(false);
                CeremonyFX.Juice(target, th.cabbage ? Candy.H("8fd45a") : Candy.H("e8343f"), 16);
                Sfx.Play("splat");
                hitAt[th.target] = t; hits[th.target]++;
                var v = V[th.target];
                if (v.cust) v.cust.SetTint(Color.Lerp(v.data.color, th.cabbage ? Candy.H("7cbf4a") : Candy.H("d9553b"), Mathf.Min(0.5f, hits[th.target] * 0.08f)));
                if (k % 3 == 0) S.Comic("SPLAT!", target + Vector3.up * 0.6f, Candy.H("ff5a64"), 0.9f);
                if (k % 5 == 2) Sfx.Play("crowd_ooh", 0.6f);
            }
        }
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            float w = t - hitAt[i] < 0.6f ? Wobble(t - hitAt[i]) : 0f;
            a.pose.stretch = new Vector3(1f + 0.18f * w, 1f - 0.18f * w, 1f + 0.18f * w);
            a.pose.roll = Wob(a, 9f, 3f);
        }
        if (At(3.6f)) { S.King.Anim(KnightAnimator.Cheer, 1.4f); S.Say(S.King, "Ha! Again!"); Sfx.Play("laugh_king", 0.7f); }
        if (At(6.2f)) Sfx.Play("crowd_ooh");

        var mid = V[N / 2];
        S.Pose(S.camA, Hall.Wide(S, 10.5f, 2.2f), Hall.Look(S, 1.3f), 48f);
        S.Pose(S.camB, mid.t.position + S.hallStage.forward * 4.6f + S.hallStage.right * 1.6f + Vector3.up * 1.1f, mid.t.position + Vector3.up * 1.3f, 42f);
    }

    protected override void OnEnd()
    {
        foreach (var b in balls) if (b) b.gameObject.SetActive(false);
        S.HideProps("Stocks" + N);
        S.HideExtra("Peasant A"); S.HideExtra("Peasant B");
        S.RestoreBudget();
        ResetAll();
    }
}

/// <summary>
/// Paid 6. The Executioner: a masked executioner raises a comically huge axe; CUT AWAY to a shadow on the wall, "CHOP!"
/// and crows flying off. Nothing graphic is ever shown. Cut back: bandages on their helmets, dizzy.
/// </summary>
public class ExecutionerAct : CeremonyAct
{
    public override string Id => "executioner";
    public override float Length => 7.5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.6f, "CamB"), (2.9f, "CamC"), (4.7f, "CamA") };

    Vector3[] pos;
    CeremonyActor exe;
    Transform axe, shadowAxe, shadowExe;
    readonly List<Transform> shadowVictims = new List<Transform>();
    readonly List<Transform> bandages = new List<Transform>();
    readonly List<Transform> crows = new List<Transform>();
    Vector3 exeFrom, exeTo;

    protected override void OnBegin()
    {
        pos = Line(S.hallStage, N, 1.5f);
        var g = S.PropGroup("Executioner" + N, out bool fresh);
        if (fresh)
        {
            // the comically huge axe (pivot at the bottom of the handle)
            var ax = Props.Group(g, "Axe");
            Props.Cyl(ax, new Vector3(0, 1.6f, 0), new Vector3(0.13f, 3.2f, 0.13f), Props.WoodDark);
            Props.Box(ax, new Vector3(0, 2.75f, 0.55f), new Vector3(0.12f, 1.25f, 1.05f), Props.IronLight);
            Props.Ball(ax, new Vector3(0, 2.75f, 1.05f), new Vector3(0.12f, 1.45f, 0.5f), Candy.H("dfe6f5"));
            Props.Box(ax, new Vector3(0, 3.25f, 0), new Vector3(0.2f, 0.2f, 0.2f), Props.Iron);
            // shadow puppets on the wall (flat silhouettes)
            var sh = Props.Group(g, "Shadow");
            var sb = Props.Group(sh, "Exe");
            Props.Ball(sb, new Vector3(0, 1.1f, 0), new Vector3(1.3f, 2.1f, 0.03f), Props.Black);
            Props.Ball(sb, new Vector3(0, 2.35f, 0), new Vector3(0.95f, 0.95f, 0.03f), Props.Black);
            Props.Box(sb, new Vector3(0, 2.9f, 0), new Vector3(0.5f, 0.6f, 0.03f), Props.Black, new Vector3(0, 0, 45));
            var sa = Props.Group(sb, "Axe", new Vector3(0.3f, 1.9f, -0.01f));
            Props.Box(sa, new Vector3(0, 1.4f, 0), new Vector3(0.14f, 2.8f, 0.03f), Props.Black);
            Props.Ball(sa, new Vector3(0.6f, 2.5f, 0), new Vector3(1.2f, 1.3f, 0.03f), Props.Black);
            for (int i = 0; i < Mathf.Min(N, 4); i++)
            {
                var v = Props.Group(sh, "Victim" + i);
                Props.Ball(v, new Vector3(0, 0.5f, 0), new Vector3(1.0f, 1.0f, 0.03f), Props.Black);
                Props.Ball(v, new Vector3(0.35f, 1.0f, 0), new Vector3(0.7f, 0.7f, 0.03f), Props.Black);
            }
            for (int c = 0; c < 4; c++) Props.Crow(g, Vector3.zero).name = "Crow" + c;
            for (int i = 0; i < N; i++)
            {
                var b = Props.Group(g, "Bandage" + i);
                Props.Box(b, Vector3.zero, new Vector3(0.95f, 0.12f, 0.2f), Props.White, new Vector3(0, 0, 25));
                Props.Box(b, Vector3.zero, new Vector3(0.95f, 0.12f, 0.2f), Props.White, new Vector3(0, 0, -25));
                Props.Box(b, new Vector3(0.28f, 0.1f, 0.05f), new Vector3(0.22f, 0.22f, 0.12f), Candy.H("ffb3b8"));
            }
        }
        axe = g.Find("Axe");
        shadowExe = g.Find("Shadow/Exe");
        shadowAxe = g.Find("Shadow/Exe/Axe");
        var w = S.shadowWall;
        g.Find("Shadow").SetPositionAndRotation(w.position + w.forward * 0.05f, w.rotation * Quaternion.Euler(0, 180, 0));
        shadowExe.localPosition = new Vector3(-1.6f, 0, 0);
        shadowVictims.Clear();
        for (int i = 0; i < Mathf.Min(N, 4); i++)
        {
            var v = g.Find("Shadow/Victim" + i);
            v.localPosition = new Vector3(0.2f + i * 1.25f, 0, 0);
            shadowVictims.Add(v);
        }
        crows.Clear();
        for (int c = 0; c < 4; c++) { var cr = g.Find("Crow" + c); cr.gameObject.SetActive(false); crows.Add(cr); }
        bandages.Clear();
        for (int i = 0; i < N; i++) { var b = g.Find("Bandage" + i); b.gameObject.SetActive(false); bandages.Add(b); }
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            a.Place(pos[i], S.hallStage.forward);
            a.Anim(KnightAnimator.Tremble);
            a.pose.kneel = 1f; a.pose.lean = 18f;
        }
        S.Budget(1);
        exe = S.Extra("Executioner", Candy.H("2a2533"), "Helmet_KettleHat", "Top_Chainmail", "", 1.3f);
        float hw = HalfWidth(1.5f);
        exeFrom = S.hallStage.position + S.hallStage.right * (hw + 5f) - S.hallStage.forward * 1.5f;
        exeTo = S.hallStage.position + S.hallStage.right * (hw + 1.5f) + S.hallStage.forward * 0.9f;
        exe.Place(exeFrom, exeTo - exeFrom);
        Sfx.Play("doom_drum");
    }

    protected override void OnTick()
    {
        var f = S.hallStage.forward; var r = S.hallStage.right;
        // walk out, axe on the shoulder; then heave it up, wobbling under the weight
        float w = Smooth(K(0f, 1.5f));
        exe.t.position = Vector3.Lerp(exeFrom, exeTo, w);
        if (t < 1.5f) exe.t.rotation = Quaternion.LookRotation(exeTo - exeFrom);
        else exe.t.rotation = Quaternion.Slerp(exe.t.rotation, Quaternion.LookRotation(-r + f * 0.3f), Time.deltaTime * 6f);
        float raise = Smooth(K(1.7f, 2.5f));
        exe.pose.armsUp = raise;
        exe.pose.roll = raise * Mathf.Sin(t * 5f) * 6f;
        exe.pose.stretch = new Vector3(1f + 0.06f * raise * Mathf.Sin(t * 9f), 1f - 0.06f * raise * Mathf.Sin(t * 9f), 1f);
        var carry = exe.t.TransformPoint(new Vector3(0.45f, 1.2f, -0.3f));
        var up = exe.t.TransformPoint(new Vector3(0f, 2.3f, 0.1f));
        axe.position = Vector3.Lerp(carry, up, raise);
        axe.rotation = exe.t.rotation * Quaternion.Euler(Mathf.Lerp(-120f, 8f * Mathf.Sin(t * 5f), raise), 0, Mathf.Lerp(-20f, 0f, raise));
        if (At(1.7f)) { Sfx.Play("heave"); S.Comic("HNNNG!", exe.Head + Vector3.up * 0.8f, Candy.H("e6e2ff"), 0.7f); }
        if (At(2.0f)) Sfx.Loop("drumroll", 0.6f);
        if (At(2.9f)) Sfx.StopLoop("drumroll");

        // the shadow on the wall: the axe swings down... CHOP!
        float swing = t < 3.25f ? 0f : 115f * InQuad(K(3.25f, 3.42f));
        shadowAxe.localRotation = Quaternion.Euler(0, 0, -swing);
        shadowExe.localScale = new Vector3(1f, 1f + 0.04f * Mathf.Sin(t * 5f), 1f);
        if (At(3.42f))
        {
            Sfx.Play("chop"); Sfx.Play("thunk");
            S.Shake(0.85f);
            S.Comic("CHOP!", S.shadowWall.position + Vector3.up * 2.2f + S.shadowWall.forward * 0.8f, Candy.H("ff5a64"), 2.0f);
            CeremonyFX.Stars(S.shadowWall.position + Vector3.up * 1f + S.shadowWall.forward * 0.6f, 14);
            Sfx.Play("crows");
        }
        for (int i = 0; i < shadowVictims.Count; i++)
        {
            float hop = t > 3.45f ? Mathf.Abs(Mathf.Sin((t - 3.45f) * 9f)) * Mathf.Exp(-(t - 3.45f) * 3f) * 0.5f : 0f;
            shadowVictims[i].localPosition = new Vector3(0.2f + i * 1.25f, hop, 0);
        }
        for (int c = 0; c < crows.Count; c++)
        {
            float ct = t - 3.5f - c * 0.08f;
            var cr = crows[c];
            cr.gameObject.SetActive(ct > 0f && t < 4.75f);
            if (ct <= 0f) continue;
            var start = S.shadowWall.position + Vector3.up * 3.6f + S.shadowWall.forward * 0.4f + S.shadowWall.right * (c - 1.5f) * 0.8f;
            var dir = (S.shadowWall.forward * 1.2f + Vector3.up * 0.8f + S.shadowWall.right * (c - 1.5f) * 0.6f).normalized;
            cr.position = start + dir * (ct * 5f);
            cr.rotation = Quaternion.LookRotation(dir);
            float flap = Mathf.Sin(ct * 30f) * 45f;
            cr.Find("WingL").localRotation = Quaternion.Euler(0, 0, flap);
            cr.Find("WingR").localRotation = Quaternion.Euler(0, 0, -flap);
        }

        // back in the hall: the axe stuck in the floor, bandaged and dizzy (but fine!)
        if (At(4.7f))
        {
            axe.position = S.hallStage.position + r * (HalfWidth(1.5f) + 0.6f) + f * 1.6f + Vector3.down * 0.15f;
            axe.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(-160f, 0, 0);
            exe.pose.armsUp = 0f; exe.Anim(KnightAnimator.Wave, 2f);
            Sfx.Loop("dizzy", 0.6f);
            S.Say(exe, "Oops... missed!");
        }
        if (t >= 4.7f)
        {
            axe.position = S.hallStage.position + r * (HalfWidth(1.5f) + 0.6f) + f * 1.6f + Vector3.up * 2.9f;
            axe.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(170f, 0, 0);
            exe.pose.armsUp = 0f;
            for (int i = 0; i < N; i++)
            {
                var a = V[i];
                a.pose.lean = 0f; a.pose.dizzy = true;
                a.pose.roll = Wob(a, 3f, 10f);
                a.Anim(KnightAnimator.Idle);
                var b = bandages[i];
                b.gameObject.SetActive(true);
                b.position = a.t.position + Vector3.up * 1.62f + a.t.forward * 0.05f;
                b.rotation = a.t.rotation * Quaternion.Euler(0, 0, a.pose.roll);
            }
            if (At(5.3f)) S.Comic("ouch...", Hall.Look(S, 2.7f), Candy.H("e6e2ff"), 0.8f);
        }

        S.Pose(S.camA, Hall.Wide(S, 10.5f, 2.8f), Hall.Look(S, 1.2f), 48f);
        S.Pose(S.camB, exe.t.position + f * 3.6f - r * 1.0f + Vector3.up * 0.4f, exe.t.position + Vector3.up * 2.4f, 52f);
        var sw = S.shadowWall;
        S.Pose(S.camC, sw.position + sw.forward * 5.2f + Vector3.up * 1.7f, sw.position + Vector3.up * 1.8f, 44f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("dizzy"); Sfx.StopLoop("drumroll");
        S.HideProps("Executioner" + N);
        S.HideExtra("Executioner");
        S.RestoreBudget();
        ResetAll();
    }
}

/// <summary>Paid 7. The Rack: stretched comically long like rubber, then snap back and spin dizzily.</summary>
public class RackAct : CeremonyAct
{
    public override string Id => "rack";
    public override float Length => 6.5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (2.0f, "CamB"), (4.0f, "CamA") };

    Vector3[] pos;
    readonly List<Transform> rollers = new List<Transform>();
    readonly List<Transform> ropes = new List<Transform>();
    readonly List<Transform> wheels = new List<Transform>();

    protected override void OnBegin()
    {
        pos = Line(S.hallStage, N, 1.6f);
        var g = S.PropGroup("Rack" + N, out bool fresh);
        if (fresh)
        {
            for (int i = 0; i < N; i++)
            {
                var rk = Props.Group(g, "Rack" + i);
                foreach (float x in new[] { -0.75f, 0.75f }) Props.Box(rk, new Vector3(x, 2.0f, -0.25f), new Vector3(0.18f, 4.0f, 0.18f), Props.WoodDark);
                Props.Cyl(rk, new Vector3(0, 3.85f, -0.25f), new Vector3(0.28f, 1.6f, 0.28f), Props.Wood, new Vector3(0, 0, 90), "Roller");
                Props.Box(rk, new Vector3(0, 0.12f, -0.25f), new Vector3(1.7f, 0.24f, 0.4f), Props.WoodDark);
                var rope = Props.Group(rk, "Rope", new Vector3(0, 3.85f, -0.15f));
                foreach (float x in new[] { -0.22f, 0.22f }) Props.Box(rope, new Vector3(x, -0.5f, 0), new Vector3(0.05f, 1f, 0.05f), Props.Rope);
                var wh = Props.Group(rk, "Wheel", new Vector3(0.9f, 3.85f, -0.25f), new Vector3(0, 0, 90));
                Props.Cyl(wh, Vector3.zero, new Vector3(0.9f, 0.08f, 0.9f), Props.Wood);
                Props.Box(wh, Vector3.zero, new Vector3(0.1f, 0.1f, 1.05f), Props.WoodDark);
                Props.Box(wh, Vector3.zero, new Vector3(1.05f, 0.1f, 0.1f), Props.WoodDark);
            }
        }
        rollers.Clear(); ropes.Clear(); wheels.Clear();
        for (int i = 0; i < N; i++)
        {
            var rk = g.Find("Rack" + i);
            rk.SetPositionAndRotation(pos[i], S.hallStage.rotation);
            rollers.Add(rk.Find("Roller")); ropes.Add(rk.Find("Rope")); wheels.Add(rk.Find("Wheel"));
            var a = V[i];
            a.Place(pos[i] + Vector3.up * 0.24f, S.hallStage.forward);
            a.Anim(KnightAnimator.Tremble);
            a.pose.armsUp = 1f;
        }
        Sfx.Play("creak", 0.7f);
    }

    protected override void OnTick()
    {
        float stretch = Smooth(K(0.8f, 3.2f));
        float tension = stretch + 0.05f * Mathf.Sin(t * 22f) * stretch;
        if (t < 3.3f)
        {
            Every(0.45f, 0.8f, 3.2f, k => Sfx.Play("stretch", 0.7f, 0.8f + k * 0.12f));
            if (At(1.4f)) S.Comic("strrrretch!", Hall.Look(S, 3.6f), Candy.H("e6e2ff"), 0.9f);
        }
        if (At(3.3f))
        {
            Sfx.Play("snap"); Sfx.Play("boing");
            S.Shake(0.4f);
            S.Comic("BOING!", Hall.Look(S, 2.6f), Candy.GoldText, 1.4f);
            foreach (var a in V) CeremonyFX.Stars(a.Head, 6);
            S.King.Anim(KnightAnimator.Cheer, 1.2f);
        }
        if (At(4.0f)) Sfx.Loop("dizzy", 0.6f);
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            Vector3 s;
            if (t < 3.3f) s = new Vector3(1f - 0.3f * tension, 1f + 1.0f * tension, 1f - 0.3f * tension);
            else
            {
                float w = Wobble(t - 3.3f, 16f, 2.6f);
                s = new Vector3(1f - 0.3f * w, 1f + 1.0f * w, 1f - 0.3f * w);
            }
            a.pose.stretch = s;
            a.pose.armsUp = t < 3.3f ? 1f : 0f;
            if (t >= 3.3f)
            {
                float sp = t - 3.3f;
                a.pose.spin = 900f * (1f - Mathf.Exp(-sp * 1.2f)) + i * 20f;
                a.pose.dizzy = true;
                a.pose.roll = Mathf.Sin(sp * 5f + a.seed) * 8f * Mathf.Clamp01(sp);
            }
            // rope tension: shorten as the roller winds (top of the hands follows the stretch)
            float handY = 0.24f + 1.95f * s.y * 1.0f;
            ropes[i].localScale = new Vector3(1f, Mathf.Max(0.05f, 3.85f - handY), 1f);
            ropes[i].gameObject.SetActive(t < 3.3f);
            rollers[i].localRotation = Quaternion.Euler(0, 0, 90) * Quaternion.Euler(0, -stretch * 720f, 0);
            wheels[i].localRotation = Quaternion.Euler(0, 0, 90) * Quaternion.Euler(0, stretch * 720f, 0);
        }
        var mid = V[N / 2];
        S.Pose(S.camA, Hall.Wide(S, 11f, 3.2f), Hall.Look(S, 1.8f), 50f);
        S.Pose(S.camB, mid.t.position + S.hallStage.forward * 6.2f + S.hallStage.right * 1.4f + Vector3.up * 1.9f, mid.t.position + Vector3.up * 2.1f, 46f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("dizzy");
        S.HideProps("Rack" + N);
        ResetAll();
    }
}

/// <summary>Paid 8. Iron Maiden: the door slams, it shakes and rattles, they stumble out tattered with stars.</summary>
public class IronMaidenAct : CeremonyAct
{
    public override string Id => "iron_maiden";
    public override float Length => 7f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.6f, "CamB"), (4.3f, "CamA") };

    Vector3[] pos;
    readonly List<Transform> cabinets = new List<Transform>();
    readonly List<Transform> doors = new List<Transform>();
    string[] tops;

    protected override void OnBegin()
    {
        pos = Line(S.hallStage, N, 1.6f);
        var g = S.PropGroup("Maiden" + N, out bool fresh);
        if (fresh)
        {
            for (int i = 0; i < N; i++)
            {
                var c = Props.Group(g, "Maiden" + i);
                var body = Props.Group(c, "Body");
                Props.Box(body, new Vector3(0, 1.4f, -0.5f), new Vector3(1.4f, 2.8f, 0.12f), Props.Iron);
                foreach (float x in new[] { -0.7f, 0.7f }) Props.Box(body, new Vector3(x, 1.4f, 0f), new Vector3(0.12f, 2.8f, 1.0f), Props.Iron);
                Props.Ball(body, new Vector3(0, 2.8f, 0), new Vector3(1.5f, 0.6f, 1.1f), Props.Iron);
                Props.Box(body, new Vector3(0, 0.05f, 0), new Vector3(1.5f, 0.1f, 1.1f), Props.Iron);
                var door = Props.Group(c, "Door", new Vector3(-0.7f, 0, 0.5f));
                Props.Box(door, new Vector3(0.7f, 1.4f, 0), new Vector3(1.4f, 2.8f, 0.12f), Props.IronLight);
                Props.Ball(door, new Vector3(0.7f, 2.2f, 0.08f), new Vector3(0.8f, 0.9f, 0.1f), Props.Gold);
                foreach (float x in new[] { 0.55f, 0.85f }) Props.Ball(door, new Vector3(x, 2.28f, 0.13f), new Vector3(0.12f, 0.08f, 0.05f), Props.Black);
                Props.Box(door, new Vector3(0.7f, 2.0f, 0.13f), new Vector3(0.24f, 0.05f, 0.04f), Props.Black);
                foreach (float y in new[] { 0.6f, 1.4f }) Props.Box(door, new Vector3(0.7f, y, 0.08f), new Vector3(1.3f, 0.1f, 0.05f), Props.Iron);
            }
        }
        cabinets.Clear(); doors.Clear();
        tops = new string[N];
        for (int i = 0; i < N; i++)
        {
            var c = g.Find("Maiden" + i);
            c.SetPositionAndRotation(pos[i], S.hallStage.rotation);
            cabinets.Add(c); doors.Add(c.Find("Door"));
            var a = V[i];
            a.Place(pos[i] + S.hallStage.forward * 1.3f, S.hallStage.forward);
            a.Anim(KnightAnimator.Tremble);
            tops[i] = a.cust ? a.cust.top : "";
        }
    }

    protected override void OnTick()
    {
        var f = S.hallStage.forward;
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            // nudged backwards into the cabinet
            float inK = Smooth(K(0.3f, 1.0f));
            if (t < 4.1f) a.t.position = pos[i] + f * Mathf.Lerp(1.3f, 0.05f, inK);
            float door = t < 1.15f ? 110f : t < 4.0f ? 110f * (1f - InQuad(K(1.15f, 1.25f))) : 110f * OutBack(K(4.0f, 4.35f), 1.2f);
            doors[i].localRotation = Quaternion.Euler(0, -door, 0);
            a.pose.hidden = t > 1.25f && t < 4.05f;
            // shaking and rattling
            float shake = t > 1.3f && t < 3.9f ? 1f : 0f;
            float j = shake * (Mathf.PerlinNoise(t * 18f, i * 3.1f) - 0.5f);
            cabinets[i].SetPositionAndRotation(pos[i] + Vector3.up * shake * Mathf.Abs(Mathf.Sin(t * 23f + i)) * 0.12f,
                S.hallStage.rotation * Quaternion.Euler(j * 10f, 0, j * 14f));
            if (t > 4.05f)
            {
                // stumble out, tattered, stars round the head
                float o = Smooth(K(4.05f, 4.8f));
                a.t.position = pos[i] + f * Mathf.Lerp(0.05f, 1.6f, o) + a.t.right * Mathf.Sin((t + a.seed) * 4f) * 0.15f;
                a.pose.dizzy = true;
                a.pose.roll = Wob(a, 4f, 12f);
                a.pose.lean = Wob(a, 3f, 8f);
                a.Anim(KnightAnimator.Idle);
            }
        }
        if (At(1.25f)) { Sfx.Play("slam"); S.Shake(0.6f); S.Comic("SLAM!", Hall.Look(S, 3.2f), Candy.H("ff5a64"), 1.3f); }
        if (At(1.35f)) Sfx.Loop("rattle", 0.8f);
        Every(0.55f, 1.5f, 3.8f, k =>
        {
            int i = k % N;
            S.Comic(k % 2 == 0 ? "RATTLE!" : (k % 3 == 0 ? "ow!" : "ouch!"), cabinets[i].position + Vector3.up * 3.2f, k % 2 == 0 ? Candy.GoldText : Candy.H("e6e2ff"), 0.7f);
            CeremonyFX.Stars(cabinets[i].position + Vector3.up * 3f, 4);
            Sfx.Play("clang", 0.5f, 0.9f + 0.1f * (k % 3));
        });
        if (At(3.9f)) Sfx.StopLoop("rattle");
        if (At(4.0f)) Sfx.Play("creak");
        if (At(4.1f))
        {
            foreach (var a in V)
            {
                if (a.cust) { a.cust.Set(CosmeticSlot.Top, ""); a.cust.SetTint(Color.Lerp(a.data.color, Candy.H("6b5a4a"), 0.4f)); }
                CeremonyFX.Feathers(a.Chest, 4);
            }
            Sfx.Loop("dizzy", 0.6f);
            S.Comic("tattered...", Hall.Look(S, 2.8f), Candy.H("e6e2ff"), 0.8f);
            S.King.Anim(KnightAnimator.Cheer, 1.3f);
        }
        var mid = cabinets[N / 2];
        S.Pose(S.camA, Hall.Wide(S, 11f, 3f), Hall.Look(S, 1.5f), 48f);
        S.Pose(S.camB, mid.position + f * 6.4f + S.hallStage.right * 1.8f + Vector3.up * 1.7f, mid.position + Vector3.up * 1.5f, 46f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("rattle"); Sfx.StopLoop("dizzy");
        for (int i = 0; i < N; i++) if (V[i].cust && tops != null) V[i].cust.Set(CosmeticSlot.Top, tops[i]);
        S.HideProps("Maiden" + N);
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}

/// <summary>Paid 11. Feather Torture: strapped to chairs while jesters tickle them with giant feathers until they cry laughing.</summary>
public class FeatherAct : CeremonyAct
{
    public override string Id => "feathers";
    public override float Length => 7f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (2.0f, "CamB"), (4.6f, "CamA") };

    Vector3[] pos;
    CeremonyActor ja, jb;
    Transform fa, fb;

    protected override void OnBegin()
    {
        pos = Line(S.hallStage, N, 1.6f);
        var g = S.PropGroup("Feathers" + N, out bool fresh);
        if (fresh)
        {
            for (int i = 0; i < N; i++)
            {
                var c = Props.Group(g, "Chair" + i);
                Props.Box(c, new Vector3(0, 0.5f, 0), new Vector3(1.0f, 0.12f, 0.9f), Props.Wood);
                Props.Box(c, new Vector3(0, 1.25f, -0.42f), new Vector3(1.0f, 1.5f, 0.12f), Props.Wood);
                foreach (var (x, z) in new[] { (-0.42f, -0.36f), (0.42f, -0.36f), (-0.42f, 0.36f), (0.42f, 0.36f) })
                    Props.Box(c, new Vector3(x, 0.25f, z), new Vector3(0.12f, 0.5f, 0.12f), Props.WoodDark);
                Props.Box(c, new Vector3(0, 1.05f, -0.1f), new Vector3(1.06f, 0.12f, 0.75f), Props.Rope);
            }
            foreach (var n in new[] { "FeatherA", "FeatherB" })
            {
                var fe = Props.Group(g, n);
                Props.Cyl(fe, new Vector3(0, 0.6f, 0), new Vector3(0.05f, 1.2f, 0.05f), Props.White);
                Props.Ball(fe, new Vector3(0, 1.4f, 0), new Vector3(0.12f, 1.6f, 0.5f), n == "FeatherA" ? Candy.H("ff6fae") : Candy.H("7ab3ff"));
            }
        }
        for (int i = 0; i < N; i++)
        {
            var c = g.Find("Chair" + i);
            c.SetPositionAndRotation(pos[i], S.hallStage.rotation);
            var a = V[i];
            a.Place(pos[i] + Vector3.up * 0.56f - S.hallStage.forward * 0.15f, S.hallStage.forward);
            a.Anim(KnightAnimator.SitOnThrone);
        }
        fa = g.Find("FeatherA"); fb = g.Find("FeatherB");
        S.Budget(2);
        ja = S.Extra("Jester A", Candy.H("ff4fd8"), "Helmet_TriplePlume", "Top_CrestTabard", "");
        jb = S.Extra("Jester B", Candy.H("21b5b0"), "Helmet_TriplePlume", "", "");
        Sfx.Play("jester_bells");
    }

    protected override void OnTick()
    {
        var f = S.hallStage.forward; var r = S.hallStage.right;
        // the jesters dance along the row, swishing their feathers
        float span = HalfWidth(1.6f);
        float pa = Mathf.PingPong(t * 0.7f, 1f), pb = Mathf.PingPong(t * 0.7f + 0.5f, 1f);
        Vector3 Spot(float k, float side) => S.hallStage.position + r * Mathf.Lerp(-span, span, k) + f * 1.05f + r * side * 0.4f;
        var spA = Spot(pa, -1f); var spB = Spot(pb, 1f);
        ja.t.position = spA + Vector3.up * Mathf.Abs(Mathf.Sin(t * 8f)) * 0.15f;
        jb.t.position = spB + Vector3.up * Mathf.Abs(Mathf.Sin(t * 8f + 1f)) * 0.15f;
        ja.t.rotation = Quaternion.LookRotation(-f); jb.t.rotation = Quaternion.LookRotation(-f);
        ja.Anim(KnightAnimator.Wave); jb.Anim(KnightAnimator.Wave);
        float sw = Mathf.Sin(t * 16f) * 35f;
        fa.SetPositionAndRotation(ja.t.position + Vector3.up * 1.0f + r * 0.45f, Quaternion.LookRotation(-f) * Quaternion.Euler(-60f + sw, 0, 20f));
        fb.SetPositionAndRotation(jb.t.position + Vector3.up * 1.0f - r * 0.45f, Quaternion.LookRotation(-f) * Quaternion.Euler(-60f - sw, 0, -20f));
        Every(0.3f, 0.6f, 6.6f, k => { if (k % 2 == 0) CeremonyFX.Feathers((k % 4 == 0 ? fa : fb).position + Vector3.up * 1.2f, 1); });

        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            float near = Mathf.Max(Near(a, ja), Near(a, jb));
            float laugh = Mathf.Clamp01(K(0.8f, 2.5f) * 0.6f + near);
            a.pose.lift = Mathf.Abs(Mathf.Sin((t + a.seed) * 20f)) * 0.09f * laugh;
            a.pose.stretch = new Vector3(1f + 0.06f * Mathf.Sin(t * 20f + a.seed) * laugh, 1f - 0.06f * Mathf.Sin(t * 20f + a.seed) * laugh, 1f);
            a.pose.roll = Mathf.Sin((t + a.seed) * 7f) * 10f * laugh;
            a.pose.lean = -8f * laugh;
            if (t > 2.4f && Random.value < 0.25f * laugh)
            {
                CeremonyFX.Tears(a.Head + Vector3.down * 0.35f + a.t.forward * 0.3f + a.t.right * 0.22f, a.t.right);
                CeremonyFX.Tears(a.Head + Vector3.down * 0.35f + a.t.forward * 0.3f - a.t.right * 0.22f, -a.t.right);
            }
        }
        Every(0.42f, 0.9f, 6.6f, k =>
        {
            var a = V[k % N];
            Sfx.Play("giggle", 0.7f, 0.9f + 0.08f * (k % 5));
            if (k % 2 == 0) S.Comic(k % 4 == 0 ? "HA HA HA!" : "HEE HEE!", a.Head + Vector3.up * 0.5f, Candy.GoldText, 0.75f);
        });
        if (At(4.0f)) { S.Say(V[0], "Stop! I can't- HAHA!"); S.King.Anim(KnightAnimator.Cheer, 1.2f); }

        var mid = V[N / 2];
        S.Pose(S.camA, Hall.Wide(S, 10f, 2.8f), Hall.Look(S, 1.1f), 48f);
        S.Pose(S.camB, mid.t.position + f * 4.8f - r * 0.9f + Vector3.up * 1.7f, mid.t.position + Vector3.up * 1.2f, 44f);
    }

    static float Near(CeremonyActor a, CeremonyActor j) => Mathf.Clamp01(1.4f - Vector3.Distance(Flat(a.t.position), Flat(j.t.position)));
    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    protected override void OnEnd()
    {
        S.HideProps("Feathers" + N);
        S.HideExtra("Jester A"); S.HideExtra("Jester B");
        S.RestoreBudget();
        ResetAll();
    }
}
