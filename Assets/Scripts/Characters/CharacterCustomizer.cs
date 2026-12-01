using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dresses a Sallet Knight: player colour plus one cosmetic per slot (helmet, top, bottom, item).
/// The knight and all its cosmetics share ONE material instance (TITC/Knight) so a knight is a single
/// SRP batch; the player colour is just that material's _BaseColor.
/// </summary>
[DisallowMultipleComponent]
public class CharacterCustomizer : MonoBehaviour
{
    public CosmeticLibrary library;
    public Material baseMaterial;
    public Color playerColor = new Color(0.18f, 0.48f, 0.94f);

    [Header("Equipped (cosmetic ids, empty = none)")]
    public string helmet;
    public string top;
    public string bottom;
    public string item;

    [Header("Rig")]
    public Transform plumeBone;
    public Renderer[] baseRenderers;

    Material mat;
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly Dictionary<string, Transform> sockets = new Dictionary<string, Transform>();
    bool hidePlume;

    /// <summary>This knight's own material instance (null outside Play mode).</summary>
    public Material Material { get { EnsureMaterial(); return mat; } }
    public Color PlayerColor => playerColor;

    void Awake() => Apply();

    void OnDestroy()
    {
        if (mat) Destroy(mat);
    }

    void EnsureMaterial()
    {
        if (mat || !baseMaterial) return;
        if (!Application.isPlaying)
        {
            // Edit mode (setup scripts): keep the shared asset so nothing unsaved ends up referenced by a scene.
            foreach (var r in baseRenderers) if (r) r.sharedMaterial = baseMaterial;
            return;
        }
        mat = new Material(baseMaterial) { name = baseMaterial.name + " (" + name + ")" };
        mat.color = playerColor;
        foreach (var r in baseRenderers) if (r) r.sharedMaterial = mat;
    }

    /// <summary>Tint only (e.g. greyed out when knocked out). Does not change the remembered player colour.</summary>
    public void SetTint(Color c) { if (Material) mat.color = c; }

    public void SetColor(Color c)
    {
        playerColor = c;
        if (Material) mat.color = c;
    }

    public string Get(CosmeticSlot slot) => slot switch
    {
        CosmeticSlot.Helmet => helmet, CosmeticSlot.Top => top, CosmeticSlot.Bottom => bottom, _ => item
    };

    public void Set(CosmeticSlot slot, string id, bool apply = true)
    {
        switch (slot)
        {
            case CosmeticSlot.Helmet: helmet = id; break;
            case CosmeticSlot.Top: top = id; break;
            case CosmeticSlot.Bottom: bottom = id; break;
            default: item = id; break;
        }
        if (apply) Apply();
    }

    /// <summary>Random outfit: each slot is filled with probability <paramref name="chance"/>.</summary>
    public void Randomize(System.Random rng, float chance = 0.6f)
    {
        if (!library) return;
        foreach (CosmeticSlot s in System.Enum.GetValues(typeof(CosmeticSlot)))
        {
            var list = library.InSlot(s);
            Set(s, list.Count > 0 && rng.NextDouble() < chance ? list[rng.Next(list.Count)].id : "", false);
        }
        Apply();
    }

    /// <summary>(Re)builds the cosmetic meshes on the sockets.</summary>
    public void Apply()
    {
        EnsureMaterial();
        foreach (var g in spawned) Kill(g);
        spawned.Clear();
        foreach (var t in GetComponentsInChildren<Transform>(true))   // leftovers (e.g. saved in a scene)
            if (t && t.name.StartsWith(Prefix)) Kill(t.gameObject);
        hidePlume = false;
        if (!library) return;
        foreach (var id in new[] { helmet, top, bottom, item })
        {
            var c = library.Find(id);
            if (c == null) continue;
            if (c.slot == CosmeticSlot.Helmet) hidePlume = true;
            foreach (var p in c.parts)
            {
                var socket = Socket(p.socket);
                if (!socket || !p.mesh) continue;
                var go = new GameObject(Prefix + c.id, typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = gameObject.layer;
                go.transform.SetParent(socket, false);
                go.transform.localPosition = p.localPosition;
                go.transform.localRotation = p.localRotation;
                go.transform.localScale = p.localScale;
                go.GetComponent<MeshFilter>().sharedMesh = p.mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat ? mat : baseMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                spawned.Add(go);
            }
        }
        ApplyPlume();
    }

    const string Prefix = "COS_";

    static void Kill(GameObject g)
    {
        if (!g) return;
        g.SetActive(false);
        if (Application.isPlaying) Destroy(g); else DestroyImmediate(g);
    }

    Transform Socket(string socketName)
    {
        if (sockets.TryGetValue(socketName, out var t) && t) return t;
        t = FindDeep(transform, socketName);
        sockets[socketName] = t;
        return t;
    }

    static Transform FindDeep(Transform root, string n)
    {
        if (root.name == n) return root;
        foreach (Transform c in root)
        {
            var r = FindDeep(c, n);
            if (r) return r;
        }
        return null;
    }

    void ApplyPlume()
    {
        if (plumeBone) plumeBone.localScale = hidePlume ? Vector3.zero : Vector3.one;
    }

    // The Animator writes the plume bone's scale every frame; a helmet cosmetic hides it afterwards.
    void LateUpdate()
    {
        if (hidePlume) ApplyPlume();
    }
}
