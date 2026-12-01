using UnityEngine;
/// <summary>Render a close camera shot to a PNG (works in Play mode). Run: script run --file AgentScripts/CloseShot.cs --entry CloseShot.Shot --args '[px,py,pz, tx,ty,tz, fov, "file.png"]'</summary>
public static class CloseShot
{
    public static string Shot(float px, float py, float pz, float tx, float ty, float tz, float fov, string file)
    {
        var go = new GameObject("TmpCloseCam");
        var cam = go.AddComponent<Camera>();
        var main = Camera.main;
        if (main) { cam.CopyFrom(main); }
        cam.fieldOfView = fov; cam.nearClipPlane = 0.05f;
        cam.cullingMask = ~((1 << 9) | (1 << 11));
        go.transform.position = new Vector3(px, py, pz);
        go.transform.LookAt(new Vector3(tx, ty, tz));
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        System.IO.File.WriteAllBytes("Screenshots/" + file, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
        return "Screenshots/" + file;
    }
}
