using System.Collections.Generic;
using UnityEngine;

// Judgments staged on the outdoor sets of the Throne Room scene (castle wall + moat + courtyard, the river and
// waterfall, the bear pit, the galleon). All slapstick: no blood, no gore.

static class Moat
{
    public const float WaterY = 0.4f;

    /// <summary>The shared crocodiles (Crocodile Moat and Gallows Trapdoor).</summary>
    public static List<Transform> Crocs(CeremonyDirector s)
    {
        var g = s.PropGroup("Crocs", out bool fresh);
        if (fresh) for (int i = 0; i < 4; i++) Props.Croc(g, Vector3.zero).name = "Croc" + i;
        var l = new List<Transform>();
        foreach (Transform c in g) l.Add(c);
        return l;
    }

    /// <summary>Lazy circling in the moat (time, index) → position on the water.</summary>
    public static Vector3 Circle(CeremonyDirector s, float t, int i, float r = 3.2f)
    {
        float a = t * 0.5f + i * Mathf.PI / 2f;
        return s.moat.position + new Vector3(Mathf.Cos(a) * r * 1.8f, 0f, Mathf.Sin(a) * r * 0.6f) + Vector3.up * -0.05f;
    }

    public static void Swim(Transform croc, Vector3 p, Vector3 prev, float jaw)
    {
        var d = p - prev; d.y = 0;
        croc.position = p + Vector3.up * Mathf.Sin(Time.time * 3f + croc.GetSiblingIndex()) * 0.04f;
        if (d.sqrMagnitude > 1e-6f) croc.rotation = Quaternion.Slerp(croc.rotation, Quaternion.LookRotation(d), 0.25f);
        croc.Find("Jaw").localRotation = Quaternion.Euler(jaw, 0, 0);
    }
}

/// <summary>Free 3. Catapult Launch: launched over the castle wall, ending as a twinkle star in the sky with a "ding".</summary>
public class CatapultAct : CeremonyAct
{
    public override string Id => "catapult";
    public override float Length => 7.5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.75f, "CamB"), (3.7f, "CamC") };

    Vector3[] pos;
    readonly List<Transform> arms = new List<Transform>();
    readonly List<Transform> stars = new List<Transform>();
    Vector3[] launch, sky, at37;
    const float Release = 1.62f;
    static readonly Vector3 G = new Vector3(0, -6f, 0);

    protected override void OnBegin()
    {
        var c = S.courtyard;
        pos = Line(c, N, 2.5f);
        var g = S.PropGroup("Catapults" + N, out bool fresh);
        if (fresh)
        {
            for (int i = 0; i < N; i++)
            {
                var k = Props.Group(g, "Catapult" + i);
                Props.Box(k, new Vector3(0, 0.45f, 0), new Vector3(1.5f, 0.3f, 2.4f), Props.Wood);
                foreach (float x in new[] { -0.8f, 0.8f })
                    foreach (float z in new[] { -0.8f, 0.8f })
                        Props.Cyl(k, new Vector3(x, 0.4f, z), new Vector3(0.8f, 0.14f, 0.8f), Props.WoodDark, new Vector3(0, 0, 90));
                foreach (float x in new[] { -0.6f, 0.6f }) Props.Box(k, new Vector3(x, 1.1f, 0.3f), new Vector3(0.18f, 1.4f, 0.18f), Props.WoodDark);
                Props.Box(k, new Vector3(0, 1.85f, 0.3f), new Vector3(1.4f, 0.18f, 0.18f), Props.WoodDark);
                var arm = Props.Group(k, "Arm", new Vector3(0, 1.0f, 0.1f));
                Props.Box(arm, new Vector3(0, 0, -0.9f), new Vector3(0.22f, 0.22f, 2.2f), Props.Wood);
                Props.Cyl(arm, new Vector3(0, 0.05f, -1.95f), new Vector3(0.9f, 0.35f, 0.9f), Props.WoodDark, null, "Bucket");
                Props.Box(k, new Vector3(0, 0.75f, 0.95f), new Vector3(0.6f, 0.5f, 0.5f), Props.Iron);
            }
            for (int i = 0; i < N; i++)
            {
                var st = Props.Group(g, "Star" + i);
                Props.Part(st, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.9f, Candy.H("fff3b0"), null, "Core", true);
                Props.Part(st, PrimitiveType.Cube, Vector3.zero, new Vector3(0.18f, 2.4f, 0.18f), Candy.H("ffe88e"), new Vector3(0, 0, 0), "RayV", true);
                Props.Part(st, PrimitiveType.Cube, Vector3.zero, new Vector3(2.4f, 0.18f, 0.18f), Candy.H("ffe88e"), null, "RayH", true);
            }
        }
        arms.Clear(); stars.Clear();
        launch = new Vector3[N]; sky = new Vector3[N]; at37 = new Vector3[N];
        for (int i = 0; i < N; i++)
        {
            var k = g.Find("Catapult" + i);
            k.SetPositionAndRotation(pos[i], c.rotation);
            arms.Add(k.Find("Arm"));
            var st = g.Find("Star" + i);
            st.gameObject.SetActive(false);
            stars.Add(st);
            sky[i] = S.wallStage.position + new Vector3((i - (N - 1) / 2f) * 3.4f, 17f + Mathf.Sin(i * 2.3f) * 2.5f, -46f);
            V[i].Anim(KnightAnimator.SitOnThrone);
        }
        Sfx.Play("creak", 0.8f);
    }

    float ArmAngle(float tt) => tt < Release - 0.05f ? -35f + Mathf.Sin(tt * 40f) * 1.5f * K(0.6f, 1.5f) : Mathf.Lerp(-35f, 95f, OutBack(K(Release - 0.05f, Release + 0.2f), 1.1f));

    protected override void OnTick()
    {
        var c = S.courtyard;
        if (At(0.9f)) S.Comic("3... 2... 1...", c.position + Vector3.up * 3.5f, Candy.H("e6e2ff"), 0.9f);
        if (At(Release - 0.05f)) { Sfx.Play("catapult"); Sfx.Play("boing"); S.Shake(0.4f); for (int i = 0; i < N; i++) CeremonyFX.Dust(pos[i], 3, 1f, 1.5f); }
        if (At(Release + 0.15f)) Sfx.Play("scream", 0.9f, 1.1f);
        for (int i = 0; i < N; i++)
        {
            var arm = arms[i];
            arm.localRotation = Quaternion.Euler(ArmAngle(t), 0, 0);
            var bucket = arm.TransformPoint(new Vector3(0, 0.25f, -1.95f));
            var a = V[i];
            if (t < Release)
            {
                a.t.SetPositionAndRotation(bucket, Quaternion.LookRotation(c.forward));
                a.pose.roll = Wob(a, 40f, 3f);
                launch[i] = bucket;
            }
            else if (t < 3.7f)
            {
                float tau = t - Release;
                var v = c.forward * 7.8f + Vector3.up * 13.5f + c.right * (i - (N - 1) / 2f) * 0.6f;
                a.t.position = launch[i] + v * tau + 0.5f * G * tau * tau;
                a.t.rotation = Quaternion.LookRotation(c.forward) * Quaternion.Euler(tau * 540f, 0, 0);
                a.pose.armsUp = 1f;
                a.pose.stretch = new Vector3(0.9f, 1.15f, 0.9f);
                at37[i] = a.t.position;
            }
            else
            {
                // far away into the sky, shrinking... and *ding*: a twinkle star
                float k = Smooth(K(3.7f, 4.9f + i * 0.2f));
                a.t.position = Vector3.Lerp(at37[i], sky[i], k);
                a.t.localScale = Vector3.one * Mathf.Lerp(1f, 0.08f, k);
                a.t.Rotate(Vector3.right, 600f * Time.deltaTime, Space.Self);
                float st = 5.0f + i * 0.22f;
                a.pose.hidden = t > st;
                bool show = t > st;
                stars[i].gameObject.SetActive(show);
                if (show)
                {
                    float p = t - st;
                    stars[i].position = sky[i];
                    stars[i].rotation = Quaternion.LookRotation(S.camC.transform.position - sky[i]) * Quaternion.Euler(0, 0, p * 40f);
                    stars[i].localScale = Vector3.one * (4.5f * OutBack(Mathf.Clamp01(p / 0.3f), 3f) * (0.9f + 0.15f * Mathf.Sin(p * 12f)));
                }
                if (At(st)) { Sfx.Play("ding", 0.9f, 1f + i * 0.08f); CeremonyFX.Sparkle(sky[i], 10, 2f); }
            }
        }
        if (At(5.2f)) S.Comic("DING!", S.wallStage.position + new Vector3(0, 13f, -30f), Candy.GoldText, 2.4f);

        var avg = Vector3.zero; foreach (var a in V) avg += a.t.position; avg /= N;
        S.Pose(S.camA, c.position - c.forward * 9f + c.right * 6f + Vector3.up * 3.5f, c.position + Vector3.up * 1.4f, 50f);
        S.Pose(S.camB, c.position + c.right * 17f + Vector3.up * 5f + c.forward * 2f, Vector3.Lerp(c.position + Vector3.up * 3f, avg, 0.85f), 55f);
        S.Pose(S.camC, S.wallStage.position + new Vector3(0, 2f, 4f), S.wallStage.position + new Vector3(0, 13f, -40f), 50f);
    }

    protected override void OnEnd()
    {
        S.HideProps("Catapults" + N);
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}

/// <summary>Paid 4. Crocodile Moat: thrown off the castle wall into the moat; crocodiles snap; only their helmets bob back up.</summary>
public class CrocMoatAct : CeremonyAct
{
    public override string Id => "croc_moat";
    public override float Length => 7f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.6f, "CamB"), (3.0f, "CamC"), (5.0f, "CamA") };

    Vector3[] pos, splash;
    bool[] splashed;
    List<Transform> crocs;
    Vector3[] crocPrev;

    protected override void OnBegin()
    {
        pos = Line(S.wallStage, N, 1.5f);
        splash = new Vector3[N]; splashed = new bool[N];
        for (int i = 0; i < N; i++)
        {
            V[i].Place(pos[i], S.wallStage.forward);
            V[i].Anim(KnightAnimator.Tremble);
            splash[i] = new Vector3(pos[i].x, Moat.WaterY, pos[i].z) + S.wallStage.forward * 2.6f;
        }
        crocs = Moat.Crocs(S);
        crocPrev = new Vector3[crocs.Count];
        for (int c = 0; c < crocs.Count; c++) { crocPrev[c] = Moat.Circle(S, -0.1f, c); crocs[c].position = crocPrev[c]; }
        Sfx.Loop("wind", 0.4f);
    }

    protected override void OnTick()
    {
        var f = S.wallStage.forward;
        if (At(0.9f)) S.Comic("Whoa-oa-oa!", S.wallStage.position + Vector3.up * 2.6f, Candy.H("e6e2ff"), 1f);
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            float t0 = 1.5f + i * 0.12f;
            if (t < t0)
            {
                a.pose.armsUp = 0.5f + 0.5f * Mathf.Sin((t + a.seed) * 14f) * K(0.5f, 1f);
                a.pose.lean = Mathf.Sin((t + a.seed) * 6f) * 14f * K(0.5f, 1f);
            }
            else
            {
                float tau = t - t0;
                var p = pos[i] + f * 2.6f * Mathf.Min(tau, 1.2f) / 1.2f;
                p.y = pos[i].y + 2.0f * tau - 0.5f * 13f * tau * tau;
                if (p.y <= Moat.WaterY)
                {
                    if (!splashed[i])
                    {
                        splashed[i] = true;
                        CeremonyFX.Splash(splash[i], 40); Sfx.Play("splash"); S.Shake(0.2f);
                    }
                    // under water (hidden); from 5 s only the helmet bobs on the surface
                    a.pose.hidden = t < 5.0f;
                    p = splash[i];
                    p.y = Moat.WaterY - 1.78f + (t > 5.0f ? Mathf.Sin((t + a.seed) * 3f) * 0.07f + 0.02f * OutBack(K(5.0f, 5.4f)) : -2f);
                    a.t.rotation = Quaternion.LookRotation(-f) * Quaternion.Euler(Mathf.Sin(t * 2f + a.seed) * 8f, 0, Mathf.Sin(t * 1.7f + a.seed) * 10f);
                    a.pose.armsUp = 0f; a.pose.lean = 0f;
                    a.Anim(KnightAnimator.Idle);
                }
                else
                {
                    a.pose.armsUp = 1f;
                    a.t.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(tau * 300f, 0, 0);
                }
                a.t.position = p;
            }
        }
        if (At(1.55f)) Sfx.Play("scream");
        // crocodiles: lazy circles, rush the splashes and SNAP, then drift off
        for (int c = 0; c < crocs.Count; c++)
        {
            Vector3 target;
            float jaw = 0f;
            int vi = Mathf.Min(N - 1, c * N / crocs.Count);
            if (t < 2.9f) target = Moat.Circle(S, t, c);
            else if (t < 4.7f)
            {
                target = Vector3.Lerp(Moat.Circle(S, 2.9f, c), splash[vi] - f * 0.4f + S.wallStage.right * 0.6f * (c % 2 == 0 ? 1 : -1), Smooth(K(2.9f, 3.4f)));
                jaw = t > 3.3f ? Mathf.Abs(Mathf.Sin(t * 14f + c)) * -35f : 0f;
            }
            else target = Moat.Circle(S, t - 4.7f + 2.9f, c, 5f);
            Moat.Swim(crocs[c], target, crocPrev[c], jaw);
            crocPrev[c] = target;
        }
        Every(0.3f, 3.3f, 4.6f, k =>
        {
            var cp = crocs[k % crocs.Count].position;
            Sfx.Play("snap", 0.8f, 0.9f + 0.1f * (k % 3));
            CeremonyFX.Splash(cp + Vector3.up * 0.2f, 12);
            CeremonyFX.Bubbles(cp, 4);
            if (k % 2 == 0) S.Comic("SNAP!", cp + Vector3.up * 1.4f, Candy.H("8fd45a"), 1.0f);
            S.Shake(0.15f);
        });
        if (At(5.0f)) Sfx.Play("bloop");
        if (At(5.9f)) { var cp = crocs[0].position; Sfx.Play("burp"); S.Comic("BURP!", cp + Vector3.up * 1.4f, Candy.H("8fd45a"), 1f); CeremonyFX.Bubbles(cp, 6); }
        if (t > 5.0f && Random.value < 0.05f) CeremonyFX.Bubbles(splash[Random.Range(0, N)], 2);

        var w = S.wallStage.position;
        S.Pose(S.camA, t < 5f ? w + new Vector3(0, -4.5f, -16f) : w + new Vector3(2f, -5.6f, -12.5f),
            t < 5f ? w + new Vector3(0, -1.2f, 0) : S.moat.position + new Vector3(0, 0, 1.5f), t < 5f ? 50f : 44f);
        S.Pose(S.camB, w + new Vector3(4.5f, 3.6f, 3.6f), S.moat.position + new Vector3(0, 0, 2.5f), 55f);
        S.Pose(S.camC, S.moat.position + new Vector3(7f, 2.6f, -6f), S.moat.position + new Vector3(0, 0.3f, 2.5f), 46f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("wind");
        S.HideProps("Crocs");
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}

/// <summary>Paid 5. Gallows Trapdoor (no hanging): the platform floor drops and they fall straight into the crocodile moat.</summary>
public class GallowsAct : CeremonyAct
{
    public override string Id => "gallows";
    public override float Length => 6.5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.45f, "CamB"), (2.75f, "CamC"), (4.4f, "CamA") };

    Vector3[] pos;
    readonly List<Transform> leaves = new List<Transform>();
    Transform lever;
    List<Transform> crocs;
    Vector3[] crocPrev;
    bool[] splashed;
    const float DropAt = 1.25f, FallAt = 1.5f;

    protected override void OnBegin()
    {
        var w = S.wallStage;
        float ground = w.position.y - 0.35f;   // the platform sits level with the wall walk
        pos = Line(w, N, 1.5f);
        for (int i = 0; i < N; i++) { pos[i] += w.forward * 2.3f; pos[i].y = ground + 0.12f; }
        var g = S.PropGroup("Gallows" + N, out bool fresh);
        float hw = HalfWidth(1.5f) + 1.1f;
        if (fresh)
        {
            var pl = Props.Group(g, "Platform");
            // deck boards with a gap row for the trapdoors
            Props.Box(pl, new Vector3(0, -0.06f, 0.6f), new Vector3(hw * 2f, 0.12f, 1.2f), Props.Wood);
            Props.Box(pl, new Vector3(0, -0.06f, 3.3f), new Vector3(hw * 2f, 0.12f, 0.8f), Props.Wood);
            foreach (float x in new[] { -hw, hw })
            {
                Props.Box(pl, new Vector3(x, -0.06f, 2.0f), new Vector3(0.4f, 0.12f, 4f), Props.WoodDark);
                Props.Box(pl, new Vector3(x, 1.6f, 2.0f), new Vector3(0.25f, 3.3f, 0.25f), Props.WoodDark);
                Props.Box(pl, new Vector3(x, -0.6f, 3.4f), new Vector3(0.2f, 1.2f, 0.2f), Props.WoodDark, new Vector3(35, 0, 0));
            }
            Props.Box(pl, new Vector3(0, 3.25f, 2.0f), new Vector3(hw * 2f + 0.4f, 0.25f, 0.25f), Props.WoodDark);
            Props.Box(pl, new Vector3(0, 3.5f, 2.0f), new Vector3(2.2f, 0.5f, 0.12f), Props.Red, null, "Sign");
            for (int i = 0; i < N; i++) Props.Trapdoor(pl, Vector3.zero, 1.35f).name = "Trapdoor" + i;
            var lv = Props.Group(pl, "Lever", new Vector3(hw - 0.6f, 0, 0.5f));
            Props.Box(lv, new Vector3(0, 0.1f, 0), new Vector3(0.4f, 0.2f, 0.3f), Props.Iron);
            Props.Box(lv, new Vector3(0, 0.55f, 0), new Vector3(0.08f, 0.9f, 0.08f), Props.Iron);
            Props.Ball(lv, new Vector3(0, 1.0f, 0), Vector3.one * 0.18f, Props.Red);
        }
        var plat = g.Find("Platform");
        plat.SetPositionAndRotation(new Vector3(w.position.x, ground, w.position.z), w.rotation);
        leaves.Clear();
        for (int i = 0; i < N; i++)
        {
            var td = plat.Find("Trapdoor" + i);
            td.SetPositionAndRotation(pos[i] - Vector3.up * 0.12f, w.rotation * Quaternion.Euler(0, 180, 0));
            leaves.Add(td.Find("Leaf"));
            V[i].Place(pos[i], -w.forward);
            V[i].Anim(KnightAnimator.Tremble);
        }
        lever = plat.Find("Lever");
        crocs = Moat.Crocs(S);
        crocPrev = new Vector3[crocs.Count];
        for (int c = 0; c < crocs.Count; c++) { crocPrev[c] = Moat.Circle(S, 0f, c); crocs[c].position = crocPrev[c]; }
        splashed = new bool[N];
    }

    protected override void OnTick()
    {
        var w = S.wallStage;
        lever.localRotation = Quaternion.Euler(t < 1.05f ? -30f : Mathf.Lerp(-30f, 40f, OutQuad(K(1.05f, 1.2f))), 0, 0);
        if (At(1.05f)) Sfx.Play("lever");
        float open = t < DropAt ? 0f : 100f * OutBack(K(DropAt, DropAt + 0.2f), 2f);
        foreach (var l in leaves) l.localRotation = Quaternion.Euler(open, 0, 0);
        if (At(DropAt)) { Sfx.Play("trapdoor"); S.Shake(0.3f); S.Comic("!", w.position + w.forward * 2.3f + Vector3.up * 2.8f, Candy.GoldText, 1.6f); }
        if (At(FallAt)) Sfx.Play("scream");
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            if (t > DropAt && t < FallAt) { a.pose.lean = 25f; a.pose.armsUp = 0.8f; }
            float tau = t - FallAt;
            if (tau > 0f)
            {
                var p = pos[i];
                p.y = pos[i].y - 0.5f * 12f * tau * tau;
                a.pose.stretch = new Vector3(0.85f, 1.2f, 0.85f);
                a.pose.armsUp = 1f;
                if (p.y < Moat.WaterY)
                {
                    if (!splashed[i]) { splashed[i] = true; CeremonyFX.Splash(new Vector3(p.x, Moat.WaterY, p.z), 45); Sfx.Play("splash"); S.Shake(0.25f); }
                    // later they pop up, gasping, and paddle away from the crocodiles
                    float up = t > 4.4f ? OutBack(K(4.4f, 4.8f)) : 0f;
                    p.y = Moat.WaterY - 3f + up * 1.75f + (t > 4.8f ? Mathf.Sin((t + a.seed) * 5f) * 0.06f : 0f);
                    p += w.right * (t > 4.8f ? (t - 4.8f) * 1.6f * (i % 2 == 0 ? 1 : -1) : 0f);
                    a.pose.hidden = up <= 0f;
                    a.pose.stretch = Vector3.one; a.pose.lean = 0f;
                    a.pose.armsUp = t > 4.8f ? 0.5f + 0.5f * Mathf.Sin((t + a.seed) * 16f) : 0f;
                }
                a.t.position = p;
            }
        }
        if (At(4.5f)) { S.Comic("GASP!", S.moat.position + Vector3.up * 2f + w.forward * -2f, Candy.H("bfe6ff"), 1.2f); Sfx.Play("gasp"); }
        if (At(5.2f)) { S.Comic("GLUB!", S.moat.position + Vector3.up * 1.6f, Candy.H("bfe6ff"), 1f); Sfx.Play("bloop"); }
        for (int c = 0; c < crocs.Count; c++)
        {
            var target = t < 3f ? Moat.Circle(S, t, c) : Vector3.Lerp(Moat.Circle(S, 3f, c), new Vector3(pos[c * N / crocs.Count].x, Moat.WaterY - 0.05f, pos[0].z) - w.forward * 2.2f, Smooth(K(3f, 4.4f)));
            if (t > 4.8f) target += w.right * (t - 4.8f) * 1.3f * (c % 2 == 0 ? 1 : -1);
            Moat.Swim(crocs[c], target, crocPrev[c], t > 4.6f ? Mathf.Abs(Mathf.Sin(t * 10f + c)) * -30f : 0f);
            crocPrev[c] = target;
        }
        var mid = pos[N / 2];
        S.Pose(S.camA, t < 4.4f ? mid + w.right * (HalfWidth(1.5f) + 7f) + w.forward * 4.5f + Vector3.up * -1.5f : S.moat.position + new Vector3(0, 4.5f, -10f),
            t < 4.4f ? mid + Vector3.up * -1f : S.moat.position + new Vector3(0, 0.3f, 2f), t < 4.4f ? 50f : 48f);
        S.Pose(S.camB, mid + w.forward * 8.5f + w.right * 3f + Vector3.down * 2.2f, mid + Vector3.down * 0.6f, 50f);
        S.Pose(S.camC, new Vector3(mid.x + 5f, Moat.WaterY + 1.8f, mid.z) + w.forward * 7f, new Vector3(mid.x, Moat.WaterY + 0.5f, mid.z), 46f);
    }

    protected override void OnEnd()
    {
        foreach (var l in leaves) if (l) l.localRotation = Quaternion.identity;
        S.HideProps("Gallows" + N); S.HideProps("Crocs");
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}

/// <summary>Paid 9. The Bear Pit: dropped into a pit with a grumpy cartoon bear, then a big dust-cloud fight with limbs and stars poking out.</summary>
public class BearPitAct : CeremonyAct
{
    public override string Id => "bear_pit";
    public override float Length => 8f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.6f, "CamB"), (3.1f, "CamA"), (6.2f, "CamB") };

    Transform bear, cloud;
    readonly List<Transform> limbs = new List<Transform>();
    Vector3[] rim, floor;
    bool[] landed;

    protected override void OnBegin()
    {
        var p = S.pitStage.position;
        var g = S.PropGroup("BearPit", out bool fresh);
        if (fresh)
        {
            bear = Props.Group(g, "Bear");
            Props.Ball(bear, new Vector3(0, 1.1f, 0), new Vector3(1.9f, 2.1f, 1.6f), Props.Bear);
            Props.Ball(bear, new Vector3(0, 0.95f, 0.45f), new Vector3(1.3f, 1.5f, 0.9f), Candy.H("c9955e"));
            var head = Props.Group(bear, "Head", new Vector3(0, 2.4f, 0.1f));
            Props.Ball(head, Vector3.zero, new Vector3(1.3f, 1.15f, 1.15f), Props.Bear);
            foreach (float x in new[] { -0.48f, 0.48f }) { Props.Ball(head, new Vector3(x, 0.55f, 0), Vector3.one * 0.42f, Props.Bear); Props.Ball(head, new Vector3(x, 0.55f, 0.06f), Vector3.one * 0.22f, Candy.H("c9955e")); }
            Props.Ball(head, new Vector3(0, -0.18f, 0.55f), new Vector3(0.6f, 0.45f, 0.5f), Candy.H("c9955e"));
            Props.Ball(head, new Vector3(0, -0.06f, 0.8f), new Vector3(0.24f, 0.17f, 0.15f), Props.Black);
            foreach (float x in new[] { -0.25f, 0.25f })
            {
                Props.Ball(head, new Vector3(x, 0.12f, 0.5f), new Vector3(0.16f, 0.16f, 0.1f), Props.Black);
                Props.Box(head, new Vector3(x, 0.3f, 0.52f), new Vector3(0.3f, 0.07f, 0.06f), Props.Black, new Vector3(0, 0, x < 0 ? -22f : 22f), "Brow");
            }
            foreach (float x in new[] { -0.95f, 0.95f }) Props.Ball(bear, new Vector3(x, 1.3f, 0.3f), new Vector3(0.5f, 1.1f, 0.5f), Props.Bear, new Vector3(0, 0, x < 0 ? 25 : -25), x < 0 ? "PawL" : "PawR");
            foreach (float x in new[] { -0.55f, 0.55f }) Props.Ball(bear, new Vector3(x, 0.25f, 0.35f), new Vector3(0.6f, 0.5f, 0.8f), Props.Bear);
            cloud = Props.Group(g, "Cloud");
            var rnd = new System.Random(3);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.7f;
                Props.Ball(cloud, new Vector3(Mathf.Cos(a) * 1.2f, 1.2f + (float)rnd.NextDouble() * 1.4f, Mathf.Sin(a) * 1.0f), Vector3.one * (1.6f + (float)rnd.NextDouble() * 0.9f),
                    i % 3 == 0 ? Candy.H("e9e1cf") : Candy.H("d8cdb5"));
            }
            for (int i = 0; i < 6; i++)
            {
                var lb = Props.Group(g, "Limb" + i);
                bool paw = i % 3 == 2;
                Props.Part(lb, PrimitiveType.Capsule, new Vector3(0, 0.55f, 0), new Vector3(0.22f, 0.55f, 0.22f), paw ? Props.Bear : Props.IronLight);
                Props.Ball(lb, new Vector3(0, 1.1f, 0), Vector3.one * (paw ? 0.42f : 0.3f), paw ? Props.Bear : Props.Iron);
            }
        }
        bear = g.Find("Bear"); cloud = g.Find("Cloud");
        limbs.Clear();
        for (int i = 0; i < 6; i++) limbs.Add(g.Find("Limb" + i));
        rim = new Vector3[N]; floor = new Vector3[N]; landed = new bool[N];
        for (int i = 0; i < N; i++)
        {
            float a = Mathf.Lerp(-70f, 70f, N == 1 ? 0.5f : i / (float)(N - 1)) * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
            rim[i] = p + dir * 7.6f + Vector3.up * 4f;
            floor[i] = p + dir * 3.4f;
            V[i].Place(rim[i], -dir);
            V[i].Anim(KnightAnimator.Tremble);
        }
        bear.SetPositionAndRotation(p + new Vector3(0, -0.4f, 1.0f), Quaternion.Euler(0, 180, 0) * Quaternion.Euler(-70, 0, 0));
        cloud.position = p; cloud.gameObject.SetActive(false);
        foreach (var l in limbs) l.gameObject.SetActive(false);
        Sfx.Play("snore", 0.7f);
    }

    protected override void OnTick()
    {
        var p = S.pitStage.position;
        if (At(0.4f)) S.Comic("Zzz...", p + new Vector3(0, 2.2f, 1f), Candy.H("bfe6ff"), 0.9f);
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            float t0 = 1.2f + i * 0.1f;
            if (t < t0) { a.pose.lean = 15f; continue; }
            float k = K(t0, t0 + 0.7f);
            if (k < 1f)
            {
                var q = Vector3.Lerp(rim[i], floor[i], k);
                q.y = Mathf.Lerp(rim[i].y, floor[i].y, k) + Mathf.Sin(k * Mathf.PI) * 1.2f;
                a.t.position = q;
                a.pose.armsUp = 1f;
                a.pose.stretch = new Vector3(0.9f, 1.15f, 0.9f);
            }
            else if (!landed[i])
            {
                landed[i] = true;
                a.t.position = floor[i];
                a.pose.armsUp = 0f;
                a.pose.stretch = new Vector3(1.2f, 0.75f, 1.2f);
                CeremonyFX.Dust(floor[i], 4, 0.9f, 1.2f);
                Sfx.Play("thud", 0.7f);
            }
            else if (t < 3.0f) a.pose.stretch = Vector3.Lerp(a.pose.stretch, Vector3.one, Time.deltaTime * 8f);
        }
        // the bear wakes up, grumpy, and charges
        float wake = Smooth(K(2.0f, 2.5f));
        float charge = Smooth(K(2.6f, 3.0f));
        if (t < 3.0f)
        {
            bear.position = Vector3.Lerp(p + new Vector3(0, -0.4f, 1.0f), p, wake);
            bear.rotation = Quaternion.Euler(0, 180, 0) * Quaternion.Euler(Mathf.Lerp(-70f, 0f, wake), 0, 0);
            bear.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t * 20f) * (wake - charge) * wake);
        }
        if (At(2.05f)) { Sfx.Play("growl"); S.Comic("GRRR!", p + Vector3.up * 3.8f, Candy.H("ff5a64"), 1.5f); S.Shake(0.35f); }
        if (At(2.7f)) { Sfx.Play("roar_small"); }
        // dust-cloud fight
        bool fight = t > 3.0f && t < 6.1f;
        cloud.gameObject.SetActive(t > 2.95f && t < 6.5f);
        if (cloud.gameObject.activeSelf)
        {
            float s = t < 6.1f ? OutBack(K(2.95f, 3.2f)) : 1f - Smooth(K(6.1f, 6.5f));
            cloud.localScale = Vector3.one * s * (1f + 0.08f * Mathf.Sin(t * 17f));
            cloud.rotation = Quaternion.Euler(0, t * 90f, Mathf.Sin(t * 11f) * 6f);
            if (Random.value < 0.4f) CeremonyFX.Dust(p + Random.insideUnitSphere * 2f + Vector3.up * 1.4f, 1, 1.3f, 2f);
        }
        bear.gameObject.SetActive(!fight);
        foreach (var a in V) a.pose.hidden = fight;
        if (At(3.0f)) Sfx.Loop("fight", 0.9f);
        if (At(6.1f)) { Sfx.StopLoop("fight"); CeremonyFX.Dust(p + Vector3.up, 20, 1.6f, 3f); }
        for (int i = 0; i < limbs.Count; i++)
        {
            var lb = limbs[i];
            float ph = Mathf.Repeat(t * 2.3f + i * 0.37f, 1f);
            bool on = fight && ph < 0.4f;
            lb.gameObject.SetActive(on);
            if (on)
            {
                float a = (i * 97f + Mathf.Floor(t * 2.3f + i * 0.37f) * 53f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0.35f + 0.4f * Mathf.Sin(a * 3f), Mathf.Sin(a)).normalized;
                lb.position = p + Vector3.up * 1.6f + dir * 1.6f;
                lb.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                lb.localScale = Vector3.one * Mathf.Sin(ph / 0.4f * Mathf.PI);
            }
        }
        string[] pow = { "POW!", "BONK!", "WHAM!", "OOF!", "THWACK!" };
        Every(0.38f, 3.15f, 6.0f, k =>
        {
            var at = p + Vector3.up * (1.6f + Random.Range(0f, 1.8f)) + Quaternion.Euler(0, k * 137f, 0) * Vector3.forward * 2.2f;
            S.Comic(pow[k % pow.Length], at, k % 2 == 0 ? Candy.GoldText : Candy.H("ff5a64"), 1.1f);
            CeremonyFX.Stars(at, 5);
            Sfx.Play(k % 2 == 0 ? "bonk" : "boing", 0.7f, 0.9f + 0.1f * (k % 4));
            S.Shake(0.22f);
        });
        // aftermath: knocked flat in a ring; the bear sits back, smug
        if (t >= 6.1f)
        {
            bear.position = p;
            bear.rotation = Quaternion.Euler(0, 180, 0);
            bear.localScale = new Vector3(1.05f, 0.92f, 1.05f);
            bear.Find("Head").localRotation = Quaternion.Euler(-12f, Mathf.Sin(t * 2f) * 12f, 0);
            for (int i = 0; i < N; i++)
            {
                var a = V[i];
                var dir = (floor[i] - p).normalized;
                a.t.position = p + dir * 2.6f;
                a.t.rotation = Quaternion.LookRotation(-dir);
                a.Anim(KnightAnimator.KnockedOut);
                a.pose.stretch = Vector3.one;
            }
            if (At(6.6f)) { S.Comic("Hmph.", p + Vector3.up * 3.6f, Candy.H("e6e2ff"), 0.9f); Sfx.Play("hmph"); }
        }

        S.Pose(S.camA, p + new Vector3(0, 9.5f, -13f), p + new Vector3(0, 1.2f, 0), 46f);
        S.Pose(S.camB, t < 6f ? p + new Vector3(2.4f, 1.3f, -5.5f) : p + new Vector3(-3.5f, 2.4f, -6.5f), p + new Vector3(0, 1.3f, 0.5f), 50f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("fight");
        S.HideProps("BearPit");
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}

/// <summary>Paid 10. Dunking Chair: dunked into the river again and again until they come up spitting out a fish.</summary>
public class DunkingChairAct : CeremonyAct
{
    public override string Id => "dunking_chair";
    public override float Length => 7f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (2.5f, "CamB"), (5.3f, "CamC") };

    Vector3[] pos;
    readonly List<Transform> beams = new List<Transform>();
    readonly List<Transform> chairs = new List<Transform>();
    readonly List<Transform> fish = new List<Transform>();
    float[] lastSeatY;
    static readonly float[] Dunks = { 1.0f, 2.6f, 4.2f };
    const float PivotH = 2.3f, Arm = 4.6f;

    protected override void OnBegin()
    {
        var d = S.dunkStage;
        pos = Line(d, N, 2.2f);
        var g = S.PropGroup("Dunk" + N, out bool fresh);
        if (fresh)
        {
            for (int i = 0; i < N; i++)
            {
                var u = Props.Group(g, "Dunk" + i);
                Props.Box(u, new Vector3(0, PivotH / 2f, 0), new Vector3(0.3f, PivotH, 0.3f), Props.WoodDark);
                Props.Box(u, new Vector3(0, 0.1f, 0), new Vector3(1.0f, 0.2f, 1.0f), Props.Stone);
                var beam = Props.Group(u, "Beam", new Vector3(0, PivotH, 0));
                Props.Box(beam, new Vector3(0, 0, Arm / 2f - 0.8f), new Vector3(0.22f, 0.22f, Arm + 1.6f), Props.Wood);
                Props.Box(beam, new Vector3(0, -0.25f, -1.5f), new Vector3(0.7f, 0.6f, 0.6f), Props.Stone);
                var chair = Props.Group(u, "Chair");
                Props.Box(chair, new Vector3(0, 0, 0), new Vector3(0.9f, 0.1f, 0.8f), Props.Wood);
                Props.Box(chair, new Vector3(0, 0.6f, -0.38f), new Vector3(0.9f, 1.2f, 0.1f), Props.Wood);
                foreach (float x in new[] { -0.4f, 0.4f }) Props.Box(chair, new Vector3(x, 0.9f, 0f), new Vector3(0.05f, 1.8f, 0.05f), Props.Rope);
                Props.Fish(g, Vector3.zero).name = "Fish" + i;
            }
        }
        beams.Clear(); chairs.Clear(); fish.Clear();
        lastSeatY = new float[N];
        for (int i = 0; i < N; i++)
        {
            var u = g.Find("Dunk" + i);
            u.SetPositionAndRotation(pos[i], d.rotation);
            beams.Add(u.Find("Beam")); chairs.Add(u.Find("Chair"));
            var f = g.Find("Fish" + i); f.gameObject.SetActive(false); fish.Add(f);
            V[i].Anim(KnightAnimator.SitOnThrone);
            lastSeatY[i] = 10f;
        }
    }

    float Angle()
    {
        float down = 0f;
        foreach (var s in Dunks) down = Mathf.Max(down, Smooth(K(s, s + 0.35f)) * (1f - Smooth(K(s + 0.65f, s + 1.0f))));
        return Mathf.Lerp(-16f, 52f, down);   // beam pitch: negative = chair up
    }

    protected override void OnTick()
    {
        var d = S.dunkStage;
        float ang = Angle();
        float water = Moat.WaterY;
        for (int i = 0; i < N; i++)
        {
            var beam = beams[i];
            beam.localRotation = Quaternion.Euler(ang + Mathf.Sin(t * 3f + i) * 1.5f, 0, 0);
            var end = beam.TransformPoint(new Vector3(0, 0, Arm));
            var chair = chairs[i];
            chair.position = end + Vector3.down * 1.9f;
            chair.rotation = d.rotation * Quaternion.Euler(0, 180, 0);
            var a = V[i];
            a.t.SetPositionAndRotation(chair.position + Vector3.up * 0.06f, chair.rotation);
            float seatY = chair.position.y;
            if ((lastSeatY[i] > water && seatY <= water) || (lastSeatY[i] < water - 1.5f && seatY >= water - 1.5f))
            {
                CeremonyFX.Splash(new Vector3(chair.position.x, water, chair.position.z), 28);
                if (i % 2 == 0) Sfx.Play("splash", 0.7f, 0.9f + 0.1f * (i % 3));
            }
            if (lastSeatY[i] < water - 1.5f && seatY >= water - 1.5f) CeremonyFX.Bubbles(new Vector3(chair.position.x, water, chair.position.z), 5);
            lastSeatY[i] = seatY;
            // after each dunk: spit water, shake the head, a bit wetter each time
            float wet = K(1.4f, 5f);
            if (a.cust) a.cust.SetTint(Color.Lerp(a.data.color, Candy.H("3a5a8a"), wet * 0.35f));
            a.pose.spin = Mathf.Sin(t * 25f) * 18f * Mathf.Max(0f, Mathf.Max(Bump(2.05f), Mathf.Max(Bump(3.65f), Bump(5.25f))));
            a.pose.roll = Wob(a, 6f, 4f);
            // the fish
            float ft = t - 5.6f - i * 0.05f;
            var fsh = fish[i];
            fsh.gameObject.SetActive(ft > 0f && ft < 1.4f);
            if (ft > 0f)
            {
                var mouth = a.Head + Vector3.down * 0.55f + a.t.forward * 0.35f;
                var dir = a.t.forward;
                fsh.position = mouth + dir * ft * 3.2f + Vector3.up * (3.5f * ft - 4.9f * ft * ft);
                fsh.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(ft * 720f, 0, Mathf.Sin(ft * 30f) * 30f);
            }
        }
        foreach (var s in Dunks) if (At(s + 0.25f)) { Sfx.Play("glub", 0.8f); }
        if (At(2.1f)) { S.Comic("PFFT!", V[N / 2].Head + Vector3.up * 0.5f, Candy.H("bfe6ff"), 0.9f); Sfx.Play("spit", 0.8f); foreach (var a in V) CeremonyFX.Juice(a.Head + Vector3.down * 0.5f + a.t.forward * 0.4f, Candy.H("bfe6ff"), 8); }
        if (At(3.7f)) { S.Comic("GLUB GLUB!", V[N / 2].Head + Vector3.up * 0.6f, Candy.H("bfe6ff"), 0.9f); }
        if (At(5.6f)) { Sfx.Play("ptoo"); S.Comic("PTOO!", V[N / 2].Head + Vector3.up * 0.7f, Candy.GoldText, 1.6f); S.Shake(0.2f); }
        if (At(6.4f)) Sfx.Play("fish_flop");

        var mid = chairs[N / 2].position;
        S.Pose(S.camA, d.position + d.right * (HalfWidth(2.2f) + 7.5f) + d.forward * 3.5f + Vector3.up * 2.5f, d.position + d.forward * 3.6f + Vector3.up * 1f, 50f);
        S.Pose(S.camB, mid - d.forward * 3.2f + d.right * 1.3f + Vector3.up * 0.6f, mid + Vector3.up * 1.0f, 46f);
        S.Pose(S.camC, mid - d.forward * 5.8f + d.right * 3.2f + Vector3.up * 1.6f, mid - d.forward * 1.5f + Vector3.up * 1.4f, 52f);
    }

    float Bump(float at) => t > at && t < at + 0.5f ? Mathf.Sin((t - at) / 0.5f * Mathf.PI) : 0f;

    protected override void OnEnd()
    {
        S.HideProps("Dunk" + N);
        ResetAll();
    }
}

/// <summary>Paid 12. Barrel Over the Falls: stuffed into barrels and rolled down a waterfall, bouncing and spinning.</summary>
public class BarrelFallsAct : CeremonyAct
{
    public override string Id => "barrel_falls";
    public override float Length => 7.5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (2.35f, "CamB"), (4.3f, "CamC") };

    Vector3[] start;
    readonly List<Transform> barrels = new List<Transform>();
    Vector3[] edge;
    bool[] splashed, bonked;

    protected override void OnBegin()
    {
        var r = S.riverStage;
        start = Line(r, N, 1.35f);
        var g = S.PropGroup("Barrels" + N, out bool fresh);
        if (fresh) for (int i = 0; i < N; i++) Props.Barrel(g, Vector3.zero).name = "Barrel" + i;
        barrels.Clear();
        edge = new Vector3[N]; splashed = new bool[N]; bonked = new bool[N];
        for (int i = 0; i < N; i++)
        {
            barrels.Add(g.Find("Barrel" + i));
            V[i].Anim(KnightAnimator.Tremble);
            V[i].pose.stretch = new Vector3(1f, 0.62f, 1f);
        }
        Sfx.Loop("waterfall", 0.55f);
    }

    protected override void OnTick()
    {
        var r = S.riverStage;
        float fallStart = 2.6f;
        for (int i = 0; i < N; i++)
        {
            var b = barrels[i];
            float my = fallStart + i * 0.12f;
            Vector3 p; Quaternion q;
            float distToEdge = Vector3.Dot(S.fallsBase.position - start[i], r.forward);
            if (t < my)
            {
                // drift downstream to the edge, bobbing and slowly turning
                float k = InQuad(Mathf.Clamp01(t / my));
                p = start[i] + r.forward * (Mathf.Max(0f, distToEdge - 3.5f) * k) + Vector3.up * (0.25f + Mathf.Sin((t + i) * 4f) * 0.08f);
                q = Quaternion.Euler(0, t * 40f + i * 30f, Mathf.Sin(t * 3f + i) * 8f);
                edge[i] = p;
            }
            else if (t < my + 1.15f)
            {
                // over the falls: tumbling, bonk off a rock on the way down
                float tau = t - my;
                p = edge[i] + r.forward * (2.4f * tau + 0.3f) + Vector3.up * (1.5f * tau - 5.2f * tau * tau) * 1.25f;
                if (tau > 0.55f) p += r.right * Mathf.Sin((tau - 0.55f) * 6f) * 0.5f * (i % 2 == 0 ? 1 : -1);
                q = Quaternion.LookRotation(r.forward) * Quaternion.Euler(tau * 560f, 0, tau * 180f);
                if (!bonked[i] && tau > 0.55f) { bonked[i] = true; if (i % 2 == 0) { Sfx.Play("bonk", 0.8f); S.Comic("BONK!", p + Vector3.up, Candy.GoldText, 1f); CeremonyFX.Stars(p, 5); } }
            }
            else
            {
                // splash into the pool, pop up and spin off downstream, dizzy
                float tau = t - my - 1.15f;
                var land = S.fallsBase.position + r.right * (i - (N - 1) / 2f) * 1.5f;
                if (!splashed[i]) { splashed[i] = true; CeremonyFX.Splash(land, 50); Sfx.Play("splash"); S.Shake(0.3f); }
                float pop = tau < 0.5f ? -1.2f * Mathf.Sin(tau / 0.5f * Mathf.PI) : Mathf.Sin(tau * 4f + i) * 0.07f;
                p = land + r.forward * (tau * 1.6f) + Vector3.up * (0.25f + pop);
                q = Quaternion.Euler(0, tau * 260f + i * 40f, Mathf.Sin(tau * 5f) * 10f);
                V[i].pose.dizzy = tau > 0.6f;
            }
            b.SetPositionAndRotation(p, q);
            // the knight sits inside, squashed down so only the helmet and eyes peek out
            var a = V[i];
            a.t.SetPositionAndRotation(b.TransformPoint(new Vector3(0, -0.22f, 0)), q);
        }
        if (At(1.4f)) S.Say(V[0], "Is that... a waterfall?!");
        if (At(fallStart + 0.1f)) { Sfx.Play("scream"); S.Comic("WHEEEE!", S.fallsBase.position + Vector3.up * 6.5f, Candy.H("bfe6ff"), 1.3f); }
        if (At(5.0f)) Sfx.Loop("dizzy", 0.5f);

        S.Pose(S.camA, r.position - r.forward * 7f + Vector3.up * 3.2f + r.right * 2f, r.position + r.forward * 7f, 52f);
        S.Pose(S.camB, S.fallsBase.position + r.right * 11.5f + Vector3.up * 4.2f + r.forward * 3f, S.fallsBase.position + Vector3.up * 3.6f - r.forward * 1f, 52f);
        S.Pose(S.camC, S.fallsBase.position + r.forward * 11f + r.right * 5f + Vector3.up * 2.6f, S.fallsBase.position + r.forward * 3.5f + Vector3.up * 0.6f, 48f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("waterfall"); Sfx.StopLoop("dizzy");
        S.HideProps("Barrels" + N);
        ResetAll();
    }
}

/// <summary>Legendary 13. Dragon Swoop: the sky darkens, a cartoon dragon swoops in, grabs them and flies off into the clouds.</summary>
public class DragonSwoopAct : CeremonyAct
{
    public override string Id => "dragon_swoop";
    public override float Length => 8.5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (1.7f, "CamB"), (3.0f, "CamA"), (4.6f, "CamC") };

    Vector3[] pos;
    Transform dragon, wingL, wingR, shadow, jaw;
    Vector3 p0, p1, p2, p3;
    const float SwoopIn = 2.2f, Grab = 3.25f, Gone = 7.0f;

    protected override void OnBegin()
    {
        var c = S.courtyard;
        var center = c.position + c.forward * 2.2f;
        pos = new Vector3[N];
        for (int i = 0; i < N; i++) pos[i] = center + c.right * ((i - (N - 1) / 2f) * 1.4f);
        var g = S.PropGroup("Dragon", out bool fresh);
        if (fresh)
        {
            Color body = Candy.H("e8343f"), belly = Candy.H("ffc83d"), wing = Candy.H("8a5cf0"), horn = Candy.H("f6e7c1");
            var d = Props.Group(g, "Dragon");
            Props.Ball(d, Vector3.zero, new Vector3(2.0f, 1.8f, 4.2f), body);
            Props.Ball(d, new Vector3(0, -0.35f, 0.2f), new Vector3(1.6f, 1.3f, 3.4f), belly);
            Props.Ball(d, new Vector3(0, 0.8f, 2.4f), new Vector3(1.0f, 1.0f, 2.2f), body, new Vector3(-35, 0, 0));
            var head = Props.Group(d, "Head", new Vector3(0, 1.6f, 3.6f));
            Props.Ball(head, Vector3.zero, new Vector3(1.6f, 1.3f, 1.8f), body);
            Props.Box(head, new Vector3(0, -0.15f, 1.1f), new Vector3(1.1f, 0.55f, 1.2f), body);
            var jw = Props.Group(head, "Jaw", new Vector3(0, -0.4f, 0.5f));
            Props.Box(jw, new Vector3(0, -0.1f, 0.6f), new Vector3(1.0f, 0.25f, 1.1f), belly);
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                Props.Ball(head, new Vector3(x, 0.4f, 0.6f), Vector3.one * 0.45f, Props.White);
                Props.Ball(head, new Vector3(x, 0.42f, 0.8f), new Vector3(0.2f, 0.25f, 0.12f), Props.Black);
                Props.Cyl(head, new Vector3(x * 0.9f, 0.9f, -0.3f), new Vector3(0.22f, 1.0f, 0.22f), horn, new Vector3(-40, 0, x < 0 ? 20 : -20));
                Props.Ball(head, new Vector3(x * 0.4f, 0.05f, 1.68f), Vector3.one * 0.14f, Props.Black);
            }
            foreach (var (side, n) in new[] { (-1f, "WingL"), (1f, "WingR") })
            {
                var w = Props.Group(d, n, new Vector3(side * 0.8f, 0.6f, 0.3f));
                Props.Box(w, new Vector3(side * 2.6f, 0, -0.5f), new Vector3(5.2f, 0.1f, 2.6f), wing);
                Props.Cyl(w, new Vector3(side * 2.6f, 0.08f, 0.8f), new Vector3(0.2f, 5.2f, 0.2f), body, new Vector3(0, 0, 90));
                for (int k = 0; k < 3; k++) Props.Box(w, new Vector3(side * (1.6f + k * 1.4f), 0.08f, -0.6f), new Vector3(0.12f, 0.12f, 2.6f), body);
            }
            for (int k = 0; k < 5; k++) Props.Ball(d, new Vector3(0, 0.2f - k * 0.12f, -2.3f - k * 0.9f), Vector3.one * (1.1f - k * 0.17f), body);
            Props.Box(d, new Vector3(0, -0.5f, -6.8f), new Vector3(0.8f, 0.12f, 0.8f), belly, new Vector3(0, 45, 0));
            for (int k = 0; k < 4; k++) Props.Box(d, new Vector3(0, 1.0f - k * 0.05f, 1.2f - k * 1.0f), new Vector3(0.12f, 0.45f, 0.45f), belly, new Vector3(45, 0, 0));
            foreach (float x in new[] { -0.7f, 0.7f }) Props.Ball(d, new Vector3(x, -1.0f, 0.4f), new Vector3(0.5f, 0.8f, 0.5f), body);
            var sh = Props.Group(g, "Shadow");
            Props.Ball(sh, Vector3.zero, new Vector3(10f, 0.04f, 5f), Candy.H("2b2240"));
        }
        dragon = g.Find("Dragon"); wingL = dragon.Find("WingL"); wingR = dragon.Find("WingR"); jaw = dragon.Find("Head/Jaw");
        shadow = g.Find("Shadow");
        p0 = center + new Vector3(-38f, 24f, -6f);
        p1 = center + new Vector3(-14f, 2f, -3f);
        p2 = center + new Vector3(12f, 4.5f, 3f);
        p3 = center + new Vector3(40f, 34f, 30f);
        dragon.gameObject.SetActive(false);
        for (int i = 0; i < N; i++) { V[i].Place(pos[i], -c.forward); V[i].Anim(KnightAnimator.Tremble); }
        Sfx.Loop("wind", 0.7f);
    }

    static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float k)
    {
        float u = 1f - k;
        return u * u * u * a + 3f * u * u * k * b + 3f * u * k * k * c + k * k * k * d;
    }

    Vector3 DragonAt(float tt) => Bez(p0, p1, p2, p3, Mathf.Clamp01((tt - SwoopIn) / (Gone - SwoopIn)));

    protected override void OnTick()
    {
        var c = S.courtyard;
        S.SetGloom(Smooth(K(0.1f, 1.5f)) * (1f - Smooth(K(7.4f, 8.4f))));
        // a huge shadow sweeps across the courtyard
        shadow.gameObject.SetActive(t > 0.7f && t < 2.3f);
        shadow.position = pos[0] + c.right * Mathf.Lerp(-30f, 30f, K(0.7f, 2.3f)) + Vector3.up * 0.03f + c.forward * 1.5f;
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            if (t < Grab)
            {
                a.pose.lean = -20f * K(0.5f, 1.5f);   // looking up at the sky
                if (t > 2.4f) { a.pose.kneel = 0.5f; a.pose.armsUp = 1f; }
            }
        }
        if (At(1.7f)) Sfx.Play("wings_far");
        if (At(SwoopIn - 0.2f)) { Sfx.Play("roar"); S.Comic("ROAAAR!", c.position + c.forward * 2f + Vector3.up * 6f, Candy.H("ff5a64"), 2.2f); S.Shake(0.7f); S.UI.Flash(new Color(1f, 0.85f, 0.5f, 0.5f)); }
        dragon.gameObject.SetActive(t > SwoopIn && t < Gone);
        if (dragon.gameObject.activeSelf)
        {
            var p = DragonAt(t);
            var ahead = DragonAt(t + 0.05f);
            dragon.position = p;
            if ((ahead - p).sqrMagnitude > 1e-5f) dragon.rotation = Quaternion.LookRotation(ahead - p) * Quaternion.Euler(0, 0, Mathf.Sin(t * 2f) * 8f);
            float flap = Mathf.Sin(t * 9f) * 38f;
            wingL.localRotation = Quaternion.Euler(0, 0, flap);
            wingR.localRotation = Quaternion.Euler(0, 0, -flap);
            jaw.localRotation = Quaternion.Euler(t < SwoopIn + 0.6f ? 25f : 5f, 0, 0);
            // legendary extras: golden sparkle trail
            if (Random.value < 0.7f) CeremonyFX.Sparkle(p - dragon.forward * 4f, 2, 1.5f);
        }
        Every(0.66f, SwoopIn, Gone, k => Sfx.Play("wing_flap", 0.8f));
        if (At(Grab))
        {
            Sfx.Play("whoosh"); Sfx.Play("scream", 1f, 1.15f);
            S.Shake(0.6f);
            CeremonyFX.Dust(pos[N / 2], 10, 1.0f, 4f);
            CeremonyFX.Sparkle(pos[N / 2] + Vector3.up * 2f, 30, 2f);
            S.Comic("SWOOP!", pos[N / 2] + Vector3.up * 3.5f, Candy.GoldText, 1.8f);
        }
        if (t >= Grab)
        {
            for (int i = 0; i < N; i++)
            {
                var a = V[i];
                // dangling from the claws in a cluster, kicking
                var local = new Vector3((i - (N - 1) / 2f) * 0.75f, -2.3f - (i % 2) * 0.55f, 0.4f - (i % 3) * 0.3f);
                a.t.position = dragon.TransformPoint(local);
                a.t.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(dragon.forward, Vector3.up)) * Quaternion.Euler(Mathf.Sin((t + a.seed) * 6f) * 15f, 0, Mathf.Sin((t + a.seed) * 5f) * 12f);
                a.pose.kneel = 0f; a.pose.lean = 0f;
                a.pose.armsUp = 1f;
                a.Anim(KnightAnimator.Tremble);
                a.pose.hidden = t > Gone;
            }
        }
        if (At(Gone - 0.05f)) { CeremonyFX.Smoke(DragonAt(Gone), 14); Sfx.Play("poof"); }
        if (At(7.6f)) S.Comic("...and they were never seen again.", c.position + Vector3.up * 9f + c.forward * 4f, Candy.H("e6e2ff"), 0.8f);

        S.Pose(S.camA, c.position - c.forward * 9f + Vector3.up * 1.7f, c.position + c.forward * 3f + Vector3.up * (t > 3f ? 6.5f : 4.5f), 58f);
        S.Pose(S.camB, pos[N / 2] - c.forward * 2.5f + Vector3.up * 1.0f + c.right * 1.5f, pos[N / 2] + c.forward * 6f - c.right * 14f + Vector3.up * 13f, 56f);
        var dp = dragon.gameObject.activeSelf ? dragon.position : DragonAt(Gone);
        S.Pose(S.camC, c.position - c.forward * 10f + Vector3.up * 4f, dp, 52f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("wind");
        S.SetGloom(0f);
        S.HideProps("Dragon");
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}

/// <summary>Map-specific 14 (Royal Galleon only). Walk the Plank: forced off the ship's plank into shark waters.</summary>
public class WalkPlankAct : CeremonyAct
{
    public override string Id => "walk_plank";
    public override float Length => 7f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (2.2f, "CamB"), (4.4f, "CamC") };

    readonly List<Transform> fins = new List<Transform>();
    float[] fallAt; bool[] splashed;
    const float Tip = 4.6f, Speed = 2.0f, March = 1.2f;

    protected override void OnBegin()
    {
        var g = S.PropGroup("Fins", out bool fresh);
        if (fresh)
            for (int i = 0; i < 3; i++)
            {
                var f = Props.Group(g, "Fin" + i);
                Props.Box(f, new Vector3(0, 0.2f, 0), new Vector3(0.12f, 0.9f, 0.9f), Candy.H("7d8aa0"), new Vector3(45, 0, 0));
            }
        fins.Clear();
        foreach (Transform f in g) fins.Add(f);
        fallAt = new float[N]; splashed = new bool[N];
        for (int i = 0; i < N; i++) { fallAt[i] = -1f; V[i].Anim(KnightAnimator.Tremble); }
        Sfx.Loop("shark", 0.6f);
        Sfx.Loop("waves", 0.4f);
    }

    float Dist(int i) => 3.6f - i * 0.95f + Speed * Mathf.Max(0f, t - March);

    protected override void OnTick()
    {
        var gs = S.galleonStage;
        var water = gs.position + gs.forward * (Tip + 1.2f); water.y = 0f;
        for (int i = 0; i < N; i++)
        {
            var a = V[i];
            float d = Mathf.Min(Dist(i), Tip);
            if (fallAt[i] < 0f && Dist(i) >= Tip + 0.35f) { fallAt[i] = t; Sfx.Play("scream", 0.7f, 1f + 0.08f * i); }
            if (fallAt[i] < 0f)
            {
                a.t.position = gs.position + gs.forward * d;
                a.t.rotation = Quaternion.LookRotation(gs.forward);
                bool atTip = Dist(i) >= Tip;
                a.pose.armsUp = atTip ? 0.5f + 0.5f * Mathf.Sin(t * 18f + i) : 0f;
                a.pose.roll = atTip ? Mathf.Sin(t * 14f + i) * 16f : Wob(a, 9f, 2f);
                if (a.anim) a.anim.speedMultiplier = 0.7f;
            }
            else
            {
                float tau = t - fallAt[i];
                var p = gs.position + gs.forward * (Tip + 0.6f * tau) + Vector3.up * (1.2f * tau - 4.9f * tau * tau);
                p += gs.right * (i % 3 - 1) * 0.4f * tau;
                a.t.position = p;
                a.t.rotation = Quaternion.LookRotation(gs.forward) * Quaternion.Euler(tau * 200f, 0, 0);
                a.pose.armsUp = 1f;
                if (p.y < 0f)
                {
                    a.pose.hidden = true;
                    if (!splashed[i]) { splashed[i] = true; CeremonyFX.Splash(new Vector3(p.x, 0f, p.z), 36); Sfx.Play("splash"); }
                }
            }
        }
        if (At(0.6f)) S.Comic("Walk the plank!", gs.position + Vector3.up * 3f, Candy.H("e6e2ff"), 1f);
        bool allIn = true; foreach (var s in splashed) allIn &= s;
        for (int f = 0; f < fins.Count; f++)
        {
            float a = t * 1.3f + f * 2.1f;
            float r = allIn ? 1.0f : 3.2f;
            var p = water + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            var d = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
            fins[f].SetPositionAndRotation(p, Quaternion.LookRotation(d));
        }
        Every(0.5f, 4.6f, 6.8f, k => { CeremonyFX.Bubbles(water + Random.insideUnitSphere * 1.5f, 3); if (k == 1) { S.Comic("GLUB GLUB!", water + Vector3.up * 1.5f, Candy.H("bfe6ff"), 1f); Sfx.Play("bloop"); } });

        S.Pose(S.camA, gs.position + gs.right * 12f + gs.forward * 2.5f + Vector3.up * 1.2f, gs.position + gs.forward * 2.5f, 50f);
        S.Pose(S.camB, gs.position + gs.forward * 8.8f + gs.right * 3.4f + Vector3.up * 1.2f, gs.position + gs.forward * 3.2f + Vector3.up * 1.0f, 48f);
        S.Pose(S.camC, water + gs.forward * 6f + gs.right * 4f + Vector3.up * 1.4f, water + Vector3.up * 0.3f, 48f);
    }

    protected override void OnEnd()
    {
        Sfx.StopLoop("shark"); Sfx.StopLoop("waves");
        S.HideProps("Fins");
        foreach (var a in V) { Reset(a); a.pose.hidden = false; }
    }
}
