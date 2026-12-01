using System.Collections.Generic;
using UnityEngine;

/// <summary>A torch, brazier or lamp. Flames are lit at night only; light comes from the baked Night scenario.</summary>
public class TorchSconce : MonoBehaviour
{
    /// <summary>Every enabled fire in the scene (drawn together by <see cref="FlameInstancer"/>).</summary>
    public static readonly List<TorchSconce> All = new List<TorchSconce>();

    public GameObject flame;          // flame mesh (night only); rendered by FlameInstancer when present
    public ParticleSystem fire;       // embers / fire particles, enabled only near the player
    public Light bakedLight;          // baked-only light (contributes to the Night lightmaps)
    public Vector3 LightPosition => bakedLight ? bakedLight.transform.position : transform.position;

    MeshRenderer flameRenderer;
    public MeshRenderer FlameRenderer => flameRenderer ? flameRenderer : (flame ? flameRenderer = flame.GetComponent<MeshRenderer>() : null);

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void SetLit(bool lit)
    {
        if (flame) flame.SetActive(lit);
        if (!lit) SetParticles(false);
    }

    public void SetParticles(bool on)
    {
        if (!fire) return;
        if (on && !fire.gameObject.activeSelf) { fire.gameObject.SetActive(true); fire.Play(); }
        else if (!on && fire.gameObject.activeSelf) fire.gameObject.SetActive(false);
    }
}
