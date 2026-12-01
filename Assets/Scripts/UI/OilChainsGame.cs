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
            linkImgs.Add(Deco(area, "Link", new Color(0.35f, 0.35f, 0.38f), l, new Vector2(38, 28), UIKit.Circle));
        can = Deco(area, "Oil Can", new Color(0.7f, 0.55f, 0.15f), Links[0] + new Vector2(-30, -70), new Vector2(70, 60)).rectTransform;
        Deco(can, "Spout", new Color(0.5f, 0.4f, 0.1f), new Vector2(40, 30), new Vector2(40, 12));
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
            linkImgs[next].color = new Color(0.9f, 0.65f, 0.15f);
            next++;
            SetProgress(next / (float)Links.Count);
        }
        if (next >= Links.Count) Finish("Smooth and silent!");
    }

    protected override void OnUp(Vector2 p) => dragging = false;
}
