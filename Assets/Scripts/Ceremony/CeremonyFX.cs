using UnityEngine;

/// <summary>
/// Pooled ceremony particles: five particle systems created once and fed with <c>Emit</c> (no instantiation during
/// the ceremony): falling drops (splash, sweat, tears, tomato juice), floating puffs (dust clouds, bubbles), stars,
/// confetti and feathers. Materials come from the scene builder.
/// </summary>
public class CeremonyFX : MonoBehaviour
{
    public static CeremonyFX I { get; private set; }
    public Material dotMat, starMat, squareMat, featherMat;

    ParticleSystem drops, puffs, stars, confetti, feathers, rain;

    void Awake()
    {
        I = this;
        drops = Make("Drops", dotMat, 1.4f, 400);
        puffs = Make("Puffs", dotMat, -0.04f, 300, grow: true);
        stars = Make("Stars", starMat, 0.35f, 200, spin: true);
        confetti = Make("Confetti", squareMat, 0.22f, 600, spin: true, noise: true);
        feathers = Make("Feathers", featherMat, 0.04f, 200, spin: true, noise: true);
        rain = Make("ConfettiRain", squareMat, 0.12f, 400, spin: true, noise: true);
        var em = rain.emission; em.rateOverTime = 0f;
        var sh = rain.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14, 0.2f, 10);
        var main = rain.main; main.startLifetime = 6f; main.startSpeed = 0.3f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
        var grad = new Gradient { mode = GradientMode.Fixed };
        var cols = new[] { "e8343f", "2e7bf0", "31c26b", "ffc83d", "ff6fae", "8a5cf0" };
        var keys = new GradientColorKey[cols.Length];
        for (int i = 0; i < cols.Length; i++) keys[i] = new GradientColorKey(Candy.H(cols[i]), (i + 1) / (float)cols.Length);
        grad.SetKeys(keys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
        main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
        rain.Play();
    }

    void OnDestroy() { if (I == this) I = null; }

    ParticleSystem Make(string n, Material m, float gravity, int max, bool grow = false, bool spin = false, bool noise = false)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = false; main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.startSpeed = 0f; main.startLifetime = 1f;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        if (grow)
        {
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.3f, 1f), new Keyframe(1, 1.25f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;
        }
        else
        {
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(0.75f, 1f), new Keyframe(1, 0f)));
        }
        if (spin) { var r = ps.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-4f, 4f); }
        if (noise) { var nz = ps.noise; nz.enabled = true; nz.strength = 0.6f; nz.frequency = 0.5f; }
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = m;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play();
        return ps;
    }

    static void Burst(ParticleSystem ps, Vector3 pos, int count, Color color, float size, float speed, float life, Vector3 up, float spread = 1f, float sizeJitter = 0.4f)
    {
        if (!ps) return;
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            ep.position = pos;
            var dir = (up + Random.insideUnitSphere * spread).normalized;
            ep.velocity = dir * speed * Random.Range(0.5f, 1.2f);
            ep.startColor = color;
            ep.startSize = size * Random.Range(1f - sizeJitter, 1f + sizeJitter);
            ep.startLifetime = life * Random.Range(0.7f, 1.2f);
            ep.rotation = Random.Range(0f, 360f);
            ps.Emit(ep, 1);
        }
    }

    public static void Splash(Vector3 p, int n = 40) { if (I) Burst(I.drops, p, n, new Color(0.75f, 0.9f, 1f), 0.28f, 6f, 1.0f, Vector3.up, 0.6f); }
    public static void Sweat(Vector3 p) { if (I) Burst(I.drops, p, 2, new Color(0.55f, 0.85f, 1f), 0.14f, 1.6f, 0.6f, Vector3.up, 1.2f); }
    public static void Tears(Vector3 p, Vector3 side) { if (I) Burst(I.drops, p, 2, new Color(0.55f, 0.85f, 1f), 0.07f, 2.2f, 0.45f, (side + Vector3.up * 0.6f).normalized, 0.3f); }
    /// <summary>Cartoon food chunks (tomato / cabbage bits), spinning squares, never soft "blood" blobs.</summary>
    public static void Juice(Vector3 p, Color c, int n = 18) { if (I) { Burst(I.confetti, p, n, c, 0.16f, 4f, 0.9f, Vector3.up, 1.1f); Burst(I.stars, p, 3, Color.white, 0.25f, 2f, 0.4f, Vector3.up, 1.2f); } }
    public static void Dust(Vector3 p, int n = 14, float size = 1.2f, float speed = 1.5f) { if (I) Burst(I.puffs, p, n, new Color(0.86f, 0.82f, 0.74f), size, speed, 1.4f, Vector3.up * 0.4f, 1.2f); }
    public static void Smoke(Vector3 p, int n = 8) { if (I) Burst(I.puffs, p, n, new Color(0.45f, 0.42f, 0.5f), 1.4f, 1f, 1.6f, Vector3.up, 0.8f); }
    public static void Bubbles(Vector3 p, int n = 6) { if (I) Burst(I.puffs, p, n, new Color(0.85f, 0.95f, 1f), 0.25f, 1.2f, 0.9f, Vector3.up, 0.4f); }
    public static void Stars(Vector3 p, int n = 10) { if (I) Burst(I.stars, p, n, Candy.H("ffd84a"), 0.35f, 3f, 0.9f, Vector3.up, 1.2f); }
    public static void Sparkle(Vector3 p, int n = 12, float r = 1f) { if (I) Burst(I.stars, p, n, Candy.H("fff3b0"), 0.25f * r, 2f * r, 0.8f, Vector3.up, 1.5f); }
    static readonly string[] ConfettiColors = { "e8343f", "2e7bf0", "31c26b", "ffc83d", "ff6fae", "8a5cf0" };
    public static void Confetti(Vector3 p, int n = 80)
    {
        if (!I) return;
        foreach (var c in ConfettiColors) Burst(I.confetti, p, n / ConfettiColors.Length, Candy.H(c), 0.18f, 7f, 3f, Vector3.up, 0.7f);
    }
    public static void Feathers(Vector3 p, int n = 5) { if (I) Burst(I.feathers, p, n, Color.white, 0.35f, 1.5f, 2.5f, Vector3.up, 1.5f); }
    public static void Flare(Vector3 p) { if (I) Burst(I.stars, p, 6, Candy.H("ffb13b"), 0.18f, 2.5f, 0.6f, Vector3.up, 0.6f); }

    /// <summary>Colourful confetti falling over an area (winners' celebration).</summary>
    public static void ConfettiRain(Vector3 center, float rate)
    {
        if (!I) return;
        I.rain.transform.position = center;
        var em = I.rain.emission; em.rateOverTime = rate;
        // multicolour comes from startColor (random gradient)
    }
}
