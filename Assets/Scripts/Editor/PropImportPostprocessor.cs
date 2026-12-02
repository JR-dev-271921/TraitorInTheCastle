using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Import rules for the art-pass props (Assets/Models/Props): no imported materials, no animation, and smoothed
/// normals baked into the tangents so the TITC/ToonProp inverted-hull outline has no gaps at hard (bevelled) edges.
/// </summary>
public class PropImportPostprocessor : AssetPostprocessor
{
    const string Folder = "Assets/Models/Props/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var mi = (ModelImporter)assetImporter;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.None;     // replaced by smoothed normals below
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importAnimation = false;
        mi.animationType = ModelImporterAnimationType.None;
    }

    void OnPostprocessModel(GameObject root)
    {
        if (!assetPath.StartsWith(Folder)) return;
        var meshes = new HashSet<Mesh>();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh) meshes.Add(mf.sharedMesh);
        foreach (var m in meshes) OutlineNormals.Bake(m);
    }
}
