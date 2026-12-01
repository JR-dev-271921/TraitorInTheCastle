using UnityEngine;

/// <summary>Gentle, smooth torch-light flicker (two octaves of Perlin noise, desynced per light).</summary>
[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    [Range(0f, 0.5f)] public float amount = 0.12f;   // +/- fraction of the base intensity
    public float speed = 2.2f;

    Light l;
    float baseIntensity, seed;

    void Awake() { l = GetComponent<Light>(); baseIntensity = l.intensity; seed = Random.value * 100f; }

    void Update()
    {
        float t = Time.time * speed;
        float n = Mathf.PerlinNoise(seed, t) * 0.7f + Mathf.PerlinNoise(seed + 31.7f, t * 2.6f) * 0.3f; // 0..1, smooth
        l.intensity = baseIntensity * (1f + amount * (2f * n - 1f));
    }
}
