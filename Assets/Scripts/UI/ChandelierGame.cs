using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Great Hall: drag a flame from the torch to each of the 5 chandelier candles.</summary>
public class ChandelierGame : MiniGame
{
    public readonly List<Vector2> candleTips = new List<Vector2>();
    public Vector2 TorchPos => new Vector2(-380, -150);
    readonly List<Image> candleFlames = new List<Image>();
    readonly List<bool> lit = new List<bool>();
    Image carried;
    bool holding;
    int litCount;

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Drag a flame from the torch to all 5 candles";
        Art(area, "Chain", "chain", new Vector2(0, 236), new Vector2(24, 96));
        Art(area, "Ring Hub", "hub", new Vector2(0, 150), new Vector2(64, 86));
        Art(area, "Ring", "woodring", new Vector2(0, 110), new Vector2(640, 40));
        for (int i = 0; i < 5; i++)
        {
            var x = -260 + i * 130;
            var y = 125 + (i % 2 == 0 ? 0 : 14);
            Art(area, "Candle", "candle", new Vector2(x, y + 40), new Vector2(34, 84));
            Deco(area, "Wick", new Color(0.1f, 0.1f, 0.1f), new Vector2(x, y + 86), new Vector2(5, 12));
            var f = Art(area, "Candle Flame", "flame", new Vector2(x, y + 106), new Vector2(30, 46));
            f.enabled = false;
            candleFlames.Add(f);
            candleTips.Add(new Vector2(x, y + 92));
            lit.Add(false);
        }
        // The torch the flame is taken from.
        Art(area, "Torch Fire", "flame", TorchPos + new Vector2(0, 30), new Vector2(84, 120));
        Art(area, "Torch Handle", "torch", TorchPos + new Vector2(0, -60), new Vector2(34, 136));
        DecoText(area, "Torch", 28, Color.white, TorchPos + new Vector2(0, -140), new Vector2(200, 40));
        carried = Art(area, "Carried Flame", "flame", Vector2.zero, new Vector2(48, 70));
        carried.enabled = false;
    }

    protected override void OnDown(Vector2 p)
    {
        if (Vector2.Distance(p, TorchPos + new Vector2(0, 20)) < 110f)
        {
            holding = true; carried.enabled = true; carried.rectTransform.anchoredPosition = p;
            hint.text = "Now touch the flame to each candle";
        }
    }

    protected override void OnMove(Vector2 p)
    {
        if (!holding) return;
        carried.rectTransform.anchoredPosition = p;
        for (int i = 0; i < candleTips.Count; i++)
        {
            if (lit[i] || Vector2.Distance(p, candleTips[i]) > 45f) continue;
            lit[i] = true; candleFlames[i].enabled = true; litCount++;
            SetProgress(litCount / 5f);
            if (litCount == 5) { carried.enabled = false; Finish("The Great Hall glows!"); }
        }
    }

    protected override void OnUp(Vector2 p)
    {
        if (!holding) return;
        holding = false; carried.enabled = false;
        if (litCount < 5) hint.text = "The flame went out - fetch another from the torch";
    }
}
