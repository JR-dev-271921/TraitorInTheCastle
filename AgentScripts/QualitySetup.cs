using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the Low / Medium / High quality levels (see QualityTier.cs) and their URP assets.
/// Run: unity command script run --file AgentScripts/QualitySetup.cs --entry QualitySetup.Build
/// </summary>
public static class QualitySetup
{
    public static string Build()
    {
        var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        // Low: a copy of the mobile asset without realtime shadows, lower render scale, fewer additional lights
        const string lowPath = "Assets/Settings/Low_RPAsset.asset";
        if (!AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(lowPath)) AssetDatabase.CopyAsset("Assets/Settings/Mobile_RPAsset.asset", lowPath);
        var low = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(lowPath);
        var so = new SerializedObject(low);
        so.FindProperty("m_MainLightShadowsSupported").boolValue = false;
        so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
        so.FindProperty("m_ShadowDistance").floatValue = 0f;
        so.FindProperty("m_RenderScale").floatValue = 0.7f;
        so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 2;
        so.FindProperty("m_SoftShadowsSupported").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        var mso = new SerializedObject(mobile);
        mso.FindProperty("m_ShadowDistance").floatValue = 25f;
        mso.FindProperty("m_SoftShadowsSupported").boolValue = false;
        mso.ApplyModifiedPropertiesWithoutUndo();
        // High: the follow camera sits 7 m from the knight, so 22 m / 1 cascade (2048) covers the view
        // (50 m / 4 cascades drew every dressed prop up to 4x into the shadow map)
        var pso = new SerializedObject(pc);
        pso.FindProperty("m_ShadowDistance").floatValue = 22f;
        pso.FindProperty("m_ShadowCascadeCount").intValue = 1;
        // nothing samples the camera depth / opaque textures (ToonWater bakes its shore map): skip the extra passes
        pso.FindProperty("m_RequireDepthTexture").boolValue = false;
        pso.FindProperty("m_RequireOpaqueTexture").boolValue = false;
        // torch / hearth point-light shadows render 6 cube faces each: the baked Night lightmaps already have them
        pso.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
        pso.ApplyModifiedPropertiesWithoutUndo();
        // SSAO needs a depth-normals prepass (every object drawn twice) and fights the flat toon shading: off
        var pcRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        if (pcRenderer)
        {
            foreach (var f in pcRenderer.rendererFeatures)
                if (f && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion")) { f.SetActive(false); EditorUtility.SetDirty(f); }
            EditorUtility.SetDirty(pcRenderer);
        }
        pso.ApplyModifiedPropertiesWithoutUndo();

        var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        var arr = qs.FindProperty("m_QualitySettings");
        // keep exactly 3 levels: [0] Low (from Mobile), [1] Medium (Mobile), [2] High (PC)
        int pcIndex = -1, mobileIndex = -1;
        for (int i = 0; i < arr.arraySize; i++)
        {
            var n = arr.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue;
            if (n == "PC" || n == "High") pcIndex = i;
            if (n == "Mobile" || n == "Medium") mobileIndex = i;
        }
        if (arr.arraySize == 2 && mobileIndex == 0)
        {
            arr.InsertArrayElementAtIndex(0);       // duplicate Mobile → becomes [0] (Low), Mobile moves to [1]
        }
        void Level(int i, string name, UniversalRenderPipelineAsset rp, float lodBias, int texLimit, int pixelLights, int maxLod)
        {
            var e = arr.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = name;
            e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = rp;
            e.FindPropertyRelative("lodBias").floatValue = lodBias;
            var tl = e.FindPropertyRelative("globalTextureMipmapLimit") ?? e.FindPropertyRelative("textureQuality");
            if (tl != null) tl.intValue = texLimit;
            e.FindPropertyRelative("pixelLightCount").intValue = pixelLights;
            e.FindPropertyRelative("maximumLODLevel").intValue = maxLod;
            e.FindPropertyRelative("vSyncCount").intValue = 0;
            var sp = e.FindPropertyRelative("softParticles"); if (sp != null) sp.boolValue = false;
            // every tier must exist on every platform (the template levels excluded Standalone / Android+iPhone)
            var ex = e.FindPropertyRelative("excludedTargetPlatforms"); if (ex != null) ex.ClearArray();
        }
        Level(0, "Low", low, 0.55f, 1, 2, 0);
        Level(1, "Medium", mobile, 1.0f, 0, 4, 0);
        Level(2, "High", pc, 1.6f, 0, 8, 0);
        // default for every platform: Medium (QualityTier picks the real tier at startup)
        var ppd = qs.FindProperty("m_PerPlatformDefaultQuality");
        for (int i = 0; i < ppd.arraySize; i++) ppd.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = 1;
        qs.FindProperty("m_CurrentQuality").intValue = 1;
        qs.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return "quality levels: " + string.Join(", ", QualitySettings.names);
    }
}
