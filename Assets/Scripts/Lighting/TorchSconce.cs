using UnityEngine;

/// <summary>A torch, brazier or lamp. Flames are lit at night only; light comes from the baked Night scenario.</summary>
public class TorchSconce : MonoBehaviour
{
    public GameObject flame;          // emissive flickering flame mesh (night only)
    public ParticleSystem fire;       // small fire particles, enabled only near the player
    public Light bakedLight;          // baked-only light (contributes to the Night lightmaps)
    public Vector3 LightPosition => bakedLight ? bakedLight.transform.position : transform.position;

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
