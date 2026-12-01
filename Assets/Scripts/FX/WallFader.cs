using System.Collections.Generic;
using UnityEngine;

/// <summary>Makes walls between the camera and the player see-through.</summary>
public class WallFader : MonoBehaviour
{
    public Transform target;
    public LayerMask walls;
    public Material fadedMaterial;
    public float radius = 1.2f;

    readonly Dictionary<Renderer, Material> faded = new Dictionary<Renderer, Material>();
    readonly HashSet<Renderer> hitNow = new HashSet<Renderer>();
    readonly RaycastHit[] buffer = new RaycastHit[32];

    void LateUpdate()
    {
        if (!target || !fadedMaterial) return;
        hitNow.Clear();
        Vector3 from = transform.position;
        foreach (var h in new[] { 0.3f, 1.2f, 2.2f })
        {
            Vector3 to = target.position + Vector3.up * h;
            Vector3 d = to - from;
            int n = Physics.SphereCastNonAlloc(from, radius, d.normalized, buffer, d.magnitude - 0.6f, walls, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var r = buffer[i].collider.GetComponent<Renderer>();
                if (r) hitNow.Add(r);
            }
        }
        foreach (var r in hitNow)
            if (!faded.ContainsKey(r)) { faded[r] = r.sharedMaterial; r.sharedMaterial = fadedMaterial; }

        List<Renderer> restore = null;
        foreach (var kv in faded)
            if (!hitNow.Contains(kv.Key)) (restore ??= new List<Renderer>()).Add(kv.Key);
        if (restore != null)
            foreach (var r in restore) { if (r) r.sharedMaterial = faded[r]; faded.Remove(r); }
    }

    public int FadedCount => faded.Count;
}
