using UnityEngine;
using UnityEngine.UI;

/// <summary>Placeholder chore: tap the big button a few times. Swapped for real mini-games later.</summary>
public class PlaceholderGame : MiniGame
{
    public const int RequiredTaps = 6;
    public string action = "Tap to work";
    int taps;
    RectTransform button;

    protected override void Build()
    {
        hint.text = $"{action} ({RequiredTaps} taps)";
        var b = UIKit.CButton(area, "TAP", 64, new Color(0.55f, 0.4f, 0.2f), new Vector2(0, 50), new Vector2(300, 300), Tap, UIKit.Circle);
        button = (RectTransform)b.transform;
    }

    public void Tap()
    {
        if (Finished) return;
        taps++;
        button.localScale = Vector3.one * (taps % 2 == 0 ? 1f : 0.92f);
        SetProgress(taps / (float)RequiredTaps);
        if (taps >= RequiredTaps) Finish("Done!");
    }
}
