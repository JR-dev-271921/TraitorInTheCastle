using System.Collections;
using UnityEngine;

/// <summary>Scene-wide visual effects: splashes, ripples, wet footprints, drips. Materials are assigned by the builder.</summary>
public class FX : MonoBehaviour
{
    public static FX I { get; private set; }

    public Material discMaterial;   // soft disc (footprints, drops)
    public Material ringMaterial;   // ring (ripples)
    public Material splashMaterial; // particles

    void Awake() => I = this;
    void OnDestroy() { if (I == this) I = null; }

    static GameObject Quad(string name, Material m, Vector3 pos, float size, Color color, float yaw = 0f)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, yaw, 0f));
        go.transform.localScale = Vector3.one * size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", color);
        r.SetPropertyBlock(block);
        return go;
    }

    // ---------- Ripples ----------
    public void Ripples(Vector3 center, float duration = 3f, float radius = 2.6f)
    {
        StartCoroutine(RippleRoutine(center, duration, radius));
    }

    IEnumerator RippleRoutine(Vector3 center, float duration, float radius)
    {
        float t = 0f;
        while (t < duration)
        {
            var off = new Vector3(Random.Range(-0.6f, 0.6f), 0, Random.Range(-0.6f, 0.6f));
            StartCoroutine(OneRipple(center + off + Vector3.up * 0.16f, radius));
            yield return new WaitForSeconds(0.45f);
            t += 0.45f;
        }
    }

    IEnumerator OneRipple(Vector3 pos, float radius)
    {
        var q = Quad("Ripple", ringMaterial, pos, 0.3f, new Color(0.8f, 0.9f, 1f, 0.8f));
        var r = q.GetComponent<MeshRenderer>();
        var block = new MaterialPropertyBlock();
        float life = 1.6f;
        for (float t = 0; t < life; t += Time.deltaTime)
        {
            float k = t / life;
            q.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, radius * 2f, k);
            block.SetColor("_Color", new Color(0.8f, 0.9f, 1f, 0.8f * (1f - k)));
            r.SetPropertyBlock(block);
            yield return null;
        }
        Destroy(q);
    }

    // ---------- Splash ----------
    public void Splash(Vector3 pos, int count = 40)
    {
        var go = new GameObject("Splash");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.5f; main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        main.startColor = new Color(0.75f, 0.88f, 1f, 0.9f);
        main.gravityModifier = 1.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 30f; shape.radius = 0.5f;
        shape.rotation = new Vector3(-90f, 0, 0);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = splashMaterial;
        ps.Play();
        Destroy(go, 2f);
    }

    // ---------- Wet effect ----------
    public void MakeWet(Character c, float seconds)
    {
        if (!c.TryGetComponent<WetEffect>(out var wet)) wet = c.gameObject.AddComponent<WetEffect>();
        wet.Begin(seconds);
    }

    public void Footprint(Vector3 pos, float yaw, float fadeSeconds)
    {
        StartCoroutine(FootprintRoutine(pos, yaw, fadeSeconds));
    }

    IEnumerator FootprintRoutine(Vector3 pos, float yaw, float fade)
    {
        var q = Quad("WetFootprint", discMaterial, pos + Vector3.up * 0.03f, 1f, new Color(0.04f, 0.1f, 0.22f, 0.9f), yaw);
        q.transform.localScale = new Vector3(0.42f, 0.65f, 1f);
        var r = q.GetComponent<MeshRenderer>();
        var block = new MaterialPropertyBlock();
        for (float t = 0; t < fade; t += Time.deltaTime)
        {
            block.SetColor("_Color", new Color(0.04f, 0.1f, 0.22f, 0.9f * (1f - t / fade)));
            r.SetPropertyBlock(block);
            yield return null;
        }
        Destroy(q);
    }

    public ParticleSystem Drips(Transform parent)
    {
        var go = new GameObject("Drips");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.up * 1.6f;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 0.6f;
        main.startSpeed = 0.2f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        main.startColor = new Color(0.75f, 0.92f, 1f, 1f);
        main.gravityModifier = 2.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 40f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(0.8f, 1.2f, 0.8f);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = splashMaterial;
        ps.Play();
        return ps;
    }
}
