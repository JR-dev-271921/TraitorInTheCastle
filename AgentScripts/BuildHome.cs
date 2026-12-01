using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds Assets/Scenes/Home.unity: the Home stage (castle battlements, banners, sky + clouds, round stage, confetti,
/// 5-knight lineup) and the Lobby stage (purple hall, round table with the room code, red carpet, 6 knights).
/// Run: unity command script run --file AgentScripts/BuildHome.cs --entry BuildHome.Build
/// </summary>
public static class BuildHome
{
    const string ScenePath = "Assets/Scenes/Home.unity";
    const string MeshDir = "Assets/Models/Home";
    const string MatDir = "Assets/Materials/Home";
    const float LX = 100f;      // lobby stage offset
    static Texture2D flatTint;

    static Color H(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

    public static string Build()
    {
        Directory.CreateDirectory(MeshDir);
        Directory.CreateDirectory(MatDir);
        flatTint = FlatTint();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- lighting
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = H("a29cd0");
        RenderSettings.ambientEquatorColor = H("8d88b8");
        RenderSettings.ambientGroundColor = H("6c6794");
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 0.8f; sun.color = H("fff4e0");
        sun.shadows = LightShadows.None;
        sun.transform.rotation = Quaternion.Euler(48f, -28f, 0f);

        // ---- materials (TITC/Knight with a flat tint texture = flat toon colour + navy outline)
        var lav = M("Lavender", "d9cdf3"); var lavD = M("LavenderDark", "b9a8e6"); var grass = M("Grass", "6fc76a", 0);
        var stage = M("Stage", "cdbdf0"); var stageD = M("StageSide", "a996d8"); var gold = M("Gold", "ffc83d");
        var red = M("BannerRed", "e8343f"); var blue = M("BannerBlue", "2e7bf0"); var green = M("BannerGreen", "31c26b");
        var goldB = M("BannerGold", "f2a922"); var wood = M("Wood", "b97a45"); var woodL = M("WoodLight", "d39552");
        var woodD = M("WoodDark", "7a4a26"); var hallWall = M("HallWall", "4a3c8c"); var hallLine = M("HallLine", "3a2e72");
        var hallFloor = M("HallFloor", "3b2f74", 0); var floorTile = M("HallFloorTile", "45388a", 0); var carpet = M("Carpet", "a3203a");

        var root = new GameObject("Home Stage").transform;
        // ground + stage
        Obj("Ground", Box(new Vector3(0, -0.05f, 10), new Vector3(120, 0.1f, 80)), grass, root);
        Obj("Stage", Lathe(new[] { (0f, 0f), (6.2f, 0f), (6.2f, 0.3f), (0f, 0.3f) }, 48), stage, root, new Vector3(0, 0, 0.9f), Vector3.one, new Vector3(1f, 1f, 0.62f));
        Obj("StageRing", Lathe(new[] { (4.95f, 0.3f), (5.15f, 0.3f), (5.15f, 0.32f), (4.95f, 0.32f) }, 48, closed: true), gold, root, new Vector3(0, 0, 0.9f), Vector3.one, new Vector3(1f, 1f, 0.62f));
        // battlements
        var wallParts = new List<(Mesh, Matrix4x4)>();
        wallParts.Add((Box(Vector3.zero, new Vector3(60, 3.4f, 0.7f)), Matrix4x4.Translate(new Vector3(0, 1.7f, 7))));
        for (float x = -29f; x <= 29f; x += 2.4f)
            wallParts.Add((Box(Vector3.zero, new Vector3(1.2f, 0.9f, 0.7f)), Matrix4x4.Translate(new Vector3(x, 3.85f, 7))));
        Obj("Battlements", Combine(wallParts), lav, root);
        var bands = new List<(Mesh, Matrix4x4)>();
        foreach (float y in new[] { 0.9f, 2.0f, 3.1f })
            bands.Add((Box(Vector3.zero, new Vector3(60, 0.07f, 0.04f)), Matrix4x4.Translate(new Vector3(0, y, 6.63f))));
        Obj("StoneLines", Combine(bands), lavD, root);
        // banners on the wall
        var banners = new[] { (-8.8f, red), (-5.4f, blue), (5.4f, green), (8.8f, goldB) };
        foreach (var (x, mat) in banners)
        {
            Obj("Banner", Prism(new[] { new Vector2(-0.7f, 0), new Vector2(0.7f, 0), new Vector2(0.7f, -2.5f), new Vector2(0, -1.95f), new Vector2(-0.7f, -2.5f) }, 0.06f),
                mat, root, new Vector3(x, 3.35f, 6.58f), Vector3.one);
            Obj("BannerRod", Box(Vector3.zero, new Vector3(1.7f, 0.12f, 0.12f)), woodD, root, new Vector3(x, 3.38f, 6.55f));
            Obj("Emblem", Prism(new[] { new Vector2(0, 0.34f), new Vector2(0.24f, 0), new Vector2(0, -0.34f), new Vector2(-0.24f, 0) }, 0.04f),
                gold, root, new Vector3(x, 2.1f, 6.53f), Vector3.one);
        }
        // sky gradient + volumetric 3D clouds that drift slowly
        SkyAndClouds(root);
        // confetti
        Confetti(root);
        // knight slots: player in the middle, biggest
        var homeSlots = new List<Transform>();
        var slotDefs = new[] { (0f, 0f, 1.2f, 180f), (-2.3f, 0.9f, 1.05f, 172f), (2.3f, 0.9f, 1.05f, 188f), (-4.4f, 1.6f, 1.0f, 166f), (4.4f, 1.6f, 1.0f, 194f) };
        foreach (var (x, z, s, ry) in slotDefs)
        {
            var t = new GameObject("HomeSlot").transform; t.SetParent(root, false);
            t.position = new Vector3(x, 0.3f, z); t.rotation = Quaternion.Euler(0, ry, 0); t.localScale = Vector3.one * s;
            homeSlots.Add(t);
        }

        // ---- lobby hall
        var lobby = new GameObject("Lobby Stage").transform;
        Obj("HallFloor", Box(new Vector3(LX, -0.1f, 4), new Vector3(34, 0.2f, 30)), hallFloor, lobby);
        var tiles = new List<(Mesh, Matrix4x4)>();
        for (int ix = -8; ix <= 8; ix++)
            for (int iz = -6; iz <= 8; iz++)
                if (((ix + iz) & 1) == 0) tiles.Add((Box(Vector3.zero, new Vector3(2f, 0.02f, 2f)), Matrix4x4.Translate(new Vector3(LX + ix * 2f, 0.005f, iz * 2f))));
        Obj("HallFloorTiles", Combine(tiles), floorTile, lobby);
        Obj("HallBackWallL", Box(new Vector3(LX - 9.7f, 3.5f, 11), new Vector3(14.6f, 7, 0.6f)), hallWall, lobby);
        Obj("HallBackWallR", Box(new Vector3(LX + 9.7f, 3.5f, 11), new Vector3(14.6f, 7, 0.6f)), hallWall, lobby);
        Obj("HallBackWallTop", Box(new Vector3(LX, 6.1f, 11), new Vector3(4.8f, 1.8f, 0.6f)), hallWall, lobby);
        Obj("HallLeftWall", Box(new Vector3(LX - 15, 3.5f, 4), new Vector3(0.6f, 7, 16)), hallWall, lobby);
        Obj("HallRightWall", Box(new Vector3(LX + 15, 3.5f, 4), new Vector3(0.6f, 7, 16)), hallWall, lobby);
        var bricks = new List<(Mesh, Matrix4x4)>();
        // mortar lines, kept off the doorway (frame spans x +-3.2, up to the arch at ~7.2 m)
        for (float y = 0.6f; y < 7f; y += 0.7f)
            foreach (float sx in new[] { -1f, 1f })
                bricks.Add((Box(Vector3.zero, new Vector3(13.8f, 0.06f, 0.04f)), Matrix4x4.Translate(new Vector3(LX + sx * 10.1f, y, 10.68f))));
        for (float y = 0.6f; y < 7f; y += 0.7f)
            for (float x = -16f + ((int)(y / 0.7f) % 2) * 1.2f; x < 17f; x += 2.4f)
                if (Mathf.Abs(x) > 3.3f)
                    bricks.Add((Box(Vector3.zero, new Vector3(0.06f, 0.7f, 0.04f)), Matrix4x4.Translate(new Vector3(LX + x, y + 0.35f, 10.68f))));
        Obj("HallBricks", Combine(bricks), hallLine, lobby);
        Obj("Carpet", Lathe(new[] { (4.3f, 0f), (6.1f, 0f), (6.1f, 0.04f), (4.3f, 0.04f) }, 56, closed: true), carpet, lobby, new Vector3(LX, 0.01f, 1.2f));
        Obj("CarpetTrim", Lathe(new[] { (5.15f, 0.05f), (5.3f, 0.05f), (5.3f, 0.06f), (5.15f, 0.06f) }, 56, closed: true), gold, lobby, new Vector3(LX, 0.01f, 1.2f));
        Obj("Table", Lathe(new[] { (0f, 0f), (2.6f, 0f), (2.9f, 0.55f), (3.5f, 0.78f), (3.5f, 0.9f), (0f, 0.9f) }, 48), wood, lobby, new Vector3(LX, 0, 1.2f));
        Obj("TableTop", Lathe(new[] { (0f, 0.9f), (3.1f, 0.9f), (3.1f, 0.93f), (0f, 0.93f) }, 48), woodL, lobby, new Vector3(LX, 0, 1.2f));
        Obj("TableRing", Lathe(new[] { (2.2f, 0.935f), (2.3f, 0.935f), (2.3f, 0.945f), (2.2f, 0.945f) }, 48, closed: true), woodD, lobby, new Vector3(LX, 0, 1.2f));
        foreach (var (x, mat) in new[] { (-6.5f, red), (6f, blue) })
        {
            Obj("HallBanner", Prism(new[] { new Vector2(-0.9f, 0), new Vector2(0.9f, 0), new Vector2(0.9f, -3.2f), new Vector2(0, -2.6f), new Vector2(-0.9f, -3.2f) }, 0.06f),
                mat, lobby, new Vector3(LX + x, 6.6f, 10.6f));
            Obj("HallEmblem", Prism(new[] { new Vector2(0, 0.45f), new Vector2(0.32f, 0), new Vector2(0, -0.45f), new Vector2(-0.32f, 0) }, 0.04f),
                gold, lobby, new Vector3(LX + x, 4.9f, 10.55f));
        }
        LobbyProps(lobby, gold, red, blue, wood, woodD);
        var (doorL, doorR, doorGlow) = BigDoor(lobby, gold, woodD);
        var lobbySlots = new List<Transform>();
        var ldefs = new[] { (0f, -3.0f, 180f), (-3.4f, -2.4f, 160f), (3.4f, -2.4f, 200f), (-2.7f, 4.8f, 175f), (0f, 5.3f, 180f), (2.7f, 4.8f, 185f) };
        foreach (var (x, z, ry) in ldefs)
        {
            var t = new GameObject("LobbySlot").transform; t.SetParent(lobby, false);
            t.position = new Vector3(LX + x, 0f, z); t.rotation = Quaternion.Euler(0, ry, 0);
            lobbySlots.Add(t);
        }
        // room code scroll on the table (world-space UI)
        var codeCanvasGo = new GameObject("RoomCode", typeof(Canvas));
        codeCanvasGo.transform.SetParent(lobby, false);
        var codeCanvas = codeCanvasGo.GetComponent<Canvas>();
        codeCanvas.renderMode = RenderMode.WorldSpace;
        var crt = (RectTransform)codeCanvasGo.transform;
        crt.sizeDelta = new Vector2(620, 250);
        crt.position = new Vector3(LX, 0.95f, 1.75f);
        crt.rotation = Quaternion.Euler(90f, 0, 0);       // lies flat on the tabletop (never clips, never hides knights)
        crt.localScale = Vector3.one * 0.0072f;
        Candy.Img(crt, "Border", "RR", Candy.Navy);
        Candy.Img(crt, "Paper", "RR", H("f6e7c1"), Candy.Fill(crt, "Paper", 7));
        foreach (float sx in new[] { 0f, 1f })
        {
            var roll = Candy.Rect(crt, "Roll", new Vector2(sx, 0.5f), new Vector2(sx == 0 ? -10 : 10, 0), new Vector2(46, 290), new Vector2(0.5f, 0.5f));
            Candy.Img(roll, "Border", "RR16", Candy.Navy);
            Candy.Img(roll, "Wood", "RR16", H("e0c48c"), Candy.Fill(roll, "Wood", 5));
        }
        Candy.TextAt(crt, "ROOM CODE", 44, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(560, 56), TMPro.TextAlignmentOptions.Center, H("8a5a2e"), false)
            .characterSpacing = 12;
        var code = Candy.TextAt(crt, "MOAT42", 120, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(560, 140), TMPro.TextAlignmentOptions.Center, H("4a2c14"), false);
        code.name = "Code";
        code.characterSpacing = 6;

        // ---- season-pass preview stage (rendered into the Season card)
        var preview = new GameObject("Preview Stage").transform;
        var pslot = new GameObject("PreviewSlot").transform; pslot.SetParent(preview, false);
        pslot.position = new Vector3(-100, 0, 0); pslot.rotation = Quaternion.Euler(0, 160, 0); pslot.localScale = Vector3.one * 1.0f;
        var pcam = new GameObject("PreviewCam").AddComponent<Camera>();
        pcam.transform.SetParent(preview, false);
        pcam.transform.position = new Vector3(-100, 1.25f, -4.6f);
        pcam.transform.LookAt(new Vector3(-100, 1.12f, 0));
        pcam.fieldOfView = 32; pcam.clearFlags = CameraClearFlags.SolidColor; pcam.backgroundColor = new Color(0, 0, 0, 0);
        pcam.farClipPlane = 12; pcam.depth = -5;
        pcam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

        // ---- cameras
        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = H("5bb4f5");
        cam.farClipPlane = 200;
        camGo.AddComponent<UniversalAdditionalCameraData>();
        Transform Pose(string n, Vector3 pos, Vector3 look, float fov, Color bg)
        {
            var p = new GameObject(n).AddComponent<Camera>();
            p.enabled = false; p.fieldOfView = fov; p.backgroundColor = bg;
            p.transform.position = pos; p.transform.LookAt(look);
            return p.transform;
        }
        var homePose = Pose("HomeCamPose", new Vector3(0, 2.5f, -12.2f), new Vector3(0, 2.25f, 0), 31f, H("5bb4f5"));
        var lobbyPose = Pose("LobbyCamPose", new Vector3(LX + 2.6f, 8.4f, -13.4f), new Vector3(LX + 2.6f, 0.6f, 1.6f), 33f, H("2a2260"));
        camGo.transform.SetPositionAndRotation(homePose.position, homePose.rotation);
        cam.fieldOfView = 31f;

        // ---- menu controller
        var hs = new GameObject("HomeScreen").AddComponent<HomeScreen>();
        hs.knightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/SalletKnight.prefab");
        hs.cam = cam; hs.homeCamPose = homePose; hs.lobbyCamPose = lobbyPose;
        hs.homeSlots = homeSlots.ToArray(); hs.lobbySlots = lobbySlots.ToArray();
        hs.previewSlot = pslot; hs.previewCam = pcam;
        hs.roomCodeRoot = crt;
        hs.doorLeft = doorL; hs.doorRight = doorR; hs.doorGlow = doorGlow;
        var guardSlots = new List<Transform>();
        foreach (float gx in new[] { -3.75f, 3.75f })
        {
            var g = new GameObject("GuardSlot").transform; g.SetParent(lobby, false);
            g.position = new Vector3(LX + gx, 0, 9.3f); g.rotation = Quaternion.Euler(0, 180, 0); g.localScale = Vector3.one * 1.55f;
            guardSlots.Add(g);
        }
        hs.guardSlots = guardSlots.ToArray();
        var dp = new GameObject("DoorPoint").transform; dp.SetParent(lobby, false); dp.position = new Vector3(LX, 0, 9.0f);
        hs.doorPoint = dp;
        hs.copyFlag = lobby.Find("CopyFlag");

        EditorSceneManager.SaveScene(scene, ScenePath);
        // Home first, then the castle.
        var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
        scenes.AddRange(EditorBuildSettings.scenes.Where(s => s.path != ScenePath));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        return $"Home scene saved; build scenes: {string.Join(", ", EditorBuildSettings.scenes.Select(s => Path.GetFileNameWithoutExtension(s.path)))}";
    }

    // ------------------------------------------------------------------ big door
    static (Transform, Transform, GameObject) BigDoor(Transform lobby, Material gold, Material woodD)
    {
        var stone = M("DoorStone", "6b5ab0"); var door = M("DoorWood", "8c5a34"); var iron = M("Iron", "3b3a46");
        Matrix4x4 T(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
        var frame = new List<(Mesh, Matrix4x4)>
        {
            (Box(Vector3.zero, new Vector3(0.8f, 5.6f, 0.9f)), T(-2.8f, 2.8f, 0)), (Box(Vector3.zero, new Vector3(0.8f, 5.6f, 0.9f)), T(2.8f, 2.8f, 0)),
            (Box(Vector3.zero, new Vector3(6.4f, 0.8f, 0.9f)), T(0, 5.6f, 0)),
            (Prism(new[] { new Vector2(-3.2f, 0), new Vector2(3.2f, 0), new Vector2(0, 1.2f) }, 0.9f), T(0, 6.0f, 0)),
        };
        Obj("DoorFrame", Combine(frame), stone, lobby, new Vector3(LX, 0, 10.45f));
        Transform Leaf(string name, float hingeX, float dir)
        {
            var hinge = new GameObject(name).transform;
            hinge.SetParent(lobby, false);
            hinge.position = new Vector3(LX + hingeX, 0, 10.5f);
            float w = 2.4f, cx = dir * w / 2f;
            var plank = new List<(Mesh, Matrix4x4)> { (Box(Vector3.zero, new Vector3(w, 5.2f, 0.22f)), T(cx, 2.6f, 0)) };
            var bands = new List<(Mesh, Matrix4x4)>();
            foreach (float y in new[] { 0.9f, 2.6f, 4.3f }) bands.Add((Box(Vector3.zero, new Vector3(w * 0.96f, 0.22f, 0.06f)), T(cx, y, -0.13f)));
            bands.Add((Box(Vector3.zero, new Vector3(0.12f, 5.0f, 0.06f)), T(cx, 2.6f, -0.13f)));
            var ring = new List<(Mesh, Matrix4x4)> { (Lathe(new[] { (0.13f, -0.03f), (0.19f, -0.03f), (0.19f, 0.03f), (0.13f, 0.03f) }, 14, closed: true), Matrix4x4.TRS(new Vector3(dir * (w - 0.45f), 2.4f, -0.2f), Quaternion.Euler(90, 0, 0), Vector3.one)) };
            foreach (var (n, m, parts) in new[] { ("Planks", door, plank), ("Bands", iron, bands), ("Ring", gold, ring) })
            {
                var go = Obj(name + n, Combine(parts), m, hinge);
                go.transform.localPosition = Vector3.zero;
                go.isStatic = false;
            }
            return hinge;
        }
        var left = Leaf("DoorLeft", -2.4f, 1f);
        var right = Leaf("DoorRight", 2.4f, -1f);
        // warm daylight beyond the door, seen when it opens
        var glowMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/DoorGlow.mat");
        if (!glowMat) { glowMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(glowMat, MatDir + "/DoorGlow.mat"); }
        glowMat.SetColor("_BaseColor", H("ffe9a8"));
        var room = ThroneRoom(lobby, gold, glowMat);
        return (left, right, room);
    }

    // ------------------------------------------------------------------ throne room (seen through the open door)
    static GameObject ThroneRoom(Transform lobby, Material gold, Material sunlight)
    {
        var root = new GameObject("ThroneRoom").transform;
        root.SetParent(lobby, false);
        var floor = M("ThroneFloor", "e9d6a6", 0); var wall = M("ThroneWall", "c9b0e8"); var carpet = M("ThroneCarpet", "c92a3a");
        var dais = M("ThroneDais", "9c86d6"); var red = M("ThroneRed", "c92a3a"); var blue = M("BannerBlue", "2e7bf0");
        Matrix4x4 T(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
        const float Z0 = 11.3f;
        Obj("TRFloor", Box(new Vector3(0, -0.1f, 0), new Vector3(12, 0.2f, 12)), floor, root, new Vector3(LX, 0, Z0 + 6));
        Obj("TRWallL", Box(Vector3.zero, new Vector3(0.5f, 8, 12)), wall, root, new Vector3(LX - 6, 4, Z0 + 6));
        Obj("TRWallR", Box(Vector3.zero, new Vector3(0.5f, 8, 12)), wall, root, new Vector3(LX + 6, 4, Z0 + 6));
        Obj("TRBack", Box(Vector3.zero, new Vector3(12, 8, 0.5f)), wall, root, new Vector3(LX, 4, Z0 + 11.5f));
        // sunlit windows on the back wall
        foreach (float x in new[] { -3.8f, 3.8f })
            Obj("TRWindow", Prism(new[] { new Vector2(-0.7f, 0), new Vector2(0.7f, 0), new Vector2(0.7f, 2.2f), new Vector2(0, 2.9f), new Vector2(-0.7f, 2.2f) }, 0.08f),
                sunlight, root, new Vector3(LX + x, 2.6f, Z0 + 11.2f));
        Obj("TRCarpet", Box(Vector3.zero, new Vector3(2.4f, 0.04f, 9f)), carpet, root, new Vector3(LX, 0.02f, Z0 + 4.4f));
        var steps = new List<(Mesh, Matrix4x4)>
        {
            (Box(Vector3.zero, new Vector3(5.5f, 0.35f, 3.2f)), T(0, 0.175f, 0)),
            (Box(Vector3.zero, new Vector3(4.2f, 0.35f, 2.4f)), T(0, 0.525f, 0.35f)),
        };
        Obj("TRDais", Combine(steps), dais, root, new Vector3(LX, 0, Z0 + 9.3f));
        // the big throne
        var body = new List<(Mesh, Matrix4x4)>
        {
            (Box(Vector3.zero, new Vector3(2.2f, 1.0f, 1.8f)), T(0, 0.5f, 0)),
            (Prism(new[] { new Vector2(-1.1f, 0), new Vector2(1.1f, 0), new Vector2(1.1f, 3.4f), new Vector2(0, 4.3f), new Vector2(-1.1f, 3.4f) }, 0.4f), T(0, 0, 0.75f)),
            (Box(Vector3.zero, new Vector3(0.32f, 0.6f, 1.6f)), T(-1.0f, 1.3f, 0)), (Box(Vector3.zero, new Vector3(0.32f, 0.6f, 1.6f)), T(1.0f, 1.3f, 0)),
        };
        var chev = new[] { new Vector2(-0.55f, 0), new Vector2(0, 0.45f), new Vector2(0.55f, 0), new Vector2(0.55f, 0.22f), new Vector2(0, 0.67f), new Vector2(-0.55f, 0.22f) };
        var trim = new List<(Mesh, Matrix4x4)>
        {
            (Box(Vector3.zero, new Vector3(2.3f, 0.14f, 1.9f)), T(0, 1.02f, 0)),
            (Prism(chev, 0.08f), T(0, 2.6f, 0.52f)), (Prism(chev, 0.08f), T(0, 1.9f, 0.52f)),
            (Lathe(new[] { (0f, 0f), (0.26f, 0f), (0.26f, 0.3f), (0f, 0.42f) }, 12), T(0, 4.25f, 0.75f)),
        };
        var tp = new Vector3(LX, 0.7f, Z0 + 9.6f);
        Obj("TRThrone", Combine(body), red, root, tp, null, null, Quaternion.Euler(0, 180, 0));
        Obj("TRThroneTrim", Combine(trim), gold, root, tp, null, null, Quaternion.Euler(0, 180, 0));
        foreach (float x in new[] { -3.2f, 3.2f })
        {
            Obj("TRBanner", Prism(new[] { new Vector2(-0.8f, 0), new Vector2(0.8f, 0), new Vector2(0.8f, -3.6f), new Vector2(0, -3.0f), new Vector2(-0.8f, -3.6f) }, 0.06f),
                x < 0 ? red : blue, root, new Vector3(LX + x, 7.2f, Z0 + 11.15f));
            Obj("TRPillar", Lathe(new[] { (0f, 0f), (0.55f, 0f), (0.45f, 0.4f), (0.4f, 7.4f), (0.55f, 8f), (0f, 8f) }, 12), wall, root, new Vector3(LX + x * 1.55f, 0, Z0 + 4f));
        }
        // warm light from the windows only lights the throne room
        var l = new GameObject("TRLight").AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.transform.position = new Vector3(LX, 5f, Z0 + 5f);
        l.type = LightType.Point; l.range = 12f; l.intensity = 2.2f; l.color = H("ffe2a8"); l.shadows = LightShadows.None;
        return root.gameObject;
    }

    // ------------------------------------------------------------------ lobby props
    static void LobbyProps(Transform lobby, Material gold, Material red, Material blue, Material wood, Material woodD)
    {
        var steel = M("Steel", "c3cad6"); var throneRed = M("ThroneRed", "c92a3a"); var wax = M("CandleWax", "f4ecd8");
        var flame = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/CandleFlame.mat");
        if (!flame) { flame = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(flame, MatDir + "/CandleFlame.mat"); }
        flame.SetColor("_BaseColor", H("ffd34d"));
        EditorUtility.SetDirty(flame);
        Matrix4x4 T(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));

        // candles on the table (wax + gold dish + unlit flickering flame)
        foreach (var (x, z) in new[] { (-2.35f, 1.1f), (2.35f, 1.1f), (-1.2f, 3.0f), (1.4f, 2.95f) })
        {
            var p = new Vector3(LX + x, 0.93f, z);
            Obj("CandleDish", Lathe(new[] { (0f, 0f), (0.2f, 0f), (0.2f, 0.05f), (0f, 0.05f) }, 16), gold, lobby, p);
            Obj("Candle", Lathe(new[] { (0f, 0.05f), (0.085f, 0.05f), (0.085f, 0.5f), (0f, 0.5f) }, 12), wax, lobby, p);
            var f = Obj("CandleFlame", Lathe(new[] { (0f, 0f), (0.07f, 0.08f), (0.05f, 0.18f), (0f, 0.28f) }, 10), flame, lobby, p + Vector3.up * 0.5f);
            f.isStatic = false;
            f.AddComponent<CandleFlicker>();
        }
        // goblet, coin stack and the red flag on the table
        Obj("Goblet", Lathe(new[] { (0f, 0f), (0.18f, 0f), (0.05f, 0.08f), (0.05f, 0.3f), (0.2f, 0.42f), (0.22f, 0.62f), (0f, 0.62f) }, 16), gold, lobby, new Vector3(LX - 2.1f, 0.93f, 0.0f));
        var coins = new List<(Mesh, Matrix4x4)>();
        for (int i = 0; i < 4; i++) coins.Add((Lathe(new[] { (0f, 0f), (0.24f, 0f), (0.24f, 0.07f), (0f, 0.07f) }, 16), T(i * 0.02f, i * 0.075f, 0)));
        Obj("Coins", Combine(coins), gold, lobby, new Vector3(LX + 2.2f, 0.93f, 0.1f));
        // red flag pinned into the corner of the room-code map; tap it to copy the code
        Obj("FlagPole", Box(Vector3.zero, new Vector3(0.07f, 1.5f, 0.07f)), woodD, lobby, new Vector3(LX + 1.95f, 1.68f, 2.45f));
        var flag = Obj("CopyFlag", Prism(new[] { new Vector2(0, 0), new Vector2(0.95f, 0), new Vector2(0.72f, -0.3f), new Vector2(0.95f, -0.6f), new Vector2(0, -0.6f) }, 0.05f),
            red, lobby, new Vector3(LX + 1.99f, 2.42f, 2.45f));
        flag.isStatic = false;
        var col = flag.AddComponent<BoxCollider>(); col.center = new Vector3(0.47f, -0.3f, 0); col.size = new Vector3(1.1f, 0.75f, 0.4f);
        var copy = new GameObject("CopyIcon").AddComponent<SpriteRenderer>();
        copy.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/UI/UIAtlas.png").OfType<Sprite>().First(sp => sp.name == "icon_copy");
        copy.transform.SetParent(flag.transform, false);
        copy.transform.localPosition = new Vector3(0.38f, -0.3f, -0.04f);
        copy.transform.localScale = Vector3.one * 0.36f;
        copy.sortingOrder = 2;
        // blue shield with a gold cross on the back wall
        var shieldPts = new[] { new Vector2(-0.7f, 0.8f), new Vector2(0.7f, 0.8f), new Vector2(0.7f, 0f), new Vector2(0.35f, -0.6f), new Vector2(0, -0.85f), new Vector2(-0.35f, -0.6f), new Vector2(-0.7f, 0f) };
        Obj("WallShield", Prism(shieldPts, 0.12f), blue, lobby, new Vector3(LX - 9.6f, 3.8f, 10.6f));
        var cross = new List<(Mesh, Matrix4x4)> { (Box(Vector3.zero, new Vector3(0.18f, 1.3f, 0.06f)), T(0, -0.05f, 0)), (Box(Vector3.zero, new Vector3(1.0f, 0.18f, 0.06f)), T(0, 0.2f, 0)) };
        Obj("WallShieldCross", Combine(cross), gold, lobby, new Vector3(LX - 9.6f, 3.8f, 10.52f));
    }

    // ------------------------------------------------------------------ sky + clouds
    static void SkyAndClouds(Transform root)
    {
        // gradient backdrop (deep blue at the top -> pale at the horizon)
        var skyMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Sky.mat");
        if (!skyMat) { skyMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(skyMat, MatDir + "/Sky.mat"); }
        skyMat.SetColor("_BaseColor", Color.white);
        var sky = new Mesh { name = "SkyGradient" };
        Color top = H("3f8fe8"), mid = H("7fbdf5"), hor = H("c9ebff");
        sky.vertices = new[] { new Vector3(-150, -10, 0), new Vector3(150, -10, 0), new Vector3(-150, 6, 0), new Vector3(150, 6, 0), new Vector3(-150, 60, 0), new Vector3(150, 60, 0) };
        sky.colors = new[] { hor, hor, mid, mid, top, top };
        sky.triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
        sky.RecalculateNormals(); sky.RecalculateBounds();
        AssetDatabase.CreateAsset(sky, $"{MeshDir}/SkyGradient_{meshCount++}.asset");
        var skyGo = new GameObject("Sky", typeof(MeshFilter), typeof(MeshRenderer));
        skyGo.transform.SetParent(root, false);
        skyGo.transform.position = new Vector3(0, 0, 80);
        skyGo.GetComponent<MeshFilter>().sharedMesh = sky;
        skyGo.GetComponent<MeshRenderer>().sharedMaterial = skyMat;

        // soft lit cloud material: white tops in the sun, blue-grey undersides from the sky ambient
        var cloudMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Cloud.mat");
        if (!cloudMat) { cloudMat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(cloudMat, MatDir + "/Cloud.mat"); }
        cloudMat.SetColor("_BaseColor", H("ffffff"));
        cloudMat.SetFloat("_Smoothness", 0.0f);
        cloudMat.SetFloat("_SpecularHighlights", 0f); cloudMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        cloudMat.SetFloat("_EnvironmentReflections", 0f); cloudMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        cloudMat.EnableKeyword("_EMISSION");
        cloudMat.SetColor("_EmissionColor", H("a9b8d4"));   // bright, with soft blue-grey shade underneath
        cloudMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(cloudMat);

        var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(tmp);
        // a cumulus = a flat-bottomed base of wide puffs + taller billows on top
        (float x, float y, float r)[] puffs =
        {
            (-1.9f, 0.15f, 0.85f), (-0.9f, 0.1f, 1.0f), (0.3f, 0.12f, 1.05f), (1.5f, 0.1f, 0.9f), (2.4f, 0.12f, 0.7f),
            (-1.2f, 0.85f, 0.95f), (0.0f, 1.25f, 1.25f), (1.2f, 0.95f, 1.0f), (0.6f, 1.75f, 0.8f), (-0.6f, 1.6f, 0.75f),
        };
        var rng = new System.Random(11);
        var clouds = new[] { (-9.5f, 9.2f, 34f, 1.55f), (-1.5f, 11.6f, 42f, 1.25f), (7.5f, 10.0f, 36f, 1.6f), (15f, 8.0f, 40f, 1.15f), (-17f, 7.6f, 38f, 1.2f), (24f, 11f, 46f, 1.3f) };
        int n = 0;
        foreach (var (cx, cy, cz, sc) in clouds)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            foreach (var (x, y, r) in puffs)
            {
                float jr = r * (0.85f + 0.3f * (float)rng.NextDouble());
                var m = Object.Instantiate(sphere);
                // squash the puffs a little and cut them flat underneath
                var v = m.vertices;
                for (int k = 0; k < v.Length; k++) { v[k].y *= 0.82f; v[k].z *= 0.7f; if (y < 0.3f && v[k].y < -0.15f) v[k].y = -0.15f; }
                m.vertices = v; m.RecalculateNormals();
                parts.Add((m, Matrix4x4.TRS(new Vector3(x, y, (float)rng.NextDouble() * 0.6f - 0.3f) * sc, Quaternion.identity, Vector3.one * jr * 2f * sc)));
            }
            var go = Obj("Cloud", Combine(parts), cloudMat, root, new Vector3(cx, cy, cz));
            go.isStatic = false;
            var mr = go.GetComponent<MeshRenderer>();
            mr.receiveShadows = false;
            var drift = go.AddComponent<CloudDrift>();
            drift.speed = 0.12f + 0.08f * (n++ % 3);
        }
    }

    // ------------------------------------------------------------------ helpers
    static Texture2D FlatTint()
    {
        const string p = "Assets/Textures/FlatTint.asset";
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        if (t) return t;
        t = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = "FlatTint", filterMode = FilterMode.Point };
        t.SetPixels(Enumerable.Repeat(new Color(0, 1, 0, 0), 16).ToArray());   // tint swatch: albedo = _BaseColor
        t.Apply();
        AssetDatabase.CreateAsset(t, p);
        return t;
    }

    static Material M(string name, string hex, float outline = 3f)
    {
        string p = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("TITC/Knight")); AssetDatabase.CreateAsset(m, p); }
        m.SetTexture("_BaseMap", flatTint);
        m.SetColor("_BaseColor", H(hex));
        m.SetFloat("_OutlineWidth", outline);
        m.SetFloat("_ShadeStrength", 0.25f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static int meshCount;

    static GameObject Obj(string name, Mesh mesh, Material mat, Transform parent, Vector3? pos = null, Vector3? scale = null,
        Vector3? meshScale = null, Quaternion? rot = null)
    {
        if (meshScale.HasValue && meshScale.Value != Vector3.one)
        {
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = Vector3.Scale(v[i], meshScale.Value);
            mesh.vertices = v; mesh.RecalculateBounds();
        }
        OutlineNormals.Bake(mesh);
        mesh.name = name;
        string p = $"{MeshDir}/{name}_{meshCount++}.asset";
        AssetDatabase.CreateAsset(mesh, p);
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.position = pos ?? Vector3.zero;
        go.transform.rotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale ?? Vector3.one;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.isStatic = true;
        return go;
    }

    static Mesh Box(Vector3 c, Vector3 s)
    {
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var src = tmp.GetComponent<MeshFilter>().sharedMesh;
        var m = new Mesh();
        var v = src.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = c + Vector3.Scale(v[i], s);
        m.vertices = v; m.normals = src.normals; m.uv = src.uv; m.triangles = src.triangles;
        m.RecalculateBounds();
        Object.DestroyImmediate(tmp);
        return m;
    }

    static Mesh Combine(List<(Mesh mesh, Matrix4x4 m)> parts)
    {
        var ci = parts.Select(p => new CombineInstance { mesh = p.mesh, transform = p.m }).ToArray();
        var m = new Mesh { indexFormat = IndexFormat.UInt32 };
        m.CombineMeshes(ci, true, true);
        foreach (var p in parts) Object.DestroyImmediate(p.mesh);
        return m;
    }

    /// <summary>Revolve a (radius, y) profile; flat-shaded sides, caps at radius 0.</summary>
    static Mesh Lathe((float r, float y)[] prof, int segs, bool closed = false)
    {
        var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
        int n = prof.Length;
        int edges = closed ? n : n - 1;
        for (int e = 0; e < edges; e++)
        {
            var a = prof[e]; var b = prof[(e + 1) % n];
            for (int i = 0; i < segs; i++)
            {
                float t0 = 2 * Mathf.PI * i / segs, t1 = 2 * Mathf.PI * (i + 1) / segs;
                var p00 = new Vector3(Mathf.Cos(t0) * a.r, a.y, Mathf.Sin(t0) * a.r);
                var p01 = new Vector3(Mathf.Cos(t1) * a.r, a.y, Mathf.Sin(t1) * a.r);
                var p10 = new Vector3(Mathf.Cos(t0) * b.r, b.y, Mathf.Sin(t0) * b.r);
                var p11 = new Vector3(Mathf.Cos(t1) * b.r, b.y, Mathf.Sin(t1) * b.r);
                int k = verts.Count;
                verts.AddRange(new[] { p00, p01, p11, p10 });
                var nrm = Vector3.Cross(p01 - p00, p10 - p00);
                if (nrm.sqrMagnitude < 1e-10f) nrm = Vector3.Cross(p11 - p01, p00 - p01);
                nrm = nrm.normalized;
                // orient outward / upward
                // profiles are counter-clockwise in (r, y): the outward normal of an edge is (dy, -dr)
                var mid = (p00 + p11) * 0.5f;
                var radial = new Vector3(mid.x, 0, mid.z).normalized;
                var outward = radial * (b.y - a.y) + Vector3.up * -(b.r - a.r);
                if (Vector3.Dot(nrm, outward) < 0) { nrm = -nrm; tris.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
                else tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                norms.AddRange(new[] { nrm, nrm, nrm, nrm });
            }
        }
        var m = new Mesh { indexFormat = IndexFormat.UInt32 };
        m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
        m.uv = new Vector2[verts.Count];
        m.RecalculateBounds();
        return m;
    }

    /// <summary>Extruded 2D polygon (XY plane, convex-ish fan), thickness along Z.</summary>
    static Mesh Prism(Vector2[] poly, float depth)
    {
        var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
        int n = poly.Length;
        float hz = depth / 2;
        // front (-Z) and back (+Z) caps as fans around the centroid
        var cen = poly.Aggregate(Vector2.zero, (s, p) => s + p) / n;
        foreach (var (z, nz) in new[] { (-hz, -1f), (hz, 1f) })
        {
            int c = verts.Count;
            verts.Add(new Vector3(cen.x, cen.y, z)); norms.Add(new Vector3(0, 0, nz));
            for (int i = 0; i < n; i++) { verts.Add(new Vector3(poly[i].x, poly[i].y, z)); norms.Add(new Vector3(0, 0, nz)); }
            for (int i = 0; i < n; i++)
            {
                int a = c + 1 + i, b = c + 1 + (i + 1) % n;
                if (nz < 0) tris.AddRange(new[] { c, a, b }); else tris.AddRange(new[] { c, b, a });
            }
        }
        for (int i = 0; i < n; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % n];
            int k = verts.Count;
            var nrm = new Vector3(b.y - a.y, -(b.x - a.x), 0).normalized;
            verts.AddRange(new[] { new Vector3(a.x, a.y, -hz), new Vector3(b.x, b.y, -hz), new Vector3(b.x, b.y, hz), new Vector3(a.x, a.y, hz) });
            norms.AddRange(new[] { nrm, nrm, nrm, nrm });
            tris.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
        }
        var m = new Mesh();
        m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
        // make every triangle face along its normal
        var t = m.triangles; var v = m.vertices; var nn = m.normals;
        for (int i = 0; i < t.Length; i += 3)
        {
            var fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            if (Vector3.Dot(fn, nn[t[i]]) < 0) { (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); }
        }
        m.triangles = t;
        m.uv = new Vector2[verts.Count];
        m.RecalculateBounds();
        return m;
    }

    static void Confetti(Transform parent)
    {
        const string tp = "Assets/Textures/Confetti.asset";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        if (!tex)
        {
            tex = new Texture2D(16, 8, TextureFormat.RGBA32, false) { name = "Confetti" };
            tex.SetPixels(Enumerable.Repeat(Color.white, 128).ToArray());
            tex.Apply();
            AssetDatabase.CreateAsset(tex, tp);
        }
        const string mp = MatDir + "/Confetti.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(mat, mp); }
        mat.SetTexture("_BaseMap", tex);
        var go = new GameObject("Confetti");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(0, 6.5f, 1.5f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 5; main.loop = true; main.prewarm = true;
        main.startLifetime = 7f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.14f, 0.22f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.07f, 0.11f);
        main.startSizeZ = 1f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.gravityModifier = 0.03f;
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var grad = new Gradient { mode = GradientMode.Fixed };
        var cols = new[] { "e8343f", "2e7bf0", "31c26b", "ffc83d", "ff6fae", "8a5cf0" };
        grad.SetKeys(cols.Select((h, i) => new GradientColorKey(H(h), (i + 1) / (float)cols.Length)).ToArray(),
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
        main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
        var em = ps.emission; em.rateOverTime = 14;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14, 0.2f, 4);
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.4f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
    }
}
