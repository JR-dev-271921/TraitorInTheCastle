using UnityEngine; using System.Linq;
// Play-mode only helpers for the overview screenshot (gone when Play mode stops).
RenderSettings.ambientLight = new Color(0.75f, 0.75f, 0.8f);
GameObject.Find("Moonlight").GetComponent<Light>().intensity = 1.1f;
var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
foreach (var r in Object.FindObjectsByType<Room>(FindObjectsSortMode.None).Where(r => r.isMainRoom)) {
  var go = new GameObject("MapLabel " + r.roomName); go.layer = 9; // VisionMask layer: main camera covers it, map camera excludes... use Default instead
  go.layer = 0;
  go.transform.SetPositionAndRotation(r.transform.position + Vector3.up * 8, Quaternion.Euler(90, 0, 0));
  var tm = go.AddComponent<TextMesh>(); tm.font = font; tm.fontSize = 90; tm.characterSize = 0.32f; tm.anchor = TextAnchor.MiddleCenter;
  tm.text = r.roomName; tm.color = Color.white; go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
}
var map = GameObject.Find("MapCamera").GetComponent<Camera>(); map.enabled = true;
return "ok";
