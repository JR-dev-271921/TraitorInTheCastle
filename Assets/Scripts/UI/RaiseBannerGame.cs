using UnityEngine;

/// <summary>Watchtower (VISIBLE): swipe up repeatedly to haul the banner up the pole.</summary>
public class RaiseBannerGame : MiniGame
{
    public const int SwipesNeeded = 6;
    public const float MinSwipe = 120f;
    public int Swipes { get; private set; }
    RectTransform banner;
    Vector2 start;

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Swipe UP to pull the rope!";
        Art(area, "Pole", "pole", new Vector2(150, 40), new Vector2(26, 480));
        Art(area, "Pole Top", "finial", new Vector2(150, 288), new Vector2(42, 42));
        Art(area, "Rope", "rope", new Vector2(-150, 40), new Vector2(18, 480));
        banner = Art(area, "Banner", "banner", new Vector2(225, -150), new Vector2(136, 106)).rectTransform;
        Art(banner, "Crest", "crest", new Vector2(0, 10), new Vector2(48, 48));
        DecoText(area, "^\n^\n^", 46, new Color(1, 1, 1, 0.6f), new Vector2(-150, 40), new Vector2(80, 200));
    }

    protected override void OnDown(Vector2 p) => start = p;

    protected override void OnUp(Vector2 p)
    {
        var d = p - start;
        if (d.y >= MinSwipe && Mathf.Abs(d.x) < d.y) Pull();
        else if (d.y <= -MinSwipe) hint.text = "Other way - swipe UP!";
    }

    public void Pull()
    {
        if (Finished) return;
        Swipes++;
        banner.anchoredPosition = new Vector2(225, -150 + 380f * Swipes / SwipesNeeded);
        SetProgress(Swipes / (float)SwipesNeeded);
        hint.text = $"Heave! {Swipes}/{SwipesNeeded}";
        if (Swipes >= SwipesNeeded) Finish("The banner flies high!");
    }
}
