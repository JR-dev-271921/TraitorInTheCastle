using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Dev scene Assets/Scenes/Dev/PropReview.unity: a batch's prefabs in a 6-column grid with the in-game knight.
/// Run: unity command script run --file AgentScripts/PropReview.cs --entry PropReview.Build --args '["Batch1_Architecture"]'</summary>
public static class PropReview
{
    public static string Build(string batch)
    {
        Directory.CreateDirectory("Assets/Scenes/Dev");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.78f, 0.76f, 0.86f); RenderSettings.ambientEquatorColor = new Color(0.66f, 0.63f, 0.72f); RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.5f);
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.25f; sun.color = new Color(1f, 0.96f, 0.88f);
        sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48, -35, 0);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = new Vector3(14, 1, 10); ground.transform.position = new Vector3(26, -0.21f, -22);
        var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")); gm.color = new Color(0.97f, 0.94f, 0.88f); ground.GetComponent<Renderer>().sharedMaterial = gm;
        var knight = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/SalletKnight.prefab");
        var prefabs = Directory.GetFiles($"Assets/Prefabs/Props/{batch}", "*.prefab").Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace(Path.DirectorySeparatorChar, '/'))).ToList();
        string[] order = { "Wall_Battlements", "Wall_Corner", "Wall_Doorway", "GreatHall_Archway", "Wall_Window", "Wall_StainedGlass", "Tower_Round", "Tower_Square",
            "Gatehouse", "Drawbridge", "Stairs_Stone", "Stairs_Wood", "Stairs_Spiral", "WallWalk_Railing", "Floor_Stone", "Floor_Wood", "Floor_Cobble",
            "Floor_Terracotta", "Carpet_Runner", "Pillar_Stone", "Beam_Support", "Door_Wood", "Gate_Iron", "Torch_Sconce", "Roof_Tiles", "Chimney" };
        prefabs = prefabs.OrderBy(p => { int i = System.Array.FindIndex(order, o => p.name.EndsWith(o)); return i < 0 ? 999 : i; }).ToList();
        for (int i = 0; i < prefabs.Count; i++)
        {
            var pos = new Vector3((i % 6) * 10f, 0, -(i / 6) * 11f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i]);
            go.transform.position = pos;
            if (knight) { var k = (GameObject)PrefabUtility.InstantiatePrefab(knight); k.transform.position = pos + new Vector3(6.5f, 0, -2.5f); k.transform.rotation = Quaternion.Euler(0, 200, 0); }
        }
        var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>(); cam.tag = "MainCamera";
        cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.97f, 0.94f, 0.88f);
        cam.orthographic = true; cam.orthographicSize = 19; cam.farClipPlane = 400;
        cam.transform.rotation = Quaternion.Euler(40, -12, 0);
        cam.transform.position = new Vector3(25, 2, -21) - cam.transform.forward * 150;
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Dev/PropReview.unity");
        return $"{prefabs.Count} prefabs placed";
    }
}
