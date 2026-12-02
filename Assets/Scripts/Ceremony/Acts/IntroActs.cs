using System.Linq;
using UnityEngine;

/// <summary>1. Doors burst open: cut to the throne room, drums boom, torches flare (2 s).</summary>
public class DoorsAct : CeremonyAct
{
    public override string Id => "doors";
    public override float Length => 2f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA") };

    protected override void OnBegin()
    {
        S.King.t.SetPositionAndRotation(S.walkStart.position, S.walkStart.rotation);
        S.King.Anim(KnightAnimator.Idle);
        if (!CeremonyData.TraitorsWin) foreach (var l in V) l.pose.hidden = true;   // dragged in during the walk
        Sfx.Play("drumroll_short", 0.6f);
    }

    protected override void OnTick()
    {
        float open = OutBack(K(0.35f, 0.8f), 1.2f) * 105f;
        if (S.doorLeft) S.doorLeft.localRotation = Quaternion.Euler(0, -open, 0);
        if (S.doorRight) S.doorRight.localRotation = Quaternion.Euler(0, open, 0);
        if (At(0.35f))
        {
            Sfx.Play("door_burst"); Sfx.Play("drum");
            S.Shake(0.75f);
            for (int i = -2; i <= 2; i++) CeremonyFX.Dust(S.walkStart.position + new Vector3(i * 1.6f, 0.1f, 2.6f), 2, 0.9f, 2.2f);
        }
        if (At(0.62f))
        {
            Sfx.Play("torch_whoomp");
            foreach (var f in S.torchFires) if (f) CeremonyFX.Flare(f.position + Vector3.up * 0.3f);
        }
        if (At(1.25f)) Sfx.Play("drum", 0.9f, 0.9f);
        float flare = K(0.6f, 0.75f) * (1f - K(0.9f, 1.9f) * 0.75f);
        S.SetTorchFlare(flare);
        float push = Smooth(K(0f, 2f));
        S.Pose(S.camA, new Vector3(0, 1.35f + push * 0.15f, -6.2f - push * 1.2f), S.walkStart.position + new Vector3(0, 2.1f, 0), 46f);
    }

    protected override void OnEnd()
    {
        if (S.doorLeft) S.doorLeft.localRotation = Quaternion.Euler(0, -100f, 0);
        if (S.doorRight) S.doorRight.localRotation = Quaternion.Euler(0, 100f, 0);
        S.SetTorchFlare(0.25f);
    }
}

/// <summary>
/// 2. The Walk of Doom: the King walks slowly down the red carpet in slow motion (low camera), the losers kneel in
/// chains on both sides and tremble (sweat, chattering teeth) as the King passes. Loyal win: the Traitors are dragged
/// in by their chains first (5 s).
/// </summary>
public class WalkOfDoomAct : CeremonyAct
{
    public override string Id => "walk";
    public override float Length => 5f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (2.4f, "CamB") };

    Vector3 from, to;
    Vector3[] dragFrom;
    bool[] passed;

    protected override void OnBegin()
    {
        to = S.walkEnd.position;
        from = to - S.walkEnd.forward * 9.2f;
        S.King.Place(from, S.walkEnd.forward);
        S.King.anim.ClearOverride();
        S.King.anim.speedMultiplier = 0.5f;
        Sfx.Play("whoosh_slow");
        Sfx.Play("drum");
        passed = new bool[N];
        dragFrom = new Vector3[N];
        for (int i = 0; i < N; i++)
        {
            var l = V[i];
            l.pose.hidden = false;
            if (!CeremonyData.TraitorsWin)
            {
                dragFrom[i] = new Vector3(l.spot.x, l.spot.y, from.z - 6f - i * 0.8f);
                l.t.position = dragFrom[i];
            }
        }
    }

    protected override void OnTick()
    {
        var k = S.King;
        k.t.position = Vector3.Lerp(from, to, t / Length);
        k.t.rotation = Quaternion.LookRotation(S.walkEnd.forward);
        Every(1.15f, 0.25f, Length, i => { Sfx.Play("drum", 0.75f, 0.85f); S.Shake(0.12f); });

        for (int i = 0; i < N; i++)
        {
            var l = V[i];
            if (!CeremonyData.TraitorsWin)
            {
                // dragged in by the chains, heels sliding, leaning back
                float d = Smooth(K(0.1f * i, 2.1f + 0.1f * i));
                l.t.position = Vector3.Lerp(dragFrom[i], l.spot, d);
                l.t.rotation = l.spotRot;
                l.pose.lean = -24f * (1f - d);
                l.pose.kneel = d > 0.97f ? 1f : 0f;
                l.chainAnchor = d < 0.97f ? l.t.position + S.walkEnd.forward * 3f + Vector3.up * 0.6f : l.spot - l.t.forward * 0.2f + l.t.right * (l.seed > 50 ? 0.9f : -0.9f);
                if (d < 0.97f && Random.value < 0.15f) CeremonyFX.Dust(l.t.position, 1, 0.5f, 0.6f);
            }
            float dz = Mathf.Abs(l.spot.z - k.t.position.z);
            float near = Mathf.Clamp01(1f - dz / 1.8f);
            l.pose.roll = Mathf.Sin((t + l.seed) * 55f) * 7f * near;
            if (!passed[i] && near > 0.6f)
            {
                passed[i] = true;
                Sfx.Play("chatter", 0.7f);
                S.Comic("chatter chatter", l.Head + Vector3.up * 0.2f, Candy.H("bfe6ff"), 0.45f);
                for (int s = 0; s < 3; s++) CeremonyFX.Sweat(l.Head);
            }
        }
        // low tracking camera in front of the King, then low side angle past the trembling losers
        var kp = k.t.position;
        S.Pose(S.camA, kp + S.walkEnd.forward * 4.6f + Vector3.up * 0.45f, kp + Vector3.up * 1.45f, 50f);
        S.Pose(S.camB, new Vector3(0.7f, 0.55f, kp.z - 3.2f), new Vector3(0f, 1.7f, kp.z + 3.5f), 52f);
    }

    protected override void OnEnd()
    {
        S.King.anim.speedMultiplier = 1f;
        foreach (var l in V)
        {
            l.pose.roll = 0f; l.pose.lean = 0f;
            l.t.SetPositionAndRotation(l.spot, l.spotRot);
            S.Kneel(l, true);
        }
    }
}

/// <summary>3. The crown: the King sits on the throne, a crown drops onto their head, gloating emote (3 s).</summary>
public class CrownAct : CeremonyAct
{
    public override string Id => "crown";
    public override float Length => 3f;
    public override (float at, string cam)[] Shots => new[] { (0f, "CamA"), (0.9f, "CamB"), (2.0f, "CamC") };

    Vector3 from;
    Transform crown, socket;
    CosmeticLibrary.Part part;

    protected override void OnBegin()
    {
        from = S.King.t.position;
        var k = S.King;
        if (k.cust)
        {
            k.cust.Set(CosmeticSlot.Helmet, "");          // the crown replaces any helmet
            part = k.cust.library ? k.cust.library.Find("Helmet_Crown")?.parts.FirstOrDefault() : null;
            socket = k.t.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "Socket_Head");
        }
    }

    protected override void OnTick()
    {
        var k = S.King;
        var seat = S.throneSeat;
        float c = Smooth(K(0f, 0.8f));
        if (t < 0.85f)
        {
            var p = Vector3.Lerp(from, seat.position, c);
            p.y = Mathf.Lerp(from.y, seat.position.y, Smooth(K(0.15f, 0.75f)));
            k.t.position = p;
            k.t.rotation = Quaternion.Slerp(Quaternion.LookRotation(-seat.forward), seat.rotation, Smooth(K(0.45f, 0.8f)));
        }
        if (At(0.8f)) { k.t.SetPositionAndRotation(seat.position, seat.rotation); k.Anim(KnightAnimator.SitOnThrone); Sfx.Play("sit_thud", 0.6f); }

        if (At(0.9f) && part != null && socket)
        {
            crown = new GameObject("FallingCrown", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            crown.SetParent(socket, false);
            crown.localRotation = part.localRotation;
            crown.localScale = part.localScale;
            crown.GetComponent<MeshFilter>().sharedMesh = part.mesh;
            crown.GetComponent<MeshRenderer>().sharedMaterial = k.cust.Material;
            Sfx.Play("whistle_down", 0.8f);
        }
        if (crown)
        {
            float f = InQuad(K(0.9f, 1.4f));
            crown.position = socket.TransformPoint(part.localPosition) + Vector3.up * (3.2f * (1f - f));
            crown.Rotate(Vector3.up, 600f * Time.deltaTime * (1f - f), Space.World);
        }
        if (At(1.4f))
        {
            if (crown) Object.Destroy(crown.gameObject);
            crown = null;
            if (k.cust) k.cust.Set(CosmeticSlot.Helmet, "Helmet_Crown");
            k.pose.stretch = new Vector3(1.15f, 0.82f, 1.15f);
            Sfx.Play("fanfare"); Sfx.Play("ting");
            S.Shake(0.25f);
            CeremonyFX.Sparkle(k.Head, 24, 1.3f);
            CeremonyFX.Confetti(S.throne.position + Vector3.up * 3.5f + S.throne.forward * 1.5f, 120);
            S.Comic("ALL HAIL!", k.Head + Vector3.up * 0.8f, Candy.GoldText, 1.1f);
            foreach (var w in S.Winners) if (w != k) w.Anim(KnightAnimator.Cheer, 2.5f);
            Sfx.Play("cheer", 0.7f);
        }
        if (t > 1.4f) k.pose.stretch = Vector3.one + new Vector3(0.15f, -0.18f, 0.15f) * Wobble(t - 1.4f);
        if (At(1.65f)) { k.Anim(KnightAnimator.Cheer, 1.2f); Sfx.Play("gloat", 0.8f); }
        k.pose.lean = t > 1.65f && t < 2.85f ? -10f : 0f;
        if (At(2.85f)) k.Anim(KnightAnimator.SitOnThrone);

        var tp = S.throne.position;
        S.Pose(S.camA, tp + new Vector3(2.4f, 1.3f, -7.5f), tp + new Vector3(0, 1.6f, 0), 42f);
        float push = Smooth(K(0.9f, 2.0f));
        S.Pose(S.camB, seat.position + seat.forward * (5.2f - push * 0.8f) + Vector3.up * 1.3f, seat.position + Vector3.up * 1.45f, 38f);
        S.Pose(S.camC, tp + new Vector3(0, 3.0f, -8.2f), tp + new Vector3(0, 1.9f, 0), 40f);
    }

    protected override void OnEnd()
    {
        if (crown) Object.Destroy(crown.gameObject);
        var k = S.King;
        if (k.cust && k.cust.helmet != "Helmet_Crown") k.cust.Set(CosmeticSlot.Helmet, "Helmet_Crown");
        k.pose.ResetPose();
        k.t.SetPositionAndRotation(S.throneSeat.position, S.throneSeat.rotation);
        k.Anim(KnightAnimator.SitOnThrone);
    }
}
