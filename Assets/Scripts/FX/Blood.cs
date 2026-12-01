using System.Collections;
using UnityEngine;

/// <summary>
/// Cartoon blood for knock-outs: a burst of red droplets and a splat on the floor that grows in.
/// Bright, flat and gore-free to match the chibi style. Self-contained (no scene setup needed).
/// </summary>
public static class Blood
{
    static ParticleSystem template;
    static Material dropMat;
    static readonly Color Red = new Color(0.86f, 0.08f, 0.14f);
    static readonly Color DarkRed = new Color(0.62f, 0.03f, 0.08f);

    /// <summary>Spray at a body; dir = direction of the blow (droplets fly that way), floorY = ground height.</summary>
    public static void Spawn(Vector3 pos, Vector3 dir, float floorY, float size = 1f)
    {
        Burst(pos + Vector3.up * 0.7f * size, dir, size);
        var runner = CoroutineHost.I;
        runner.StartCoroutine(Splat(new Vector3(pos.x, floorY + 0.08f, pos.z) + dir.normalized * 0.25f, size));
    }

    /// <summary>Droplets only (no floor splat): the moment a blade goes in.</summary>
    public static void Spray(Vector3 at, Vector3 dir, float size = 0.6f) => Burst(at, dir, size);

    static void Burst(Vector3 at, Vector3 dir, float size)
    {
        if (!template)
        {
            var go = new GameObject("BloodBurst");
            Object.DontDestroyOnLoad(go);
            go.SetActive(false);
            template = go.AddComponent<ParticleSystem>();
            template.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = template.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.gravityModifier = 2.2f;
            main.startColor = new ParticleSystem.MinMaxGradient(Red, DarkRed);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = template.emission; em.rateOverTime = 0;
            var sh = template.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.05f;
            var sz = template.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.4f));
            var r = template.GetComponent<ParticleSystemRenderer>();
            dropMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "BloodDrop" };
            dropMat.SetTexture("_BaseMap", DotTexture());
            // transparent, so the droplets are round (URP particles default to opaque squares)
            dropMat.SetFloat("_Surface", 1f);
            dropMat.SetFloat("_Blend", 0f);
            dropMat.SetOverrideTag("RenderType", "Transparent");
            dropMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            dropMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            dropMat.SetFloat("_ZWrite", 0f);
            dropMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dropMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            r.sharedMaterial = dropMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
        }
        var ps = Object.Instantiate(template, at, Quaternion.LookRotation((dir.normalized + Vector3.up * 0.9f).normalized));
        ps.gameObject.SetActive(true);
        var m = ps.main; m.startSizeMultiplier = size;
        ps.Emit(Mathf.RoundToInt(26 * size));
        Object.Destroy(ps.gameObject, 1.5f);
    }

    static Texture2D DotTexture()
    {
        const int n = 32;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "BloodDot", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(n / 2f - 1 - d) * 255));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static IEnumerator Splat(Vector3 at, float size)
    {
        yield return new WaitForSeconds(0.25f);
        var go = new GameObject("BloodSplat");
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Candy.S("Splat");
        sr.color = Red;
        sr.sortingOrder = -1;
        float target = 1.2f * size;
        for (float t = 0; t < 0.35f; t += Time.deltaTime)
        {
            if (!go) yield break;
            go.transform.localScale = Vector3.one * target * Mathf.SmoothStep(0.2f, 1f, t / 0.35f);
            yield return null;
        }
        if (go) go.transform.localScale = Vector3.one * target;
    }

    /// <summary>Hidden helper that runs the splat coroutines.</summary>
    class CoroutineHost : MonoBehaviour
    {
        static CoroutineHost inst;
        public static CoroutineHost I
        {
            get
            {
                if (!inst) inst = new GameObject("BloodFX").AddComponent<CoroutineHost>();
                return inst;
            }
        }
    }
}
