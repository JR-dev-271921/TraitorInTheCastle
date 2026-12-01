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
        Art(area, "Hoof", "hoof", new Vector2(0, -20), new Vector2(390, 205));
        Art(area, "Horseshoe", "horseshoe", new Vector2(0, -20), new Vector2(310, 166));
        nailHead = Art(area, "Nail", "nail", new Vector2(0, 80), new Vector2(30, 70)).rectTransform;
        Meter(area, "Track", new Vector2(0, 210), new Vector2(TrackHalf * 2 + 40, 34));
        Deco(area, "Hit Zone", new Color(0.3f, 0.8f, 0.3f, 0.9f), new Vector2(0, 210), new Vector2(ZoneHalf * 2, 24), Candy.S("RR16")).type = Image.Type.Sliced;
        marker = Art(area, "Hammer", "hammer", new Vector2(0, 245), new Vector2(56, 112)).rectTransform;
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
