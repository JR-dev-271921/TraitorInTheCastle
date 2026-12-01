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
        BuildLightProbes(castle);
        BuildDayFill(castle);
        ApplyStaticFlags(castle);

        // Moat: water all around the castle foundations.
        var water = Prim(null, "Moat", PrimitiveType.Cube, new Vector3(10, WaterY - 0.05f, -8), new Vector3(700, 0.1f, 700),
            Mat("MoatWater", new Color(0.06f, 0.16f, 0.24f), 0.1f, 0.92f), collider: false);
        GameObjectUtility.SetStaticEditorFlags(water, StaticEditorFlags.BatchingStatic); // lit by the ambient probe, no lightmap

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
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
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

    static bool KitFloor(Region r) => r.name != "Herb Garden";   // the garden keeps its grass
    static bool IsDark(Region r) => r.wall && r.wall.name == "DarkStone";

    static GameObject KitPrefab(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{KitPrefabDir}/{n}.prefab");

    static GameObject KitInstance(string n, Transform parent, Vector3 pos, float yaw, Vector3? scale = null)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(KitPrefab(n), parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        if (scale.HasValue) go.transform.localScale = scale.Value;
        return go;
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
        go.transform.SetPositionAndRotation(wallPoint + Vector3.up * 1.42f, Quaternion.LookRotation(outward));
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
    static GameObject Combine(Transform group, string name, Material mat, Transform parent, int layer)
    {
        var cis = new List<CombineInstance>();
        int verts = 0;
        foreach (var mf in group.GetComponentsInChildren<MeshFilter>())
        {
            if (!mf.sharedMesh) continue;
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
        var kitMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CastleKit.mat");
        var darkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CastleKit_Dark.mat");
        var flatMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/KitStoneFlat.mat");
        Material MatFor(int reg) => IsDark(regions[reg]) ? darkMat : kitMat;

        // ---- Floors: 4 m tiles over each floor rectangle (edge tiles scaled), merged per region.
        var floorRoot = new GameObject("Floors").transform; floorRoot.SetParent(kitRoot);
        foreach (var grp in floorRects.GroupBy(f => f.reg))
        {
            var reg = regions[grp.Key];
            var tmp = new GameObject("tmp").transform;
            foreach (var (_, r) in grp)
                for (float x = r.xMin; x < r.xMax - 0.01f; x += 4f)
                    for (float z = r.yMin; z < r.yMax - 0.01f; z += 4f)
                    {
                        float w = Mathf.Min(4f, r.xMax - x), d = Mathf.Min(4f, r.yMax - z);
                        var centre = new Vector2(x + w / 2, z + d / 2);
                        bool wood = reg.name == "Library" || (reg.name == "Stables" && StablesLoft.Contains(centre));
                        KitInstance(wood ? "Floor_Wood" : "Floor_Stone", tmp, new Vector3(x, 0, z), 0f, new Vector3(w / 4f, 1f, d / 4f));
                    }
            Combine(tmp, "Floor " + reg.name, MatFor(grp.Key), floorRoot, 0);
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
                    KitInstance(win ? "Wall_Window" : "Wall_Straight", tmp, At(v), yaw, new Vector3(scale, 1f, 1f));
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
            bool fx = r.sharedMaterial && r.sharedMaterial.shader.name == "TITC/FXUnlit";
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

    static void BuildProps(Transform castle)
    {
        var wood = Mat("Wood", new Color(0.42f, 0.27f, 0.15f));
        var darkWood = Mat("DarkWood", new Color(0.26f, 0.16f, 0.09f));
        var iron = Mat("Iron", new Color(0.15f, 0.15f, 0.17f), 0.6f, 0.4f);
        var gold = Mat("Gold", new Color(0.95f, 0.72f, 0.2f), 0.8f, 0.7f);
        var bronze = Mat("Bronze", new Color(0.7f, 0.45f, 0.2f), 0.7f, 0.6f);
        var red = Mat("Banner", new Color(0.6f, 0.08f, 0.08f));
        var blue = Mat("BannerBlue", new Color(0.12f, 0.2f, 0.55f));
        var leaf = Mat("Leaf", new Color(0.2f, 0.42f, 0.18f));
        var hay = Mat("Hay", new Color(0.85f, 0.72f, 0.35f));
        var stone = Mat("PropStone", new Color(0.55f, 0.53f, 0.5f));
        var water = Mat("Water", new Color(0.1f, 0.25f, 0.38f), 0.1f, 0.95f);
        var cloth = Mat("Sack", new Color(0.7f, 0.62f, 0.45f));
        var paper = Mat("Parchment", new Color(0.9f, 0.85f, 0.7f));
        var paperWhite = Mat("CandleWax", new Color(0.95f, 0.92f, 0.82f));
        var books = Mat("Books", new Color(0.45f, 0.18f, 0.12f));
        var steel = Mat("Steel", new Color(0.7f, 0.72f, 0.75f), 0.8f, 0.6f);
        var soil = Mat("Soil", new Color(0.3f, 0.2f, 0.12f));
        var horse = Mat("Horse", new Color(0.4f, 0.26f, 0.15f));

        Transform G(string n) { var t = new GameObject(n).transform; t.SetParent(castle); return t; }

        // ---------- Courtyard ----------
        var cy = G("Courtyard Props");
        // Hero well from the castle kit (also the secret-passage exit; its water surface is at y=0.68).
        var wellGo = KitInstance("Well_Courtyard", cy, Vector3.zero, 0f);
        // Keep the NavMesh off the well (no islands on its roof or inside the ring).
        var wellNav = wellGo.AddComponent<NavMeshModifierVolume>();
        wellNav.center = new Vector3(0, 1.5f, 0); wellNav.size = new Vector3(3.6f, 5f, 3.6f); wellNav.area = 1; // Not Walkable
        Cart(cy, new Vector3(-14, 0, 12), 20f, wood, darkWood, hay);
        Cart(cy, new Vector3(14, 0, -11), -35f, wood, darkWood, cloth);
        Box(cy, "Crate", new Vector3(17, 0.6f, 15), Vector3.one * 1.2f, wood);
        Box(cy, "Crate", new Vector3(18.3f, 0.6f, 15.2f), Vector3.one * 1.2f, wood);
        Box(cy, "Crate", new Vector3(17.6f, 1.8f, 15.1f), Vector3.one * 1.2f, wood);
        Box(cy, "Crate", new Vector3(-17, 0.5f, -14), Vector3.one * 1f, wood);
        Box(cy, "Crate", new Vector3(-18.5f, 0.5f, -15), Vector3.one * 1f, wood);
        Station("Draw Water", "Courtyard", MiniGameKind.DrawWater, "", new Vector3(0, 0, 1.8f), new Vector3(0, 0, 3.1f));
        foreach (var p in new[] { new Vector3(-10, 0, 15), new Vector3(10, 0, 15), new Vector3(-10, 0, -15), new Vector3(10, 0, -15), new Vector3(-19, 0, -3), new Vector3(19, 0, 3) })
            LampPost(cy, p);

        // ---------- Great Hall ----------
        var gh = G("Great Hall Props");
        foreach (var x in new[] { -10f, 10f })
        {
            Box(gh, "Feast Table", new Vector3(x, 0.45f, 46), new Vector3(2.2f, 0.9f, 16), wood);
            Box(gh, "Bench", new Vector3(x - 1.8f, 0.25f, 46), new Vector3(0.6f, 0.5f, 15), darkWood);
            Box(gh, "Bench", new Vector3(x + 1.8f, 0.25f, 46), new Vector3(0.6f, 0.5f, 15), darkWood);
            for (int g = 0; g < 4; g++)
                Prim(gh, "Goblet", PrimitiveType.Cylinder, new Vector3(x, 1.05f, 40 + g * 4), new Vector3(0.2f, 0.15f, 0.2f), gold, collider: false);
        }
        Box(gh, "Dais", new Vector3(0, 0.15f, 61.5f), new Vector3(8, 0.3f, 4), AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/KitStoneFlat.mat"));
        for (float dx = GreatHallDais.xMin; dx < GreatHallDais.xMax - 0.01f; dx += 4f)   // wooden dais floor
            foreach (var c in KitInstance("Floor_Wood", gh, new Vector3(dx, 0.3f, GreatHallDais.yMin), 0f).GetComponents<Collider>()) Object.DestroyImmediate(c);
        foreach (var x in new[] { -15.5f, 15.5f })
            foreach (var z in new[] { 39f, 47f })
                KitInstance("Pillar_Stone", gh, new Vector3(x, 0, z), 0f);
        Box(gh, "Throne Seat", new Vector3(0, 0.8f, 62f), new Vector3(1.8f, 1f, 1.4f), gold);
        Box(gh, "Throne Back", new Vector3(0, 2.1f, 62.7f), new Vector3(1.8f, 2.6f, 0.3f), gold).GetComponent<Collider>().enabled = false;
        Box(gh, "Carpet", new Vector3(0, 0.01f, 45), new Vector3(4, 0.02f, 22), red).GetComponent<Collider>().enabled = false;
        foreach (var x in new[] { -15f, -6f, 6f, 15f })
            Box(gh, "Banner", new Vector3(x, 2.1f, 63.65f), new Vector3(1.6f, 2.4f, 0.1f), x < 0 ? red : blue).GetComponent<Collider>().enabled = false;
        foreach (var x in new[] { -3.2f, 3.2f }) // big main doors, swung open
        {
            var door = Box(gh, "Main Door", new Vector3(Mathf.Sign(x) * 2.15f, 1.45f, 35.3f), new Vector3(0.2f, 2.9f, 2f), darkWood); // leaves swung open inside the archway
            door.GetComponent<Collider>().enabled = false;
        }
        var bell = new GameObject("GreatBell").transform; bell.SetParent(gh); bell.position = new Vector3(14, 0, 58);
        Box(bell, "Post L", new Vector3(12.6f, 1.75f, 58), new Vector3(0.35f, 3.5f, 0.35f), wood);
        Box(bell, "Post R", new Vector3(15.4f, 1.75f, 58), new Vector3(0.35f, 3.5f, 0.35f), wood);
        Box(bell, "Beam", new Vector3(14, 3.4f, 58), new Vector3(3.2f, 0.35f, 0.35f), wood).GetComponent<Collider>().enabled = false;
        Prim(bell, "Bell", PrimitiveType.Cylinder, new Vector3(14, 2.5f, 58), new Vector3(1.5f, 0.6f, 1.5f), gold, collider: false);
        Prim(bell, "Bell Lip", PrimitiveType.Cylinder, new Vector3(14, 1.95f, 58), new Vector3(1.8f, 0.08f, 1.8f), gold, collider: false);
        // Chandelier hanging between the meeting area and the throne.
        var chand = new GameObject("Chandelier").transform; chand.SetParent(gh); chand.position = new Vector3(0, 3.1f, 55.5f);
        Prim(chand, "Chandelier Ring", PrimitiveType.Cylinder, new Vector3(0, 3.1f, 55.5f), new Vector3(3f, 0.04f, 3f), iron, collider: false);
        for (int c = 0; c < 5; c++)
        {
            float a = c * Mathf.PI * 2f / 5f;
            var cp = new Vector3(Mathf.Cos(a) * 1.35f, 3.3f, 55.5f + Mathf.Sin(a) * 1.35f);
            Prim(chand, "Candle", PrimitiveType.Cylinder, cp, new Vector3(0.14f, 0.2f, 0.14f), paperWhite, collider: false);
            Fire(chand, cp + Vector3.up * 0.32f, 0.14f, 9f, 2.2f, new Vector3(0, 3.0f, 55.5f), withLight: c == 0);
        }
        Station("Light the Chandelier", "Great Hall", MiniGameKind.Chandelier, "", new Vector3(0, 0, 55.5f), new Vector3(0, 0, 53.6f));

        // ---------- Kitchen ----------
        var k = G("Kitchen Props");
        Prim(k, "Cauldron", PrimitiveType.Cylinder, new Vector3(-50, 0.6f, 43), new Vector3(1.8f, 0.6f, 1.8f), iron);
        Prim(k, "Stew", PrimitiveType.Cylinder, new Vector3(-50, 1.21f, 43), new Vector3(1.6f, 0.02f, 1.6f), Mat("Stew", new Color(0.55f, 0.3f, 0.12f)), collider: false);
        Box(k, "Fireplace", new Vector3(-50, 1.6f, 55.1f), new Vector3(6, 3.2f, 1.6f), Mat("Brick", new Color(0.5f, 0.24f, 0.17f)));
        Box(k, "Fire", new Vector3(-50, 0.5f, 54.2f), new Vector3(3, 0.8f, 0.3f), flameMat).GetComponent<Collider>().enabled = false;
        var hearth = new GameObject("Hearth Light").AddComponent<Light>(); hearth.transform.SetParent(k);
        hearth.transform.position = new Vector3(-50, 1.2f, 53.2f); hearth.type = LightType.Point; hearth.range = 8f; hearth.intensity = 2.2f;
        hearth.color = new Color(1f, 0.5f, 0.2f); hearth.lightmapBakeType = LightmapBakeType.Baked; hearth.shadows = LightShadows.Hard; // the cooking fire never goes out
        foreach (var x in new[] { -58f, -42f })
        {
            Box(k, "Table", new Vector3(x, 0.45f, 38), new Vector3(4.5f, 0.9f, 1.8f), wood);
            Prim(k, "Bread", PrimitiveType.Sphere, new Vector3(x + 1, 1.0f, 38), new Vector3(0.5f, 0.25f, 0.35f), hay, collider: false);
        }
        foreach (var p in new[] { new Vector3(-62, 0, 52), new Vector3(-61, 0, 50.6f), new Vector3(-62.3f, 0, 49.3f) })
            Prim(k, "Sack", PrimitiveType.Sphere, p + Vector3.up * 0.5f, new Vector3(0.9f, 1f, 0.8f), cloth);
        foreach (var p in new[] { new Vector3(-38, 0, 54), new Vector3(-39.3f, 0, 54.2f), new Vector3(-38.5f, 0, 52.8f), new Vector3(-62, 0, 33) })
            Prim(k, "Barrel", PrimitiveType.Cylinder, p + Vector3.up * 0.6f, new Vector3(1f, 0.6f, 1f), wood);
        Station("Stir the Stew", "Kitchen", MiniGameKind.StirStew, "", new Vector3(-50, 0, 43), new Vector3(-50, 0, 40.6f));

        // ---------- Library ----------
        var lib = G("Library Props");
        foreach (var p in new[] { new Vector3(44, 0, 40), new Vector3(56, 0, 40), new Vector3(56, 0, 52) })
            Shelf(lib, p, new Vector3(6, 3f, 0.8f), darkWood, books);
        Shelf(lib, new Vector3(61.5f, 0, 47), new Vector3(0.8f, 3f, 8), darkWood, books);
        foreach (var p in new[] { new Vector3(47, 0, 46), new Vector3(47, 0, 51.5f) })
        {
            Box(lib, "Reading Desk", p + Vector3.up * 0.45f, new Vector3(2.4f, 0.9f, 1.2f), wood);
            Prim(lib, "Scroll", PrimitiveType.Cylinder, p + new Vector3(-0.5f, 1f, 0), new Vector3(0.15f, 0.4f, 0.15f), paper, collider: false)
                .transform.rotation = Quaternion.Euler(0, 0, 90);
            Prim(lib, "Scroll", PrimitiveType.Cylinder, p + new Vector3(0.4f, 1f, 0.2f), new Vector3(0.15f, 0.35f, 0.15f), paper, collider: false)
                .transform.rotation = Quaternion.Euler(0, 40, 90);
        }
        Prim(lib, "Scroll Pile", PrimitiveType.Cylinder, new Vector3(39, 0.3f, 39), new Vector3(1.2f, 0.3f, 1.2f), paper);
        Station("Copy the Scroll", "Library", MiniGameKind.CopyScroll, "", new Vector3(47, 0, 51.5f), new Vector3(47, 0, 49.6f));

        // ---------- Treasury ----------
        var tr = G("Treasury Props");
        foreach (var p in new[] { new Vector3(52, 0, 84.5f), new Vector3(55, 0, 84.5f), new Vector3(58.5f, 0, 84), new Vector3(46, 0, 84.5f) })
        {
            Box(tr, "Chest", p + Vector3.up * 0.45f, new Vector3(1.4f, 0.9f, 0.9f), darkWood);
            Box(tr, "Chest Lid", p + Vector3.up * 0.95f, new Vector3(1.45f, 0.12f, 0.95f), gold).GetComponent<Collider>().enabled = false;
        }
        foreach (var p in new[] { new Vector3(47, 0, 77.5f), new Vector3(56, 0, 76), new Vector3(57.5f, 0, 79) })
            Prim(tr, "Coin Pile", PrimitiveType.Sphere, p, new Vector3(1.8f, 0.7f, 1.8f), gold);
        // Locked gate in front of the vault alcove.
        var gate = new GameObject("Locked Gate").transform; gate.SetParent(tr);
        for (float x = 50.2f; x < 60f; x += 0.45f)
            Prim(gate, "Bar", PrimitiveType.Cylinder, new Vector3(x, 1.6f, 81.5f), new Vector3(0.1f, 1.6f, 0.1f), iron, collider: false);
        Box(gate, "Gate Rail", new Vector3(55, 3.1f, 81.5f), new Vector3(10, 0.2f, 0.2f), iron).GetComponent<Collider>().enabled = false;
        Box(gate, "Gate Blocker", new Vector3(55, 1.6f, 81.5f), new Vector3(10, 3.2f, 0.3f), iron).GetComponent<Renderer>().enabled = false;
        Box(gate, "Padlock", new Vector3(54.8f, 1.2f, 81.3f), new Vector3(0.35f, 0.45f, 0.2f), gold).GetComponent<Collider>().enabled = false;
        Station("Count the Coins", "Treasury", MiniGameKind.CountCoins, "", new Vector3(47, 0, 77.5f), new Vector3(47, 0, 75.4f));

        // ---------- Forge ----------
        var fo = G("Forge Props");
        Box(fo, "Furnace", new Vector3(-61, 1.5f, -2.5f), new Vector3(4, 3, 3), Mat("Brick", new Color(0.5f, 0.24f, 0.17f)));
        Box(fo, "Furnace Mouth", new Vector3(-59f, 0.9f, -2.5f), new Vector3(0.1f, 1.2f, 1.6f), flameMat).GetComponent<Collider>().enabled = false;
        var glow = new GameObject("Furnace Glow").AddComponent<Light>(); glow.transform.SetParent(fo);
        glow.transform.position = new Vector3(-58, 1.2f, -2.5f); glow.type = LightType.Point; glow.range = 8; glow.intensity = 2.4f; glow.color = new Color(1f, 0.45f, 0.15f);
        glow.lightmapBakeType = LightmapBakeType.Baked; glow.shadows = LightShadows.Hard; // the forge burns day and night
        Box(fo, "Bellows", new Vector3(-57.5f, 0.5f, 0.5f), new Vector3(1.4f, 0.6f, 2.2f), Mat("Leather", new Color(0.35f, 0.22f, 0.12f)));
        Box(fo, "Anvil Base", new Vector3(-53, 0.4f, -9), new Vector3(0.8f, 0.8f, 0.8f), darkWood);
        Box(fo, "Anvil", new Vector3(-53, 1.0f, -9), new Vector3(1.6f, 0.4f, 0.7f), iron);
        Prim(fo, "Quench Barrel", PrimitiveType.Cylinder, new Vector3(-50, 0.5f, -14), new Vector3(1.2f, 0.5f, 1.2f), wood);
        Prim(fo, "Coal Pile", PrimitiveType.Sphere, new Vector3(-62, 0.3f, -14), new Vector3(2.5f, 0.8f, 2.5f), Mat("Coal", new Color(0.08f, 0.08f, 0.08f)));
        Station("Pump the Bellows", "Forge", MiniGameKind.PumpBellows, "", new Vector3(-57.5f, 0, 0.5f), new Vector3(-55.4f, 0, 0.5f));

        // ---------- Armoury ----------
        var ar = G("Armoury Props");
        foreach (var z in new[] { -34f, -40f, -46f })
        {
            Box(ar, "Weapon Rack", new Vector3(-63.2f, 1.1f, z), new Vector3(0.5f, 2.2f, 3.6f), darkWood);
            for (int s = 0; s < 4; s++)
                Box(ar, "Spear", new Vector3(-62.9f, 1.4f, z - 1.2f + s * 0.8f), new Vector3(0.08f, 2.4f, 0.08f), steel).GetComponent<Collider>().enabled = false;
        }
        foreach (var z in new[] { -34f, -38f, -42f })
        {
            Prim(ar, "Armour Stand", PrimitiveType.Cylinder, new Vector3(-46, 0.9f, z), new Vector3(0.7f, 0.9f, 0.5f), steel);
            Prim(ar, "Armour Helm", PrimitiveType.Sphere, new Vector3(-46, 2.0f, z), Vector3.one * 0.55f, steel, collider: false);
        }
        Box(ar, "Grindstone Base", new Vector3(-54, 0.4f, -44), new Vector3(1.6f, 0.8f, 0.8f), wood);
        Prim(ar, "Grindstone Wheel", PrimitiveType.Cylinder, new Vector3(-54, 1.2f, -44), new Vector3(1.3f, 0.12f, 1.3f), Mat("Whetstone", new Color(0.55f, 0.5f, 0.42f)), collider: false)
            .transform.rotation = Quaternion.Euler(0, 0, 90);
        Station("Sharpen the Sword", "Armoury", MiniGameKind.SharpenSword, "", new Vector3(-54, 0, -44), new Vector3(-54, 0, -41.8f));

        // ---------- Dungeon ----------
        var du = G("Dungeon Props");
        for (int c = 0; c < 3; c++)
        {
            float zc = -99 + c * 6;
            for (float z = zc - 2.8f; z <= zc + 2.8f; z += 0.4f)
                Prim(du, "Cell Bar", PrimitiveType.Cylinder, new Vector3(-62, 1.6f, z), new Vector3(0.09f, 1.6f, 0.09f), iron, collider: false);
            Box(du, "Cell Bars Blocker", new Vector3(-62, 1.6f, zc), new Vector3(0.3f, 3.2f, 5.8f), iron).GetComponent<Renderer>().enabled = false;
            Box(du, "Cell Divider", new Vector3(-65, 1.75f, zc + 3), new Vector3(6, 3.5f, 0.4f), Mat("DarkStone", new Color(0.26f, 0.24f, 0.26f)));
            Box(du, "Straw", new Vector3(-66, 0.05f, zc), new Vector3(2, 0.1f, 2.5f), hay).GetComponent<Collider>().enabled = false;
        }
        foreach (var z in new[] { -86f, -90f, -94f })
            for (int link = 0; link < 5; link++)
                Prim(du, "Chain", PrimitiveType.Cylinder, new Vector3(-48.6f, 2.8f - link * 0.3f, z), new Vector3(0.08f, 0.14f, 0.08f), iron, collider: false);
        Box(du, "Shackle Block", new Vector3(-54, 0.4f, -99), new Vector3(1.5f, 0.8f, 1.5f), Mat("DarkStone", new Color(0.26f, 0.24f, 0.26f)));
        Station("Oil the Chains", "Dungeon", MiniGameKind.OilChains, "", new Vector3(-48.6f, 0, -90), new Vector3(-50.8f, 0, -90));

        // ---------- Chapel ----------
        var ch = G("Chapel Props");
        foreach (var x in new[] { 43.5f, 52.5f })
            foreach (var z in new[] { -10f, -7.5f, 2.5f, 5f })
                Box(ch, "Pew", new Vector3(x, 0.35f, z), new Vector3(5, 0.7f, 0.7f), wood);
        foreach (var pp in new[] { new Vector3(39, 0, -9), new Vector3(39, 0, 6), new Vector3(57.5f, 0, -9), new Vector3(57.5f, 0, -1.5f) })
            KitInstance("Pillar_Stone", ch, pp, 0f);
        Box(ch, "Altar", new Vector3(48, 0.6f, 8.6f), new Vector3(4, 1.2f, 1.4f), Mat("Marble", new Color(0.92f, 0.9f, 0.86f)));
        Prim(ch, "Candle", PrimitiveType.Cylinder, new Vector3(47, 1.45f, 8.6f), new Vector3(0.15f, 0.25f, 0.15f), paper, collider: false);
        Prim(ch, "Candle", PrimitiveType.Cylinder, new Vector3(49, 1.45f, 8.6f), new Vector3(0.15f, 0.25f, 0.15f), paper, collider: false);
        Box(ch, "Stained Glass", new Vector3(48, 2.4f, 9.7f), new Vector3(3, 2, 0.1f), Mat("Glass", new Color(0.3f, 0.35f, 0.8f), 0.2f, 0.9f)).GetComponent<Collider>().enabled = false;
        var bf = new GameObject("Bell Frame").transform; bf.SetParent(ch); bf.position = new Vector3(56.5f, 0, 7.5f);
        var chapelBells = new List<Transform>();
        Box(bf, "Frame L", new Vector3(54.2f, 1.4f, 7.5f), new Vector3(0.25f, 2.8f, 0.25f), wood);
        Box(bf, "Frame R", new Vector3(58.8f, 1.4f, 7.5f), new Vector3(0.25f, 2.8f, 0.25f), wood);
        Box(bf, "Frame Beam", new Vector3(56.5f, 2.8f, 7.5f), new Vector3(4.8f, 0.25f, 0.25f), wood).GetComponent<Collider>().enabled = false;
        for (int i = 0; i < 4; i++)
            chapelBells.Add(Prim(bf, "Small Bell", PrimitiveType.Cylinder, new Vector3(55f + i, 2.3f, 7.5f), new Vector3(0.55f, 0.3f, 0.55f), bronze, collider: false).transform);
        var bellsVisual = bf.gameObject.AddComponent<VisualTask>();
        bellsVisual.kind = VisualTask.Kind.Bells; bellsVisual.parts = chapelBells.ToArray();
        var bellAudio = bf.gameObject.AddComponent<AudioSource>();
        bellAudio.playOnAwake = false; bellAudio.spatialBlend = 1f; bellAudio.minDistance = 4f; bellAudio.maxDistance = 35f; bellAudio.rolloffMode = AudioRolloffMode.Linear;
        bellsVisual.audioSource = bellAudio;
        foreach (var b in chapelBells) dynamicObjects.Add(b.gameObject);
        Station("Ring the Chapel Bells", "Chapel", MiniGameKind.RingBells, "", new Vector3(56.5f, 0, 7.5f), new Vector3(56.5f, 0, 5.2f)).visual = bellsVisual;

        // ---------- Herb Garden ----------
        var hg = G("Herb Garden Props");
        foreach (var p in new[] { new Vector3(77, 0, -8), new Vector3(77, 0, 7), new Vector3(83, 0, -9.5f), new Vector3(93, 0, -8) })
        {
            Box(hg, "Garden Bed", p + Vector3.up * 0.2f, new Vector3(3, 0.4f, 5), soil);
            for (int s = 0; s < 6; s++)
                Prim(hg, "Herb", PrimitiveType.Sphere, p + new Vector3(((s % 2) - 0.5f) * 1.2f, 0.6f, (s / 2 - 1) * 1.4f), Vector3.one * 0.6f, leaf, collider: false);
        }
        Box(hg, "Low Wall", new Vector3(80, 0.4f, -1.5f), new Vector3(6, 0.8f, 0.4f), stone);
        Box(hg, "Low Wall", new Vector3(93, 0.4f, -3.5f), new Vector3(0.4f, 0.8f, 6), stone);
        Prim(hg, "Pond Rim", PrimitiveType.Cylinder, new Vector3(88, 0.1f, 3), new Vector3(7.6f, 0.1f, 7.6f), stone, collider: false);
        Prim(hg, "Pond Water", PrimitiveType.Cylinder, new Vector3(88, 0.13f, 3), new Vector3(6.8f, 0.1f, 6.8f), water, collider: false);
        var pondBlock = new GameObject("Pond Blocker"); pondBlock.transform.SetParent(hg); pondBlock.transform.position = new Vector3(88, 1, 3);
        var cap = pondBlock.AddComponent<CapsuleCollider>(); cap.radius = 3.4f; cap.height = 2f;
        foreach (var p in new[] { new Vector3(90.5f, 0, 9.5f), new Vector3(75, 0, 10.5f) })
        {
            Prim(hg, "Fruit Tree Trunk", PrimitiveType.Cylinder, p + Vector3.up, new Vector3(0.45f, 1f, 0.45f), wood);
            Prim(hg, "Fruit Tree", PrimitiveType.Sphere, p + Vector3.up * 2.6f, new Vector3(2.6f, 2.2f, 2.6f), leaf, collider: false);
        }
        Station("Water the Herbs", "Herb Garden", MiniGameKind.WaterHerbs, "", new Vector3(77, 0, -8), new Vector3(79.5f, 0, -8));
        foreach (var p in new[] { new Vector3(83.5f, 0, 1), new Vector3(92.5f, 0, 1.5f), new Vector3(88, 0, 8.3f) })
            LampPost(hg, p, 2.2f);

        // ---------- Stables ----------
        var st = G("Stables Props");
        foreach (var z in new[] { -39f, -43.5f, -48f, -52.5f })
            Box(st, "Stall Divider", new Vector3(-17, 0.8f, z), new Vector3(6, 1.6f, 0.3f), darkWood);
        foreach (var z in new[] { -41.25f, -45.75f, -50.25f })
        {
            Box(st, "Horse", new Vector3(-16.5f, 1.2f, z), new Vector3(2.4f, 1.1f, 0.9f), horse);
            Box(st, "Horse Neck", new Vector3(-17.9f, 1.9f, z), new Vector3(0.6f, 1.2f, 0.5f), horse).GetComponent<Collider>().enabled = false;
            Box(st, "Horse Head", new Vector3(-18.4f, 2.4f, z), new Vector3(0.9f, 0.45f, 0.45f), horse).GetComponent<Collider>().enabled = false;
        }
        foreach (var p in new[] { new Vector3(-37.5f, 0, -40), new Vector3(-37.5f, 0, -42.5f), new Vector3(-37.4f, 1.4f, -41.2f) })
            Box(st, "Haystack", p + Vector3.up * 0.6f, new Vector3(2, 1.2f, 2.2f), hay);
        Box(st, "Water Trough", new Vector3(-29, 0.4f, -50), new Vector3(4, 0.8f, 1.2f), wood);
        Box(st, "Trough Water", new Vector3(-29, 0.81f, -50), new Vector3(3.6f, 0.02f, 0.9f), water).GetComponent<Collider>().enabled = false;
        Box(st, "Farrier Anvil Base", new Vector3(-24, 0.35f, -46), new Vector3(0.7f, 0.7f, 0.7f), darkWood);
        Box(st, "Farrier Anvil", new Vector3(-24, 0.85f, -46), new Vector3(1.3f, 0.3f, 0.6f), iron);
        Station("Nail the Horseshoe", "Stables", MiniGameKind.NailHorseshoe, "", new Vector3(-24, 0, -46), new Vector3(-24, 0, -48.2f));

        // ---------- Gatehouse ----------
        var ga = G("Gatehouse Props");
        // Kit portcullis sits in the wide archway of the south (moat) wall.
        KitInstance("Gate_Portcullis", ga, new Vector3(1f, 0f, KitGateZ), 0f).name = "Portcullis";
        Box(ga, "Guard Post", new Vector3(7, 1.2f, -36), new Vector3(2.2f, 2.4f, 2.2f), darkWood);
        Box(ga, "Guard Post Roof", new Vector3(7, 2.6f, -36), new Vector3(2.8f, 0.3f, 2.8f), red).GetComponent<Collider>().enabled = false;
        foreach (var bp in new[] { new Vector3(-5, 0, -36), new Vector3(-5, 0, -43.5f) })
        {
            Prim(ga, "Brazier", PrimitiveType.Cylinder, bp + Vector3.up * 0.5f, new Vector3(0.9f, 0.5f, 0.9f), iron);
            Fire(ga, bp + Vector3.up * 1.15f, 0.6f, 8f, 2.4f, bp + Vector3.up * 1.6f);
        }
        var crank = Prim(ga, "Portcullis Crank", PrimitiveType.Cylinder, new Vector3(5.6f, 1.2f, -45.1f), new Vector3(1.2f, 0.08f, 1.2f), darkWood, collider: false);
        crank.transform.rotation = Quaternion.Euler(90, 0, 0);
        Box(ga, "Crank Post", new Vector3(5.6f, 0.6f, -45.4f), new Vector3(0.3f, 1.2f, 0.3f), iron);
        Station("Raise the Portcullis", "Gatehouse", MiniGameKind.RaisePortcullis, "", new Vector3(5.6f, 0, -45.1f), new Vector3(5.6f, 0, -43.1f));

        // ---------- Watchtower ----------
        var wt = G("Watchtower Props");
        Prim(wt, "Stair Column", PrimitiveType.Cylinder, new Vector3(-13, 1.7f, -77), new Vector3(1.2f, 1.7f, 1.2f), stone);
        for (int s = 0; s < 22; s++)
        {
            float a = s * 30f;
            var step = Box(wt, "Spiral Step", new Vector3(-13, 0.1f + s * 0.15f, -77), new Vector3(2.6f, 0.15f, 0.7f), stone);
            step.transform.rotation = Quaternion.Euler(0, a, 0);
            step.transform.position += step.transform.right * 1.3f;
            step.GetComponent<Collider>().enabled = false;
        }
        Box(wt, "Lookout Platform", new Vector3(-13, 3.45f, -77), new Vector3(3f, 0.15f, 3f), darkWood).GetComponent<Collider>().enabled = false;
        Prim(wt, "Banner Pole", PrimitiveType.Cylinder, new Vector3(-21.5f, 3.5f, -70.5f), new Vector3(0.2f, 3.5f, 0.2f), wood);
        var rig = new GameObject("Banner Rig").transform; rig.SetParent(wt); rig.position = new Vector3(-21.5f, 0, -70.5f);
        var bannerCloth = Box(rig, "Banner Cloth", new Vector3(-20.7f, 1.2f, -70.5f), new Vector3(1.6f, 1.1f, 0.05f), red);
        bannerCloth.GetComponent<Collider>().enabled = false;
        var bannerVisual = rig.gameObject.AddComponent<VisualTask>();
        bannerVisual.kind = VisualTask.Kind.Banner; bannerVisual.parts = new[] { bannerCloth.transform }; bannerVisual.bannerBottom = 1.2f; bannerVisual.bannerTop = 6.2f;
        dynamicObjects.Add(bannerCloth);
        Prim(wt, "Signal Brazier", PrimitiveType.Cylinder, new Vector3(-19, 0.6f, -77.5f), new Vector3(1.2f, 0.6f, 1.2f), iron);
        Fire(wt, new Vector3(-19, 1.35f, -77.5f), 0.7f, 9f, 2.6f, new Vector3(-19, 1.9f, -77.5f));
        Station("Raise the Banner", "Watchtower", MiniGameKind.RaiseBanner, "", new Vector3(-21.5f, 0, -70.5f), new Vector3(-19.6f, 0, -71.6f)).visual = bannerVisual;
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
        var well = WaterEnd(root, "Courtyard Well", new Vector3(0, 0.7f, 0), new Vector3(0, 0, -2.6f), true);
        Link(pond, well, PassageKind.Water, "The water is too dark and deep.", 15f);
    }

    static SecretPassage SwingShelf(Transform parent, string name, Vector3 pos, float yaw, Vector3 exit, Material wood, Material books)
    {
        var go = new GameObject(name); go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(pos + Vector3.up * 0.01f, Quaternion.Euler(0, yaw, 0));
        var hinge = new GameObject("Hinge").transform; hinge.SetParent(go.transform, false);
        hinge.localPosition = new Vector3(-1.3f, 0, 0);
        var shelf = Box(hinge, "Shelf", Vector3.zero, new Vector3(2.6f, 3f, 0.6f), wood);
        shelf.transform.localPosition = new Vector3(1.3f, 1.5f, 0); shelf.transform.localRotation = Quaternion.identity;
        Object.DestroyImmediate(shelf.GetComponent<Collider>());
        for (int row = 0; row < 3; row++)
        {
            var b = Box(hinge, "Books", Vector3.zero, new Vector3(2.3f, 0.6f, 0.66f), books);
            b.transform.localPosition = new Vector3(1.3f, 0.6f + row * 0.9f, 0); b.transform.localRotation = Quaternion.identity;
            Object.DestroyImmediate(b.GetComponent<Collider>());
        }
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
        ("Sir Roland",   new Color(0.85f, 0.12f, 0.15f)),
        ("Lady Mira",    new Color(0.65f, 0.3f, 0.9f)),
        ("Brother Tuck", new Color(0.6f, 0.38f, 0.16f)),
        ("Squire Ned",   new Color(0.2f, 0.75f, 0.25f)),
        ("Dame Elsa",    new Color(1f, 0.55f, 0.1f)),
    };

    static void BuildActorsAndSystems()
    {
        // Player and bots spawn in the Courtyard around the well.
        var player = MakeCharacter("Player", "You", new Color(0.2f, 0.45f, 0.95f), new Vector3(0, 0, -6f), true);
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
            agent.radius = 0.4f; agent.height = 2f; agent.stoppingDistance = 0.3f;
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
        follow.FollowOffset = new Vector3(0, 13f, -7.5f);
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
        var mat = Mat("Char_" + displayName.Replace(" ", ""), color);
        var body = Prim(root.transform, "Body", PrimitiveType.Capsule, pos + Vector3.up * 0.95f, new Vector3(0.85f, 0.95f, 0.85f), mat, collider: false);
        Prim(root.transform, "Helmet", PrimitiveType.Sphere, pos + Vector3.up * 1.75f, new Vector3(0.75f, 0.55f, 0.75f),
            Mat("Steel", new Color(0.7f, 0.72f, 0.75f), 0.8f, 0.6f), collider: false);
        Box(root.transform, "Visor", pos + new Vector3(0, 1.55f, 0.33f), new Vector3(0.55f, 0.22f, 0.2f),
            Mat("Visor", new Color(0.1f, 0.12f, 0.2f), 0.2f, 0.9f)).GetComponent<Collider>().enabled = false;
        Box(root.transform, "Plume", pos + new Vector3(0, 2.1f, -0.05f), new Vector3(0.12f, 0.35f, 0.55f), mat)
            .GetComponent<Collider>().enabled = false;
        var camTarget = new GameObject("CamTarget").transform; camTarget.SetParent(root.transform); camTarget.position = pos + Vector3.up * 1.2f;

        var labelGo = new GameObject("NameLabel");
        labelGo.transform.SetParent(root.transform);
        labelGo.transform.position = pos + Vector3.up * 2.85f;
        var tm = labelGo.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font; tm.fontSize = 64; tm.characterSize = 0.06f; tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center; tm.text = isPlayer ? "You" : displayName; tm.color = Color.white;
        labelGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        labelGo.AddComponent<Billboard>();

        var ch = root.AddComponent<Character>();
        ch.displayName = displayName; ch.color = color; ch.isPlayer = isPlayer;
        ch.tintRenderers = new Renderer[] { body.GetComponent<Renderer>() };
        ch.nameLabel = tm;

        var blob = Prim(root.transform, "Blob Shadow", PrimitiveType.Quad, pos + Vector3.up * 0.03f, new Vector3(1.2f, 1.2f, 1f),
            FXMat("FX_BlobShadow", new Color(0f, 0f, 0f, 0.45f), 1, 4, 2999), collider: false);
        blob.transform.rotation = Quaternion.Euler(90, 0, 0);
        blob.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = CharLayer;

        if (isPlayer)
        {
            var cc = root.AddComponent<CharacterController>();
            cc.center = Vector3.up * 1f; cc.height = 2f; cc.radius = 0.4f; cc.stepOffset = 0.3f;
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
