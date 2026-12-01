using UnityEngine;
using UnityEngine.UI;

/// <summary>Herb Garden: hold on each plant until its water gauge reaches the green band - don't overflow.</summary>
public class WaterHerbsGame : MiniGame
{
    public const float BandMin = 0.75f, BandMax = 0.95f, FillRate = 0.5f;
    public static readonly float[] PlantX = { -300f, 0f, 300f };
    public readonly float[] water = new float[3];
    public readonly bool[] done = new bool[3];
    readonly RectTransform[] fills = new RectTransform[3];
    readonly Image[] leaves = new Image[3];
    int holding = -1;
    Image stream;

    static readonly Color Wilted = new Color(0.72f, 0.7f, 0.5f);
    Image can;

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Hold on a plant to water it. Let go in the green band!";
        for (int i = 0; i < 3; i++)
        {
            var x = PlantX[i];
            leaves[i] = Art(area, "Herb", "herb", new Vector2(x, 45), new Vector2(150, 150), Wilted);
            Art(area, "Pot", "pot", new Vector2(x, -55), new Vector2(160, 128));
            var gauge = Meter(area, "Gauge", new Vector2(x + 105, 30), new Vector2(30, 220));
            Deco(gauge.transform, "Band", new Color(0.25f, 0.75f, 0.3f, 0.9f), new Vector2(0, -110 + 220 * (BandMin + BandMax) / 2), new Vector2(30, 220 * (BandMax - BandMin)));
            Deco(gauge.transform, "Overflow Line", new Color(0.9f, 0.2f, 0.15f), new Vector2(0, 110), new Vector2(36, 4));
            var f = UIKit.Image(gauge.transform, "Water", new Color(0.3f, 0.55f, 1f, 0.9f), Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(-12, 0));
            f.raycastTarget = false; fills[i] = f.rectTransform;
        }
        stream = Art(area, "Watering Stream", "stream", Vector2.zero, new Vector2(18, 140));
        stream.enabled = false;
        can = Art(stream.transform, "Watering Can", "can", new Vector2(-60, 95), new Vector2(150, 110));
        can.rectTransform.localRotation = Quaternion.Euler(0, 0, -28);
    }

    protected override void OnDown(Vector2 p)
    {
        holding = -1;
        for (int i = 0; i < 3; i++)
            if (!done[i] && Mathf.Abs(p.x - PlantX[i]) < 130f && p.y > -150 && p.y < 200) holding = i;
        stream.enabled = holding >= 0;
        if (holding >= 0) stream.rectTransform.anchoredPosition = new Vector2(PlantX[holding], 150);
    }

    protected override void OnUp(Vector2 p)
    {
        stream.enabled = false;
        if (holding < 0) return;
        int i = holding; holding = -1;
        if (water[i] >= BandMin && water[i] <= BandMax)
        {
            done[i] = true;
            leaves[i].color = Color.white;                 // perks up
            leaves[i].rectTransform.sizeDelta = Vector2.one * 160;
            int n = 0; foreach (var d in done) if (d) n++;
            SetProgress(n / 3f);
            if (n == 3) Finish("The herbs are flourishing!");
            else hint.text = "Lovely! Now the next plant";
        }
        else hint.text = "Not enough water - hold a little longer";
    }

    void Update()
    {
        if (can && can.enabled != stream.enabled) can.enabled = stream.enabled;   // the can only shows while pouring
        if (Finished || holding < 0 || !pointerHeld) return;
        water[holding] += FillRate * Time.deltaTime;
        if (water[holding] > 1f)
        {
            water[holding] = 0f;
            hint.text = "Overflow! The soil washed out - start again";
            holding = -1; stream.enabled = false;
        }
        for (int i = 0; i < 3; i++) fills[i].sizeDelta = new Vector2(-12, 220 * water[i]);
    }
}
