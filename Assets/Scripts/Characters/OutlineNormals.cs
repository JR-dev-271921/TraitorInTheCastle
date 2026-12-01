using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stores position-averaged (smoothed) normals in a mesh's tangents so the TITC/Knight inverted-hull outline
/// has no gaps at hard edges. Same rule as the model import postprocessor, for meshes generated in code.
/// </summary>
public static class OutlineNormals
{
    public static Mesh Bake(Mesh mesh)
    {
        var v = mesh.vertices;
        var n = mesh.normals;
        if (n == null || n.Length != v.Length) { mesh.RecalculateNormals(); n = mesh.normals; }
        var sum = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
        for (int i = 0; i < v.Length; i++)
        {
            var k = Key(v[i]);
            sum[k] = (sum.TryGetValue(k, out var s) ? s : Vector3.zero) + n[i];
        }
        var t = new Vector4[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var s = sum[Key(v[i])];
            var d = s.sqrMagnitude > 1e-8f ? s.normalized : n[i];
            t[i] = new Vector4(d.x, d.y, d.z, 1f);
        }
        mesh.tangents = t;
        return mesh;
    }
}
