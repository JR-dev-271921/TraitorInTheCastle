using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor builder for "Traitor in the Castle" (v2 layout). Run with:
///   unity command script run --file AgentScripts/BuildCastle.cs --entry BuildCastle.Build
/// Rooms and corridors are painted onto an occupancy grid; walls are generated only on
/// floor/empty edges, so rooms connect exclusively through the listed corridors.
/// </summary>
public static class BuildCastle
{
    const string ScenePath = "Assets/Scenes/Castle.unity";
    const string MatDir = "Assets/Materials";
    const int WallLayer = 8, MaskLayer = 9, CharLayer = 10, RoofLayer = 11;
    const float WallH = 3.5f, WallT = 0.5f, FloorBottom = -1.6f, WaterY = -1.0f;

    // ---------------- Grid ----------------
    const float Cell = 0.5f, MinX = -80f, MinZ = -112f;
    const int NX = 400, NZ = 420;
    static int[,] grid;

    class Region
    {
        public string name; public Material floor, wall; public bool room; public float torchSpacing;
    }
    static List<Region> regions;

    static int Paint(string name, float x0, float z0, float x1, float z1, Material floor, Material wall, bool room, float torchSpacing)
    {
        regions.Add(new Region { name = name, floor = floor, wall = wall, room = room, torchSpacing = torchSpacing });
        int id = regions.Count;
        for (int i = 0; i < NX; i++)
        {
            float cx = MinX + (i + 0.5f) * Cell;
            if (cx < x0 || cx >= x1) continue;
            for (int j = 0; j < NZ; j++)
            {
                float cz = MinZ + (j + 0.5f) * Cell;
                if (cz < z0 || cz >= z1) continue;
                if (room || grid[i, j] == 0) grid[i, j] = id;
            }
        }
        return id;
    }

    static int At(int i, int j) => i < 0 || j < 0 || i >= NX || j >= NZ ? 0 : grid[i, j];

    // =====================================================================
    public static string Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetupLayers();
        SetupRendering();
        InitFlame();
        dynamicObjects.Clear();

        grid = new int[NX, NZ];
        regions = new List<Region>();
        var castle = new GameObject("Castle").transform;

        // ---- Materials ----
        var stone = Mat("Stone", new Color(0.52f, 0.5f, 0.47f));
        var darkStone = Mat("DarkStone", new Color(0.26f, 0.24f, 0.26f));
        var cobble = Mat("Cobble", new Color(0.45f, 0.43f, 0.4f));
        var corridorFloor = Mat("CorridorFloor", new Color(0.4f, 0.37f, 0.34f));

        // ---- Rooms (x0, z0, x1, z1) ----
        var roomDefs = new (string name, float x0, float z0, float x1, float z1, Material floor, Material wall)[]
        {
            ("Courtyard",   -22, -20,  22,  20, cobble, stone),
            ("Great Hall",  -20,  34,  20,  64, Mat("HallFloor", new Color(0.42f, 0.33f, 0.26f)), stone),
            ("Kitchen",     -64,  30, -36,  56, Mat("KitchenFloor", new Color(0.55f, 0.4f, 0.28f)), stone),
            ("Library",      36,  36,  62,  58, Mat("LibraryFloor", new Color(0.35f, 0.25f, 0.2f)), stone),
            ("Treasury",     44,  72,  60,  86, Mat("TreasuryFloor", new Color(0.5f, 0.45f, 0.3f)), stone),
            ("Forge",       -64, -18, -44,   2, Mat("ForgeFloor", new Color(0.3f, 0.27f, 0.25f)), stone),
            ("Armoury",     -64, -50, -44, -30, Mat("ArmouryFloor", new Color(0.4f, 0.43f, 0.48f)), stone),
            ("Dungeon",     -68,-102, -48, -82, Mat("DungeonFloor", new Color(0.3f, 0.29f, 0.28f)), darkStone),
            ("Chapel",       36, -12,  60,  10, Mat("ChapelFloor", new Color(0.72f, 0.7f, 0.64f)), stone),
            ("Herb Garden",  72, -14,  96,  12, Mat("Grass", new Color(0.3f, 0.48f, 0.22f)), stone),
            ("Stables",     -40, -56, -14, -36, Mat("StableFloor", new Color(0.48f, 0.38f, 0.24f)), stone),
            ("Gatehouse",    -8, -46,  10, -32, cobble, stone),
            ("Watchtower",  -24, -80, -10, -68, Mat("TowerFloor", new Color(0.46f, 0.44f, 0.42f)), stone),
        };
        roomRects.Clear();
        foreach (var r in roomDefs)
        {
            roomRects[r.name] = new Rect(r.x0, r.z0, r.x1 - r.x0, r.z1 - r.z0);
            Paint(r.name, r.x0, r.z0, r.x1, r.z1, r.floor, r.wall, true, 10f);
            AddArea(castle, r.name, new Vector3((r.x0 + r.x1) / 2, 0, (r.z0 + r.z1) / 2), new Vector3(r.x1 - r.x0, 4, r.z1 - r.z0), true);
        }

        // ---- Corridors (only these connections exist) ----
        Corridor(castle, "Main Doors", 8f, corridorFloor, stone, (0, 20), (0, 34));
        Corridor(castle, "Kitchen Passage", 4f, corridorFloor, stone, (-22, 10), (-40, 10), (-40, 30));
        Corridor(castle, "Forge Passage", 4f, corridorFloor, stone, (-22, -6), (-34, -6), (-34, -10), (-44, -10));
        Corridor(castle, "Chapel Passage", 4f, corridorFloor, stone, (22, 2), (29, 2), (29, -2), (36, -2));
        Corridor(castle, "Stable Passage", 4f, corridorFloor, stone, (-10, -20), (-10, -28), (-27, -28), (-27, -36));
        Corridor(castle, "Gate Passage", 6f, cobble, stone, (1, -20), (1, -32));
        Corridor(castle, "Servants' Passage", 2.5f, corridorFloor, stone, (-36, 52), (-30, 52), (-30, 58), (-20, 58));
        Corridor(castle, "Library Passage", 4f, corridorFloor, stone, (20, 48), (28, 48), (28, 44), (36, 44));
        Corridor(castle, "Treasury Passage", 4f, corridorFloor, stone, (52, 58), (52, 64), (48, 64), (48, 72));
        Corridor(castle, "Forge-Armoury Passage", 4f, corridorFloor, stone, (-54, -18), (-54, -24), (-50, -24), (-50, -30));
        var stairs = Corridor(castle, "Dungeon Stairs", 3f, Mat("StairFloor", new Color(0.28f, 0.26f, 0.26f)), darkStone, (-56, -50), (-56, -62), (-58, -62), (-58, -82));
        var wallWalk = Corridor(castle, "Wall-walk", 3f, Mat("WallWalkFloor", new Color(0.55f, 0.53f, 0.5f)), stone, (-36, -56), (-36, -62), (-17, -62), (-17, -68));
        Corridor(castle, "Garden Gate", 4f, corridorFloor, stone, (60, -4), (66, -4), (66, 2), (72, 2));

        BuildFloorsAndWalls(castle);
        BuildRoofs(castle);
        StairSteps(castle, stairs);
        Crenellations(castle, wallWalk);
        BuildProps(castle);
        BuildSecretPassages(castle);
        DressRooms(castle);
        BuildGrass(castle);
        BuildLightProbes(castle);
        BuildDayFill(castle);
        ApplyStaticFlags(castle);

        // Moat, pond and well: stylized ToonWater (see BuildWater).
        BuildWater(castle);

        // ---- NavMesh ----
        var surface = castle.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~(1 << MaskLayer);
        surface.BuildNavMesh();
        const string navPath = "Assets/Scenes/Castle_NavMesh.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);

        BuildActorsAndSystems();

        EditorSceneManager.SaveScene(scene, ScenePath);
        // keep Home / ThroneRoom; just make sure the castle is in the list (after Home)
        if (!EditorBuildSettings.scenes.Any(s => s.path == ScenePath))
        {
            var list = EditorBuildSettings.scenes.ToList();
            list.Insert(Mathf.Min(1, list.Count), new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
        AssetDatabase.SaveAssets();

        var tri = NavMesh.CalculateTriangulation();
        return $"Castle v2 built: {roomDefs.Length} rooms, {regions.Count - roomDefs.Length} corridors, " +
               $"{Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length} lights, navmesh verts={tri.vertices.Length}, " +
               $"stations={Object.FindObjectsByType<TaskStation>(FindObjectsSortMode.None).Length}, passages={Object.FindObjectsByType<SecretPassage>(FindObjectsSortMode.None).Length}";
    }

    // ---------------- Project setup ----------------

    static void SetupLayers()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        layers.GetArrayElementAtIndex(WallLayer).stringValue = "VisionBlocker";
        layers.GetArrayElementAtIndex(MaskLayer).stringValue = "VisionMask";
        layers.GetArrayElementAtIndex(CharLayer).stringValue = "Characters";
        layers.GetArrayElementAtIndex(RoofLayer).stringValue = "Roof";
        tm.ApplyModifiedProperties();
    }

    static void SetupRendering()
    {
        // Forward+ so the many torch lights all render on mobile too.
        foreach (var path in new[] { "Assets/Settings/Mobile_Renderer.asset", "Assets/Settings/PC_Renderer.asset" })
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data && data.renderingMode != RenderingMode.ForwardPlus) { data.renderingMode = RenderingMode.ForwardPlus; EditorUtility.SetDirty(data); }
        }
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.productName = "Traitor in the Castle";

        // Two baked directional lights: the Sun (Day scenario) and the Moon (Night scenario).
        var light = GameObject.Find("Directional Light");
        if (light) Object.DestroyImmediate(light);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.transform.rotation = SunRotation;
        sun.color = new Color(1f, 0.93f, 0.8f); sun.intensity = 2.4f; sun.shadows = LightShadows.Soft;
        sun.lightmapBakeType = LightmapBakeType.Baked;
        var moon = new GameObject("Moon").AddComponent<Light>();
        moon.type = LightType.Directional; moon.transform.rotation = Quaternion.Euler(62f, 25f, 0f);
        moon.color = new Color(0.4f, 0.5f, 0.95f); moon.intensity = 0.28f; moon.shadows = LightShadows.Soft;
        moon.lightmapBakeType = LightmapBakeType.Baked;
        RenderSettings.fog = false;
        foreach (var bt in new[] { BuildTarget.Android, BuildTarget.iOS, BuildTarget.StandaloneWindows64 })
            PlayerSettings.SetStaticBatchingForPlatform(bt, true);
        RenderSettings.skybox = null;
        SetAmbient(TimeOfDay.Day);
    }

    // ---------------- Corridors / areas ----------------

    static List<(Vector2 a, Vector2 b, float w)> Corridor(Transform castle, string name, float width, Material floor, Material wall, params (float x, float z)[] pts)
    {
        var segs = new List<(Vector2, Vector2, float)>();
        for (int i = 1; i < pts.Length; i++)
        {
            var a = new Vector2(pts[i - 1].x, pts[i - 1].z);
            var b = new Vector2(pts[i].x, pts[i].z);
            float h = width / 2f;
            float x0 = Mathf.Min(a.x, b.x) - h, x1 = Mathf.Max(a.x, b.x) + h;
            float z0 = Mathf.Min(a.y, b.y) - h, z1 = Mathf.Max(a.y, b.y) + h;
            // Do not extend the very first / last segment end into the rooms beyond the doorway.
            Paint(name, x0, z0, x1, z1, floor, wall, false, 8f);
            AddArea(castle, name, new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2), new Vector3(x1 - x0, 4, z1 - z0), false);
            segs.Add((a, b, width));
        }
        return segs;
    }

    static void AddArea(Transform parent, string name, Vector3 center, Vector3 size, bool main)
    {
        var go = new GameObject("Area " + name);
        go.transform.SetParent(parent); go.transform.position = center;
        var r = go.AddComponent<Room>(); r.roomName = name; r.size = size; r.isMainRoom = main;
    }

    // ---------------- Floors, walls, torches from the grid ----------------

    static void BuildFloorsAndWalls(Transform castle)
    {
        var floors = new GameObject("Floors").transform; floors.SetParent(castle);
        var walls = new GameObject("Walls").transform; walls.SetParent(castle);
        var torches = new GameObject("Torches").transform; torches.SetParent(castle);
        kitRuns.Clear();
        floorRects.Clear();

        // Floors: greedy rectangles per region. The slabs stay as the (box) colliders; kit tiles are the visuals.
        var used = new bool[NX, NZ];
        for (int j = 0; j < NZ; j++)
            for (int i = 0; i < NX; i++)
            {
                int r = grid[i, j];
                if (r == 0 || used[i, j]) continue;
                int i1 = i;
                while (i1 + 1 < NX && grid[i1 + 1, j] == r && !used[i1 + 1, j]) i1++;
                int j1 = j;
                while (j1 + 1 < NZ)
                {
                    bool ok = true;
                    for (int k = i; k <= i1 && ok; k++) ok = grid[k, j1 + 1] == r && !used[k, j1 + 1];
                    if (!ok) break;
                    j1++;
                }
                for (int a = i; a <= i1; a++) for (int b = j; b <= j1; b++) used[a, b] = true;
                float x0 = MinX + i * Cell, x1 = MinX + (i1 + 1) * Cell, z0 = MinZ + j * Cell, z1 = MinZ + (j1 + 1) * Cell;
                var reg = regions[r - 1];
                bool kit = KitFloor(reg);
                var f = Box(floors, (kit ? "Floor Collider " : "Floor ") + reg.name, new Vector3((x0 + x1) / 2, FloorBottom / 2, (z0 + z1) / 2),
                    new Vector3(x1 - x0, -FloorBottom, z1 - z0), reg.floor);
                if (kit)
                {
                    Object.DestroyImmediate(f.GetComponent<MeshRenderer>());
                    Object.DestroyImmediate(f.GetComponent<MeshFilter>());
                    floorRects.Add((r - 1, new Rect(x0, z0, x1 - x0, z1 - z0)));
                }
                f.isStatic = true;
            }

        // Wall runs along X (edges between rows j-1 and j) ...
        for (int j = 0; j <= NZ; j++)
        {
            int i = 0;
            while (i < NX)
            {
                int a = At(i, j - 1), b = At(i, j);
                if ((a > 0) == (b > 0)) { i++; continue; }
                int floorReg = a > 0 ? a : b; bool floorBelow = a > 0;
                int start = i;
                while (i < NX)
                {
                    int a2 = At(i, j - 1), b2 = At(i, j);
                    if ((a2 > 0) == (b2 > 0)) break;
                    int fr = a2 > 0 ? a2 : b2;
                    if ((a2 > 0) != floorBelow || regions[fr - 1].wall != regions[floorReg - 1].wall) break;
                    i++;
                }
                kitRuns.Add(new KitRun { alongX = true, c = MinZ + j * Cell, a = MinX + start * Cell, b = MinX + i * Cell, reg = floorReg - 1,
                    toFloor = floorBelow ? Vector3.back : Vector3.forward, side = floorBelow ? 0 : 1 });
            }
        }
        // ... and along Z (edges between columns i-1 and i).
        for (int i = 0; i <= NX; i++)
        {
            int j = 0;
            while (j < NZ)
            {
                int a = At(i - 1, j), b = At(i, j);
                if ((a > 0) == (b > 0)) { j++; continue; }
                int floorReg = a > 0 ? a : b; bool floorLeft = a > 0;
                int start = j;
                while (j < NZ)
                {
                    int a2 = At(i - 1, j), b2 = At(i, j);
                    if ((a2 > 0) == (b2 > 0)) break;
                    int fr = a2 > 0 ? a2 : b2;
                    if ((a2 > 0) != floorLeft || regions[fr - 1].wall != regions[floorReg - 1].wall) break;
                    j++;
                }
                kitRuns.Add(new KitRun { alongX = false, c = MinX + i * Cell, a = MinZ + start * Cell, b = MinZ + j * Cell, reg = floorReg - 1,
                    toFloor = floorLeft ? Vector3.left : Vector3.right, side = floorLeft ? 2 : 3 });
            }
        }
        BuildKit(castle, walls, torches);
    }

    // ---------------- Castle kit (whole castle) ----------------

    const string KitPrefabDir = "Assets/Prefabs/CastleKit";
    const string CombinedDir = "Assets/Models/CastleKit/Combined";
    const float KitHalfT = 0.3f;     // kit walls are 0.6 m thick, centred on the grid line
    const float KitGateZ = -46f;     // Gatehouse south (moat) wall: wide archway + portcullis
    const float GateX0 = -2f, GateW = 6f;
    static readonly Rect StablesLoft = new Rect(-40f, -44f, 8f, 8f);   // hay loft corner of the Stables: wood floor
    static readonly Rect GreatHallDais = new Rect(-4f, 59.5f, 8f, 4f);

    /// <summary>Hidden-door openings in kit walls (along X?, wall line, from, to). The door panel itself is a moving kit wall.</summary>
    static readonly (bool alongX, float c, float a, float b)[] KitHoles =
    {
        (false, -24f, -77.2f, -74.8f),   // Watchtower west wall
        (true, -14f, 88.8f, 91.2f),      // Herb Garden south wall
    };

    struct KitRun { public bool alongX; public float c, a, b; public int reg; public Vector3 toFloor; public int side; }
    static readonly List<KitRun> kitRuns = new List<KitRun>();
    static readonly List<(int reg, Rect r)> floorRects = new List<(int, Rect)>();
    static readonly Dictionary<string, Rect> roomRects = new Dictionary<string, Rect>();
    static readonly List<Vector3> lastTorches = new List<Vector3>();
    static int combinedCount;

    static bool KitFloor(Region r) => true;   // every floor is built by BuildKit (outdoor ones as painted ground, see GroundFor)
    static bool IsDark(Region r) => r.wall && r.wall.name == "DarkStone";

    // Art pass: old castle-kit piece names -> concept-sheet architecture (Assets/Prefabs/Props/Batch1_Architecture).
    // (prefab, scale, extra yaw). The old kit stays in git history; Gate_Portcullis keeps the old piece.
    static readonly Dictionary<string, (string prefab, Vector3 scale, float yaw)> KitMap = new Dictionary<string, (string, Vector3, float)>
    {
        ["Wall_Straight"] = ("Arch_Wall_Battlements", Vector3.one, 0f),
        ["Wall_Short"] = ("Arch_Wall_Battlements", new Vector3(0.5f, 1f, 1f), 0f),
        ["Wall_Window"] = ("Arch_Wall_Window", new Vector3(4f / 3f, 1f, 1f), 0f),
        ["Wall_StainedGlass"] = ("Arch_Wall_StainedGlass", new Vector3(4f / 3f, 1f, 1f), 0f),
        ["Wall_Corner"] = ("Arch_Wall_Corner", new Vector3(4f / 3f, 1f, 4f / 3f), 0f),
        ["Wall_CornerPost"] = ("Arch_Pillar_Stone", new Vector3(0.75f, 0.85f, 0.75f), 0f),
        ["Wall_Doorway"] = ("Arch_Wall_Doorway", Vector3.one, 0f),
        ["Wall_Archway_Wide"] = ("Arch_GreatHall_Archway", Vector3.one, 0f),
        ["Floor_Stone"] = ("Arch_Floor_Stone", new Vector3(2f, 1f, 2f), 0f),
        ["Floor_Wood"] = ("Arch_Floor_Wood", new Vector3(2f, 1f, 2f), 0f),
        ["Floor_Cobble"] = ("Arch_Floor_Cobble", new Vector3(2f, 1f, 2f), 0f),
        ["Floor_Terracotta"] = ("Arch_Floor_Terracotta", new Vector3(2f, 1f, 2f), 0f),
        ["Pillar_Stone"] = ("Arch_Pillar_Stone", Vector3.one, 0f),
        ["Torch_Sconce"] = ("Arch_Torch_Sconce", Vector3.one, 0f),
    };

    static GameObject KitPrefab(string n) => KitMap.TryGetValue(n, out var m) ? PropPrefab(m.prefab)
        : AssetDatabase.LoadAssetAtPath<GameObject>($"{KitPrefabDir}/{n}.prefab");

    static GameObject KitInstance(string n, Transform parent, Vector3 pos, float yaw, Vector3? scale = null)
    {
        var map = KitMap.TryGetValue(n, out var m) ? m : (null, Vector3.one, 0f);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(KitPrefab(n), parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw + map.Item3, 0));
        go.transform.localScale = Vector3.Scale(scale ?? Vector3.one, map.Item2);
        return go;
    }

    /// <summary>Outdoor floors use a tileable painted ground texture (Assets/Textures/Ground, made by
    /// Art/Props/ground_textures.py) mapped in world space; <c>tile</c> = metres per texture repeat.</summary>
    static (string tex, float tile) GroundFor(string region) =>
        region == "Courtyard" || region == "Gatehouse" || region == "Gate Passage" ? ("Ground_Cobble", 3f)
        : region == "Herb Garden" ? ("Ground_Grass", 4f)
        : region == "Stables" ? ("Ground_Dirt", 2.5f)
        : region == "Library" ? ("Ground_Planks", 4f)
        : region == "Kitchen" ? ("Ground_Terracotta", 3f)
        : ("Ground_Flagstone", 4f);                      // halls, chapel, rooms, corridors

    static Material GroundMaterial(string tex, bool dark = false)
    {
        string mp = $"Assets/Materials/Props/M_{tex}{(dark ? "_Dark" : "")}.mat", tp = $"Assets/Textures/Ground/{tex}.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        if (ti.wrapMode != TextureWrapMode.Repeat || ti.maxTextureSize != 1024 || !ti.mipmapEnabled || ti.isReadable)
        {
            ti.wrapMode = TextureWrapMode.Repeat; ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.isReadable = false;
            ti.anisoLevel = 4; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None;
            foreach (var plat in new[] { "Android", "iPhone" })
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = plat, overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!m) { m = new Material(Shader.Find("TITC/ToonProp")); AssetDatabase.CreateAsset(m, mp); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        m.SetColor("_BaseColor", dark ? new Color(0.55f, 0.52f, 0.62f) : Color.white);
        m.SetFloat("_OutlineWidth", 0f);
        m.SetShaderPassEnabled("SRPDefaultUnlit", false);       // floors never draw the outline hull
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>A flat 2 m grid over one floor rectangle (top at y = 0), UVs = world XZ / tile.</summary>
    static void GroundPatch(Transform parent, Rect r, float tile)
    {
        int nx = Mathf.Max(1, Mathf.CeilToInt(r.width / 2f)), nz = Mathf.Max(1, Mathf.CeilToInt(r.height / 2f));
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                var p = new Vector3(Mathf.Lerp(r.xMin, r.xMax, i / (float)nx), 0f, Mathf.Lerp(r.yMin, r.yMax, j / (float)nz));
                v.Add(p); uv.Add(new Vector2(p.x, p.z) / tile);
            }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                tri.AddRange(new[] { a, c, b, b, c, d });
            }
        var mesh = new Mesh { name = "ground" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents();
        var go = new GameObject("ground"); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
    }

    static string FloorFor(string region, bool wood) =>
        wood || region == "Library" ? "Floor_Wood" : region == "Kitchen" ? "Floor_Terracotta"
        : region == "Courtyard" || region == "Gatehouse" || region == "Gate Passage" ? "Floor_Cobble" : "Floor_Stone";

    /// <summary>A tinted copy of a toon material (darker dungeon stone).</summary>
    static Material ToonVariant(Material src, string name, Color tint)
    {
        string p = $"Assets/Materials/Props/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(src); AssetDatabase.CreateAsset(m, p); }
        m.CopyPropertiesFromMaterial(src);
        m.SetColor("_BaseColor", tint);
        EditorUtility.SetDirty(m);
        return m;
    }

    static bool KitTorchBlocked(Vector3 p)
    {
        if (Mathf.Abs(p.z - KitGateZ) < 0.6f && p.x > GateX0 - 0.6f && p.x < GateX0 + GateW + 0.6f) return true;
        foreach (var h in KitHoles)
        {
            float along = h.alongX ? p.x : p.z, across = h.alongX ? p.z : p.x;
            if (Mathf.Abs(across - h.c) < 0.6f && along > h.a - 0.6f && along < h.b + 0.6f) return true;
        }
        return false;
    }

    /// <summary>Wall torch from the kit: iron sconce + the reusable Fire prefab (night only).</summary>
    static void KitTorch(Transform parent, Vector3 wallPoint, Vector3 outward, float range)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(KitPrefab("Torch_Sconce"), parent);
        go.name = "Torch";
        go.transform.SetPositionAndRotation(wallPoint + Vector3.up * 1.15f, Quaternion.LookRotation(-outward));   // art-pass sconce faces -Z
        var sc = go.GetComponentInChildren<TorchSconce>(true);
        sc.bakedLight.range = range;
        dynamicObjects.Add(sc.flame);
        dynamicObjects.Add(sc.fire.gameObject);
        lastTorches.Add(wallPoint);
    }

    /// <summary>
    /// Merges every kit mesh under <paramref name="group"/> into one static mesh asset (with fresh lightmap UVs)
    /// and replaces the group with a single renderer. Mobile: one renderer per wall run / floor.
    /// </summary>
    static GameObject Combine(Transform group, string name, Material mat, Transform parent, int layer, string lod = "_LOD0")
    {
        var cis = new List<CombineInstance>();
        int verts = 0;
        foreach (var mf in group.GetComponentsInChildren<MeshFilter>())
        {
            if (!mf.sharedMesh) continue;
            if (mf.name.Contains("_LOD") && !mf.name.EndsWith(lod)) continue;        // one LOD of each art-pass piece
            cis.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = 0, transform = mf.transform.localToWorldMatrix });
            verts += mf.sharedMesh.vertexCount;
        }
        Object.DestroyImmediate(group.gameObject);
        if (cis.Count == 0) return null;
        var mesh = new Mesh { name = name, indexFormat = verts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.CombineMeshes(cis.ToArray(), true, true, false);
        UnwrapParam.SetDefaults(out var up);
        up.hardAngle = 88f; up.packMargin = 4f / 1024f;
        Unwrapping.GenerateSecondaryUVSet(mesh, up);
        mesh.RecalculateBounds();
        mesh.Optimize();
        AssetDatabase.CreateAsset(mesh, $"{CombinedDir}/{combinedCount++:D3}_{name.Replace(' ', '_').Replace("'", "")}.asset");
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        go.layer = layer;
        return go;
    }

    static void BuildKit(Transform castle, Transform walls, Transform torches)
    {
        if (AssetDatabase.IsValidFolder(CombinedDir)) AssetDatabase.DeleteAsset(CombinedDir);
        AssetDatabase.CreateFolder("Assets/Models/CastleKit", "Combined");
        combinedCount = 0;
        var kitRoot = new GameObject("Castle Kit").transform; kitRoot.SetParent(castle);
        var kitMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Props/M_ArchTrim.mat");
        var darkMat = ToonVariant(kitMat, "M_ArchTrim_Dark", new Color(0.55f, 0.52f, 0.62f));
        var kitFlat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Props/M_ArchTrim_Flat.mat");
        var darkFlat = ToonVariant(kitFlat, "M_ArchTrim_FlatDark", new Color(0.55f, 0.52f, 0.62f));
        var flatMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/KitStoneFlat.mat");
        Material MatFor(int reg) => IsDark(regions[reg]) ? darkMat : kitMat;

        // ---- Floors: 4 m tiles over each floor rectangle (edge tiles scaled), merged per region.
        var floorRoot = new GameObject("Floors").transform; floorRoot.SetParent(kitRoot);
        foreach (var grp in floorRects.GroupBy(f => f.reg))
        {
            var reg = regions[grp.Key];
            var tmp = new GameObject("tmp").transform;
            var ground = GroundFor(reg.name);
            if (ground.tex != null)
            {
                // outdoor ground: one seamless painted texture in world space, no tile seams
                foreach (var (_, r) in grp) GroundPatch(tmp, r, ground.tile);
                Combine(tmp, "Ground " + reg.name, GroundMaterial(ground.tex, IsDark(reg)), floorRoot, 0, "_LOD0");
                continue;
            }
            foreach (var (_, r) in grp)
                for (float x = r.xMin; x < r.xMax - 0.01f; x += 2f)
                    for (float z = r.yMin; z < r.yMax - 0.01f; z += 2f)
                    {
                        float w = Mathf.Min(2f, r.xMax - x), d = Mathf.Min(2f, r.yMax - z);
                        var centre = new Vector2(x + w / 2, z + d / 2);
                        bool wood = reg.name == "Library" || (reg.name == "Stables" && StablesLoft.Contains(centre));
                        KitInstance(FloorFor(reg.name, wood), tmp, new Vector3(x, 0, z), 0f, new Vector3(w / 4f, 1f, d / 4f));   // 2 m art-pass tiles (map scale x2)
                    }
            Combine(tmp, "Floor " + reg.name, IsDark(reg) ? darkFlat : kitFlat, floorRoot, 0, "_LOD1");
        }

        // ---- Corners: Wall_Corner where both runs leave room for its 4 m arms, else a corner post.
        var wallRoot = new GameObject("Walls").transform; wallRoot.SetParent(kitRoot);
        var pieceRoot = new GameObject("Corners & Doorways").transform; pieceRoot.SetParent(kitRoot);
        Vector2 P(KitRun k, float v) => k.alongX ? new Vector2(v, k.c) : new Vector2(k.c, v);
        int n = kitRuns.Count;
        var trimA = new float[n]; var trimB = new float[n];
        int corners = 0, posts = 0;
        for (int i = 0; i < n; i++)
        {
            var kx = kitRuns[i];
            if (!kx.alongX) continue;
            foreach (bool atStart in new[] { true, false })
            {
                var e = P(kx, atStart ? kx.a : kx.b);
                for (int j = 0; j < n; j++)
                {
                    var kz = kitRuns[j];
                    if (kz.alongX) continue;
                    bool zStart = (P(kz, kz.a) - e).sqrMagnitude < 1e-4f, zEnd = (P(kz, kz.b) - e).sqrMagnitude < 1e-4f;
                    if (!zStart && !zEnd) continue;
                    bool fitX = kx.b - kx.a - trimA[i] - trimB[i] >= 3.99f, fitZ = kz.b - kz.a - trimA[j] - trimB[j] >= 3.99f;
                    if (fitX && fitZ)
                    {
                        int dX = atStart ? 1 : -1, dZ = zStart ? 1 : -1;
                        float yaw = dX > 0 ? (dZ > 0 ? 0f : 90f) : (dZ > 0 ? 270f : 180f);
                        KitInstance("Wall_Corner", pieceRoot, new Vector3(e.x, 0, e.y), yaw);
                        if (atStart) trimA[i] = 4f; else trimB[i] = 4f;
                        if (zStart) trimA[j] = 4f; else trimB[j] = 4f;
                        corners++;
                    }
                    else { KitInstance("Wall_CornerPost", pieceRoot, new Vector3(e.x, 0, e.y), 0f); posts++; }
                }
            }
        }

        // ---- Wall runs: torches, then pieces (windows in room walls), merged into one mesh per run.
        int windows = 0;
        for (int i = 0; i < n; i++)
        {
            var k = kitRuns[i];
            var reg = regions[k.reg];
            var start = k.alongX ? new Vector3(k.a, 0, k.c) : new Vector3(k.c, 0, k.a);
            lastTorches.Clear();
            TorchesAlong(torches, start, k.alongX ? Vector3.right : Vector3.forward, k.b - k.a, k.toFloor, k.side, kit: true);
            var torchAt = lastTorches.Select(t => k.alongX ? t.x : t.z).ToList();
            bool allowWindows = reg.room && !IsDark(reg);

            var tmp = new GameObject("tmp").transform;
            float yaw = k.alongX ? 0f : -90f;
            Vector3 At(float v) => k.alongX ? new Vector3(v, 0, k.c) : new Vector3(k.c, 0, v);
            void Fill(float s, float e)
            {
                float len = e - s;
                if (len < 0.05f) return;
                int count = Mathf.FloorToInt((len + 0.01f) / 4f);
                float rem = len - count * 4f, scale = 1f;
                if (count > 0 && rem > 0.01f && rem < 1f) { scale = len / (count * 4f); rem = 0f; }   // stretch slightly instead of a sliver
                float v = s;
                for (int q = 0; q < count; q++, v += 4f * scale)
                {
                    float pieceMid = v + 2f * scale;
                    bool win = allowWindows && q % 3 == 1 && scale < 1.05f && !torchAt.Any(t => Mathf.Abs(t - pieceMid) < 1.3f);
                    KitInstance(win ? (reg.name == "Chapel" || reg.name == "Great Hall" ? "Wall_StainedGlass" : "Wall_Window") : "Wall_Straight", tmp, At(v), yaw, new Vector3(scale, 1f, 1f));
                    if (win) windows++;
                }
                if (rem > 0.01f)
                    KitInstance(rem > 2.6f ? "Wall_Straight" : "Wall_Short", tmp, At(v), yaw, new Vector3(rem / (rem > 2.6f ? 4f : 2f), 1f, 1f));
            }
            // Openings inside this run: the gate archway and hidden doors.
            var cuts = new List<(float a, float b, bool gate)>();
            if (k.alongX && Mathf.Abs(k.c - KitGateZ) < 0.01f && reg.name == "Gatehouse") cuts.Add((GateX0, GateX0 + GateW, true));
            foreach (var h in KitHoles) if (h.alongX == k.alongX && Mathf.Abs(h.c - k.c) < 0.01f && h.a > k.a && h.b < k.b) cuts.Add((h.a, h.b, false));
            cuts.Sort((x, y) => x.a.CompareTo(y.a));
            float s0 = k.a + trimA[i], e0 = k.b - trimB[i];
            foreach (var cut in cuts)
            {
                Fill(s0, cut.a);
                if (cut.gate) KitInstance("Wall_Archway_Wide", tmp, At(cut.a), yaw);
                s0 = cut.b;
            }
            Fill(s0, e0);

            var run = Combine(tmp, $"Wall {reg.name} {i}", MatFor(k.reg), wallRoot, WallLayer);
            float runLen = k.b - k.a + 2 * KitHalfT, runMid = (k.a + k.b) / 2, h0 = WallH - FloorBottom;
            if (run)
            {
                // One simple box collider per run (vision blocker / NavMesh / WallFader), like the greybox wall it replaces.
                var bc = run.AddComponent<BoxCollider>();
                bc.center = k.alongX ? new Vector3(runMid, FloorBottom + h0 / 2, k.c) : new Vector3(k.c, FloorBottom + h0 / 2, runMid);
                bc.size = k.alongX ? new Vector3(runLen, h0, 2 * KitHalfT) : new Vector3(2 * KitHalfT, h0, runLen);
            }
            // Foundation below the floor (the kit walls start at y=0; outside there is only the moat).
            var fnd = Box(wallRoot, "Foundation", k.alongX ? new Vector3(runMid, FloorBottom / 2, k.c) : new Vector3(k.c, FloorBottom / 2, runMid),
                k.alongX ? new Vector3(runLen, -FloorBottom, 0.58f) : new Vector3(0.58f, -FloorBottom, runLen), flatMat);
            Object.DestroyImmediate(fnd.GetComponent<Collider>());
        }

        // ---- Doorways where corridors meet rooms: 4 m -> Wall_Doorway, 6 m -> wide archway, 8 m -> archway + short walls.
        int doors = 0;
        foreach (var kv in roomRects)
        {
            var r = kv.Value;
            foreach (var (alongX, line, outsideOffset) in new[] { (true, r.yMax, Cell / 2), (true, r.yMin, -Cell / 2), (false, r.xMin, -Cell / 2), (false, r.xMax, Cell / 2) })
            {
                float from = alongX ? r.xMin : r.yMin, to = alongX ? r.xMax : r.yMax;
                float segStart = float.NaN;
                for (float v = from; v <= to + 0.001f; v += Cell)
                {
                    bool gap = false;
                    if (v < to - 0.001f)
                    {
                        var p = alongX ? new Vector3(v + Cell / 2, 0, line + outsideOffset) : new Vector3(line + outsideOffset, 0, v + Cell / 2);
                        gap = RegionAt(p) != 0;
                    }
                    if (gap && float.IsNaN(segStart)) segStart = v;
                    if (!gap && !float.IsNaN(segStart))
                    {
                        float w = v - segStart;
                        float dYaw = alongX ? 0f : -90f;
                        Vector3 DAt(float t) => alongX ? new Vector3(t, 0, line) : new Vector3(line, 0, t);
                        if (Mathf.Abs(w - 4f) < 0.01f) { KitInstance("Wall_Doorway", pieceRoot, DAt(segStart), dYaw); doors++; }
                        else if (Mathf.Abs(w - 6f) < 0.01f) { KitInstance("Wall_Archway_Wide", pieceRoot, DAt(segStart), dYaw); doors++; }
                        else if (Mathf.Abs(w - 8f) < 0.01f)
                        {
                            KitInstance("Wall_Short", pieceRoot, DAt(segStart), dYaw, new Vector3(0.5f, 1f, 1f));
                            KitInstance("Wall_Archway_Wide", pieceRoot, DAt(segStart + 1f), dYaw);
                            KitInstance("Wall_Short", pieceRoot, DAt(segStart + 7f), dYaw, new Vector3(0.5f, 1f, 1f));
                            doors++;
                        }
                        segStart = float.NaN;
                    }
                }
            }
        }
        Debug.Log($"[Build] castle kit: {n} wall runs, {corners} corners, {posts} corner posts, {windows} windows, {doors} doorways, {combinedCount} merged meshes");
    }

    static void MakeWall(Transform parent, Vector3 center, Vector3 size, Material m)
    {
        float h = WallH - FloorBottom;
        var w = Box(parent, "Wall", new Vector3(center.x, FloorBottom + h / 2, center.z), new Vector3(size.x, h, size.z), m);
        w.layer = WallLayer;
        w.isStatic = true;
    }

    /// <summary>Torches along a wall run, on the floor side. Corridors get sparse torches with dark gaps.</summary>
    static void TorchesAlong(Transform parent, Vector3 start, Vector3 dir, float length, Vector3 toFloor, int side, bool kit = false)
    {
        // Which region is on the floor side of the run's midpoint?
        var mid = start + dir * (length / 2) + toFloor * 0.3f;
        int reg = RegionAt(mid);
        if (reg == 0 || length < 3f) return;
        var r = regions[reg - 1];
        float spacing = r.torchSpacing;
        float phase = r.room ? spacing / 2 : (side % 2 == 0 ? spacing * 0.25f : spacing * 0.75f);
        for (float d = phase; d < length - 1f; d += spacing)
        {
            var p = start + dir * d;
            // Only on real wall (the cell on the far side is empty) and on this region's floor.
            if (RegionAt(p + toFloor * 0.3f) != reg || RegionAt(p - toFloor * 0.3f) != 0) continue;
            if (KitTorchBlocked(p)) continue;
            KitTorch(parent, p + toFloor * KitHalfT, toFloor, r.room ? 8f : 5f);
        }
    }

    static int RegionAt(Vector3 p)
    {
        int i = Mathf.FloorToInt((p.x - MinX) / Cell), j = Mathf.FloorToInt((p.z - MinZ) / Cell);
        return At(i, j);
    }

    static Material flameMat, fireParticleMat;
    static readonly Quaternion SunRotation = Quaternion.Euler(52f, -35f, 0f);
    /// <summary>Objects that move at runtime (secret doors, banner, bells): never static.</summary>
    static readonly HashSet<GameObject> dynamicObjects = new HashSet<GameObject>();

    const string FirePrefabPath = "Assets/Prefabs/FX/Fire.prefab";

    /// <summary>
    /// A fire from the reusable Fire prefab (shader flame + embers + baked Night light, run by TorchSconce):
    /// lamp posts, braziers, the watchtower fire, chandelier candles. size = old flame width in metres.
    /// </summary>
    static TorchSconce Fire(Transform parent, Vector3 flamePos, float size, float range, float intensity, Vector3 lightPos, bool withLight = true)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FirePrefabPath), parent);
        float s = size / 0.22f;                                   // the Fire flame mesh is 0.22 m wide at scale 1
        go.transform.SetPositionAndRotation(flamePos - Vector3.up * size * 0.45f, Quaternion.identity);
        go.transform.localScale = Vector3.one * s;
        var sc = go.GetComponent<TorchSconce>();
        if (withLight)
        {
            sc.bakedLight.transform.position = lightPos;
            sc.bakedLight.range = range; sc.bakedLight.intensity = intensity;
        }
        else
        {
            sc.bakedLight.gameObject.SetActive(false);
            sc.bakedLight = null;
        }
        dynamicObjects.Add(sc.flame);
        dynamicObjects.Add(sc.fire.gameObject);
        return sc;
    }

    /// <summary>Outdoor lamp post (Courtyard, pond): iron pole with a lantern that burns at night.</summary>
    static void LampPost(Transform parent, Vector3 pos, float height = 3.2f)
    {
        var t = new GameObject("Lamp Post").transform; t.SetParent(parent); t.position = pos;
        var iron = Mat("Iron", new Color(0.15f, 0.15f, 0.17f), 0.6f, 0.4f);
        Prim(t, "Pole", PrimitiveType.Cylinder, pos + Vector3.up * height / 2, new Vector3(0.16f, height / 2, 0.16f), iron);
        Box(t, "Lantern Cap", pos + Vector3.up * (height + 0.32f), new Vector3(0.55f, 0.08f, 0.55f), iron).GetComponent<Collider>().enabled = false;
        Box(t, "Lantern Base", pos + Vector3.up * (height - 0.02f), new Vector3(0.45f, 0.06f, 0.45f), iron).GetComponent<Collider>().enabled = false;
        Fire(t, pos + Vector3.up * (height + 0.12f), 0.24f, 8f, 2f, pos + Vector3.up * (height + 0.15f));
    }

    static void SetAmbient(TimeOfDay tod)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientIntensity = 1f;
        if (tod == TimeOfDay.Day)
        {
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.22f);
        }
        else
        {
            RenderSettings.ambientSkyColor = new Color(0.12f, 0.15f, 0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.15f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.04f);
        }
    }

    // ---------------- Roofs, sun shafts, light probes, static flags ----------------

    static readonly HashSet<string> OpenAir = new HashSet<string> { "Courtyard", "Herb Garden", "Wall-walk", "Watchtower" };

    /// <summary>
    /// Roofs over the indoor rooms and corridors with regular skylights. Roofs live on the Roof layer,
    /// which no camera renders, so the top-down view stays clear, but the lightmapper still sees them:
    /// the Day sun only reaches the floor through skylights and doorways (light shafts on the floor).
    /// </summary>
    static void BuildRoofs(Transform castle)
    {
        var roofs = new GameObject("Roofs").transform; roofs.SetParent(castle);
        var shafts = new GameObject("Sun Shafts").transform; shafts.SetParent(castle);
        var roofMat = Mat("Roof", new Color(0.3f, 0.25f, 0.22f));
        var shaftMat = FXMat("FX_SunShaft", new Color(1f, 0.9f, 0.65f, 0.05f), 0, 4, 3001, additive: true);
        const int T = 4; // 2 m tiles
        int tx = NX / T, tz = NZ / T;
        var roofed = new bool[tx, tz];
        var sunDir = SunRotation * Vector3.forward;
        for (int a = 0; a < tx; a++)
            for (int b = 0; b < tz; b++)
            {
                int indoorCells = 0, mainCells = 0;
                for (int i = 0; i < T; i++)
                    for (int j = 0; j < T; j++)
                    {
                        int r = grid[a * T + i, b * T + j];
                        if (r == 0 || OpenAir.Contains(regions[r - 1].name)) continue;
                        indoorCells++;
                        if (regions[r - 1].room) mainCells++;
                    }
                if (indoorCells == 0) continue;
                bool skylight = mainCells == T * T ? (a % 5 == 2 && b % 4 == 1) : (mainCells == 0 && (a + b) % 5 == 0);
                // Gatehouse: a lattice roof (every other tile open) so it reads by day but stays darker than the Courtyard.
                int centreReg = grid[a * T + T / 2, b * T + T / 2];
                bool gatehouse = centreReg > 0 && regions[centreReg - 1].name == "Gatehouse";
                if (gatehouse) skylight = (a + b) % 2 == 0;
                if (skylight && gatehouse && (a + b) % 4 != 0) continue;   // open, but only every other hole gets a sun-shaft effect
                if (skylight)
                {
                    var hole = new Vector3(MinX + (a + 0.5f) * T * Cell, WallH + 0.2f, MinZ + (b + 0.5f) * T * Cell);
                    float len = hole.y / -sunDir.y;
                    var end = hole + sunDir * len;
                    var beam = Box(shafts, "Sun Shaft", (hole + end) / 2, new Vector3(1.7f, 1.7f, len), shaftMat);
                    beam.transform.rotation = Quaternion.LookRotation(sunDir);
                    Object.DestroyImmediate(beam.GetComponent<Collider>());
                    beam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    continue;
                }
                roofed[a, b] = true;
            }
        // Merge roof tiles into strips per row.
        int count = 0;
        for (int b = 0; b < tz; b++)
        {
            int a = 0;
            while (a < tx)
            {
                if (!roofed[a, b]) { a++; continue; }
                int start = a;
                while (a < tx && roofed[a, b]) a++;
                float x0 = MinX + start * T * Cell - 0.3f, x1 = MinX + a * T * Cell + 0.3f;
                float z0 = MinZ + b * T * Cell - 0.3f, z1 = MinZ + (b + 1) * T * Cell + 0.3f;
                var roof = Box(roofs, "Roof", new Vector3((x0 + x1) / 2, WallH + 0.2f, (z0 + z1) / 2), new Vector3(x1 - x0, 0.4f, z1 - z0), roofMat);
                Object.DestroyImmediate(roof.GetComponent<Collider>());
                roof.layer = RoofLayer;
                var so = new SerializedObject(roof.GetComponent<MeshRenderer>());
                so.FindProperty("m_ScaleInLightmap").floatValue = 0f; // casts shadows in the bake, takes no lightmap space
                so.ApplyModifiedPropertiesWithoutUndo();
                count++;
            }
        }
        Debug.Log($"[Build] {count} roof strips, {shafts.childCount} sun shafts");
    }

    /// <summary>
    /// Baked, Day-only soft fill lights under the roofs: skylights alone leave roofed rooms almost black by day.
    /// One every ~8 m over indoor floor; the Gatehouse gets a weaker fill (it has the lattice roof instead).
    /// </summary>
    static void BuildDayFill(Transform castle)
    {
        var root = new GameObject("Day Fill Lights").transform; root.SetParent(castle);
        int count = 0;
        void Add(Vector3 p, float k)
        {
            var l = new GameObject("Day Fill").AddComponent<Light>();
            l.transform.SetParent(root);
            l.transform.position = p;
            l.type = LightType.Point; l.range = DayFillRange; l.intensity = DayFillIntensity * k; l.color = new Color(1f, 0.95f, 0.86f);
            l.shadows = LightShadows.Soft; l.lightmapBakeType = LightmapBakeType.Baked;
            l.enabled = false;
            count++;
        }
        // Rooms: an even grid inside each roofed room (~8 m apart, kept off the walls).
        foreach (var kv in roomRects)
        {
            if (OpenAir.Contains(kv.Key)) continue;
            var r = kv.Value;
            int nx = Mathf.Max(1, Mathf.CeilToInt(r.width / 8f)), nz = Mathf.Max(1, Mathf.CeilToInt(r.height / 8f));
            float k = kv.Key == "Gatehouse" ? 0.8f : 1f;   // the Gatehouse also has its lattice roof: keep it a bit darker than the Courtyard
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                    Add(new Vector3(r.xMin + (x + 0.5f) * r.width / nx, 3.0f, r.yMin + (z + 0.5f) * r.height / nz), k);
        }
        // Corridors: along the centre line of each floor rectangle.
        foreach (var (reg, r) in floorRects)
        {
            var region = regions[reg];
            if (region.room || OpenAir.Contains(region.name)) continue;
            bool alongX = r.width >= r.height;
            float len = alongX ? r.width : r.height;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 8f));
            if (len < 2.5f) continue;
            for (int q = 0; q < n; q++)
            {
                float t = (q + 0.5f) / n;
                Add(alongX ? new Vector3(r.xMin + t * r.width, 3.0f, r.center.y) : new Vector3(r.center.x, 3.0f, r.yMin + t * r.height), 0.6f);
            }
        }
        Debug.Log($"[Build] {count} day fill lights");
    }
    const float DayFillRange = 12f;
    const float DayFillIntensity = 15f;

    static void BuildLightProbes(Transform castle)
    {
        var positions = new List<Vector3>();
        const int step = 8; // every 4 m
        for (int i = step / 2; i < NX; i += step)
            for (int j = step / 2; j < NZ; j += step)
            {
                if (grid[i, j] == 0) continue;
                float x = MinX + (i + 0.5f) * Cell, z = MinZ + (j + 0.5f) * Cell;
                positions.Add(new Vector3(x, 0.9f, z));
                positions.Add(new Vector3(x, 2.6f, z));
            }
        var go = new GameObject("Light Probes"); go.transform.SetParent(castle);
        go.AddComponent<LightProbeGroup>().probePositions = positions.ToArray();
        Debug.Log($"[Build] {positions.Count} light probes");
    }

    /// <summary>Static flags: environment = Contribute GI + static batching; FX = batching only; movers = none.</summary>
    static void ApplyStaticFlags(Transform castle)
    {
        foreach (var r in castle.GetComponentsInChildren<Renderer>(true))
        {
            var go = r.gameObject;
            bool dynamic = false;
            for (var t = go.transform; t != null; t = t.parent)
                if (dynamicObjects.Contains(t.gameObject) || t.GetComponent<SecretPassage>()) { dynamic = true; break; }
            if (dynamic || r is ParticleSystemRenderer) { GameObjectUtility.SetStaticEditorFlags(go, 0); continue; }
            bool fx = r.sharedMaterial && (r.sharedMaterial.shader.name is "TITC/FXUnlit" or "TITC/ToonFoliage" or "TITC/ToonGrass" or "TITC/ToonWater");   // FX, foliage, grass, water: probe-lit, batched only
            GameObjectUtility.SetStaticEditorFlags(go, fx ? StaticEditorFlags.BatchingStatic
                : StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
        }
        foreach (var c in castle.GetComponentsInChildren<Collider>(true))
            if (!c.GetComponent<Renderer>()) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.BatchingStatic);
    }

    static void StairSteps(Transform castle, List<(Vector2 a, Vector2 b, float w)> segs)
    {
        // Visual steps going "down" the last long run of the dungeon stairs.
        var t = new GameObject("Dungeon Stair Steps").transform; t.SetParent(castle);
        var (a, b, w) = segs[segs.Count - 1];
        var stepMat = Mat("StairEdge", new Color(0.18f, 0.17f, 0.17f));
        float len = Vector2.Distance(a, b);
        var dir = (b - a).normalized;
        for (float d = 1f; d < len - 1f; d += 1.2f)
        {
            var p = a + dir * d;
            Box(t, "Step", new Vector3(p.x, 0.01f, p.y), new Vector3(w - 0.4f, 0.02f, 0.15f), stepMat).GetComponent<Collider>().enabled = false;
        }
    }

    static void Crenellations(Transform castle, List<(Vector2 a, Vector2 b, float w)> segs)
    {
        var t = new GameObject("Wall-walk Battlements").transform; t.SetParent(castle);
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/KitStoneFlat.mat");
        foreach (var (a, b, w) in segs)
        {
            var dir = (b - a).normalized; var side = new Vector2(-dir.y, dir.x);
            float len = Vector2.Distance(a, b);
            for (float d = 0; d <= len; d += 1.6f)
                foreach (var s in new[] { -1f, 1f })
                {
                    var p = a + dir * d + side * s * (w / 2);
                    Box(t, "Merlon", new Vector3(p.x, WallH + 0.35f, p.y), new Vector3(0.6f, 0.7f, 0.6f), m).GetComponent<Collider>().enabled = false;
                }
        }
    }

    // ---------------- Props & stations ----------------

    // ---------------- Props (art pass: concept-sheet prefabs, Assets/Prefabs/Props) ----------------

    static readonly Dictionary<string, string> propPaths = new Dictionary<string, string>();
    static readonly string[] MovableParts = { "DoorL", "DoorR", "Portcullis", "Leaf", "GateL", "GateR", "Bell", "Bells", "Banner", "Door", "Lid", "Bellows", "Wheel", "Head", "Tail", "WingL", "WingR" };

    static GameObject PropPrefab(string name)
    {
        if (propPaths.Count == 0)
            foreach (var p in System.IO.Directory.GetFiles("Assets/Prefabs/Props", "*.prefab", System.IO.SearchOption.AllDirectories))
                propPaths[System.IO.Path.GetFileNameWithoutExtension(p)] = p.Replace(System.IO.Path.DirectorySeparatorChar, '/');
        return propPaths.TryGetValue(name, out var path) ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
    }

    /// <summary>Place a prop prefab (front faces -Z at yaw 0). Flames and moving parts stay dynamic (not static-batched).</summary>
    /// <summary>Lush-stylized pass: the Batch 2 nature props are replaced by the Batch 7 foliage (ToonFoliage, wind).</summary>
    static readonly Dictionary<string, string[]> FoliageSwap = new Dictionary<string, string[]>
    {
        ["CY_TreeOak"] = new[] { "LT_TreeOak", "LT_TreeOak", "LT_TreeRound" },
        ["CY_TreePine"] = new[] { "LT_TreePine" },
        ["CY_Bush"] = new[] { "LT_Bush" },
        ["CY_BushRound"] = new[] { "LT_BushFlower", "LT_Bush" },
        ["CY_Hedge"] = new[] { "LT_Hedge" },
    };
    static int foliagePick;

    static GameObject Place(string name, Transform parent, float x, float z, float yaw = 0f, float y = 0f, float scale = 1f)
    {
        if (FoliageSwap.TryGetValue(name, out var alts))
        {
            name = alts[foliagePick++ % alts.Length];
            if (name.StartsWith("LT_Tree")) scale *= 0.9f + 0.25f * Mathf.Repeat(x * 0.37f + z * 0.61f, 1f);   // size variety
        }
        var pf = PropPrefab(name);
        if (!pf) { Debug.LogWarning($"[Build] missing prop {name}"); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0));
        go.transform.localScale = Vector3.one * scale;
        foreach (var sc in go.GetComponentsInChildren<TorchSconce>(true)) { if (sc.flame) dynamicObjects.Add(sc.flame); if (sc.fire) dynamicObjects.Add(sc.fire.gameObject); }
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (MovableParts.Any(m => t.name == m || t.name.EndsWith("_" + m))) dynamicObjects.Add(t.gameObject);
        return go;
    }

    static GameObject AddCritter(string name, Transform parent, float x, float z, Critter.Mode mode, float yaw = 0f, float y = 0f, float radius = 3f, float speed = 0.8f)
    {
        var go = Place(name, parent, x, z, yaw, y);
        if (!go) return null;
        dynamicObjects.Add(go);
        var c = go.AddComponent<Critter>(); c.mode = mode; c.radius = radius; c.speed = speed;
        return go;
    }

    static void BuildProps(Transform castle)
    {
        Transform G(string n) { var t = new GameObject(n).transform; t.SetParent(castle); return t; }
        var iron = Mat("Iron", new Color(0.15f, 0.15f, 0.17f), 0.6f, 0.4f);
        var darkStone = Mat("DarkStone", new Color(0.26f, 0.24f, 0.26f));

        // ---------- Courtyard (doorways: N x=0, W z=10 / -6, E z=2, S x=-10 / 1) ----------
        var cy = G("Courtyard Props");
        var wellGo = Place("CY_Well", cy, 0, 0);                          // also the secret-passage exit (water at y = 0.9)
        var wellNav = wellGo.AddComponent<NavMeshModifierVolume>();
        wellNav.center = new Vector3(0, 1.5f, 0); wellNav.size = new Vector3(3.2f, 5f, 3.2f); wellNav.area = 1;
        Station("Draw Water", "Courtyard", MiniGameKind.DrawWater, "", new Vector3(0, 0, 1.8f), new Vector3(0, 0, 3.1f));
        Place("CY_MarketStall", cy, 15.5f, 17.6f);
        Place("CY_FruitCrates", cy, 19.4f, 13.5f, -90f);
        Place("CY_HayCart", cy, -14f, 14.5f, 160f);
        Place("CY_Haystack", cy, -19.2f, 17.6f);
        Place("CY_ChickenCoop", cy, -18.4f, -15.5f, 45f);
        Place("CY_WashingLine", cy, -16.5f, -19.2f);
        Place("CY_NoticeBoard", cy, 7.5f, 19.4f);
        Place("CY_FlowerBed", cy, -6.5f, 19.2f); Place("CY_FlowerBed", cy, 13f, -19.2f, 180f);
        Place("CY_FlowerPots", cy, 20.8f, 6.5f, -90f); Place("CY_FlowerPots", cy, -20.8f, 2.5f, 90f);
        Place("CY_Bench", cy, -5.5f, -18.8f, 180f); Place("CY_Bench", cy, 20.7f, -5f, 90f);
        Place("CY_WaterTrough", cy, 12.5f, -12.5f, 90f);
        Place("CY_HitchingPost", cy, 15.5f, -12.5f, 90f);
        Place("CY_KnightStatue", cy, 18.5f, -17.5f, 45f);
        Place("CY_Crates", cy, 18.2f, 9.5f, 90f); Place("CY_Barrels", cy, -19.8f, -12f, 90f);
        Place("CY_TreeOak", cy, -19.5f, -1.5f); Place("CY_TreePine", cy, 20f, 17.8f);
        Place("CY_Bush", cy, -12.5f, -19.0f); Place("CY_BushRound", cy, 4.5f, -19.2f);
        foreach (var p in new[] { new Vector2(-10, 15), new Vector2(10, 15), new Vector2(-10, -15), new Vector2(10, -15), new Vector2(-19, -3.5f), new Vector2(19, 3.5f) })
            Place("CY_LampPost", cy, p.x, p.y, 0f, 0f, 1.05f);
        foreach (var p in new[] { new Vector2(-15, -12), new Vector2(-13.5f, -14.5f), new Vector2(-16.5f, -10.5f), new Vector2(-12, -11) })
            AddCritter("LV_Chicken", cy, p.x, p.y, Critter.Mode.Wander, Random.Range(0, 360f), 0f, 3.5f, 0.7f);
        AddCritter("LV_Cat", cy, 6.2f, -18.9f, Critter.Mode.Idle, 200f);
        AddCritter("LV_Dog", cy, -8.5f, 13.5f, Critter.Mode.Idle, 140f);

        // ---------- Great Hall (main doors S x=0; servants' door W z=58; library E z=48) ----------
        var gh = G("Great Hall Props");
        foreach (var x in new[] { -10f, 10f })
            foreach (var z in new[] { 40f, 44.5f, 49f })
            {
                Place("GH_FeastTable", gh, x, z, 90f);
                Place("GH_Bench", gh, x - 1.15f, z, 90f); Place("GH_Bench", gh, x + 1.15f, z, 90f);
            }
        Place("GH_Throne", gh, 0f, 61.6f);
        foreach (var x in new[] { -3.2f, 3.2f }) Place("GH_Candelabra", gh, x, 61.8f);
        foreach (var x in new[] { -15.5f, 15.5f })
            foreach (var z in new[] { 39f, 47f })
                Place("Arch_Pillar_Stone", gh, x, z);
        foreach (var z in new[] { 37f, 41f, 45f, 49f, 53f }) Place("GH_LongCarpet", gh, 0f, z).transform.localScale = new Vector3(1.6f, 1f, 1f);
        foreach (var x in new[] { -15f, -6f, 6f, 15f }) Place("GH_Banners", gh, x, 63.65f);
        Place("GH_Tapestry", gh, -19.55f, 44f, -90f); Place("GH_Tapestry", gh, 19.55f, 54f, 90f);
        Place("GH_Fireplace", gh, -19.3f, 51f, -90f);
        Place("GH_WallShields", gh, 19.6f, 40f, 90f, 1.1f);
        Place("GH_SuitOfArmor", gh, -18.7f, 61f, 120f); Place("GH_SuitOfArmor", gh, 18.7f, 61f, -120f);
        Place("GH_FeastPlatter", gh, 7.5f, 62.6f);
        var bell = new GameObject("GreatBell").transform; bell.SetParent(gh); bell.position = new Vector3(14, 0, 58);
        Place("GH_GreatBell", bell, 14f, 58f);
        var chand = new GameObject("Chandelier").transform; chand.SetParent(gh); chand.position = new Vector3(0, 2.4f, 55.5f);
        Place("GH_Chandelier", chand, 0f, 55.5f, 0f, 2.4f);
        Fire(chand, new Vector3(0.8f, 3.25f, 55.5f), 0.1f, 9f, 2.2f, new Vector3(0, 3.0f, 55.5f));
        Station("Light the Chandelier", "Great Hall", MiniGameKind.Chandelier, "", new Vector3(0, 0, 55.5f), new Vector3(0, 0, 53.6f));

        // ---------- Kitchen (doors S x=-40, E z=52) ----------
        var k = G("Kitchen Props");
        Place("KI_Cauldron", k, -50f, 43f);
        Station("Stir the Stew", "Kitchen", MiniGameKind.StirStew, "", new Vector3(-50, 0, 43), new Vector3(-50, 0, 40.6f));
        Place("KI_BreadOven", k, -50f, 54.1f);
        var hearth = new GameObject("Hearth Light").AddComponent<Light>(); hearth.transform.SetParent(k);
        hearth.transform.position = new Vector3(-50, 1.2f, 52.6f); hearth.type = LightType.Point; hearth.range = 8f; hearth.intensity = 2.2f;
        hearth.color = new Color(1f, 0.5f, 0.2f); hearth.lightmapBakeType = LightmapBakeType.Baked; hearth.shadows = LightShadows.Hard;
        Place("KI_CrockShelves", k, -56.5f, 55.6f); Place("KI_PotRack", k, -44.5f, 55.6f);
        Place("KI_SausageHerbs", k, -36.3f, 45f, 90f);
        Place("KI_RoastingSpit", k, -58f, 38f); Place("KI_PieTable", k, -42f, 38f);
        Place("KI_FlourSacks", k, -62.3f, 50.5f, -90f); Place("KI_WineCasks", k, -63f, 44f, -90f);
        Place("CY_Barrels", k, -62.5f, 33f, -90f); Place("KI_ChoppingBlock", k, -45f, 46f);
        Place("KI_VegBasket", k, -55f, 46.5f); Place("KI_Broom", k, -63.4f, 40f); Place("KI_Bucket", k, -47.8f, 45.6f);

        // ---------- Library (doors W z=44, N x=52) ----------
        var lib = G("Library Props");
        foreach (var x in new[] { 42.2f, 43.9f, 57.6f, 59.3f }) Place("LI_Bookshelf", lib, x, 57.65f);
        foreach (var x in new[] { 44.5f, 46.2f, 54.5f, 56.2f }) Place("LI_Bookshelf", lib, x, 36.35f, 180f);
        foreach (var z in new[] { 41f, 42.7f, 51.5f, 53.2f }) Place("LI_Bookshelf", lib, 61.65f, z, 90f);
        Place("LI_ReadingDesk", lib, 47f, 51.5f); Place("LI_ReadingDesk", lib, 47f, 46f);
        Station("Copy the Scroll", "Library", MiniGameKind.CopyScroll, "", new Vector3(47, 0, 51.5f), new Vector3(47, 0, 49.6f));
        Place("LI_Globe", lib, 56f, 47f); Place("LI_BookPiles", lib, 38.6f, 38.6f);
        Place("LI_Ladder", lib, 45.3f, 57.3f); Place("LI_CandleStand", lib, 50.5f, 44f); Place("LI_CandleStand", lib, 50.5f, 50f);

        // ---------- Treasury (door S x=48) ----------
        var tr = G("Treasury Props");
        Place("TR_ChestOpen", tr, 52f, 84.7f); Place("TR_ChestClosed", tr, 55f, 84.7f); Place("TR_ChestClosed", tr, 58.3f, 84.5f, -15f);
        Place("TR_GemSacks", tr, 46.2f, 84.6f); Place("TR_CoinPiles", tr, 56f, 76f); Place("TR_CoinPiles", tr, 58f, 79.2f, 40f, 0f, 0.8f);
        Place("TR_CrownPedestal", tr, 45.4f, 80.5f);
        foreach (var x in new[] { 51.45f, 53.95f, 56.45f, 58.95f })                       // locked gate in front of the vault alcove
            foreach (var c in Place("Arch_Gate_Iron", tr, x, 81.5f).GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var gate = new GameObject("Locked Gate").transform; gate.SetParent(tr);
        Box(gate, "Gate Blocker", new Vector3(55, 1.6f, 81.5f), new Vector3(10, 3.2f, 0.3f), iron).GetComponent<Renderer>().enabled = false;
        Place("TR_CountingTable", tr, 47f, 77.5f);
        Station("Count the Coins", "Treasury", MiniGameKind.CountCoins, "", new Vector3(47, 0, 77.5f), new Vector3(47, 0, 75.4f));

        // ---------- Forge (doors E z=-10, S x=-54) ----------
        var fo = G("Forge Props");
        Place("FO_ForgeHearth", fo, -61.6f, -2.5f, -90f);
        var glow = new GameObject("Furnace Glow").AddComponent<Light>(); glow.transform.SetParent(fo);
        glow.transform.position = new Vector3(-59.5f, 1.2f, -2.5f); glow.type = LightType.Point; glow.range = 8; glow.intensity = 2.4f; glow.color = new Color(1f, 0.45f, 0.15f);
        glow.lightmapBakeType = LightmapBakeType.Baked; glow.shadows = LightShadows.Hard;
        Station("Pump the Bellows", "Forge", MiniGameKind.PumpBellows, "", new Vector3(-57.5f, 0, 0.5f), new Vector3(-55.4f, 0, 0.5f));
        Place("FO_Anvil", fo, -53f, -9f, 30f); Place("FO_QuenchBarrel", fo, -50.5f, -14f);
        Place("FO_CoalPile", fo, -62.3f, -14.5f, -90f); Place("FO_ToolRack", fo, -44.35f, -6.5f, 90f);
        Place("AR_WeaponRack", fo, -63.5f, -10f, -90f);

        // ---------- Armoury (door N x=-50) ----------
        var ar = G("Armoury Props");
        foreach (var z in new[] { -34f, -40f, -46f }) Place("AR_WeaponRack", ar, -63.5f, z, -90f);
        foreach (var z in new[] { -34f, -38f, -42f }) Place("AR_ArmourStand", ar, -45.8f, z, 90f);
        Place("AR_RoundShields", ar, -44.35f, -46.5f, 90f, 1.0f);
        Place("AR_Grindstone", ar, -54f, -44f);
        Station("Sharpen the Sword", "Armoury", MiniGameKind.SharpenSword, "", new Vector3(-54, 0, -44), new Vector3(-54, 0, -41.8f));
        Place("AR_TargetDummy", ar, -49.5f, -48.5f, 200f); Place("AR_TargetDummy", ar, -58.5f, -48.5f, 160f);

        // ---------- Dungeon (stairs N x=-58) ----------
        var du = G("Dungeon Props");
        for (int c = 0; c < 3; c++)
        {
            float zc = -99 + c * 6;
            foreach (var dz in new[] { -2f, 0f, 2f })
                foreach (var col in Place("DU_CellBars", du, -62f, zc + dz, 90f).GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            Box(du, "Cell Bars Blocker", new Vector3(-62, 1.6f, zc), new Vector3(0.3f, 3.2f, 5.8f), iron).GetComponent<Renderer>().enabled = false;
            Box(du, "Cell Divider", new Vector3(-65, 1.55f, zc + 3), new Vector3(6, 3.1f, 0.4f), darkStone);
            Place("DU_StrawBed", du, -66.2f, zc, 90f);
            if (c != 1) Place("DU_Bones", du, -64.5f, zc + 1.5f, c * 70f);
        }
        foreach (var z in new[] { -86f, -94f }) Place("DU_WallShackles", du, -48.3f, z, 90f);
        Place("DU_WallShackles", du, -48.3f, -90f, 90f);
        Station("Oil the Chains", "Dungeon", MiniGameKind.OilChains, "", new Vector3(-48.6f, 0, -90), new Vector3(-50.8f, 0, -90));
        Place("KI_Bucket", du, -54f, -99f);
        foreach (var (x, z, yaw) in new[] { (-67.6f, -101.6f, 45f), (-48.4f, -101.6f, -45f), (-67.6f, -82.4f, 135f) }) Place("DU_Cobweb", du, x, z, yaw, 2.2f);

        // ---------- Chapel (doors W z=-2, E z=-4) ----------
        var ch = G("Chapel Props");
        foreach (var x in new[] { 42.2f, 44.8f, 51.2f, 53.8f })
            foreach (var z in new[] { -10f, -7.5f, 2.5f, 5f })
                Place("CH_Pew", ch, x, z, 180f);
        foreach (var pp in new[] { new Vector2(39, -9), new Vector2(39, 6), new Vector2(57.5f, -9), new Vector2(57.5f, -1.5f) })
            Place("Arch_Pillar_Stone", ch, pp.x, pp.y);
        Place("CH_Altar", ch, 48f, 8.6f); Place("CH_Lectern", ch, 45.5f, 6.4f, 160f); Place("CH_Statue", ch, 38.8f, 8.6f, 135f);
        var bf = new GameObject("Bell Frame").transform; bf.SetParent(ch); bf.position = new Vector3(56.5f, 0, 7.5f);
        var frame = Place("CH_BellFrame", bf, 56.5f, 7.5f);
        var bellsPart = frame.transform.Find("CH_BellFrame_Bells");
        var bellsVisual = bf.gameObject.AddComponent<VisualTask>();
        bellsVisual.kind = VisualTask.Kind.Bells; bellsVisual.parts = new[] { bellsPart, bellsPart, bellsPart, bellsPart };
        var bellAudio = bf.gameObject.AddComponent<AudioSource>();
        bellAudio.playOnAwake = false; bellAudio.spatialBlend = 1f; bellAudio.minDistance = 4f; bellAudio.maxDistance = 35f; bellAudio.rolloffMode = AudioRolloffMode.Linear;
        bellsVisual.audioSource = bellAudio;
        Station("Ring the Chapel Bells", "Chapel", MiniGameKind.RingBells, "", new Vector3(56.5f, 0, 7.5f), new Vector3(56.5f, 0, 5.2f)).visual = bellsVisual;

        // ---------- Herb Garden (grass: trees, hedges, low walls, crates for cover; door W z=2) ----------
        var hg = G("Herb Garden Props");
        Place("HG_HerbBed", hg, 77f, -8f, 90f); Place("HG_HerbBed", hg, 77f, 7f, 90f); Place("HG_HerbBed", hg, 83f, -9.5f); Place("HG_HerbBed", hg, 93f, -8f, 90f);
        Station("Water the Herbs", "Herb Garden", MiniGameKind.WaterHerbs, "", new Vector3(77, 0, -8), new Vector3(79.5f, 0, -8));
        Place("HG_Pond", hg, 88f, 3f, 0f, 0f, 1.35f);
        var pondBlock = new GameObject("Pond Blocker"); pondBlock.transform.SetParent(hg); pondBlock.transform.position = new Vector3(88, 1, 3);
        var cap = pondBlock.AddComponent<CapsuleCollider>(); cap.radius = 3.3f; cap.height = 2f;
        Place("CY_LowWall", hg, 80f, -1.5f, 0f, 0f, 1.6f); Place("CY_LowWall", hg, 93f, -3.5f, 90f, 0f, 1.6f);
        Place("CY_TreeOak", hg, 90.5f, 9.5f); Place("CY_TreeOak", hg, 75f, 10.5f, 60f); Place("CY_TreePine", hg, 94.5f, -12.5f);
        Place("CY_Hedge", hg, 82f, 11.3f); Place("CY_Hedge", hg, 95.3f, 4f, 90f);
        Place("CY_Bush", hg, 73.2f, -12.8f); Place("CY_BushRound", hg, 85.5f, 10.8f);
        Place("HG_Trellis", hg, 84.5f, -13.1f); Place("HG_Beehive", hg, 95f, -0.5f); Place("HG_Scarecrow", hg, 85.5f, -5.5f, 20f);
        Place("HG_Fence", hg, 73.5f, -3f, 90f); Place("CY_Crates", hg, 95f, 10.5f, 90f); Place("CY_Rocks", hg, 79.5f, 3.5f);
        foreach (var p in new[] { new Vector2(81, 6), new Vector2(91, -3), new Vector2(75.5f, 1), new Vector2(86, -11) }) Place("CY_GrassTufts", hg, p.x, p.y, p.x * 20f);
        foreach (var p in new[] { new Vector2(83.5f, 1), new Vector2(92.5f, 1.5f), new Vector2(88, 8.3f) }) Place("CY_LampPost", hg, p.x, p.y, 0f, 0f, 0.85f);

        // ---------- Stables (door N x=-27) ----------
        var st = G("Stables Props");
        foreach (var z in new[] { -39f, -43.5f, -48f, -52.5f })
            foreach (var x in new[] { -18.5f, -15.5f }) Place("ST_Stall", st, x, z);
        foreach (var z in new[] { -41.25f, -45.75f, -50.25f })
        {
            AddCritter("LV_Horse", st, -16.2f, z, Critter.Mode.Idle, 90f);
            Place("ST_HayRack", st, -14.35f, z, 90f);
        }
        Place("CY_Haystack", st, -37.5f, -40f); Place("CY_Haystack", st, -37.6f, -43f, 50f);
        Place("CY_WaterTrough", st, -29f, -50f); Place("ST_Saddle", st, -21.5f, -38.2f, 90f);
        Place("ST_FarrierStand", st, -24f, -46f);
        Station("Nail the Horseshoe", "Stables", MiniGameKind.NailHorseshoe, "", new Vector3(-24, 0, -46), new Vector3(-24, 0, -48.2f));
        Place("CY_HayCart", st, -34f, -53.8f, 0f); Place("KI_Broom", st, -39.5f, -50f); Place("KI_Bucket", st, -30.6f, -48.9f);

        // ---------- Gatehouse (door N x=1; gate S) ----------
        var ga = G("Gatehouse Props");
        KitInstance("Gate_Portcullis", ga, new Vector3(1f, 0f, KitGateZ), 0f).name = "Portcullis";
        Place("GA_GuardStool", ga, 7f, -36f); Place("GA_SpearStand", ga, 9.2f, -38.5f, 90f);
        foreach (var bp in new[] { new Vector2(-5, -36), new Vector2(-5, -43.5f) }) Place("GA_Brazier", ga, bp.x, bp.y, 0f, 0f, 1.3f);
        Place("GA_PortcullisWinch", ga, 5.6f, -45.1f);
        Station("Raise the Portcullis", "Gatehouse", MiniGameKind.RaisePortcullis, "", new Vector3(5.6f, 0, -45.1f), new Vector3(5.6f, 0, -43.1f));
        Place("CY_Crates", ga, -6.6f, -45f, 90f); Place("CY_Barrels", ga, 8.8f, -33.5f);

        // ---------- Watchtower (wall-walk N x=-17) ----------
        var wt = G("Watchtower Props");
        Place("Arch_Stairs_Spiral", wt, -13f, -77f);
        var rig = new GameObject("Banner Rig").transform; rig.SetParent(wt); rig.position = new Vector3(-21.5f, 0, -70.5f);
        var pole = Place("WT_Flagpole", rig, -21.5f, -70.5f);
        var bannerVisual = rig.gameObject.AddComponent<VisualTask>();
        bannerVisual.kind = VisualTask.Kind.Banner; bannerVisual.parts = new[] { pole.transform.Find("WT_Flagpole_Banner") }; bannerVisual.bannerBottom = 1.0f; bannerVisual.bannerTop = 3.9f;
        Place("GA_Brazier", wt, -19f, -77.5f, 0f, 0f, 1.4f);
        Station("Raise the Banner", "Watchtower", MiniGameKind.RaiseBanner, "", new Vector3(-21.5f, 0, -70.5f), new Vector3(-19.6f, 0, -71.6f)).visual = bannerVisual;
        Place("WT_Spyglass", wt, -11.2f, -70.2f, 200f); Place("CY_Crates", wt, -22.6f, -78.8f);
        AddCritter("LV_Bird", wt, -13f, -77f, Critter.Mode.Perch, 30f, 4.3f);

        // ---------- living details on the walls and the moat ----------
        var life = G("Living Details");
        foreach (var (x, z, yaw) in new[] { (-21.7f, 18f, 90f), (21.7f, -10f, -90f), (8f, 63.7f, 180f), (-36.2f, 38f, 90f), (61.7f, -11f, -90f) })
            AddCritter("LV_Bird", life, x, z, Critter.Mode.Perch, yaw, 3.15f);
        foreach (var (x, z, r) in new[] { (-4f, -53f, 2.2f), (6f, -56f, 3f), (-45f, -66f, 2.5f), (30f, -30f, 3f) })
            AddCritter("LV_Duck", life, x, z, Critter.Mode.Paddle, 0f, WaterY - 0.05f, r, 0.6f);
    }

    static void Cart(Transform p, Vector3 pos, float yaw, Material wood, Material dark, Material load)
    {
        var c = new GameObject("Cart").transform; c.SetParent(p); c.position = pos; c.rotation = Quaternion.Euler(0, yaw, 0);
        var body = Box(c, "Cart Bed", pos + Vector3.up * 0.9f, new Vector3(2.2f, 0.5f, 3.4f), wood); body.transform.rotation = c.rotation;
        var cargo = Box(c, "Cargo", pos + Vector3.up * 1.4f, new Vector3(1.8f, 0.6f, 2.6f), load); cargo.transform.rotation = c.rotation;
        cargo.GetComponent<Collider>().enabled = false;
        foreach (var sx in new[] { -1.2f, 1.2f })
            foreach (var sz in new[] { -1f, 1f })
            {
                var w = Prim(c, "Wheel", PrimitiveType.Cylinder, pos + c.rotation * new Vector3(sx, 0.55f, sz), new Vector3(1.1f, 0.08f, 1.1f), dark, collider: false);
                w.transform.rotation = c.rotation * Quaternion.Euler(0, 0, 90);
            }
    }

    static void Shelf(Transform p, Vector3 basePos, Vector3 size, Material wood, Material books)
    {
        Box(p, "Bookshelf", basePos + Vector3.up * size.y / 2, size, wood);
        bool alongX = size.x > size.z;
        for (int row = 0; row < 3; row++)
        {
            var b = Box(p, "Books", basePos + Vector3.up * (0.6f + row * 0.9f),
                alongX ? new Vector3(size.x - 0.3f, 0.6f, size.z + 0.06f) : new Vector3(size.x + 0.06f, 0.6f, size.z - 0.3f), books);
            b.GetComponent<Collider>().enabled = false;
        }
    }

    static TaskStation Station(string chore, string room, MiniGameKind kind, string action, Vector3 pos, Vector3 stand)
    {
        var go = new GameObject("Station " + chore);
        go.transform.position = pos;
        go.transform.SetParent(GameObject.Find("Castle").transform);
        var st = go.AddComponent<TaskStation>();
        st.choreName = chore; st.roomName = room; st.kind = kind;
        st.placeholderAction = string.IsNullOrEmpty(action) ? "Tap to work" : action;
        var sp = new GameObject("StandPoint").transform; sp.SetParent(go.transform); sp.position = stand;
        st.standPoint = sp;
        // Small glowing marker so chores are easy to spot.
        var marker = Prim(go.transform, "Chore Marker", PrimitiveType.Cylinder, stand + Vector3.up * 0.02f, new Vector3(1.4f, 0.01f, 1.4f),
            FXMat("FX_ChoreMarker", new Color(1f, 0.85f, 0.3f, 0.35f), 1, 4, 3001, additive: true), collider: false);
        marker.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return st;
    }

    // ---------------- Dressing pass (art pass 2: "more detail") ----------------
    // Runs after the hand-placed props and the secret passages. Walks every wall run of every room and corridor and
    // fills free frontage with props from the room's palette (facing into the room), puts bigger pieces in corners,
    // hangs wall decor, adds a few islands in big rooms and scatters small ground detail outdoors. Keeps clear:
    // doorways (run ends), chore stations + stand points, secret-passage exits, torches, existing props and the
    // walking lanes between doorways and the room centre. Deterministic (fixed seed).

    class Palette
    {
        public string[] wall = new string[0], corner = new string[0], decor = new string[0], island = new string[0], scatter = new string[0];
        public float density = 0.75f, maxDepth = 1.6f, decorEvery = 0f;
        public string rug; public int rugs;
    }

    static readonly Dictionary<string, Palette> Palettes = new Dictionary<string, Palette>
    {
        ["Courtyard"] = new Palette {
            wall = new[] { "CY_Crates", "CY_Barrels", "CY_FlowerPots", "CY_Bush", "CY_BushRound", "CY_Hedge", "CY_Bench", "CY_FruitCrates", "CY_Haystack", "CY_FlowerBed" },
            corner = new[] { "CY_TreeOak", "CY_TreePine", "CY_Haystack", "CY_Barrels" },
            island = new[] { "CY_TreeOak", "CY_BushRound", "CY_TreePine" },
            scatter = new[] { "CY_GrassTufts", "CY_GrassTufts", "CY_Rocks" }, density = 0.8f },
        ["Herb Garden"] = new Palette {
            wall = new[] { "HG_Fence", "HG_Beehive", "HG_Trellis", "CY_Bush", "CY_BushRound", "CY_Hedge", "CY_FlowerBed", "CY_FlowerPots", "HG_HerbBed" },
            corner = new[] { "CY_TreeOak", "CY_TreePine", "CY_BushRound" },
            island = new[] { "HG_Scarecrow", "CY_TreeOak", "CY_FlowerBed" },
            scatter = new[] { "CY_GrassTufts", "CY_GrassTufts", "CY_Rocks" }, density = 0.85f },
        ["Gatehouse"] = new Palette {
            wall = new[] { "GA_SpearStand", "GA_GuardStool", "CY_Crates", "CY_Barrels", "GA_Brazier" },
            corner = new[] { "CY_Barrels", "CY_Crates" }, island = new[] { "CY_Crates", "GA_Brazier" }, decor = new[] { "GH_WallShields", "GH_Banners" }, decorEvery = 5f, density = 0.7f },
        ["Great Hall"] = new Palette {
            wall = new[] { "GH_SuitOfArmor", "GH_Candelabra", "GH_Bench", "KI_WineCasks", "CY_FlowerPots" },
            corner = new[] { "GH_SuitOfArmor", "CY_FlowerPots" }, decor = new[] { "GH_Banners", "GH_WallShields", "GH_Tapestry" }, decorEvery = 4.5f, density = 0.6f },
        ["Kitchen"] = new Palette {
            wall = new[] { "KI_FlourSacks", "KI_WineCasks", "CY_Barrels", "CY_Crates", "KI_VegBasket", "KI_Bucket", "KI_CrockShelves", "KI_ChoppingBlock", "CY_FruitCrates", "KI_Broom" },
            corner = new[] { "CY_Barrels", "KI_FlourSacks", "KI_WineCasks" }, decor = new[] { "KI_SausageHerbs", "KI_PotRack" }, decorEvery = 5f,
            island = new[] { "KI_PieTable", "KI_ChoppingBlock", "CY_FruitCrates" }, scatter = new[] { "KI_Bucket", "KI_VegBasket" }, density = 0.9f },
        ["Library"] = new Palette {
            wall = new[] { "LI_Bookshelf", "LI_Bookshelf", "LI_Bookshelf", "LI_BookPiles", "LI_CandleStand", "LI_Globe" },
            corner = new[] { "LI_BookPiles", "LI_Globe" }, island = new[] { "LI_ReadingDesk", "LI_Globe", "LI_CandleStand" }, scatter = new[] { "LI_BookPiles" }, rug = "Arch_Carpet_Runner", rugs = 2, density = 0.95f },
        ["Treasury"] = new Palette {
            wall = new[] { "TR_ChestClosed", "TR_GemSacks", "TR_CoinPiles", "TR_ChestOpen", "GH_SuitOfArmor" },
            corner = new[] { "TR_CoinPiles", "TR_GemSacks" }, island = new[] { "TR_ChestClosed", "TR_CoinPiles" }, scatter = new[] { "TR_CoinPiles" }, decor = new[] { "GH_WallShields" }, decorEvery = 5f, rug = "Arch_Carpet_Runner", rugs = 1, density = 0.9f },
        ["Forge"] = new Palette {
            wall = new[] { "FO_CoalPile", "FO_QuenchBarrel", "FO_ToolRack", "CY_Barrels", "CY_Crates", "KI_Bucket" },
            corner = new[] { "FO_CoalPile", "CY_Barrels" }, island = new[] { "FO_Anvil", "FO_QuenchBarrel" }, density = 0.85f },
        ["Armoury"] = new Palette {
            wall = new[] { "AR_WeaponRack", "AR_ArmourStand", "AR_RoundShields", "GA_SpearStand", "CY_Crates" },
            corner = new[] { "AR_ArmourStand", "CY_Crates" }, island = new[] { "AR_TargetDummy", "AR_WeaponRack" }, decor = new[] { "GH_WallShields" }, decorEvery = 5f, density = 0.85f },
        ["Dungeon"] = new Palette {
            wall = new[] { "DU_StrawBed", "DU_Bones", "KI_Bucket", "CY_Barrels", "CY_Crates" },
            corner = new[] { "DU_Bones", "CY_Barrels" }, island = new[] { "CY_Barrels", "DU_StrawBed" }, scatter = new[] { "DU_Bones" }, density = 0.7f },
        ["Chapel"] = new Palette {
            wall = new[] { "CH_Statue", "LI_CandleStand", "GH_Candelabra", "CY_FlowerPots", "CH_Lectern" },
            corner = new[] { "CY_FlowerPots", "CH_Statue" }, decor = new[] { "GH_Banners", "GH_Tapestry" }, decorEvery = 5f, rug = "Arch_Carpet_Runner", rugs = 1, density = 0.6f },
        ["Stables"] = new Palette {
            wall = new[] { "ST_HayRack", "ST_Saddle", "CY_Haystack", "KI_Bucket", "CY_WaterTrough", "CY_Barrels", "CY_Crates", "KI_Broom" },
            corner = new[] { "CY_Haystack", "CY_Barrels" }, island = new[] { "CY_HayCart", "CY_Haystack" }, density = 0.85f },
        ["Watchtower"] = new Palette {
            wall = new[] { "CY_Crates", "CY_Barrels", "GA_SpearStand", "WT_Spyglass" }, corner = new[] { "CY_Barrels" }, density = 0.7f },
    };

    static readonly Palette CorridorPalette = new Palette {
        wall = new[] { "CY_Crates", "CY_Barrels", "KI_Bucket", "KI_Broom", "LI_BookPiles", "KI_FlourSacks", "CY_FlowerPots" },
        decor = new[] { "GH_Banners", "GH_WallShields" }, decorEvery = 7f, density = 0.3f, maxDepth = 0.9f };

    static void DressRooms(Transform castle)
    {
        var state = Random.state;
        Random.InitState(20261203);
        var root = new GameObject("Dressing").transform; root.SetParent(castle);

        // --- what must stay free
        var blocked = new List<Rect>();                         // XZ footprints of props already there
        foreach (var r in castle.GetComponentsInChildren<Renderer>(true))
        {
            var top = r.transform; while (top.parent && top.parent != castle) top = top.parent;
            if (top == r.transform || !(top.name.EndsWith(" Props") || top.name == "Secret Passages" || top.name.StartsWith("Station "))) continue;
            if (r.name.Contains("_LOD1") || r.name.Contains("_LOD2") || r.name == "Chore Marker") continue;
            var b = r.bounds;
            if (b.min.y > 2.2f) continue;                       // chandeliers, hanging banners
            blocked.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));
        }
        var keepClear = new List<(Vector2 p, float r)>();
        foreach (var st in castle.GetComponentsInChildren<TaskStation>(true))
        {
            keepClear.Add((XZ(st.transform.position), 1.2f)); keepClear.Add((XZ(st.StandPosition), 1.5f));
        }
        foreach (var sp in castle.GetComponentsInChildren<SecretPassage>(true))
            if (sp.exitPoint) keepClear.Add((XZ(sp.exitPoint.position), 1.6f));
        foreach (var sc in castle.GetComponentsInChildren<TorchSconce>(true)) keepClear.Add((XZ(sc.transform.position), 0.7f));

        bool Free(Rect fp, float pad)
        {
            var e = Rect.MinMaxRect(fp.xMin - pad, fp.yMin - pad, fp.xMax + pad, fp.yMax + pad);
            foreach (var b in blocked) if (b.Overlaps(e)) return false;
            foreach (var (p, r) in keepClear)
            {
                float dx = Mathf.Max(e.xMin - p.x, 0, p.x - e.xMax), dz = Mathf.Max(e.yMin - p.y, 0, p.y - e.yMax);
                if (dx * dx + dz * dz < r * r) return false;
            }
            return true;
        }

        int placed = 0, decor = 0, islands = 0, scatter = 0;
        for (int reg = 0; reg < regions.Count; reg++)
        {
            var region = regions[reg];
            bool isRoom = roomRects.ContainsKey(region.name);
            var pal = isRoom ? (Palettes.TryGetValue(region.name, out var p) ? p : null) : CorridorPalette;
            if (pal == null || region.name.Contains("Secret") || region.name == "Wall-walk" || region.name.Contains("Moat")) continue;
            var group = new GameObject(region.name + " Dressing").transform; group.SetParent(root);
            var runs = kitRuns.Where(k => k.reg == reg).ToList();
            // corridors narrower than 3.4 m stay bare
            if (!isRoom)
            {
                var fr = floorRects.Where(f => f.reg == reg).Select(f => f.r).ToList();
                if (fr.Count == 0 || fr.Max(f => Mathf.Min(f.width, f.height)) < 3.4f) continue;
            }
            // walking lanes: doorway gaps → room centre
            var lanes = new List<(Vector2 a, Vector2 b)>();
            if (isRoom)
            {
                var rr = roomRects[region.name];
                foreach (var door in Doorways(runs, rr)) lanes.Add((door, rr.center));
                foreach (var st in castle.GetComponentsInChildren<TaskStation>(true))
                    if (rr.Contains(XZ(st.StandPosition))) lanes.Add((XZ(st.StandPosition), rr.center));
            }
            bool OffLane(Rect fp, float w)
            {
                foreach (var (a, b) in lanes)
                    if (SegRectDist(a, b, fp) < w) return false;
                return true;
            }

            foreach (var run in runs)
            {
                var dir = run.alongX ? Vector2.right : Vector2.up;
                var into = XZ(run.toFloor).normalized;
                float yaw = Mathf.Atan2(-into.x, -into.y) * Mathf.Rad2Deg;
                float len = run.b - run.a;
                bool cornerA = IsCorner(runs, run, run.a), cornerB = IsCorner(runs, run, run.b);
                // corners
                if (pal.corner.Length > 0)
                    foreach (var (atA, isC) in new[] { (true, cornerA), (false, cornerB) })
                    {
                        if (!isC || !run.alongX) continue;          // each corner once (from the X runs)
                        string cn = pal.corner[Random.Range(0, pal.corner.Length)];
                        float s = atA ? run.a + 0.15f + PrefabWidth(cn) / 2f : run.b - 0.15f - PrefabWidth(cn) / 2f;
                        if (TryPlace(cn, group, Pt(run, s), yaw + Random.Range(-25f, 25f), run, pal.maxDepth + 1.2f, 0.1f)) placed++;
                    }
                // frontage
                float t = run.a + (cornerA ? 2.0f : 1.4f), end = run.b - (cornerB ? 2.0f : 1.4f);
                while (t < end && pal.wall.Length > 0)
                {
                    if (Random.value > pal.density) { t += Random.Range(1.0f, 2.2f); continue; }
                    string name = pal.wall[Random.Range(0, pal.wall.Length)];
                    float w = PrefabWidth(name);
                    float s = t + w / 2;
                    if (s + w / 2 > end) break;
                    if (TryPlace(name, group, Pt(run, s), yaw, run, pal.maxDepth, 0.12f)) { placed++; t = s + w / 2 + Random.Range(0.25f, 0.9f); }
                    else t += 0.5f;
                }
                // wall decor (hung on the wall line, above head height: ignores the floor props)
                if (pal.decor.Length > 0 && pal.decorEvery > 0 && len > 3f)
                    for (float d = run.a + pal.decorEvery * 0.5f; d < run.b - 1.2f; d += pal.decorEvery)
                    {
                        var at = Pt(run, d);
                        if (keepClear.Any(k => (k.p - at).sqrMagnitude < 1.4f * 1.4f)) continue;
                        var go = Place(pal.decor[Random.Range(0, pal.decor.Length)], group, at.x - into.x * 0.05f, at.y - into.y * 0.05f, yaw);
                        if (go) { decor++; keepClear.Add((at, 1.0f)); }
                    }
            }

            // islands in big rooms + rugs
            if (isRoom)
            {
                var rr = roomRects[region.name];
                // islands: furniture clusters in the open floor so the camera never shows an empty room
                int want = pal.island.Length == 0 ? 0 : Mathf.Clamp(Mathf.FloorToInt(rr.width * rr.height / 80f), 1, 12);
                for (int i = 0, tries = 0; i < want && tries < 160; tries++)
                {
                    var c = new Vector2(Random.Range(rr.xMin + 3.2f, rr.xMax - 3.2f), Random.Range(rr.yMin + 3.2f, rr.yMax - 3.2f));
                    string name = pal.island[Random.Range(0, pal.island.Length)];
                    var go = Place(name, group, c.x, c.y, Random.Range(0, 4) * 90f + Random.Range(-15f, 15f));
                    if (!go) break;
                    var fp = Footprint(go);
                    if (!(Free(fp, 0.9f) && OffLane(fp, 1.6f))) { Object.DestroyImmediate(go); continue; }
                    blocked.Add(fp); i++; islands++;
                    // 1-3 smaller satellites hugging the island (crates by a cart, piles by a desk, bushes by a tree)
                    int sat = Random.Range(1, 4);
                    for (int k2 = 0, t2 = 0; k2 < sat && t2 < 10 && pal.wall.Length > 0; t2++)
                    {
                        string sn = pal.wall[Random.Range(0, pal.wall.Length)];
                        if (PrefabDepth(sn) > 1.2f || PrefabWidth(sn) > 1.8f || TallProp(sn)) continue;
                        float ang = Random.Range(0f, Mathf.PI * 2f), rad = Mathf.Max(fp.width, fp.height) * 0.5f + PrefabWidth(sn) * 0.5f + 0.15f;
                        var sp = fp.center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                        var sg = Place(sn, group, sp.x, sp.y, Random.Range(0f, 360f));
                        if (!sg) break;
                        var sfp = Footprint(sg);
                        if (rr.Contains(sfp.min) && rr.Contains(sfp.max) && Free(sfp, 0.1f) && OffLane(sfp, 1.4f)) { blocked.Add(sfp); k2++; islands++; }
                        else Object.DestroyImmediate(sg);
                    }
                }
                for (int i = 0, tries = 0; pal.rug != null && i < pal.rugs && tries < 40; tries++)
                {
                    var c = rr.center + new Vector2(Random.Range(-rr.width * 0.2f, rr.width * 0.2f), Random.Range(-rr.height * 0.2f, rr.height * 0.2f));
                    var go = Place(pal.rug, group, c.x, c.y, rr.width > rr.height ? 90f : 0f, 0.005f);
                    if (!go) break;
                    foreach (var col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                    var fp = Footprint(go);
                    if (Free(fp, 0.2f)) i++; else Object.DestroyImmediate(go);
                }
                // small ground detail (no colliders): grass tufts / pebbles outdoors
                if (pal.scatter.Length > 0)
                {
                    int n = Mathf.RoundToInt(rr.width * rr.height / (region.name == "Courtyard" || region.name == "Herb Garden" ? 22f : 40f));
                    for (int i = 0; i < n; i++)
                    {
                        var c = new Vector2(Random.Range(rr.xMin + 0.8f, rr.xMax - 0.8f), Random.Range(rr.yMin + 0.8f, rr.yMax - 0.8f));
                        var go = Place(pal.scatter[Random.Range(0, pal.scatter.Length)], group, c.x, c.y, Random.Range(0f, 360f), 0f, Random.Range(0.7f, 1.15f));
                        if (!go) continue;
                        foreach (var col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                        if (!Free(Footprint(go), 0.1f)) Object.DestroyImmediate(go); else scatter++;
                    }
                }
            }
        }
        Random.state = state;
        Debug.Log($"[Build] dressing: {placed} wall/corner props, {decor} wall decor, {islands} islands, {scatter} ground details");

        bool TryPlace(string name, Transform parent, Vector2 wallPt, float yaw, KitRun run, float maxDepth, float pad)
        {
            var into = XZ(run.toFloor).normalized;
            // push the prop off the wall by half its depth (+5 cm)
            float depth = PrefabDepth(name);
            if (depth > maxDepth) return false;
            var pos = wallPt + into * (0.12f + depth / 2f);
            var go = Place(name, parent, pos.x, pos.y, yaw + Random.Range(-6f, 6f));
            if (!go) return false;
            var fp = Footprint(go);
            if (!Free(fp, pad)) { Object.DestroyImmediate(go); return false; }
            blocked.Add(fp);
            return true;
        }
    }

    /// <summary>Wall-only pieces that look wrong free-standing at a random angle.</summary>
    static bool TallProp(string n) => new[] { "Bookshelf", "Shelves", "Rack", "Stand", "Statue", "Armour", "Suit", "Line", "Trellis", "Fence", "Hedge", "Board" }.Any(n.Contains);

    static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
    static Vector2 Pt(KitRun r, float s) => r.alongX ? new Vector2(s, r.c) : new Vector2(r.c, s);

    static bool IsCorner(List<KitRun> runs, KitRun run, float s)
    {
        var p = Pt(run, s);
        foreach (var o in runs)
        {
            if (o.alongX == run.alongX) continue;
            var a = Pt(o, o.a); var b = Pt(o, o.b);
            if ((p - a).sqrMagnitude < 0.1f || (p - b).sqrMagnitude < 0.1f) return true;
        }
        return false;
    }

    /// <summary>Doorway centres of a room: gaps in its wall runs along the room rectangle's edges.</summary>
    static IEnumerable<Vector2> Doorways(List<KitRun> runs, Rect rr)
    {
        var edges = new[] { (true, rr.yMin, rr.xMin, rr.xMax), (true, rr.yMax, rr.xMin, rr.xMax), (false, rr.xMin, rr.yMin, rr.yMax), (false, rr.xMax, rr.yMin, rr.yMax) };
        foreach (var (alongX, c, a, b) in edges)
        {
            float gapStart = float.NaN;
            for (float s = a + 0.25f; s <= b; s += 0.5f)
            {
                bool wall = s >= b - 0.01f || runs.Any(k => k.alongX == alongX && Mathf.Abs(k.c - c) < 0.3f && s >= k.a - 0.01f && s <= k.b + 0.01f);
                if (!wall && float.IsNaN(gapStart)) gapStart = s;
                if (wall && !float.IsNaN(gapStart))
                {
                    float mid = (gapStart + s) / 2f;
                    yield return alongX ? new Vector2(mid, c) : new Vector2(c, mid);
                    gapStart = float.NaN;
                }
            }
        }
    }

    static float SegRectDist(Vector2 a, Vector2 b, Rect r)
    {
        float best = float.MaxValue;
        for (int i = 0; i <= 16; i++)
        {
            var p = Vector2.Lerp(a, b, i / 16f);
            float dx = Mathf.Max(r.xMin - p.x, 0, p.x - r.xMax), dz = Mathf.Max(r.yMin - p.y, 0, p.y - r.yMax);
            best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
        }
        return best;
    }

    static Rect Footprint(GameObject go)
    {
        bool any = false; var b = new Bounds();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.name.Contains("_LOD1") || r.name.Contains("_LOD2")) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) b = new Bounds(go.transform.position, Vector3.one * 0.3f);
        return Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
    }

    static readonly Dictionary<string, Vector2> prefabSize = new Dictionary<string, Vector2>();
    /// <summary>Unrotated prefab footprint (x = width along the wall, y = depth).</summary>
    static Vector2 PrefabSize(string name)
    {
        if (prefabSize.TryGetValue(name, out var s)) return s;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(PropPrefab(name));
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var fp = Footprint(go);
        Object.DestroyImmediate(go);
        return prefabSize[name] = new Vector2(fp.width, fp.height);
    }
    static float PrefabWidth(string name) => PrefabSize(name).x;
    static float PrefabDepth(string name) => PrefabSize(name).y;


    // ---------------- Water (lush-stylized pass) ----------------
    const string WaterDir = "Assets/Textures/Water";

    static Material WaterMaterial(string name, float rippleScale, float waveAmp, float waveLen, float foam, Texture2D shore, Vector4 shoreRect)
    {
        string mp = $"Assets/Materials/Props/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!m) { m = new Material(Shader.Find("TITC/ToonWater")); AssetDatabase.CreateAsset(m, mp); }
        var rp = $"{WaterDir}/Water_Ripples.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(rp);
        if (ti.sRGBTexture || ti.wrapMode != TextureWrapMode.Repeat)
        {
            ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.maxTextureSize = 512;
            ti.alphaSource = TextureImporterAlphaSource.None;
            foreach (var plat in new[] { "Android", "iPhone" })
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = plat, overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
        }
        m.SetTexture("_RippleTex", AssetDatabase.LoadAssetAtPath<Texture2D>(rp));
        m.SetTexture("_ShoreTex", shore);
        m.SetVector("_ShoreRect", shoreRect);
        m.SetFloat("_RippleScale", rippleScale);
        m.SetFloat("_WaveAmp", waveAmp);
        m.SetFloat("_WaveLen", waveLen);
        m.SetFloat("_FoamWidth", foam);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Distance (m) from every layout-grid cell to the nearest castle cell (0 inside the castle).</summary>
    static float[,] CastleDistance()
    {
        var dist = new float[NX, NZ];
        var q = new Queue<(int, int)>();
        for (int i = 0; i < NX; i++)
            for (int j = 0; j < NZ; j++)
            {
                if (grid[i, j] > 0) { dist[i, j] = 0; q.Enqueue((i, j)); }
                else dist[i, j] = float.MaxValue;
            }
        while (q.Count > 0)
        {
            var (i, j) = q.Dequeue();
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    if (di == 0 && dj == 0) continue;
                    int a = i + di, b = j + dj;
                    if (a < 0 || b < 0 || a >= NX || b >= NZ) continue;
                    float nd = dist[i, j] + (di != 0 && dj != 0 ? 1.4142f : 1f) * Cell;
                    if (nd < dist[a, b] - 0.001f) { dist[a, b] = nd; q.Enqueue((a, b)); }
                }
        }
        return dist;
    }

    /// <summary>Shore map over the layout grid: 1 at the castle walls, fading to 0 at <paramref name="reach"/> m.</summary>
    static Texture2D BakeShoreMap(float[,] dist, float reach)
    {
        var tex = new Texture2D(NX, NZ, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "MoatShore" };
        var px = new Color32[NX * NZ];
        for (int j = 0; j < NZ; j++)
            for (int i = 0; i < NX; i++)
            {
                float v = Mathf.Clamp01(1f - dist[i, j] / reach);
                px[j * NX + i] = new Color32((byte)(v * v * 255f), 0, 0, 255);
            }
        tex.SetPixels32(px); tex.Apply(false, false);
        string path = $"{WaterDir}/MoatShore.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    static float DistAt(float[,] dist, float x, float z)
    {
        int i = Mathf.FloorToInt((x - MinX) / Cell), j = Mathf.FloorToInt((z - MinZ) / Cell);
        if (i < 0 || j < 0 || i >= NX || j >= NZ) return 99f;
        return dist[i, j];
    }

    static void BuildWater(Transform castle)
    {
        var root = new GameObject("Water").transform;
        const float reach = 6f;
        var dist = CastleDistance();
        var shore = BakeShoreMap(dist, reach);
        var rect = new Vector4(MinX, MinZ, 1f / (NX * Cell), 1f / (NZ * Cell));
        var moatMat = WaterMaterial("M_Water_Moat", 7f, 0.07f, 6f, 0.32f, shore, rect);
        var pondMat = WaterMaterial("M_Water_Pond", 3f, 0.012f, 2.5f, 0.4f, null, Vector4.zero);

        // far water: the old big plane, a little lower (waves are invisible at that size)
        var far = Prim(root, "Moat", PrimitiveType.Cube, new Vector3(10, WaterY - 0.18f, -8), new Vector3(700, 0.1f, 700), moatMat, collider: false);
        far.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // near water: 2.5 m grid chunks, only where water can be seen (outside the castle footprint)
        const float step = 2.5f, margin = 34f, chunk = 25f;
        float x0 = MinX - margin, z0 = MinZ - margin, x1 = MinX + NX * Cell + margin, z1 = MinZ + NZ * Cell + margin;
        int chunks = 0, tris = 0;
        for (float cx = x0; cx < x1; cx += chunk)
            for (float cz = z0; cz < z1; cz += chunk)
            {
                var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
                var index = new Dictionary<(int, int), int>();
                int Vert(int a, int b)
                {
                    if (index.TryGetValue((a, b), out var id)) return id;
                    float x = cx + a * step, z = cz + b * step;
                    id = v.Count; v.Add(new Vector3(x, WaterY, z));
                    col.Add(new Color(Mathf.Clamp01(1f - DistAt(dist, x, z) / 3f), 0, 0, 1)); index[(a, b)] = id;
                    return id;
                }
                int n = Mathf.RoundToInt(chunk / step);
                for (int a = 0; a < n; a++)
                    for (int b = 0; b < n; b++)
                    {
                        float qx = cx + (a + 0.5f) * step, qz = cz + (b + 0.5f) * step;
                        // quads more than 2 m inside the castle footprint are hidden under the floors
                        int gi = Mathf.FloorToInt((qx - MinX) / Cell), gj = Mathf.FloorToInt((qz - MinZ) / Cell);
                        bool inside = true;
                        for (int da = -5; da <= 5 && inside; da += 5)
                            for (int db = -5; db <= 5 && inside; db += 5)
                            {
                                int ii = gi + da, jj = gj + db;
                                inside = ii >= 0 && jj >= 0 && ii < NX && jj < NZ && grid[ii, jj] > 0;
                            }
                        if (inside) continue;
                        int p00 = Vert(a, b), p10 = Vert(a + 1, b), p01 = Vert(a, b + 1), p11 = Vert(a + 1, b + 1);
                        t.AddRange(new[] { p00, p01, p10, p10, p01, p11 });
                    }
                if (t.Count == 0) continue;
                var mesh = new Mesh { name = $"Water_{chunks}" };
                mesh.SetVertices(v); mesh.SetColors(col); mesh.SetTriangles(t, 0);
                mesh.normals = Enumerable.Repeat(Vector3.up, v.Count).ToArray();
                mesh.RecalculateBounds();
                mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + new Vector3(0, 0.6f, 0));
                AssetDatabase.CreateAsset(mesh, $"{CombinedDir}/{combinedCount++:D3}_Water_{chunks}.asset");
                var go = new GameObject($"Moat Water {chunks}");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = moatMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                chunks++; tris += t.Count / 3;
            }

        // pond + well surfaces (ellipse discs, foam at the rim)
        WaterDisc(root, "Pond Water", new Vector3(88f, 0.212f, 3f), 2.78f, 2.05f, pondMat);
        WaterDisc(root, "Well Water", new Vector3(0f, 0.935f, 0f), 0.85f, 0.85f, pondMat);
        root.SetParent(castle);
        foreach (var r in root.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
        Debug.Log($"[Build] water: {chunks} moat chunks, {tris} tris, shore map {NX}x{NZ}");
    }

    static void WaterDisc(Transform parent, string name, Vector3 c, float rx, float rz, Material m)
    {
        const int rings = 7, segs = 32;
        var v = new List<Vector3> { Vector3.zero }; var col = new List<Color> { new Color(0, 0, 0, 1) }; var t = new List<int>();
        for (int r = 1; r <= rings; r++)
        {
            float k = r / (float)rings;
            for (int s = 0; s < segs; s++)
            {
                float a = s * Mathf.PI * 2f / segs;
                v.Add(new Vector3(Mathf.Cos(a) * rx * k, 0, Mathf.Sin(a) * rz * k));
                col.Add(new Color(Mathf.Pow(k, 2.2f), 0, 0, 1));
            }
        }
        for (int s = 0; s < segs; s++) t.AddRange(new[] { 0, 1 + (s + 1) % segs, 1 + s });
        for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int a = 1 + (r - 1) * segs + s, b = 1 + (r - 1) * segs + (s + 1) % segs, cc = a + segs, d = b + segs;
                t.AddRange(new[] { a, b, cc, b, d, cc });
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetColors(col); mesh.SetTriangles(t, 0);
        mesh.normals = Enumerable.Repeat(Vector3.up, v.Count).ToArray();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, $"{CombinedDir}/{combinedCount++:D3}_{name.Replace(' ', '_')}.asset");
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = c;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
    }


    // ---------------- Grass (lush-stylized pass) ----------------
    // Individual blades (5 verts / 3 tris) baked into world-space 8 m chunk meshes, drawn with TITC/ToonGrass.
    // Herb Garden: everywhere; Courtyard: bands along the walls + patches around trees. Blades skip anything solid
    // (a down-ray that hits a collider above the floor). No colliders, probe-lit, not static (not lightmapped).

    static void BuildGrass(Transform castle)
    {
        Physics.SyncTransforms();
        var root = new GameObject("Grass").transform; root.SetParent(castle);
        root.gameObject.AddComponent<GrassInteraction>();
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Props/M_Grass.mat");
        if (!mat) { mat = new Material(Shader.Find("TITC/ToonGrass")); AssetDatabase.CreateAsset(mat, "Assets/Materials/Props/M_Grass.mat"); }
        var rnd = new System.Random(4242);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        var spots = new List<Vector3>();
        void Area(Rect r, float perM2, System.Func<Vector2, bool> keep)
        {
            int n = Mathf.RoundToInt(r.width * r.height * perM2);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector2(R(r.xMin, r.xMax), R(r.yMin, r.yMax));
                if (keep != null && !keep(p)) continue;
                if (Physics.Raycast(new Vector3(p.x, 3f, p.y), Vector3.down, out var hit, 4f, ~(1 << MaskLayer), QueryTriggerInteraction.Ignore) && hit.point.y > 0.06f) continue;
                spots.Add(new Vector3(p.x, 0f, p.y));
            }
        }
        // Herb Garden: the whole lawn (0.2 m in from the walls)
        if (roomRects.TryGetValue("Herb Garden", out var hg))
            Area(Rect.MinMaxRect(hg.xMin + 0.2f, hg.yMin + 0.2f, hg.xMax - 0.2f, hg.yMax - 0.2f), 24f, null);
        // Courtyard: 1.6 m bands along its walls + patches under the trees
        if (roomRects.TryGetValue("Courtyard", out var cy))
        {
            var trees = castle.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("LT_Tree") && cy.Contains(XZ(t.position))).Select(t => XZ(t.position)).ToList();
            Area(cy, 20f, p =>
            {
                float edge = Mathf.Min(Mathf.Min(p.x - cy.xMin, cy.xMax - p.x), Mathf.Min(p.y - cy.yMin, cy.yMax - p.y));
                float jag = 0.45f * Mathf.Sin(p.x * 1.3f) * Mathf.Cos(p.y * 1.1f);
                if (edge < 1.6f + jag) return true;
                foreach (var t in trees) if ((t - p).sqrMagnitude < (2.1f + jag) * (2.1f + jag)) return true;
                return false;
            });
        }

        // chunk + mesh
        int blades = 0, chunks = 0;
        foreach (var grp in spots.GroupBy(s => (Mathf.FloorToInt(s.x / 8f), Mathf.FloorToInt(s.z / 8f))))
        {
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            foreach (var p in grp)
            {
                float a = R(0, Mathf.PI * 2), w = R(0.05f, 0.085f), h = R(0.2f, 0.42f), rand = R(0f, 1f);
                var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var lean = new Vector3(R(-1, 1), 0, R(-1, 1)).normalized * R(0.03f, 0.14f);
                int b = v.Count;
                v.Add(p - side * w * 0.5f); v.Add(p + side * w * 0.5f);
                v.Add(p - side * w * 0.32f + Vector3.up * h * 0.55f + lean * 0.35f);
                v.Add(p + side * w * 0.32f + Vector3.up * h * 0.55f + lean * 0.35f);
                v.Add(p + Vector3.up * h + lean);
                col.Add(new Color(0, rand, 0, 1)); col.Add(new Color(0, rand, 0, 1));
                col.Add(new Color(0.55f, rand, 0, 1)); col.Add(new Color(0.55f, rand, 0, 1));
                col.Add(new Color(1, rand, 0, 1));
                t.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2, b + 2, b + 3, b + 4 });
                blades++;
            }
            var mesh = new Mesh { name = $"Grass_{chunks}", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetColors(col); mesh.SetTriangles(t, 0);
            mesh.SetUVs(0, v.Select(p => new Vector2(p.x, p.z)).ToList());   // the light baker rejects meshes without UVs
            mesh.normals = Enumerable.Repeat(Vector3.up, v.Count).ToArray();
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + new Vector3(0.6f, 0.3f, 0.6f));
            AssetDatabase.CreateAsset(mesh, $"{CombinedDir}/{combinedCount++:D3}_Grass_{chunks}.asset");
            var go = new GameObject($"Grass {chunks}");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.lightProbeUsage = LightProbeUsage.Off;            // uniform SH ambient for the whole field
            chunks++;
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
        Debug.Log($"[Build] grass: {blades} blades in {chunks} chunks ({blades * 3} tris total)");
    }


    // ---------------- Secret passages ----------------

    static void BuildSecretPassages(Transform castle)
    {
        var root = new GameObject("Secret Passages").transform; root.SetParent(castle);
        var shelfWood = Mat("DarkWood", new Color(0.26f, 0.16f, 0.09f));
        var books = Mat("Books", new Color(0.45f, 0.18f, 0.12f));
        var wallStone = Mat("Stone", new Color(0.52f, 0.5f, 0.47f));

        // a) Library <-> Dungeon: swinging bookshelves.
        var libShelf = SwingShelf(root, "Library Bookshelf", new Vector3(40, 0, 57.55f), 180f, new Vector3(40, 0, 55.4f), shelfWood, books);
        var dunShelf = SwingShelf(root, "Dungeon Bookshelf", new Vector3(-48.45f, 0, -96), -90f, new Vector3(-50.6f, 0, -96), shelfWood, books);
        Link(libShelf, dunShelf, PassageKind.Bookshelf, "Just an old bookshelf.", 3f);

        // b) Watchtower <-> Herb Garden: hidden doors in the wall.
        var towerDoor = HiddenDoor(root, "Watchtower Hidden Door", new Vector3(-23.85f, 0, -76), 90f, new Vector3(-21.6f, 0, -76), wallStone);
        var gardenDoor = HiddenDoor(root, "Herb Garden Hidden Door", new Vector3(90, 0, -13.85f), 0f, new Vector3(90, 0, -11.6f), wallStone);
        Link(towerDoor, gardenDoor, PassageKind.HiddenDoor, "The wall is solid stone.", 3f);

        // c) Herb Garden pond <-> Courtyard well.
        var pond = WaterEnd(root, "Herb Garden Pond", new Vector3(88, 0.15f, 3), new Vector3(88, 0, -1.4f), false);
        var well = WaterEnd(root, "Courtyard Well", new Vector3(0, 0.9f, 0), new Vector3(0, 0, -2.6f), true);
        Link(pond, well, PassageKind.Water, "The water is too dark and deep.", 15f);
    }

    static SecretPassage SwingShelf(Transform parent, string name, Vector3 pos, float yaw, Vector3 exit, Material wood, Material books)
    {
        var go = new GameObject(name); go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(pos + Vector3.up * 0.01f, Quaternion.Euler(0, yaw, 0));
        var hinge = new GameObject("Hinge").transform; hinge.SetParent(go.transform, false);
        hinge.localPosition = new Vector3(-1.3f, 0, 0);
        var shelf = (GameObject)PrefabUtility.InstantiatePrefab(PropPrefab("LI_Bookshelf"), hinge);     // art-pass bookshelf, facing the room
        shelf.transform.localPosition = new Vector3(1.3f, 0, 0); shelf.transform.localRotation = Quaternion.Euler(0, 180, 0);
        shelf.transform.localScale = new Vector3(1.625f, 1.2f, 1.2f);
        foreach (var c in shelf.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var sp = go.AddComponent<SecretPassage>();
        sp.animated = hinge;
        sp.exitPoint = Exit(go.transform, exit);
        return sp;
    }

    static SecretPassage HiddenDoor(Transform parent, string name, Vector3 pos, float yaw, Vector3 exit, Material stone)
    {
        var go = new GameObject(name); go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        // The panel is a piece of kit wall filling a 2.4 m opening in the wall run; it sticks out 2 cm (the tell).
        var panel = new GameObject("Door Panel").transform; panel.SetParent(go.transform, false);
        panel.localPosition = new Vector3(0, 1.7f, 0);
        var piece = KitInstance("Wall_Short", panel, Vector3.zero, 0f);
        piece.transform.localPosition = new Vector3(-1.2f, -1.7f, -0.13f);
        piece.transform.localRotation = Quaternion.identity;
        piece.transform.localScale = new Vector3(1.2f, 1f, 1f);
        foreach (var c in piece.GetComponents<Collider>()) Object.DestroyImmediate(c);
        var sp = go.AddComponent<SecretPassage>();
        sp.animated = panel;
        sp.exitPoint = Exit(go.transform, exit);
        return sp;
    }

    static SecretPassage WaterEnd(Transform parent, string name, Vector3 waterCenter, Vector3 exit, bool isWell)
    {
        var go = new GameObject(name); go.transform.SetParent(parent);
        go.transform.position = waterCenter;
        var sp = go.AddComponent<SecretPassage>();
        sp.waterCenter = go.transform;
        sp.isWell = isWell;
        sp.exitPoint = Exit(go.transform, exit);
        return sp;
    }

    static Transform Exit(Transform parent, Vector3 pos)
    {
        var t = new GameObject("Exit").transform; t.SetParent(parent); t.position = pos;
        return t;
    }

    static void Link(SecretPassage a, SecretPassage b, PassageKind kind, string msg, float cooldown)
    {
        foreach (var (p, o) in new[] { (a, b), (b, a) })
        {
            p.other = o; p.kind = kind; p.loyalMessage = msg; p.cooldown = cooldown;
            p.passageName = p.gameObject.name;
        }
    }

    // ---------------- Actors, cameras, managers ----------------

    static readonly (string name, Color color)[] BotDefs =
    {
        // Sallet Knight palette colours (see Docs/ArtStyle.md)
        ("Sir Roland",   new Color32(0xe8, 0x34, 0x3f, 0xff)),
        ("Lady Mira",    new Color32(0x8a, 0x5c, 0xf0, 0xff)),
        ("Brother Tuck", new Color32(0xff, 0xc8, 0x3d, 0xff)),
        ("Squire Ned",   new Color32(0x31, 0xc2, 0x6b, 0xff)),
        ("Dame Elsa",    new Color32(0xff, 0x8a, 0x24, 0xff)),
    };

    static void BuildActorsAndSystems()
    {
        // Player and bots spawn in the Courtyard around the well.
        var player = MakeCharacter("Player", "You", new Color32(0x2e, 0x7b, 0xf0, 0xff), new Vector3(0, 0, -6f), true);
        var bots = new GameObject("Bots");
        for (int i = 0; i < BotDefs.Length; i++)
        {
            float a = (i + 0.5f) / BotDefs.Length * Mathf.PI * 2f;
            var pos = new Vector3(Mathf.Cos(a) * 6.5f, 0, Mathf.Sin(a) * 6.5f + 1f);
            if (NavMesh.SamplePosition(pos, out var hit, 3f, NavMesh.AllAreas)) pos = hit.position;
            var bot = MakeCharacter("Bot " + BotDefs[i].name, BotDefs[i].name, BotDefs[i].color, pos, false);
            bot.transform.SetParent(bots.transform, true);
            var agent = bot.AddComponent<NavMeshAgent>();
            agent.speed = 3.6f; agent.angularSpeed = 720f; agent.acceleration = 14f;
            agent.radius = 0.3f; agent.height = 1.15f; agent.stoppingDistance = 0.3f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            bot.AddComponent<BotBrain>();
        }

        // Player lantern: lights the area the player can see.
        var lantern = new GameObject("Lantern").AddComponent<Light>();
        lantern.transform.SetParent(player.transform, false);
        lantern.transform.localPosition = new Vector3(0, 2.4f, 0.6f);
        lantern.type = LightType.Point; lantern.range = 9f; lantern.intensity = 3f; lantern.color = new Color(1f, 0.85f, 0.65f);
        lantern.shadows = LightShadows.None;
        lantern.enabled = false; // night only (LightingScenarios turns it on)

        // ---- Cameras ----
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.01f, 0.01f, 0.02f);
        cam.farClipPlane = 400f;
        cam.cullingMask = ~(1 << RoofLayer);
        var brain = cam.gameObject.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.6f);
        var target = player.transform.Find("CamTarget");
        var vcamGo = new GameObject("FollowCam");
        var vcam = vcamGo.AddComponent<CinemachineCamera>();
        vcam.Follow = target; vcam.LookAt = target; vcam.Priority = 10;
        var lens = vcam.Lens; lens.FieldOfView = 48f; lens.FarClipPlane = 400f; vcam.Lens = lens;
        var follow = vcamGo.AddComponent<CinemachineFollow>();
        follow.FollowOffset = new Vector3(0, 5.6f, -4.4f);   // ~52° pitch, 7.1 m: tighter, more top-down (Among Us feel)
        var ts = follow.TrackerSettings; ts.BindingMode = BindingMode.WorldSpace; ts.PositionDamping = new Vector3(0.3f, 0.3f, 0.3f);
        follow.TrackerSettings = ts;
        vcamGo.AddComponent<CinemachineRotationComposer>().Damping = Vector2.zero;
        vcamGo.transform.SetPositionAndRotation(target.position + follow.FollowOffset, Quaternion.LookRotation(-follow.FollowOffset));

        var moatGo = new GameObject("MoatCam");
        var moatCam = moatGo.AddComponent<CinemachineCamera>();
        moatCam.Priority = -1;
        var mlens = moatCam.Lens; mlens.FieldOfView = 55f; mlens.FarClipPlane = 400f; moatCam.Lens = mlens;
        moatGo.transform.position = new Vector3(9f, 7.5f, -40f);
        moatGo.transform.rotation = Quaternion.LookRotation(new Vector3(1, 0.5f, -51) - moatGo.transform.position);

        // Top-down map camera (disabled; used for map screenshots).
        var mapGo = new GameObject("MapCamera");
        var map = mapGo.AddComponent<Camera>();
        map.orthographic = true; map.orthographicSize = 100f;
        mapGo.transform.SetPositionAndRotation(new Vector3(14, 200, -8), Quaternion.Euler(90, 0, 0));
        map.cullingMask = ~((1 << MaskLayer) | (1 << RoofLayer));
        map.clearFlags = CameraClearFlags.SolidColor; map.backgroundColor = new Color(0.05f, 0.12f, 0.18f);
        map.farClipPlane = 400f; map.depth = -10; map.enabled = false;

        // ---- FX, vision, wall fading ----
        var fx = new GameObject("FX").AddComponent<FX>();
        fx.discMaterial = FXMat("FX_Disc", Color.white, 1, 4, 3002);
        fx.ringMaterial = FXMat("FX_Ring", Color.white, 2, 4, 3002);
        fx.splashMaterial = FXMat("FX_Splash", Color.white, 1, 4, 3003);

        var visionGo = new GameObject("Vision") { layer = MaskLayer };
        var vision = visionGo.AddComponent<VisionMask>();
        vision.target = player.transform;
        vision.blockers = 1 << WallLayer;
        vision.material = FXMat("FX_VisionDarkness", Color.white, 0, (int)CompareFunction.Always, 4000);

        var fader = cam.gameObject.AddComponent<WallFader>();
        fader.target = player.transform;
        fader.walls = 1 << WallLayer;
        fader.fadedMaterial = FXMat("FX_WallFaded", new Color(0.52f, 0.5f, 0.47f, 0.18f), 0, 4, 3000);

        // ---- Managers ----
        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        gm.wallMask = 1 << WallLayer;
        gm.greatBell = GameObject.Find("GreatBell").transform;
        var center = new GameObject("MeetingCenter"); center.transform.position = new Vector3(0, 0, 47);
        gm.meetingCenter = center.transform; gm.meetingRadius = 6.5f;
        var throwPt = new GameObject("MoatThrowPoint"); throwPt.transform.position = new Vector3(1, 4.3f, -46.3f); // top of the Gatehouse archway
        var landPt = new GameObject("MoatLandingPoint"); landPt.transform.position = new Vector3(1, WaterY, -55f);
        gm.moatThrowPoint = throwPt.transform; gm.moatLandingPoint = landPt.transform;
        gm.moatCamera = moatCam;
        new GameObject("GameUI").AddComponent<GameUI>();

        // Lighting scenario switcher (data assigned after the Day/Night bakes).
        var ls = new GameObject("Lighting Scenarios").AddComponent<LightingScenarios>();
        ls.torches = Object.FindObjectsByType<TorchSconce>(FindObjectsSortMode.None);
        ls.dayOnly = new[] { GameObject.Find("Sun Shafts") };
        ls.nightOnly = new GameObject[0];
        ls.playerLantern = lantern;
        ls.poolCullingMask = 1 << CharLayer; // realtime pool only adds light to characters; walls already have it baked
        var fi = ls.gameObject.AddComponent<FlameInstancer>();
        fi.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FX_FireFlame.mat");
        fi.mesh = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/CastleKit/Torch_Sconce.fbx").OfType<Mesh>().First(m => m.name == "Torch_Flame");
        ls.day = AssetDatabase.LoadAssetAtPath<LightingScenarioData>(ScenarioPath(TimeOfDay.Day));
        ls.night = AssetDatabase.LoadAssetAtPath<LightingScenarioData>(ScenarioPath(TimeOfDay.Night));
    }

    static GameObject MakeCharacter(string goName, string displayName, Color color, Vector3 pos, bool isPlayer)
    {
        var root = new GameObject(goName);
        root.transform.position = pos;
        // Sallet Knight visual (Assets/Prefabs/Characters/SalletKnight.prefab, built by AgentScripts/KnightSetup.cs).
        // Bots get a random outfit; AgentScripts/KnightSetup.ApplyToScene deals them distinct cosmetics instead.
        var knightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/SalletKnight.prefab");
        var knight = (GameObject)PrefabUtility.InstantiatePrefab(knightPrefab, root.transform);
        knight.name = "Knight";
        knight.transform.localPosition = Vector3.zero;
        var cust = knight.GetComponent<CharacterCustomizer>();
        cust.playerColor = color;
        if (!isPlayer) cust.Randomize(new System.Random(displayName.GetHashCode()), 0.65f);
        var camTarget = new GameObject("CamTarget").transform; camTarget.SetParent(root.transform); camTarget.position = pos + Vector3.up * 1.2f;

        var tm = Candy.NameTag(root.transform, isPlayer ? "You" : displayName, Color.white, new Vector3(0, 1.55f, 0), 3.2f);

        var ch = root.AddComponent<Character>();
        ch.displayName = displayName; ch.color = color; ch.isPlayer = isPlayer;
        ch.tintRenderers = new Renderer[0];
        ch.nameLabel = tm;

        var blob = Prim(root.transform, "Blob Shadow", PrimitiveType.Quad, pos + Vector3.up * 0.03f, new Vector3(1.2f, 1.2f, 1f),
            FXMat("FX_BlobShadow", new Color(0f, 0f, 0f, 0.45f), 1, 4, 2999), collider: false);
        blob.transform.rotation = Quaternion.Euler(90, 0, 0);
        blob.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = CharLayer;

        if (isPlayer)
        {
            var cc = root.AddComponent<CharacterController>();
            cc.center = Vector3.up * 0.58f; cc.height = 1.15f; cc.radius = 0.3f; cc.stepOffset = 0.25f;
            root.AddComponent<PlayerController>();
        }
        return root;
    }

    // ---------------- Primitive / material helpers ----------------

    static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material m) =>
        Prim(parent, name, PrimitiveType.Cube, center, size, m);

    static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material m, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent) go.transform.SetParent(parent, true);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static Material Mat(string name, Color color, float metallic = 0f, float smoothness = 0.2f)
    {
        Directory.CreateDirectory(MatDir);
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m || m.shader.name != "Universal Render Pipeline/Lit")
        {
            if (m) AssetDatabase.DeleteAsset(path);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material FXMat(string name, Color color, int mode, int ztest, int queue, bool additive = false)
    {
        Directory.CreateDirectory(MatDir);
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("TITC/FXUnlit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("TITC/FXUnlit");
        m.SetColor("_Color", color);
        m.SetFloat("_Mode", mode);
        m.SetFloat("_ZTest", ztest);
        m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.renderQueue = queue;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void InitFlame()
    {
        flameMat = FXMat("FX_Flame", new Color(1f, 0.55f, 0.15f, 1f), 0, 4, 3001, additive: true);
        flameMat.SetFloat("_Flicker", 1f);
        fireParticleMat = FXMat("FX_FireParticle", Color.white, 1, 4, 3002, additive: true);
    }

    // =====================================================================
    // Baked lighting scenarios
    // =====================================================================

    static void OpenCastle()
    {
        if (SceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    static void Save()
    {
        var sc = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        AssetDatabase.SaveAssets();
    }

    static string ScenarioPath(TimeOfDay tod) => $"Assets/Lighting/{tod}.asset";

    static void SetupLightingSettings()
    {
        Directory.CreateDirectory("Assets/Lighting");
        const string path = "Assets/Lighting/CastleLighting.lighting";
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
        if (!ls) { ls = new LightingSettings { name = "CastleLighting" }; AssetDatabase.CreateAsset(ls, path); }
        ls.bakedGI = true;
        ls.realtimeGI = false;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        ls.lightmapResolution = 3f;
        ls.lightmapPadding = 2;
        ls.lightmapMaxSize = 1024;
        ls.directionalityMode = LightmapsMode.NonDirectional;
        ls.lightmapCompression = LightmapCompression.NormalQuality;
        ls.ao = false;
        ls.directSampleCount = 16;
        ls.indirectSampleCount = 64;
        ls.environmentSampleCount = 64;
        ls.maxBounces = 2;
        ls.filteringMode = LightingSettings.FilterMode.Auto;
        EditorUtility.SetDirty(ls);
        Lightmapping.lightingSettings = ls;
    }

    /// <summary>Turns on the lights that belong to a scenario before baking it.</summary>
    static void PrepareScenario(TimeOfDay tod)
    {
        bool night = tod == TimeOfDay.Night;
        GameObject.Find("Sun").GetComponent<Light>().enabled = !night;
        GameObject.Find("Moon").GetComponent<Light>().enabled = night;
        foreach (var t in Object.FindObjectsByType<TorchSconce>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.bakedLight) t.bakedLight.enabled = night;
            if (t.flame) t.flame.SetActive(night);
        }
        var fill = GameObject.Find("Castle").transform.Find("Day Fill Lights");
        if (fill) foreach (var l in fill.GetComponentsInChildren<Light>(true)) l.enabled = !night;
        var shafts = GameObject.Find("Castle").transform.Find("Sun Shafts");
        if (shafts) shafts.gameObject.SetActive(!night);
        SetAmbient(tod);
    }

    static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.GetSiblingIndex() + t.name : t.name;

    static Renderer[] LightmappedRenderers() =>
        Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < 65534)
            .OrderBy(r => PathOf(r.transform), System.StringComparer.Ordinal)
            .Cast<Renderer>().ToArray();

    public static async System.Threading.Tasks.Task<string> Bake(string which)
    {
        var tod = which == "Night" ? TimeOfDay.Night : TimeOfDay.Day;
        OpenCastle();
        SetupLightingSettings();
        PrepareScenario(tod);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        if (!Lightmapping.BakeAsync()) return "BakeAsync refused to start";
        while (Lightmapping.isRunning && sw.Elapsed.TotalMinutes < 30)
            await System.Threading.Tasks.Task.Delay(1000);
        if (Lightmapping.isRunning) return "bake still running after 30 min";
        return Capture(which) + $" (bake {sw.Elapsed.TotalSeconds:F0}s)";
    }

    /// <summary>Starts a scenario bake and returns at once (poll Lightmapping.isRunning, then call Capture).</summary>
    public static string StartBake(string which)
    {
        var tod = which == "Night" ? TimeOfDay.Night : TimeOfDay.Day;
        OpenCastle();
        SetupLightingSettings();
        PrepareScenario(tod);
        return Lightmapping.BakeAsync() ? $"{tod} bake started" : "BakeAsync refused to start";
    }

    /// <summary>Copies the finished bake's lightmaps/probes into Assets/Lighting/{which}.</summary>
    public static string Capture(string which)
    {
        var tod = which == "Night" ? TimeOfDay.Night : TimeOfDay.Day;
        if (Lightmapping.isRunning) return "bake still running";
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // Copy the baked lightmaps out of the scene's lighting folder so the next bake doesn't overwrite them.
        string dir = $"Assets/Lighting/{tod}";
        if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
        AssetDatabase.CreateFolder("Assets/Lighting", tod.ToString());
        var maps = LightmapSettings.lightmaps;
        var copies = new Texture2D[maps.Length];
        for (int i = 0; i < maps.Length; i++)
        {
            var src = AssetDatabase.GetAssetPath(maps[i].lightmapColor);
            var dst = $"{dir}/Lightmap-{i}{Path.GetExtension(src)}";
            AssetDatabase.CopyAsset(src, dst);
            copies[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        var data = ScriptableObject.CreateInstance<LightingScenarioData>();
        data.timeOfDay = tod;
        data.lightmapColor = copies;
        var probes = LightmapSettings.lightProbes;
        var sh = probes != null ? probes.bakedProbes : new SphericalHarmonicsL2[0];
        data.probeCoefficients = new float[sh.Length * 27];
        for (int p = 0; p < sh.Length; p++) System.Array.Copy(LightingScenarios.ToFloats(sh[p]), 0, data.probeCoefficients, p * 27, 27);
        data.ambientProbe = LightingScenarios.ToFloats(RenderSettings.ambientProbe);
        var rends = LightmappedRenderers();
        data.lightmapIndices = rends.Select(r => r.lightmapIndex).ToArray();
        data.lightmapScaleOffsets = rends.Select(r => r.lightmapScaleOffset).ToArray();
        data.cameraBackground = tod == TimeOfDay.Day ? new Color(0.35f, 0.5f, 0.65f) : new Color(0.01f, 0.01f, 0.03f);
        AssetDatabase.DeleteAsset(ScenarioPath(tod));
        AssetDatabase.CreateAsset(data, ScenarioPath(tod));
        AssetDatabase.SaveAssets();
        Save();
        return $"{tod} baked in {sw.Elapsed.TotalSeconds:F0}s: {maps.Length} lightmap(s) {(maps.Length > 0 && maps[0].lightmapColor ? maps[0].lightmapColor.width + "px" : "")}, {sh.Length} probes, {rends.Length} lightmapped renderers";
    }

    /// <summary>After both bakes: hook the data into the scene switcher and check both bakes packed identically.</summary>
    public static string FinishLighting()
    {
        OpenCastle();
        var day = AssetDatabase.LoadAssetAtPath<LightingScenarioData>(ScenarioPath(TimeOfDay.Day));
        var night = AssetDatabase.LoadAssetAtPath<LightingScenarioData>(ScenarioPath(TimeOfDay.Night));
        var ls = Object.FindAnyObjectByType<LightingScenarios>();
        ls.day = day; ls.night = night;
        ls.renderers = LightmappedRenderers();
        ls.bakeOnlyLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(l => l.lightmapBakeType == LightmapBakeType.Baked).ToArray();
        bool same = day.lightmapIndices.Length == night.lightmapIndices.Length && day.lightmapColor.Length == night.lightmapColor.Length;
        for (int i = 0; same && i < day.lightmapIndices.Length; i++)
            same = day.lightmapIndices[i] == night.lightmapIndices[i] && (day.lightmapScaleOffsets[i] - night.lightmapScaleOffsets[i]).sqrMagnitude < 1e-8f;
        ls.identicalPacking = same;
        // Leave the editor scene showing Day.
        PrepareScenario(TimeOfDay.Day);
        ls.Apply(TimeOfDay.Day, null);
        EditorUtility.SetDirty(ls);
        Save();
        return $"scenarios wired: renderers={ls.renderers.Length} identicalPacking={same} dayMaps={day.lightmapColor.Length} nightMaps={night.lightmapColor.Length}";
    }

}
