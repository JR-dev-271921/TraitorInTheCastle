using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Placeholder props for the ceremony built from primitives with the TITC/Knight toon material (flat colour + navy
/// outline, per Docs/ArtStyle.md). One material per colour (cached, SRP-batcher friendly) and one outline-baked mesh
/// per primitive. Swap in final models later: every prop is created by a named builder method in the acts.
/// </summary>
public static class Props
{
    static Material toonBase, unlitBase;
    static readonly Dictionary<Color32, Material> toon = new Dictionary<Color32, Material>();
    static readonly Dictionary<Color32, Material> unlit = new Dictionary<Color32, Material>();
    static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();

    // palette (ArtStyle: warm wood, iron, gold, cloth)
    public static readonly Color Wood = Candy.H("b97a45"), WoodDark = Candy.H("7a4a26"), WoodLight = Candy.H("d9a066"),
        Iron = Candy.H("4a4858"), IronLight = Candy.H("8a8a9a"), Gold = Candy.H("ffc83d"), Red = Candy.H("e8343f"),
        Green = Candy.H("31c26b"), CrocGreen = Candy.H("5fae3c"), Bear = Candy.H("8a5a34"), Stone = Candy.H("a89c8e"),
        White = Candy.H("f4f1ea"), Black = Candy.H("1a1726"), Water = Candy.H("3f9be0"), Rope = Candy.H("d8b77a");

    public static void Init(Material toonMat, Material unlitMat)
    {
        if (toonBase != toonMat) { toon.Clear(); toonBase = toonMat; }
        if (unlitBase != unlitMat) { unlit.Clear(); unlitBase = unlitMat; }
    }

    public static Material Mat(Color c)
    {
        Color32 k = c;
        if (toon.TryGetValue(k, out var m) && m) return m;
        m = new Material(toonBase) { name = "Prop " + ColorUtility.ToHtmlStringRGB(c) };
        m.SetColor("_BaseColor", c);
        toon[k] = m;
        return m;
    }

    public static Material Glow(Color c)
    {
        Color32 k = c;
        if (unlit.TryGetValue(k, out var m) && m) return m;
        m = new Material(unlitBase) { name = "Glow " + ColorUtility.ToHtmlStringRGB(c) };
        m.SetColor("_BaseColor", c);
        unlit[k] = m;
        return m;
    }

    static Mesh MeshOf(PrimitiveType t)
    {
        if (meshes.TryGetValue(t, out var m) && m) return m;
        var tmp = GameObject.CreatePrimitive(t);
        m = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
        m.name = t + " (outline)";
        Object.Destroy(tmp);
        OutlineNormals.Bake(m);
        meshes[t] = m;
        return m;
    }

    public static Transform Group(Transform parent, string name, Vector3 localPos = default, Vector3? euler = null)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
        return t;
    }

    public static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color c, Vector3? euler = null, string name = null, bool glow = false)
    {
        var go = new GameObject(name ?? type.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
        var t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
        t.localScale = scale;
        go.GetComponent<MeshFilter>().sharedMesh = MeshOf(type);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = glow ? Glow(c) : Mat(c);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return t;
    }

    public static Transform Box(Transform p, Vector3 pos, Vector3 size, Color c, Vector3? euler = null, string name = null) => Part(p, PrimitiveType.Cube, pos, size, c, euler, name);
    public static Transform Ball(Transform p, Vector3 pos, Vector3 size, Color c, Vector3? euler = null, string name = null) => Part(p, PrimitiveType.Sphere, pos, size, c, euler, name);
    /// <summary>Cylinder: size = (diameter, length, diameter); Unity's cylinder is 2 m tall, so y is halved here.</summary>
    public static Transform Cyl(Transform p, Vector3 pos, Vector3 size, Color c, Vector3? euler = null, string name = null) =>
        Part(p, PrimitiveType.Cylinder, pos, new Vector3(size.x, size.y * 0.5f, size.z), c, euler, name);
    public static Transform Eye(Transform p, Vector3 pos, float size, Color c) => Part(p, PrimitiveType.Sphere, pos, Vector3.one * size, c, null, "Eye", true);

    // ------------------------------------------------------------------ shared composite props

    /// <summary>Cartoon crocodile (about 3 m long), facing +Z. Child "Jaw" opens around X.</summary>
    public static Transform Croc(Transform parent, Vector3 pos)
    {
        var root = Group(parent, "Croc", pos);
        Box(root, new Vector3(0, 0, -0.2f), new Vector3(0.9f, 0.45f, 2f), CrocGreen);
        Box(root, new Vector3(0, -0.05f, -1.6f), new Vector3(0.45f, 0.3f, 1.2f), CrocGreen, new Vector3(-6, 0, 0));
        Box(root, new Vector3(0, 0.05f, 1.15f), new Vector3(0.7f, 0.22f, 1.0f), CrocGreen);
        var jaw = Group(root, "Jaw", new Vector3(0, -0.06f, 0.7f));
        Box(jaw, new Vector3(0, -0.06f, 0.45f), new Vector3(0.62f, 0.16f, 0.95f), Candy.H("4f9631"));
        for (int i = 0; i < 4; i++)
        {
            Box(root, new Vector3(-0.25f + 0.17f * i, -0.08f, 1.55f), new Vector3(0.07f, 0.12f, 0.07f), White);
        }
        foreach (float x in new[] { -0.22f, 0.22f })
        {
            Ball(root, new Vector3(x, 0.32f, 0.55f), new Vector3(0.28f, 0.28f, 0.28f), White);
            Ball(root, new Vector3(x, 0.36f, 0.66f), new Vector3(0.12f, 0.14f, 0.1f), Black);
        }
        for (int i = 0; i < 5; i++) Box(root, new Vector3(0, 0.26f, -1.0f + i * 0.4f), new Vector3(0.18f, 0.14f, 0.18f), Candy.H("4f9631"), new Vector3(0, 45, 0));
        return root;
    }

    /// <summary>Wooden barrel (1.2 m), pivot at its centre.</summary>
    public static Transform Barrel(Transform parent, Vector3 pos)
    {
        var root = Group(parent, "Barrel", pos);
        Cyl(root, Vector3.zero, new Vector3(1.0f, 1.2f, 1.0f), Wood);
        Cyl(root, Vector3.zero, new Vector3(1.12f, 0.3f, 1.12f), Wood);
        foreach (float y in new[] { -0.42f, 0.42f }) Cyl(root, new Vector3(0, y, 0), new Vector3(1.06f, 0.1f, 1.06f), Iron);
        return root;
    }

    /// <summary>Small fish (orange, 0.5 m) along +Z.</summary>
    public static Transform Fish(Transform parent, Vector3 pos)
    {
        var root = Group(parent, "Fish", pos);
        Ball(root, Vector3.zero, new Vector3(0.22f, 0.3f, 0.5f), Candy.H("ff8a24"));
        Box(root, new Vector3(0, 0, -0.3f), new Vector3(0.04f, 0.28f, 0.2f), Candy.H("ff6a1a"), new Vector3(45, 0, 0));
        Ball(root, new Vector3(0.08f, 0.05f, 0.15f), Vector3.one * 0.07f, Black);
        return root;
    }

    /// <summary>A crow (dark body + flapping wings "WingL"/"WingR").</summary>
    public static Transform Crow(Transform parent, Vector3 pos)
    {
        var root = Group(parent, "Crow", pos);
        Ball(root, Vector3.zero, new Vector3(0.28f, 0.26f, 0.5f), Black);
        Ball(root, new Vector3(0, 0.1f, 0.28f), Vector3.one * 0.2f, Black);
        Box(root, new Vector3(0, 0.08f, 0.42f), new Vector3(0.06f, 0.06f, 0.14f), Gold);
        var wl = Group(root, "WingL", new Vector3(-0.12f, 0.05f, 0));
        Box(wl, new Vector3(-0.3f, 0, 0), new Vector3(0.6f, 0.04f, 0.3f), Black);
        var wr = Group(root, "WingR", new Vector3(0.12f, 0.05f, 0));
        Box(wr, new Vector3(0.3f, 0, 0), new Vector3(0.6f, 0.04f, 0.3f), Black);
        return root;
    }

    /// <summary>Wooden trapdoor leaf hinged on its -Z edge (child "Leaf" rotates around X).</summary>
    public static Transform Trapdoor(Transform parent, Vector3 pos, float size)
    {
        var root = Group(parent, "Trapdoor", pos);
        Box(root, new Vector3(0, 0.005f, 0), new Vector3(size, 0.02f, size), Black, null, "Hole");
        var leaf = Group(root, "Leaf", new Vector3(0, 0.03f, -size / 2f));
        Box(leaf, new Vector3(0, 0, size / 2f), new Vector3(size * 0.98f, 0.06f, size * 0.98f), Wood);
        foreach (float x in new[] { -0.3f, 0.3f }) Box(leaf, new Vector3(x * size, 0.035f, size / 2f), new Vector3(0.08f, 0.02f, size * 0.95f), Iron);
        return root;
    }

    public static void SetActiveChildren(Transform root, bool on) { if (root) root.gameObject.SetActive(on); }
}
