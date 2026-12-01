using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Switches between the baked Day and Night lighting scenarios at match start: swaps lightmaps,
/// light probe coefficients and the ambient probe, and toggles the objects that only exist in one
/// scenario (torch flames, sun shafts). At night a small pool of realtime lights follows the torches
/// nearest the player (max 8 realtime lights including the player's lantern).
/// </summary>
public class LightingScenarios : MonoBehaviour
{
    public static LightingScenarios I { get; private set; }

    public LightingScenarioData day, night;
    [Tooltip("Static renderers that use lightmaps, in the order stored in the scenario data.")]
    public Renderer[] renderers;
    [Tooltip("True when both bakes packed every renderer identically (only the textures need swapping).")]
    public bool identicalPacking = true;
    public GameObject[] dayOnly;
    public GameObject[] nightOnly;
    public TorchSconce[] torches;
    [Tooltip("Sun, Moon, torch and fire lights used only for baking. Always disabled at runtime: their light is in the lightmaps.")]
    public Light[] bakeOnlyLights;
    public Light playerLantern;

    [Header("Night realtime pool")]
    public int realtimeTorchLights = 7;
    public float poolRange = 6f;
    public float poolIntensity = 1.6f;
    public LayerMask poolCullingMask = ~0;
    public int particleTorches = 12;
    [Tooltip("Embers / fire particles only play on torches this close to the player.")]
    public float emberRange = 10f;
    public Vector3 lanternOffset = new Vector3(0f, 2.6f, -1.8f);

    public TimeOfDay Current { get; private set; }
    public bool Applied { get; private set; }

    readonly List<Light> pool = new List<Light>();
    readonly List<TorchSconce> sorted = new List<TorchSconce>();
    Transform target;
    float refreshTimer;

    void Awake() => I = this;
    void OnDestroy() { if (I == this) I = null; }

    public void Apply(TimeOfDay tod, Transform player)
    {
        Current = tod;
        target = player;
        if (bakeOnlyLights != null) foreach (var l in bakeOnlyLights) if (l) l.enabled = false;
        var data = tod == TimeOfDay.Day ? day : night;
        if (data != null)
        {
            var maps = new LightmapData[data.lightmapColor.Length];
            for (int i = 0; i < maps.Length; i++) maps[i] = new LightmapData { lightmapColor = data.lightmapColor[i] };
            LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
            LightmapSettings.lightmaps = maps;

            if (!identicalPacking && data.lightmapIndices != null)
                for (int i = 0; i < renderers.Length && i < data.lightmapIndices.Length; i++)
                {
                    if (!renderers[i]) continue;
                    renderers[i].lightmapIndex = data.lightmapIndices[i];
                    renderers[i].lightmapScaleOffset = data.lightmapScaleOffsets[i];
                }

            var probes = LightmapSettings.lightProbes;
            if (probes != null && data.probeCoefficients != null && data.probeCoefficients.Length == probes.count * 27)
            {
                var sh = probes.bakedProbes;
                for (int p = 0; p < sh.Length; p++) sh[p] = FromFloats(data.probeCoefficients, p * 27);
                probes.bakedProbes = sh;
            }
            if (data.ambientProbe != null && data.ambientProbe.Length == 27)
                RenderSettings.ambientProbe = FromFloats(data.ambientProbe, 0);
            var cam = Camera.main;
            if (cam) cam.backgroundColor = data.cameraBackground;
        }

        foreach (var go in dayOnly) if (go) go.SetActive(tod == TimeOfDay.Day);
        foreach (var go in nightOnly) if (go) go.SetActive(tod == TimeOfDay.Night);
        foreach (var t in torches) if (t) t.SetLit(tod == TimeOfDay.Night);
        if (playerLantern) playerLantern.enabled = tod == TimeOfDay.Night;

        // Realtime pool only exists at night.
        if (tod == TimeOfDay.Night && pool.Count == 0)
            for (int i = 0; i < realtimeTorchLights; i++)
            {
                var l = new GameObject("NightTorchLight " + i).AddComponent<Light>();
                l.type = LightType.Point; l.range = poolRange; l.intensity = poolIntensity;
                l.color = new Color(1f, 0.6f, 0.28f); l.shadows = LightShadows.None;
                l.cullingMask = poolCullingMask;
                l.gameObject.AddComponent<TorchFlicker>();
                l.enabled = false;
                pool.Add(l);
            }
        foreach (var l in pool) l.enabled = false;
        Applied = true;
        refreshTimer = 0f;
    }

    static SphericalHarmonicsL2 FromFloats(float[] f, int o)
    {
        var sh = new SphericalHarmonicsL2();
        for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) sh[c, k] = f[o + c * 9 + k];
        return sh;
    }

    public static float[] ToFloats(SphericalHarmonicsL2 sh)
    {
        var f = new float[27];
        for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) f[c * 9 + k] = sh[c, k];
        return f;
    }

    void Update()
    {
        if (!Applied || Current != TimeOfDay.Night || !target) return;
        // Lantern held towards the camera side so the visible faces of nearby knights are lit.
        if (playerLantern) playerLantern.transform.SetPositionAndRotation(target.position + lanternOffset, Quaternion.identity);
        refreshTimer -= Time.deltaTime;
        if (refreshTimer > 0f) return;
        refreshTimer = 0.3f;

        var p = target.position;
        sorted.Clear();
        foreach (var t in torches) if (t) sorted.Add(t);
        sorted.Sort((a, b) => (a.LightPosition - p).sqrMagnitude.CompareTo((b.LightPosition - p).sqrMagnitude));

        for (int i = 0; i < pool.Count; i++)
        {
            bool use = i < sorted.Count && (sorted[i].LightPosition - p).sqrMagnitude < 18f * 18f;
            pool[i].enabled = use;
            if (use) pool[i].transform.position = sorted[i].LightPosition;
        }
        for (int i = 0; i < sorted.Count; i++)
            sorted[i].SetParticles(i < particleTorches && (sorted[i].LightPosition - p).sqrMagnitude < emberRange * emberRange);
    }

    public int ActiveRealtimeLights
    {
        get
        {
            int n = playerLantern && playerLantern.enabled ? 1 : 0;
            foreach (var l in pool) if (l.enabled) n++;
            return n;
        }
    }
}
