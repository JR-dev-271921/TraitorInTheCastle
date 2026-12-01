using UnityEngine;

/// <summary>Slow sideways drift for the Home sky clouds; wraps around when it leaves the view.</summary>
public class CloudDrift : MonoBehaviour
{
    public float speed = 0.15f;
    public float minX = -32f, maxX = 34f;
    float bob;

    void Start() => bob = transform.position.x;

    void Update()
    {
        var p = transform.position;
        p.x += speed * Time.deltaTime;
        if (p.x > maxX) p.x = minX;
        p.y += Mathf.Sin(Time.time * 0.3f + bob) * 0.0015f;
        transform.position = p;
    }
}
