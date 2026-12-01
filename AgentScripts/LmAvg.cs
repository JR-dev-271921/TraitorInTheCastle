using UnityEngine; using UnityEditor;
string Avg(string path){
  var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
  var rt = RenderTexture.GetTemporary(64,64,0,RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
  Graphics.Blit(t, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
  var r = new Texture2D(64,64,TextureFormat.RGBAFloat,false,true); r.ReadPixels(new Rect(0,0,64,64),0,0); r.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
  var px = r.GetPixels(); Vector3 s = Vector3.zero; int n=0; foreach (var c in px) { if (c.r+c.g+c.b <= 0) continue; s += new Vector3(c.r,c.g,c.b); n++; }
  s /= Mathf.Max(1,n); return $"{path.Substring(15)} avg=({s.x:F2},{s.y:F2},{s.z:F2})";
}
var cur = LightmapSettings.lightmaps.Length > 0 ? AssetDatabase.GetAssetPath(LightmapSettings.lightmaps[0].lightmapColor) : "-";
return Avg("Assets/Lighting/Day/Lightmap-0.exr") + " | " + Avg("Assets/Lighting/Night/Lightmap-0.exr") + " | " + Avg("Assets/Lighting/Day/Lightmap-1.exr") + " | " + Avg("Assets/Lighting/Night/Lightmap-1.exr") + " | active map1=" + cur;
