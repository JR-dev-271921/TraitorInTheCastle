using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Imports the Blender castle kit and builds its materials and prefabs. Run with:
///   unity command script run --file AgentScripts/CastleKitSetup.cs --entry CastleKitSetup.Run
/// Models: Assets/Models/CastleKit/*.fbx (exported from E:\UnityProjects\Art\CastleKit.blend)
/// Prefabs: Assets/Prefabs/CastleKit/*.prefab, plus the reusable Assets/Prefabs/FX/Fire.prefab.
/// </summary>
public static class CastleKitSetup
{
    const string ModelDir = "Assets/Models/CastleKit";
    const string PrefabDir = "Assets/Prefabs/CastleKit";
    const string FxDir = "Assets/Prefabs/FX";
    const string PalettePath = "Assets/Textures/CastlePalette.png";
    public const string KitMatPath = "Assets/Materials/CastleKit.mat";
    public const string FlameMatPath = "Assets/Materials/FX_FireFlame.mat";
    public const string KitDarkMatPath = "Assets/Materials/CastleKit_Dark.mat";
    public const string KitFlatMatPath = "Assets/Materials/KitStoneFlat.mat";
    public const string FirePrefabPath = FxDir + "/Fire.prefab";
    const int WallLayer = 8;

    const StaticEditorFlags EnvStatic = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

    public static string Run()
    {
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(FxDir);
        SetupPalette();
        var kitMat = SetupKitMaterial();
        SetupVariantMaterials(kitMat);
        var flameMat = SetupFlameMaterial();
        SetupModelImports();
        var fire = BuildFirePrefab(flameMat);

        var log = new System.Text.StringBuilder();
        // name, layer, static, colliders
        Piece("Wall_Straight", kitMat, WallLayer, true, log, go => Box(go, new Vector3(2f, 1.75f, 0), new Vector3(4f, 3.5f, 0.6f)));
        Piece("Wall_Short", kitMat, WallLayer, true, log, go => Box(go, new Vector3(1f, 1.75f, 0), new Vector3(2f, 3.5f, 0.6f)));
        Piece("Wall_Corner", kitMat, WallLayer, true, log, go =>
        {
            Box(go, new Vector3((4f - 0.37f) / 2f, 1.75f, 0), new Vector3(4.37f, 3.5f, 0.74f));
            Box(go, new Vector3(0, 1.75f, (4f + 0.37f) / 2f), new Vector3(0.6f, 3.5f, 4f - 0.37f));
        });
        Piece("Wall_CornerPost", kitMat, WallLayer, true, log, go => Box(go, new Vector3(0, 1.8f, 0), new Vector3(0.74f, 3.6f, 0.74f)));
        Piece("Wall_Doorway", kitMat, WallLayer, true, log, go =>
        {
            Box(go, new Vector3(0.5f, 1.75f, 0), new Vector3(1f, 3.5f, 0.6f));
            Box(go, new Vector3(3.5f, 1.75f, 0), new Vector3(1f, 3.5f, 0.6f));
            Box(go, new Vector3(2f, 3.05f, 0), new Vector3(2f, 0.9f, 0.6f));
        });
        Piece("Wall_Window", kitMat, WallLayer, true, log, go => Box(go, new Vector3(2f, 1.75f, 0), new Vector3(4f, 3.5f, 0.6f)));
        Piece("Wall_Archway_Wide", kitMat, WallLayer, true, log, go =>
        {
            Box(go, new Vector3(0.5f, 2.1f, 0), new Vector3(1f, 4.2f, 0.6f));
            Box(go, new Vector3(5.5f, 2.1f, 0), new Vector3(1f, 4.2f, 0.6f));
            Box(go, new Vector3(3f, 3.6f, 0), new Vector3(4f, 1.2f, 0.6f));
        });
        Piece("Gate_Portcullis", kitMat, 0, true, log, go => Box(go, new Vector3(0, 1.5f, 0), new Vector3(3.9f, 3f, 0.15f)));
        Piece("Floor_Stone", kitMat, 0, true, log, go => Box(go, new Vector3(2f, -0.05f, 2f), new Vector3(4f, 0.1f, 4f)));
        Piece("Floor_Wood", kitMat, 0, true, log, go => Box(go, new Vector3(2f, -0.05f, 2f), new Vector3(4f, 0.1f, 4f)));
        Piece("Pillar_Stone", kitMat, 0, true, log, go =>
        {
            var c = go.AddComponent<CapsuleCollider>(); c.center = new Vector3(0, 1.75f, 0); c.radius = 0.42f; c.height = 3.5f;
        });
        Piece("Well_Courtyard", kitMat, 0, true, log, go =>
        {
            // Tall capsule so its straight part covers the whole ring from the floor up.
            var c = go.AddComponent<CapsuleCollider>(); c.center = new Vector3(0, 1f, 0); c.radius = 1.62f; c.height = 6f;
        });
        Piece("Torch_Sconce", kitMat, 0, true, log, go =>
        {
            // Swap the raw flame mesh for the reusable Fire prefab (flame shader + embers + baked light).
            var raw = go.transform.Find("Torch_Flame");
            var at = raw ? raw.localPosition : new Vector3(0, 0.88f, 0.3f);
            if (raw) Object.DestroyImmediate(raw.gameObject);
            var f = (GameObject)PrefabUtility.InstantiatePrefab(fire, go.transform);
            f.transform.localPosition = at;
            f.transform.localRotation = Quaternion.identity;
            f.transform.localScale = Vector3.one * 1.25f; // reads better from the top-down camera
        });
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // ------------------------------------------------------------------ assets

    static void SetupPalette()
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(PalettePath);
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.mipmapEnabled = false;          // UVs sit in the middle of flat swatches: no mips needed
        ti.filterMode = FilterMode.Point;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.Uncompressed; // 64x64: 16 KB, keeps swatches exact
        ti.alphaSource = TextureImporterAlphaSource.None;
        ti.SaveAndReimport();
    }

    static Material SetupKitMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(KitMatPath);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, KitMatPath); }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.12f);
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Dungeon tint of the kit material, and a flat stone colour for leftover greybox boxes (foundations, dais, merlons).</summary>
    static void SetupVariantMaterials(Material kit)
    {
        var dark = AssetDatabase.LoadAssetAtPath<Material>(KitDarkMatPath);
        if (!dark) { dark = new Material(kit); AssetDatabase.CreateAsset(dark, KitDarkMatPath); }
        dark.CopyPropertiesFromMaterial(kit);
        dark.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.66f));
        EditorUtility.SetDirty(dark);
        var flat = AssetDatabase.LoadAssetAtPath<Material>(KitFlatMatPath);
        if (!flat) { flat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(flat, KitFlatMatPath); }
        flat.SetColor("_BaseColor", new Color(0x77 / 255f, 0x71 / 255f, 0x6b / 255f));
        flat.SetFloat("_Smoothness", 0.12f);
        flat.enableInstancing = true;
        EditorUtility.SetDirty(flat);
    }

    static Material SetupFlameMaterial()
    {
        var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Fire/FireFlame.shadergraph");
        var m = AssetDatabase.LoadAssetAtPath<Material>(FlameMatPath);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, FlameMatPath); }
        m.shader = sh;
        m.SetColor("_ColorBase", new Color(1f, 0.42f, 0.08f));
        m.SetColor("_ColorTip", new Color(1f, 0.86f, 0.32f));
        m.SetFloat("_Intensity", 1.6f);
        m.SetFloat("_Sway", 0.035f);
        m.SetFloat("_Speed", 1f);
        m.SetFloat("_FlameHeight", 0.41f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void SetupModelImports()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;   // no normal maps
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
            mi.generateSecondaryUV = true;                     // lightmap UVs (UV0 is the palette)
            mi.secondaryUVHardAngle = 88f;
            mi.secondaryUVPackMargin = 8f;
            mi.SaveAndReimport();
        }
    }

    // ------------------------------------------------------------------ Fire (reusable)

    /// <summary>Flame (shader-animated mesh) + embers (near the player, night only) + baked night light, run by TorchSconce.</summary>
    static GameObject BuildFirePrefab(Material flameMat)
    {
        var flameMesh = AssetDatabase.LoadAllAssetsAtPath($"{ModelDir}/Torch_Sconce.fbx");
        Mesh mesh = null;
        foreach (var o in flameMesh) if (o is Mesh m && m.name == "Torch_Flame") mesh = m;

        var root = new GameObject("Fire");
        var sc = root.AddComponent<TorchSconce>();

        var flame = new GameObject("Flame");
        flame.transform.SetParent(root.transform, false);
        flame.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = flame.AddComponent<MeshRenderer>();
        mr.sharedMaterial = flameMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        sc.flame = flame;

        var embers = new GameObject("Embers");
        embers.transform.SetParent(root.transform, false);
        embers.transform.localPosition = new Vector3(0, 0.25f, 0);
        var ps = embers.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.duration = 2f;
        main.maxParticles = 8;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.45f, 0.1f));
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy; // braziers / lamps scale the whole Fire
        var em = ps.emission; em.rateOverTime = 5f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = 0.05f;
        shape.rotation = new Vector3(-90f, 0, 0);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.8f; noise.quality = ParticleSystemNoiseQuality.Low;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.3f));
        var pr = embers.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FX_FireParticle.mat");
        pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        pr.lightProbeUsage = LightProbeUsage.Off; pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        embers.SetActive(false);   // TorchSconce turns it on only near the player at night
        sc.fire = ps;

        var lightGo = new GameObject("Baked Light");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 0.3f, 0.25f);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point; l.range = 8f; l.intensity = 2.2f; l.color = new Color(1f, 0.6f, 0.28f);
        l.shadows = LightShadows.Hard; l.lightmapBakeType = LightmapBakeType.Baked;
        sc.bakedLight = l;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, FirePrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------------------------ kit prefabs

    static void Piece(string name, Material mat, int layer, bool isStatic, System.Text.StringBuilder log, System.Action<GameObject> setup)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{name}.fbx");
        var go = (GameObject)Object.Instantiate(model);
        go.name = name;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.gameObject.layer = layer;
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(r.gameObject, EnvStatic);
        }
        setup(go);
        int tris = 0;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh) tris += (int)mf.sharedMesh.GetIndexCount(0) / 3;
        PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        log.AppendLine($"{name}: prefab ok, {tris} tris");
    }

    static void Box(GameObject go, Vector3 center, Vector3 size)
    {
        var b = go.AddComponent<BoxCollider>(); b.center = center; b.size = size;
    }
}
