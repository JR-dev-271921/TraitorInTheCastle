using UnityEngine;

/// <summary>Cheap torch flicker.</summary>
[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    Light l;
    float baseIntensity, seed;

    void Awake() { l = GetComponent<Light>(); baseIntensity = l.intensity; seed = Random.value * 100f; }

    void Update()
    {
        float n = Mathf.PerlinNoise(seed, Time.time * 6f);
        l.intensity = baseIntensity * (0.8f + 0.4f * n);
    }
}
