using UnityEngine;

/// <summary>Dripping water and fading wet footprints after the Traitor uses the pond/well passage.</summary>
public class WetEffect : MonoBehaviour
{
    public float footprintSpacing = 0.75f;
    public float footprintFade = 4f;

    float remaining;
    ParticleSystem drips;
    Vector3 lastStep;
    bool leftFoot;

    public bool IsWet => remaining > 0f;

    public void Begin(float seconds)
    {
        remaining = seconds;
        lastStep = transform.position;
        if (!drips && FX.I) drips = FX.I.Drips(transform);
        if (drips) drips.Play();
        enabled = true;
    }

    void Update()
    {
        if (remaining <= 0f) return;
        remaining -= Time.deltaTime;
        var p = transform.position; p.y = 0;
        var l = lastStep; l.y = 0;
        if (Vector3.Distance(p, l) >= footprintSpacing && FX.I)
        {
            var dir = (p - l).normalized;
            var side = Vector3.Cross(Vector3.up, dir) * (leftFoot ? -0.15f : 0.15f);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            FX.I.Footprint(new Vector3(p.x, 0f, p.z) + side, yaw, footprintFade);
            leftFoot = !leftFoot;
            lastStep = transform.position;
        }
        if (remaining <= 0f)
        {
            if (drips) drips.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            enabled = false;
        }
    }
}
