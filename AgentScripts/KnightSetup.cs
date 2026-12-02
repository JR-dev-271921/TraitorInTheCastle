using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Sallet Knight setup. Run with:
///   unity command script run --file AgentScripts/KnightSetup.cs --entry KnightSetup.Assets
///   unity command script run --file AgentScripts/KnightSetup.cs --entry KnightSetup.ApplyToScene
/// Assets: material, animator controller, cosmetic library and Assets/Prefabs/Characters/SalletKnight.prefab.
/// ApplyToScene: swaps the capsule player/bots in the open scene for knights (bots get random outfits).
/// </summary>
public static class KnightSetup
{
    public const string ModelPath = "Assets/Models/Characters/SalletKnight.fbx";
    public const string CosmeticDir = "Assets/Models/Characters/Cosmetics";
    public const string PalettePath = "Assets/Textures/KnightPalette.png";
    public const string MaterialPath = "Assets/Materials/Knight.mat";
    public const string ControllerPath = "Assets/Animations/Knight.controller";
    public const string LibraryPath = "Assets/Prefabs/Characters/CosmeticLibrary.asset";
    public const string PrefabPath = "Assets/Prefabs/Characters/SalletKnight.prefab";
    public const float ModelScale = 1.1f / 1.48f;   // knight helmet top 1.1 m (art pass; was 1.3 = 1.92 m)

    public static readonly string[] Clips =
        { "Idle", "Walk", "Run", "DoTask", "KnockedOut", "Wave", "Cheer", "Tremble", "SitOnThrone",
          "KnockedOutFront", "Attack", "DeathBack", "DeathSpin", "DeathFlop" };

    public static string Assets()
    {
        Directory.CreateDirectory("Assets/Animations");
        Directory.CreateDirectory("Assets/Prefabs/Characters");
        AssetDatabase.ImportAsset(PalettePath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset("Assets/Models/Characters", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

        // ---- material
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!mat) { mat = new Material(Shader.Find("TITC/Knight")); AssetDatabase.CreateAsset(mat, MaterialPath); }
        mat.shader = Shader.Find("TITC/Knight");
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath));
        mat.SetColor("_BaseColor", Color.white);
        mat.enableInstancing = false;
        EditorUtility.SetDirty(mat);

        // ---- animator controller: one state per clip, no parameters (KnightAnimator crossfades by name)
        var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        // Reuse the controller asset (deleting + recreating it leaves stale in-memory references behind).
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
                   ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var cs in sm.states.ToArray()) sm.RemoveState(cs.state);
        foreach (var n in Clips)
        {
            var st = sm.AddState(n);
            st.motion = clips[n];
            st.writeDefaultValues = true;
            if (n == "Idle") sm.defaultState = st;
        }

        // ---- reference knight (raw model) to measure sockets
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var refKnight = Object.Instantiate(model);
        refKnight.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var bindClip = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().First(c => c.name == "BindPose");
        bindClip.SampleAnimation(refKnight, 0f);   // measure sockets in the rest pose

        // ---- cosmetic library
        var lib = AssetDatabase.LoadAssetAtPath<CosmeticLibrary>(LibraryPath);
        if (!lib) { lib = ScriptableObject.CreateInstance<CosmeticLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
        lib.cosmetics.Clear();
        var order = new[] { "Helmet_TriplePlume", "Helmet_Horns", "Helmet_Crown", "Helmet_KettleHat",
            "Top_CrestTabard", "Top_Chainmail", "Top_RoyalCape", "Bottom_LeatherBoots", "Bottom_GoldGreaves",
            "Item_WoodenSword", "Item_RoundShield", "Item_Lantern", "Item_Banner", "Item_Pike" };
        var report = new List<string>();
        foreach (var id in order)
        {
            var path = $"{CosmeticDir}/{id}.fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var inst = Object.Instantiate(src);   // keep the root transform: single-mesh FBX roots carry the socket offset
            var c = new CosmeticLibrary.Cosmetic
            {
                id = id,
                displayName = Nice(id.Substring(id.IndexOf('_') + 1)),
                hidden = id == "Item_Pike",
                slot = id.StartsWith("Helmet") ? CosmeticSlot.Helmet : id.StartsWith("Top") ? CosmeticSlot.Top
                     : id.StartsWith("Bottom") ? CosmeticSlot.Bottom : CosmeticSlot.Item,
            };
            int tris = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                string socket = SocketFor(id, mf.name);
                var s = FindDeep(refKnight.transform, socket);
                var t = mf.transform;
                c.parts.Add(new CosmeticLibrary.Part
                {
                    mesh = mf.sharedMesh,
                    socket = socket,
                    localPosition = s.InverseTransformPoint(t.position),
                    localRotation = Quaternion.Inverse(s.rotation) * t.rotation,
                    localScale = Div(t.lossyScale, s.lossyScale),
                });
                tris += mf.sharedMesh.triangles.Length / 3;
            }
            report.Add($"{id}:{tris}");
            lib.cosmetics.Add(c);
            Object.DestroyImmediate(inst);
        }
        EditorUtility.SetDirty(lib);
        Object.DestroyImmediate(refKnight);

        // ---- prefab: root (customizer + animator driver) / Model (FBX, scaled, Animator)
        var root = new GameObject("SalletKnight");
        var m = (GameObject)PrefabUtility.InstantiatePrefab(model);
        m.name = "Model";
        m.transform.SetParent(root.transform, false);
        m.transform.localScale = Vector3.one * ModelScale;
        var anim = m.GetComponent<Animator>();       // the FBX's own Animator (Generic import) with its Avatar
        if (!anim) anim = m.AddComponent<Animator>();
        anim.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        Renderer body = null; GameObject stars = null;
        foreach (var smr in m.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.sharedMaterial = mat;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smr.receiveShadows = false;
            smr.skinnedMotionVectors = false;
            // generous bounds: the knocked-out pose lies down and the cheer jumps
            smr.localBounds = new Bounds(new Vector3(0, 0.2f, 0.85f), new Vector3(2.4f, 2.6f, 2.4f));
            if (smr.name == "Knight_Stars") stars = smr.gameObject; else body = smr;
        }
        stars.SetActive(false);
        var cust = root.AddComponent<CharacterCustomizer>();
        cust.library = lib;
        cust.baseMaterial = mat;
        cust.baseRenderers = new[] { body, stars.GetComponent<Renderer>() };
        cust.plumeBone = FindDeep(m.transform, "Plume");
        var ka = root.AddComponent<KnightAnimator>();
        ka.animator = anim;
        ka.stars = stars;
        int bodyTris = body.GetComponent<SkinnedMeshRenderer>().sharedMesh.triangles.Length / 3;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);
        return $"prefab saved; clips={clips.Count}; body tris={bodyTris}; " + string.Join(" ", report);
    }

    static string SocketFor(string id, string meshName)
    {
        if (meshName.EndsWith("_L")) return "Socket_FootL";
        if (meshName.EndsWith("_R")) return "Socket_FootR";
        if (id.StartsWith("Helmet")) return "Socket_Head";
        if (id.StartsWith("Top")) return "Socket_Body";
        return id is "Item_RoundShield" or "Item_Lantern" ? "Socket_HandL" : "Socket_HandR";   // pike: right hand
    }

    static string Nice(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(?<=[a-z])([A-Z])", " $1");
    static Vector3 Div(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

    public static Transform FindDeep(Transform root, string n)
    {
        if (root.name == n) return root;
        foreach (Transform c in root) { var r = FindDeep(c, n); if (r) return r; }
        return null;
    }

    // ------------------------------------------------------------------ scene swap

    /// <summary>Palette player colours (match the Blender lineup).</summary>
    public static readonly (string name, Color color)[] BotLooks =
    {
        ("Sir Roland", Hex("e8343f")), ("Lady Mira", Hex("8a5cf0")), ("Brother Tuck", Hex("ffc83d")),
        ("Squire Ned", Hex("31c26b")), ("Dame Elsa", Hex("ff8a24")),
    };
    public static readonly Color PlayerColor = Hex("2e7bf0");

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

    /// <summary>Puts a knight on a character root (removes the old capsule parts). Returns the customizer.</summary>
    public static CharacterCustomizer Dress(GameObject root, Color color, System.Random rng)
    {
        foreach (var n in new[] { "Body", "Helmet", "Visor", "Plume", "Knight" })
        {
            var t = root.transform.Find(n);
            if (t) Object.DestroyImmediate(t.gameObject);
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var k = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        k.name = "Knight";
        k.transform.localPosition = Vector3.zero;
        k.transform.localRotation = Quaternion.identity;
        foreach (var t in k.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;
        var cust = k.GetComponent<CharacterCustomizer>();
        cust.playerColor = color;
        if (rng != null) cust.Randomize(rng, 0.65f);
        else { cust.helmet = cust.top = cust.bottom = cust.item = ""; }
        PrefabUtility.RecordPrefabInstancePropertyModifications(cust);
        var ch = root.GetComponent<Character>();
        if (ch)
        {
            ch.color = color;
            ch.tintRenderers = new Renderer[0];
            var oldLabel = root.transform.Find("NameLabel");
            if (oldLabel) Object.DestroyImmediate(oldLabel.gameObject);
            ch.nameLabel = Candy.NameTag(root.transform, ch.isPlayer ? "You" : ch.displayName, Color.white, new Vector3(0, 2.65f, 0), 4f);
            EditorUtility.SetDirty(ch);
        }
        return cust;
    }

    public static string ApplyToScene()
    {
        var rng = new System.Random(1234);
        var lib = AssetDatabase.LoadAssetAtPath<CosmeticLibrary>(LibraryPath);
        // Deal each slot from a shuffled bag so bots don't share a cosmetic.
        var bags = new Dictionary<CosmeticSlot, List<string>>();
        foreach (CosmeticSlot sl in System.Enum.GetValues(typeof(CosmeticSlot)))
            bags[sl] = lib.InSlot(sl).Select(c => c.id).OrderBy(_ => rng.Next()).ToList();
        var outfits = new List<string>();
        int botIndex = 0;
        foreach (var ch in Object.FindObjectsByType<Character>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .OrderBy(c => c.displayName))
        {
            Color col = ch.isPlayer ? PlayerColor : BotLooks.FirstOrDefault(b => b.name == ch.displayName).color;
            if (col.a == 0) col = ch.color;
            var cust = Dress(ch.gameObject, col, null);
            if (!ch.isPlayer)
            {
                foreach (var kv in bags)
                {
                    bool wear = rng.NextDouble() < 0.7 && botIndex < kv.Value.Count;
                    cust.Set(kv.Key, wear ? kv.Value[botIndex] : "", false);
                }
                cust.Apply();
                PrefabUtility.RecordPrefabInstancePropertyModifications(cust);
                botIndex++;
            }
            outfits.Add($"{ch.displayName}: {cust.helmet}|{cust.top}|{cust.bottom}|{cust.item}");
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return string.Join("\n", outfits);
    }
}
