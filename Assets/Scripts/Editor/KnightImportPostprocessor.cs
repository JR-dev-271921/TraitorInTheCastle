using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Import rules for the Sallet Knight (Assets/Models/Characters) and its palette:
/// no imported materials, looping clips named after the Blender actions, and smoothed normals baked into
/// the tangents so the TITC/Knight inverted-hull outline has no gaps at hard edges.
/// </summary>
public class KnightImportPostprocessor : AssetPostprocessor
{
    const string Folder = "Assets/Models/Characters/";
    const string KnightFbx = Folder + "SalletKnight.fbx";

    void OnPreprocessTexture()
    {
        if (!assetPath.EndsWith("KnightPalette.png")) return;
        var ti = (TextureImporter)assetImporter;
        ti.sRGBTexture = false;              // R/G of tint swatches are raw values; the shader linearises colour swatches
        ti.mipmapEnabled = false;
        ti.filterMode = FilterMode.Point;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = false;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
    }

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var mi = (ModelImporter)assetImporter;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.None;   // tangents are replaced by smoothed normals below
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.isReadable = false;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.optimizeMeshVertices = true;
        if (assetPath == KnightFbx)
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.optimizeGameObjects = false;          // sockets must stay real transforms
            mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        }
        else
        {
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
        }
    }

    void OnPreprocessAnimation()
    {
        if (assetPath != KnightFbx) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            int bar = c.name.LastIndexOf('|');
            if (bar >= 0) c.name = c.name.Substring(bar + 1);
            // one-shot clips: attack and the three deaths; everything else loops
            c.loopTime = !(c.name == "Attack" || c.name.StartsWith("Death"));
            c.loopPose = false;
            c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = false;
        }
        mi.clipAnimations = clips;
    }

    void OnPostprocessModel(GameObject root)
    {
        if (!assetPath.StartsWith(Folder)) return;
        var meshes = new HashSet<Mesh>();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh) meshes.Add(mf.sharedMesh);
        foreach (var sr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (sr.sharedMesh) meshes.Add(sr.sharedMesh);
        foreach (var m in meshes) BakeSmoothNormals(m);
    }

    /// <summary>Average the normals of all vertices that share a position and store them in the tangents.</summary>
    static void BakeSmoothNormals(Mesh mesh)
    {
        var v = mesh.vertices;
        var n = mesh.normals;
        if (n == null || n.Length != v.Length) return;
        var sum = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
        for (int i = 0; i < v.Length; i++)
        {
            var k = Key(v[i]);
            sum[k] = (sum.TryGetValue(k, out var s) ? s : Vector3.zero) + n[i];
        }
        var t = new Vector4[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var s = sum[Key(v[i])];
            var d = s.sqrMagnitude > 1e-8f ? s.normalized : n[i];
            t[i] = new Vector4(d.x, d.y, d.z, 1f);
        }
        mesh.tangents = t;
    }
}
