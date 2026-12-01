using UnityEngine;
using UnityEngine.UI;

/// <summary>Stables: tap when the swinging hammer marker is over the nail. Four good hits.</summary>
public class NailHorseshoeGame : MiniGame
{
    public const int HitsNeeded = 4;
    public const float TrackHalf = 320f, ZoneHalf = 42f, Period = 1.4f;
    public float MarkerX { get; private set; }
    public int Hits { get; private set; }
    RectTransform marker, nailHead;
    float t, cooldown;

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Tap when the hammer is over the nail!";
        Deco(area, "Hoof", new Color(0.3f, 0.2f, 0.12f), new Vector2(0, -20), new Vector2(380, 200), UIKit.Circle);
        Deco(area, "Horseshoe", new Color(0.55f, 0.55f, 0.6f), new Vector2(0, -20), new Vector2(300, 160), UIKit.Circle);
        Deco(area, "Horseshoe Gap", new Color(0.3f, 0.2f, 0.12f), new Vector2(0, -40), new Vector2(200, 120), UIKit.Circle);
        nailHead = Deco(area, "Nail", new Color(0.8f, 0.8f, 0.85f), new Vector2(0, 80), new Vector2(26, 60)).rectTransform;
        Deco(area, "Track", new Color(0, 0, 0, 0.5f), new Vector2(0, 210), new Vector2(TrackHalf * 2 + 40, 34));
        Deco(area, "Hit Zone", new Color(0.3f, 0.8f, 0.3f, 0.85f), new Vector2(0, 210), new Vector2(ZoneHalf * 2, 34));
        marker = Deco(area, "Hammer", new Color(0.85f, 0.85f, 0.9f), new Vector2(0, 245), new Vector2(40, 90)).rectTransform;
    }

    void Update()
    {
        if (Finished || area == null) return;
        cooldown -= Time.deltaTime;
        t += Time.deltaTime;
        MarkerX = Mathf.PingPong(t * (TrackHalf * 4 / Period), TrackHalf * 2) - TrackHalf;
        marker.anchoredPosition = new Vector2(MarkerX, 245);
    }

    protected override void OnDown(Vector2 p) => Strike();

    public void Strike()
    {
        if (Finished || cooldown > 0f) return;
        cooldown = 0.25f;
        if (Mathf.Abs(MarkerX) <= ZoneHalf)
        {
            Hits++;
            nailHead.anchoredPosition = new Vector2(0, 80 - Hits * 12);
            SetProgress(Hits / (float)HitsNeeded);
            hint.text = $"Clang! {Hits}/{HitsNeeded}";
            if (Hits >= HitsNeeded) Finish("The shoe is on tight!");
        }
        else hint.text = "Missed! Wait for the hammer to reach the nail";
    }
}
