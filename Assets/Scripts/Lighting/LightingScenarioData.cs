using UnityEngine;

public enum TimeOfDay { Day, Night }

/// <summary>Baked lighting for one scenario (Day or Night): lightmaps, light probes and ambient probe.</summary>
[CreateAssetMenu(menuName = "Traitor/Lighting Scenario")]
public class LightingScenarioData : ScriptableObject
{
    public TimeOfDay timeOfDay;
    public Texture2D[] lightmapColor;
    [Tooltip("27 floats (SH L2 RGB) per baked light probe.")]
    public float[] probeCoefficients;
    public float[] ambientProbe = new float[27];
    [Tooltip("Per-renderer lightmap index / scale-offset, in the order of LightingScenarios.renderers.")]
    public int[] lightmapIndices;
    public Vector4[] lightmapScaleOffsets;
    public Color cameraBackground = Color.black;
}
