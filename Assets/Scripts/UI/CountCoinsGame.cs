using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Treasury: tap coins into the purse until it holds exactly the total shown.</summary>
public class CountCoinsGame : MiniGame
{
    public class Coin { public int value; public Vector2 pos; public bool taken; public Image img; public TMP_Text label; }
    public readonly List<Coin> coins = new List<Coin>();
    public int Target { get; private set; }
    public int Total { get; private set; }
    TMP_Text totalText;
    static readonly int[] Values = { 1, 1, 2, 2, 5, 5, 10, 10, 1, 2 };

    protected override void Build()
    {
        EnablePointer();
        // Pick the target from a random subset so it is always reachable.
        var idx = new List<int>(); for (int i = 0; i < Values.Length; i++) idx.Add(i);
        for (int i = 0; i < idx.Count; i++) { int j = Random.Range(i, idx.Count); (idx[i], idx[j]) = (idx[j], idx[i]); }
        int pick = Random.Range(3, 6);
        for (int i = 0; i < pick; i++) Target += Values[idx[i]];

        Deco(area, "Purse", new Color(0.45f, 0.28f, 0.14f), new Vector2(330, 60), new Vector2(200, 220), UIKit.Circle);
        totalText = DecoText(area, "", 40, Color.white, new Vector2(330, 60), new Vector2(240, 120));
        DecoText(area, $"Put exactly {Target} gold in the purse", 38, new Color(1f, 0.85f, 0.3f), new Vector2(0, 270), new Vector2(900, 50));
        for (int i = 0; i < Values.Length; i++)
        {
            var c = new Coin { value = Values[i], pos = new Vector2(-380 + (i % 5) * 140, 150 - (i / 5) * 190) };
            float size = 70 + c.value * 4;
            c.img = Deco(area, "Coin", c.value >= 10 ? new Color(1f, 0.82f, 0.25f) : c.value >= 5 ? new Color(0.85f, 0.85f, 0.9f) : new Color(0.8f, 0.5f, 0.25f), c.pos, Vector2.one * size, UIKit.Circle);
            c.label = DecoText(area, c.value.ToString(), 36, new Color(0.25f, 0.15f, 0.05f), c.pos, new Vector2(100, 60));
            coins.Add(c);
        }
        hint.text = "Tap coins to drop them in the purse. Too much and they spill!";
        Refresh();
    }

    void Refresh() => totalText.text = $"{Total}\n/ {Target}";

    protected override void OnDown(Vector2 p)
    {
        foreach (var c in coins)
        {
            if (c.taken || Vector2.Distance(p, c.pos) > 55f) continue;
            Tap(c);
            return;
        }
    }

    public void Tap(Coin c)
    {
        if (Finished || c.taken) return;
        c.taken = true; c.img.enabled = false; c.label.enabled = false;
        Total += c.value;
        if (Total > Target)
        {
            hint.text = $"{Total} is too much! The coins spill out - try again";
            Total = 0;
            foreach (var k in coins) { k.taken = false; k.img.enabled = true; k.label.enabled = true; }
        }
        SetProgress(Total / (float)Target);
        Refresh();
        if (Total == Target) Finish("Exactly right!");
    }
}
