using UnityEngine;

/// <summary>
/// Feeds the knights nearest the camera to TITC/ToonGrass (<c>_GrassPushers</c>, up to 8) so grass bends away
/// from their feet. One per castle scene (BuildCastle adds it); ~free: 8 distance checks + one global array per frame.
/// </summary>
public class GrassInteraction : MonoBehaviour
{
    const int Max = 8;
    static readonly int PushersId = Shader.PropertyToID("_GrassPushers");
    readonly Vector4[] pushers = new Vector4[Max];
    readonly float[] dist = new float[Max];
    public float radius = 0.75f;

    void LateUpdate()
    {
        for (int i = 0; i < Max; i++) { pushers[i] = Vector4.zero; dist[i] = float.MaxValue; }
        var gm = GameManager.I;
        var cam = Camera.main;
        if (gm != null && cam != null)
        {
            var c = cam.transform.position;
            foreach (var ch in gm.characters)
            {
                if (!ch || !ch.gameObject.activeInHierarchy) continue;
                var p = ch.transform.position;
                float d = (p - c).sqrMagnitude;
                // keep the 8 closest (insertion into a tiny sorted list)
                for (int i = 0; i < Max; i++)
                {
                    if (d >= dist[i]) continue;
                    for (int j = Max - 1; j > i; j--) { dist[j] = dist[j - 1]; pushers[j] = pushers[j - 1]; }
                    dist[i] = d; pushers[i] = new Vector4(p.x, p.y, p.z, radius);
                    break;
                }
            }
        }
        Shader.SetGlobalVectorArray(PushersId, pushers);
    }

    void OnDisable() => Shader.SetGlobalVectorArray(PushersId, new Vector4[Max]);
}
