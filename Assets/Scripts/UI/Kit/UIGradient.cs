using UnityEngine;
using UnityEngine.UI;

/// <summary>Vertical 2- or 3-stop gradient multiplied into a Graphic's vertex colours (works with sliced sprites).</summary>
[RequireComponent(typeof(Graphic))]
public class UIGradient : BaseMeshEffect
{
    public Color top = Color.white;
    public Color mid = Color.white;
    public Color bottom = Color.gray;
    public bool useMid;

    public void Set(Color[] stops)
    {
        top = stops[0];
        useMid = stops.Length > 2;
        mid = useMid ? stops[1] : stops[0];
        bottom = stops[stops.Length - 1];
        if (graphic) graphic.SetVerticesDirty();
    }

    Color Eval(float t) => useMid
        ? (t > 0.5f ? Color.Lerp(mid, top, (t - 0.5f) * 2f) : Color.Lerp(bottom, mid, t * 2f))
        : Color.Lerp(bottom, top, t);

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        var r = graphic.rectTransform.rect;
        var v = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            float t = Mathf.InverseLerp(r.yMin, r.yMax, v.position.y);
            v.color = (Color32)((Color)v.color * Eval(t));
            vh.SetUIVertex(v, i);
        }
    }
}
