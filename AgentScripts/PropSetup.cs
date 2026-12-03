using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Imports a prop batch exported from Blender (E:\UnityProjects\Art\Props\batch*.py) and builds its prefabs:
///  - textures (Assets/Textures/Props): mipmaps, ASTC 6x6 on Android/iOS, max 1024/2048
///  - one URP Lit material per atlas (Assets/Materials/Props), GPU instancing on, emission map for glass/fire
///  - models: no imported materials, mesh compression, Read/Write off, lightmap UVs for static pieces
///  - prefabs (Assets/Prefabs/Props/&lt;Batch&gt;): LOD Group transitions, simple box/capsule colliders, static flags
///    (movable parts such as doors, portcullis and gate leaves are not static), Fire on torch sockets.
/// Run: unity command script run --file AgentScripts/PropSetup.cs --entry PropSetup.Batch1
/// </summary>
public static class PropSetup
{
    const string TexDir = "Assets/Textures/Props";
    const string MatDir = "Assets/Materials/Props";
    static readonly string[] Movable = { "DoorL", "DoorR", "Portcullis", "Leaf", "GateL", "GateR", "Bell", "Door", "Lid", "Bellows", "Wheel", "Bells", "Banner" };

    public static string Batch1()
    {
        var mat = AtlasMaterial("M_ArchTrim", "Arch_Trim", 1024, 2.5f);
        var flat = AtlasMaterial("M_ArchTrim_Flat", "Arch_Trim", 1024, 0f);     // floors + carpets: no outline at tile seams
        return Batch("Batch1_Architecture", mat, flat);
    }

    // Batches 2-6 share ONE 2048 prop atlas (one material: every room prop batches together)
    public static string Run(string batch)
    {
        AssetDatabase.Refresh();
        var mat = AtlasMaterial("M_Props", "Atlas_Props", 2048, 2.5f);
        var flat = AtlasMaterial("M_Props_Flat", "Atlas_Props", 2048, 0f);
        return Batch(batch, mat, flat);
    }

    /// <summary>Batch 7 (lush foliage): TITC/ToonFoliage material on Atlas_Foliage, probe-lit (not lightmapped).</summary>
    public static string Foliage()
    {
        AssetDatabase.Refresh();
        var p = $"{TexDir}/Atlas_Foliage.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true;
        ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f;
        ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 1024; ti.isReadable = false; ti.anisoLevel = 2;
        foreach (var plat in new[] { "Android", "iPhone" })
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = plat, overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
        ti.SaveAndReimport();
        string mp = $"{MatDir}/M_Foliage.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        var sh = Shader.Find("TITC/ToonFoliage");
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, mp); }
        m.shader = sh;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(p));
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return Batch("Batch7_Foliage", m, m);
    }

    // ------------------------------------------------------------------ material + textures
    static Material AtlasMaterial(string name, string tex, int maxSize, float outline)
    {
        Directory.CreateDirectory(MatDir);
        foreach (var suf in new[] { "Albedo", "Emission" })
        {
            var p = $"{TexDir}/{tex}_{suf}.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            if (ti == null) continue;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;   // a = 0.5 marks glow
            ti.mipmapEnabled = true;
            ti.isReadable = false;
            ti.anisoLevel = 2;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;   // trim strips tile along U only
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.Compressed;
            foreach (var plat in new[] { "Android", "iPhone" })
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = plat, overridden = true, maxTextureSize = maxSize, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
        }
        string mp = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        var shader = Shader.Find("TITC/ToonProp");
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, mp); }
        m.shader = shader;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{tex}_Albedo.png"));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_OutlineWidth", outline);
        m.SetFloat("_ShadeStrength", 0.3f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ models + prefabs
    static string Batch(string batch, Material mat, Material flat)
    {
        string modelDir = $"Assets/Models/Props/{batch}";
        string prefabDir = $"Assets/Prefabs/Props/{batch}";
        Directory.CreateDirectory(prefabDir);
        var log = new List<string>();
        var fire = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FX/Fire.prefab");
        foreach (var path in Directory.GetFiles(modelDir, "*.fbx").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importBlendShapes = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false; mi.importLights = false;
            mi.generateSecondaryUV = !path.Contains("/LT_");          // foliage is probe-lit, no lightmap UVs
            mi.SaveAndReimport();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            string name = model.name;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            int tris = 0;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = name.Contains("Floor_") || name.Contains("Carpet") || name.Contains("Rug") ? flat : mat;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                var mf = r.GetComponent<MeshFilter>();
                if (r.name.EndsWith("_LOD0") && mf) tris += mf.sharedMesh.triangles.Length / 3;
            }
            // LOD transitions (screen height): big pieces keep detail longer; Low tier shortens them via lodBias
            var lg = inst.GetComponent<LODGroup>();
            if (lg)
            {
                var lods = lg.GetLODs();
                float[] h = lods.Length >= 3 ? new[] { 0.22f, 0.07f, 0.008f } : new[] { 0.12f, 0.01f };
                for (int i = 0; i < lods.Length && i < h.Length; i++) lods[i].screenRelativeTransitionHeight = h[i];
                lg.SetLODs(lods);
                lg.fadeMode = LODFadeMode.None;
            }
            // static flags (not on movable parts)
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                bool movable = Movable.Any(m => t.name.EndsWith("_" + m)) || name.Contains("Drawbridge") || name.StartsWith("LV_") || name.StartsWith("VC_");
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, movable ? 0 : name.StartsWith("LT_")
                    ? StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic          // foliage: light probes, not lightmaps
                    : StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic |
                      StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            }
            if (name.StartsWith("LV_") || name.StartsWith("VC_"))
            {
                // animals + ceremony props: parts named by role ("Head", "Tail", "Jaw", "WingL", ...), animated by script; no colliders
                foreach (Transform c in inst.transform)
                    if (!c.name.Contains("_LOD") && c.name.StartsWith(name + "_")) c.name = c.name.Substring(name.Length + 1);
            }
            else             AddColliders(inst, name);
            // sockets
            var flame = inst.transform.Find("FlameSocket");
            if (flame && fire)
            {
                var f = (GameObject)PrefabUtility.InstantiatePrefab(fire, flame);
                f.transform.localPosition = Vector3.zero;
                f.transform.rotation = Quaternion.identity;
                f.transform.localScale = Vector3.one * 0.8f;
            }
            var smoke = inst.transform.Find("SmokeSocket");
            if (smoke) Smoke(smoke);
            PrefabUtility.SaveAsPrefabAsset(inst, $"{prefabDir}/{name}.prefab");
            Object.DestroyImmediate(inst);
            log.Add($"{name}: {tris} tris");
        }
        AssetDatabase.SaveAssets();
        return $"{batch}: {log.Count} prefabs\n" + string.Join("\n", log);
    }

    /// <summary>Simple colliders in prefab space (Unity = Blender (x, z, y)). Openings get piers + lintel boxes.</summary>
    static void AddColliders(GameObject go, string name)
    {
        void Box(Vector3 min, Vector3 max, Transform on = null)
        {
            var b = (on ? on.gameObject : go).AddComponent<BoxCollider>();
            b.center = (min + max) / 2; b.size = max - min;
        }
        void Cap(Vector3 c, float r, float h)
        {
            var cc = go.AddComponent<CapsuleCollider>();
            cc.center = c + Vector3.up * h / 2; cc.radius = r; cc.height = h; cc.direction = 1;
        }
        switch (name)
        {
            case "Arch_Wall_Doorway":
                Box(new Vector3(0, 0, -0.3f), new Vector3(1.1f, 3f, 0.3f)); Box(new Vector3(2.9f, 0, -0.3f), new Vector3(4, 3f, 0.3f));
                Box(new Vector3(1.1f, 2.6f, -0.3f), new Vector3(2.9f, 3f, 0.3f)); return;
            case "Arch_GreatHall_Archway":
                Box(new Vector3(0, 0, -0.5f), new Vector3(1.4f, 5f, 0.5f)); Box(new Vector3(4.6f, 0, -0.5f), new Vector3(6, 5f, 0.5f));
                Box(new Vector3(1.4f, 4.1f, -0.5f), new Vector3(4.6f, 5f, 0.5f)); return;
            case "Arch_Gatehouse":
                Box(new Vector3(-2.2f, 0, -2), new Vector3(-1.3f, 6f, 2)); Box(new Vector3(1.3f, 0, -2), new Vector3(2.2f, 6f, 2));
                Box(new Vector3(-1.3f, 3.7f, -2), new Vector3(1.3f, 6f, 2));
                Cap(new Vector3(-2.95f, 0, -0.6f), 1.3f, 6.5f); Cap(new Vector3(2.95f, 0, -0.6f), 1.3f, 6.5f); return;
            case "Arch_Wall_Corner":
                Box(new Vector3(-0.45f, 0, -0.45f), new Vector3(3, 3.1f, 0.45f)); Box(new Vector3(-0.45f, 0, 0.45f), new Vector3(0.45f, 3.1f, 3)); return;
            case "Arch_Tower_Round": Cap(Vector3.zero, 1.95f, 11f); return;
            case "Arch_Stairs_Spiral": Cap(Vector3.zero, 1.2f, 4f); return;
            case "Arch_Pillar_Stone": Cap(Vector3.zero, 0.5f, 3.9f); return;
            case "Arch_Carpet_Runner": case "Arch_Torch_Sconce": return;                 // flat / wall-mounted
            case "CY_TreeOak": Cap(Vector3.zero, 0.35f, 3f); return;
            case "LT_TreeOak": case "LT_TreePine": Cap(Vector3.zero, 0.32f, 3f); return;   // trunk only: walk under the canopy
            case "LT_TreeRound": Cap(Vector3.zero, 0.25f, 2.4f); return;                        // trunk only: walk under the canopy
            case "CY_TreePine": Cap(Vector3.zero, 0.3f, 2f); return;
            case "CY_GrassTufts": case "CY_FlowerPots": case "CY_LampPost": return;
            case "DU_Cobweb": case "DU_Bones": case "HG_Trellis": case "WT_Flagpole": case "WT_Spyglass": return;
            case "HG_Pond": Cap(new Vector3(0, -0.5f, 0), 2.0f, 0.8f); return;
            case "LI_Ladder": case "LI_CandleStand": case "TR_CoinPiles": case "TR_GemSacks": case "AR_RoundShields": return;
            case "GH_Chandelier": case "GH_Tapestry": case "GH_Banners": case "GH_WallShields": case "GH_LongCarpet": case "KI_SausageHerbs": case "KI_Broom": return;   // hung on walls / ceiling / flat
            case "CY_WashingLine": Box(new Vector3(-1.5f, 0, -0.06f), new Vector3(-1.4f, 2, 0.06f)); Box(new Vector3(1.4f, 0, -0.06f), new Vector3(1.5f, 2, 0.06f)); return;
            case "Arch_Door_Wood":
                Box(new Vector3(-0.75f, 0, -0.15f), new Vector3(-0.6f, 2.35f, 0.15f)); Box(new Vector3(0.6f, 0, -0.15f), new Vector3(0.75f, 2.35f, 0.15f));
                var leaf = go.transform.Find("Arch_Door_Wood_Leaf");
                if (leaf) { var b = leaf.gameObject.AddComponent<BoxCollider>(); b.center = new Vector3(-0.6f, 1.1f, 0); b.size = new Vector3(1.2f, 2.2f, 0.12f); }
                return;
            case "Arch_Gate_Iron":
                Box(new Vector3(-1.37f, 0, -0.12f), new Vector3(-1.13f, 3.4f, 0.12f)); Box(new Vector3(1.13f, 0, -0.12f), new Vector3(1.37f, 3.4f, 0.12f));
                foreach (var s in new[] { "GateL", "GateR" })
                {
                    var g = go.transform.Find("Arch_Gate_Iron_" + s);
                    if (!g) continue;
                    var b = g.gameObject.AddComponent<BoxCollider>(); b.center = new Vector3(0, 1.4f, 0); b.size = new Vector3(2.2f, 2.8f, 0.1f);
                    b.center = new Vector3(s == "GateL" ? -0.55f : 0.55f, 1.4f, 0);
                }
                return;
        }
        // default: one box around LOD0
        var lod0 = go.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name.EndsWith("_LOD0"));
        if (!lod0) return;
        var mb = lod0.GetComponent<MeshFilter>().sharedMesh.bounds;
        var bb = new Bounds(lod0.transform.TransformPoint(mb.center), Vector3.zero);
        foreach (var c in new[] { mb.min, mb.max, new Vector3(mb.min.x, mb.min.y, mb.max.z), new Vector3(mb.max.x, mb.max.y, mb.min.z) })
            bb.Encapsulate(lod0.transform.TransformPoint(c));
        var col = go.AddComponent<BoxCollider>();
        col.center = go.transform.InverseTransformPoint(bb.center); col.size = bb.size;
    }

    static void Smoke(Transform at)
    {
        var go = new GameObject("Smoke");
        go.transform.SetParent(at, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.startLifetime = 3f; main.startSpeed = 0.5f; main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startColor = new Color(0.86f, 0.84f, 0.92f, 0.8f); main.maxParticles = 12; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 3f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.1f;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.8f));
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0, 1) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ThroneRoom/FX_Dot.mat");
        r.shadowCastingMode = ShadowCastingMode.Off;
    }
}
