using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Draws every lit flame (wall torches, lamp posts, braziers, candles) with GPU instancing: one
/// Graphics.RenderMeshInstanced call per frame instead of one renderer per fire. The flame shader
/// (TITC/FireFlame) animates each instance from its own world position, so instances stay desynced.
/// </summary>
public class FlameInstancer : MonoBehaviour
{
    public Mesh mesh;
    public Material material;
    [Tooltip("Flames farther than this from the camera (XZ) are skipped.")] public float drawRange = 30f;

    readonly Matrix4x4[] buffer = new Matrix4x4[1023];
    public int LastCount { get; private set; }

    void LateUpdate()
    {
        LastCount = 0;
        if (!mesh || !material) return;
        var cam = Camera.main;
        if (!cam) return;
        Vector3 c = cam.transform.position;
        float r2 = drawRange * drawRange;
        int n = 0;
        foreach (var t in TorchSconce.All)
        {
            var fr = t.FlameRenderer;
            if (!fr) continue;
            if (fr.enabled) fr.enabled = false;            // this component draws it instead
            if (!t.flame.activeInHierarchy) continue;
            var p = fr.transform.position;
            float dx = p.x - c.x, dz = p.z - c.z;
            if (dx * dx + dz * dz > r2) continue;
            buffer[n++] = fr.transform.localToWorldMatrix;
            if (n == buffer.Length) break;
        }
        LastCount = n;
        if (n == 0) return;
        var rp = new RenderParams(material)
        {
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            lightProbeUsage = LightProbeUsage.Off,
            reflectionProbeUsage = ReflectionProbeUsage.Off,
            worldBounds = new Bounds(new Vector3(c.x, 2f, c.z), new Vector3(drawRange * 2f, 10f, drawRange * 2f)),
            layer = 0,
        };
        Graphics.RenderMeshInstanced(rp, mesh, 0, buffer, n);
    }
}
