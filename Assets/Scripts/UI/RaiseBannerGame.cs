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
        Deco(area, "Pole", new Color(0.45f, 0.3f, 0.15f), new Vector2(150, 40), new Vector2(18, 480));
        Deco(area, "Pole Top", new Color(0.9f, 0.75f, 0.3f), new Vector2(150, 285), new Vector2(34, 34), UIKit.Circle);
        Deco(area, "Rope", new Color(0.85f, 0.8f, 0.65f), new Vector2(-150, 40), new Vector2(8, 480));
        banner = Deco(area, "Banner", new Color(0.7f, 0.1f, 0.1f), new Vector2(225, -150), new Vector2(130, 100)).rectTransform;
        Deco(banner, "Crest", new Color(0.95f, 0.8f, 0.3f), Vector2.zero, new Vector2(46, 46), UIKit.Circle);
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
