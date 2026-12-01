using UnityEngine;
// Edit-mode overview render of the kit area: eval with --file. Writes Screenshots/editor_kit_overview.png.
var go = new GameObject("TmpShotCam");
var cam = go.AddComponent<Camera>();
cam.orthographic = false; cam.fieldOfView = 50f;
go.transform.position = new Vector3(1f, 46f, -46f);
go.transform.LookAt(new Vector3(1f, 0f, -14f));
cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.25f, 0.3f);
cam.cullingMask = ~((1 << 9) | (1 << 11)); // no vision mask, no roofs
var sun = new GameObject("TmpSun").AddComponent<Light>();
sun.type = LightType.Directional; sun.intensity = 1.4f; sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f); sun.shadows = LightShadows.Soft;
var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
RenderTexture.active = rt;
var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
System.IO.File.WriteAllBytes("Screenshots/editor_kit_overview.png", tex.EncodeToPNG());
RenderTexture.active = null; cam.targetTexture = null;
Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(sun.gameObject); Object.DestroyImmediate(tex);
return "saved";
