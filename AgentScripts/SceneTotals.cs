using UnityEngine; using System.Linq;
// Whole-scene totals (works in edit or play mode): renderers, static, lightmapped, mesh tris/verts, lights, materials.
long tris = 0, verts = 0; int rends = 0, stat = 0, lm = 0, inst = 0;
var mats = new System.Collections.Generic.HashSet<Material>();
foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
{
    if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
    var mf = mr.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
    rends++; if (mr.gameObject.isStatic) stat++; if (mr.lightmapIndex >= 0 && mr.lightmapIndex < 65534) lm++;
    var m = mf.sharedMesh; for (int s = 0; s < m.subMeshCount; s++) tris += m.GetIndexCount(s) / 3; verts += m.vertexCount;
    foreach (var x in mr.sharedMaterials) if (x) { mats.Add(x); if (x.enableInstancing) inst++; }
}
int lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.enabled);
int ps = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length;
int gos = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
return $"gameObjects={gos} meshRenderers={rends} static={stat} lightmapped={lm} sceneTris={tris / 1000}k sceneVerts={verts / 1000}k materials={mats.Count} enabledLights={lights} particleSystems={ps} lightmaps={LightmapSettings.lightmaps.Length}";
