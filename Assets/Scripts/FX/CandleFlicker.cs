using UnityEngine;

/// <summary>Cheap candle flame wobble (scale only, per-object phase).</summary>
public class CandleFlicker : MonoBehaviour
{
    Vector3 baseScale;
    float phase;

    void Awake()
    {
        baseScale = transform.localScale;
        phase = (transform.position.x * 3.1f + transform.position.z * 1.7f) % 10f;
    }

    void Update()
    {
        float t = Time.time * 9f + phase;
        float k = 1f + 0.12f * Mathf.Sin(t) + 0.06f * Mathf.Sin(t * 2.3f);
        float w = 1f - (k - 1f) * 0.5f;   // a taller flame gets a little thinner
        transform.localScale = new Vector3(baseScale.x * w, baseScale.y * k, baseScale.z * w);
    }
}
