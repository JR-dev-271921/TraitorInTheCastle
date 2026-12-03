using UnityEngine;

public enum GraphicsTier { Low, Medium, High }

/// <summary>
/// Quality tiers for phones (Project Settings → Quality has matching levels "Low", "Medium", "High", built by
/// AgentScripts/QualitySetup.cs, each with its own URP asset):
///  - Low  (2-3 GB RAM): no realtime shadows, render scale 0.7, half-res textures, short LOD distances, half the
///    animals, fewer particles, no prop outlines (the ToonProp outline pass doubles draw calls), 30 fps
///  - Medium: hard shadows (25 m), render scale 0.8, 60 fps
///  - High: soft shadows, full render scale, longer LOD distances, 60 fps
/// Auto-picked on first launch from the device RAM; changeable in Settings (saved in PlayerPrefs).
/// </summary>
public static class QualityTier
{
    const string Key = "TITC.Settings.Graphics";
    public static GraphicsTier Current { get; private set; } = GraphicsTier.Medium;
    public static bool AutoPicked { get; private set; }

    public static float CritterDensity => Current == GraphicsTier.Low ? 0.5f : 1f;
    public static float ParticleScale => Current == GraphicsTier.Low ? 0.4f : Current == GraphicsTier.Medium ? 0.75f : 1f;
    /// <summary>Share of grass blades drawn (TITC/ToonGrass culls the rest in the vertex shader).</summary>
    public static float GrassDensity => Current == GraphicsTier.Low ? 0.4f : Current == GraphicsTier.Medium ? 0.75f : 1f;
    public static int TargetFps =>Current == GraphicsTier.Low ? 30 : 60;

    public static GraphicsTier AutoPick()
    {
        int mb = SystemInfo.systemMemorySize;
        if (Application.isMobilePlatform)
            return mb <= 3200 ? GraphicsTier.Low : mb <= 6200 ? GraphicsTier.Medium : GraphicsTier.High;
        return mb <= 4200 ? GraphicsTier.Medium : GraphicsTier.High;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        AutoPicked = !PlayerPrefs.HasKey(Key);
        Current = AutoPicked ? AutoPick() : (GraphicsTier)Mathf.Clamp(PlayerPrefs.GetInt(Key), 0, 2);
        if (AutoPicked) { PlayerPrefs.SetInt(Key, (int)Current); PlayerPrefs.Save(); }
        Apply();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => ApplyOutlines();
#if UNITY_EDITOR
        // material assets are shared with the editor: put the outline pass back when play mode ends
        UnityEditor.EditorApplication.playModeStateChanged += s =>
        {
            if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode) SetOutlines(true);
        };
#endif
    }

    public static void Set(GraphicsTier t)
    {
        Current = t;
        PlayerPrefs.SetInt(Key, (int)t); PlayerPrefs.Save();
        Apply();
    }

    /// <summary>Switch to the matching Quality level (its URP asset, LOD bias, texture limit) and the frame-rate cap.</summary>
    public static void Apply()
    {
        string want = Current.ToString();
        var names = QualitySettings.names;
        for (int i = 0; i < names.Length; i++)
            if (names[i] == want) { QualitySettings.SetQualityLevel(i, true); break; }
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFps;
        Shader.SetGlobalFloat("_GrassDensity", GrassDensity);
        ApplyOutlines();
    }

    const string ToonShader = "TITC/ToonProp", OutlinePass = "SRPDefaultUnlit";
    static readonly System.Collections.Generic.HashSet<Material> toonMats = new();

    /// <summary>Low tier skips the inverted-hull outline pass on every ToonProp material in the loaded scenes.</summary>
    static void ApplyOutlines() => SetOutlines(Current != GraphicsTier.Low);

    static void SetOutlines(bool on)
    {
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
                if (m && m.shader && m.shader.name == ToonShader) toonMats.Add(m);
        toonMats.RemoveWhere(m => !m);
        // zero-width materials (floors, carpets) never draw the hull: it would be a wasted draw call per renderer
        foreach (var m in toonMats) m.SetShaderPassEnabled(OutlinePass, on && m.GetFloat("_OutlineWidth") > 0.01f);
    }

    /// <summary>Thin out particle systems on lower tiers (call after a scene's effects exist).</summary>
    public static void ScaleParticles(GameObject root = null)
    {
        if (Current == GraphicsTier.High) return;
        var systems = root ? root.GetComponentsInChildren<ParticleSystem>(true) : Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
        foreach (var ps in systems)
        {
            var main = ps.main;
            main.maxParticles = Mathf.Max(2, Mathf.RoundToInt(main.maxParticles * ParticleScale));
            var em = ps.emission;
            em.rateOverTimeMultiplier *= ParticleScale;
        }
    }
}
