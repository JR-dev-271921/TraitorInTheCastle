using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Among-Us style vision. Casts rays around the player against wall colliders, then draws a
/// darkness mesh over everything outside the visible area. The mesh lives on a horizontal plane
/// above the walls; each ground point is projected along the camera ray onto that plane, so the
/// darkness lines up with the ground as seen from the (moving) follow camera.
/// </summary>
public class VisionMask : MonoBehaviour
{
    public static VisionMask I { get; private set; }

    public Transform target;
    public LayerMask blockers;
    public Material material;
    [Tooltip("Fully clear within this distance.")] public float clearRadius = 6.5f;
    [Tooltip("Fully dark beyond this distance.")] public float darkRadius = 9.5f;
    public float wallPad = 1.0f;
    public int rays = 240;
    public float planeHeight = 4.5f;
    public float referenceHeight = 0.8f;
    public float farRadius = 250f;
    public Color darkness = new Color(0.01f, 0.01f, 0.02f, 1f);

    Mesh mesh;
    Vector3[] verts;
    Color[] colors;
    float[] hits;
    GameObject maskObject;

    void Awake()
    {
        I = this;
        mesh = new Mesh { name = "VisionDarkness" };
        mesh.MarkDynamic();
        verts = new Vector3[rays * 3];
        colors = new Color[rays * 3];
        hits = new float[rays];
        var tris = new int[rays * 12];
        for (int i = 0; i < rays; i++)
        {
            int a = i * 3, b = ((i + 1) % rays) * 3, t = i * 12;
            // ring 0-1
            tris[t + 0] = a; tris[t + 1] = b; tris[t + 2] = a + 1;
            tris[t + 3] = a + 1; tris[t + 4] = b; tris[t + 5] = b + 1;
            // ring 1-2
            tris[t + 6] = a + 1; tris[t + 7] = b + 1; tris[t + 8] = a + 2;
            tris[t + 9] = a + 2; tris[t + 10] = b + 1; tris[t + 11] = b + 2;
        }
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);

        maskObject = new GameObject("VisionDarkness", typeof(MeshFilter), typeof(MeshRenderer));
        maskObject.layer = gameObject.layer;
        maskObject.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = maskObject.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    void OnEnable() { RenderPipelineManager.beginCameraRendering += OnBeginCamera; if (maskObject) maskObject.SetActive(true); }
    void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnBeginCamera; if (maskObject) maskObject.SetActive(false); }
    void OnDestroy() { if (I == this) I = null; if (maskObject) Destroy(maskObject); }

    void LateUpdate()
    {
        if (!target) return;
        Vector3 origin = target.position; origin.y = referenceHeight;
        for (int i = 0; i < rays; i++)
        {
            float a = i * Mathf.PI * 2f / rays;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            hits[i] = Physics.Raycast(origin, dir, out var hit, darkRadius, blockers, QueryTriggerInteraction.Ignore)
                ? hit.distance : float.PositiveInfinity;
        }
    }

    void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
    {
        if (!target || cam != Camera.main) return;
        Vector3 c = cam.transform.position;
        Vector3 p0 = target.position; p0.y = referenceHeight;
        float denom = c.y - referenceHeight;
        if (denom <= 0.1f) return;
        float k = (planeHeight - referenceHeight) / denom;

        for (int i = 0; i < rays; i++)
        {
            float a = i * Mathf.PI * 2f / rays;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            float h = hits[i];
            float r0 = Mathf.Min(h + wallPad, clearRadius);
            float r1 = Mathf.Max(r0 + 0.4f, Mathf.Min(h + wallPad + 0.8f, darkRadius));
            SetVert(i * 3 + 0, p0 + dir * r0, c, k, 0f);
            SetVert(i * 3 + 1, p0 + dir * r1, c, k, 1f);
            SetVert(i * 3 + 2, p0 + dir * farRadius, c, k, 1f);
        }
        mesh.vertices = verts;
        mesh.colors = colors;
    }

    void SetVert(int idx, Vector3 ground, Vector3 cam, float k, float alpha)
    {
        verts[idx] = ground + (cam - ground) * k;
        var col = darkness; col.a *= alpha;
        colors[idx] = col;
    }

    public void SetVisible(bool on) { if (maskObject) maskObject.SetActive(on); }
}
