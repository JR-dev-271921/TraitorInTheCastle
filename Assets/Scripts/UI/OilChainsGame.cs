using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Dungeon: drag the oil can along the chain, link by link.</summary>
public class OilChainsGame : MiniGame
{
    public List<Vector2> Links { get; } = new List<Vector2>();
    readonly List<Image> linkImgs = new List<Image>();
    int next;
    RectTransform can;
    bool dragging;

    static readonly Color Rusty = new Color(0.72f, 0.5f, 0.4f);

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Drag the oil can along the chain from the left";
        var path = new[] { new Vector2(-400, -130), new Vector2(-220, 80), new Vector2(-40, -80), new Vector2(140, 150), new Vector2(380, 40) };
        for (int s = 1; s < path.Length; s++)
        {
            int n = Mathf.RoundToInt(Vector2.Distance(path[s - 1], path[s]) / 46f);
            for (int k = (s == 1 ? 0 : 1); k <= n; k++) Links.Add(Vector2.Lerp(path[s - 1], path[s], k / (float)n));
        }
        foreach (var l in Links)
            linkImgs.Add(Art(area, "Link", "link", l, new Vector2(46, 34), Rusty));
        can = Art(area, "Oil Can", "oilcan", Links[0] + new Vector2(-30, -70), new Vector2(110, 88)).rectTransform;
    }

    protected override void OnDown(Vector2 p)
    {
        dragging = Vector2.Distance(p, can.anchoredPosition) < 110f || Vector2.Distance(p, Links[next]) < 80f;
        if (dragging) OnMove(p);
    }

    protected override void OnMove(Vector2 p)
    {
        if (!dragging) return;
        can.anchoredPosition = p + new Vector2(-30, -30);
        while (next < Links.Count && Vector2.Distance(p, Links[next]) < 40f)
        {
            linkImgs[next].color = new Color(1f, 0.85f, 0.45f);        // oiled: gleams gold
            next++;
            SetProgress(next / (float)Links.Count);
        }
        if (next >= Links.Count) Finish("Smooth and silent!");
    }

    protected override void OnUp(Vector2 p) => dragging = false;
}
