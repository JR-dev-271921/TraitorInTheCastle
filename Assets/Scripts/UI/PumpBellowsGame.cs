using UnityEngine;
using UnityEngine.UI;

/// <summary>Forge: tap in rhythm to keep the fire in the green zone for a few seconds.</summary>
public class PumpBellowsGame : MiniGame
{
    public const float ZoneMin = 0.55f, ZoneMax = 0.8f, Needed = 5f, Decay = 0.2f, PerTap = 0.11f;
    public float Heat { get; private set; } = 0.2f;
    float inZone;
    RectTransform heatFill, bellows;
    Image fire;

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Tap to pump the bellows - keep the fire in the green zone";
        var gauge = Meter(area, "Gauge", new Vector2(330, 60), new Vector2(70, 400));
        Deco(gauge.transform, "Green Zone", new Color(0.25f, 0.7f, 0.25f, 0.85f), new Vector2(0, -200 + 400 * (ZoneMin + ZoneMax) / 2), new Vector2(70, 400 * (ZoneMax - ZoneMin)));
        var f = UIKit.Image(gauge.transform, "Heat", new Color(1f, 0.45f, 0.1f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(-30, 0));
        f.raycastTarget = false; heatFill = f.rectTransform;
        fire = Art(area, "Fire", "flame", new Vector2(-60, 40), new Vector2(200, 200));
        fire.rectTransform.pivot = new Vector2(0.5f, 0.05f);
        fire.rectTransform.anchoredPosition = new Vector2(-60, -55);
        Art(area, "Coals", "coals", new Vector2(-60, -60), new Vector2(320, 64));
        bellows = Art(area, "Bellows", "bellows", new Vector2(-330, 0), new Vector2(200, 140)).rectTransform;
        DecoText(area, "TAP!", 40, Color.white, new Vector2(-330, -110), new Vector2(200, 50));
    }

    protected override void OnDown(Vector2 p) => Pump();

    public void Pump()
    {
        if (Finished) return;
        Heat = Mathf.Min(1f, Heat + PerTap);
        bellows.localScale = new Vector3(1f, 0.7f, 1f);
    }

    void Update()
    {
        if (Finished || area == null) return;
        Heat = Mathf.Max(0f, Heat - Decay * Time.deltaTime);
        bellows.localScale = Vector3.MoveTowards(bellows.localScale, Vector3.one, Time.deltaTime * 2f);
        bool good = Heat >= ZoneMin && Heat <= ZoneMax;
        if (good) inZone += Time.deltaTime;
        hint.text = Heat > ZoneMax ? "Too hot! Ease off" : good ? "Perfect - keep it there!" : "Pump harder!";
        heatFill.sizeDelta = new Vector2(-30, 400 * Heat);
        fire.rectTransform.sizeDelta = Vector2.one * (120 + 200 * Heat);
        fire.color = Color.Lerp(new Color(0.55f, 0.35f, 0.35f), Color.white, Heat);   // dull embers -> roaring
        SetProgress(inZone / Needed);
        if (inZone >= Needed) Finish("The forge roars!");
    }
}
