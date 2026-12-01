using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Swipe back and forth along the blade.</summary>
public class SharpenSwordGame : MiniGame
{
    public const float RequiredDistance = 3600f;
    RectTransform hitArea, whetstone;
    Image blade;
    float total, lastX;
    bool hasLast;
    static readonly Color Dull = new Color(0.42f, 0.42f, 0.45f), Shiny = new Color(0.85f, 0.95f, 1f);

    protected override void Build()
    {
        hint.text = "Swipe back and forth along the blade";
        var hit = UIKit.CImage(area, "BladeHitArea", new Color(1, 1, 1, 0.04f), new Vector2(40, 50), new Vector2(760, 280));
        hitArea = hit.rectTransform;
        blade = UIKit.CImage(area, "Blade", Dull, new Vector2(60, 50), new Vector2(600, 80));
        blade.raycastTarget = false;
        var tip = UIKit.CImage(area, "Tip", Dull, new Vector2(370, 50), new Vector2(60, 60));
        tip.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); tip.raycastTarget = false;
        UIKit.CImage(area, "Guard", new Color(0.7f, 0.55f, 0.2f), new Vector2(-250, 50), new Vector2(36, 200)).raycastTarget = false;
        UIKit.CImage(area, "Grip", new Color(0.35f, 0.2f, 0.1f), new Vector2(-320, 50), new Vector2(110, 46)).raycastTarget = false;
        UIKit.CImage(area, "Pommel", new Color(0.7f, 0.55f, 0.2f), new Vector2(-385, 50), new Vector2(50, 50), UIKit.Circle).raycastTarget = false;
        whetstone = UIKit.CImage(area, "Whetstone", new Color(0.5f, 0.45f, 0.38f), new Vector2(60, 50), new Vector2(100, 130)).rectTransform;
        whetstone.GetComponent<Image>().raycastTarget = false;
        UIKit.Relay(hit.gameObject, e => { hasLast = false; SwipeAt(Local(hitArea, e)); }, e => SwipeAt(Local(hitArea, e)));
    }

    /// <summary>Feed a pointer position local to the blade hit area.</summary>
    public void SwipeAt(Vector2 local)
    {
        if (Finished) return;
        if (hasLast) total += Mathf.Min(Mathf.Abs(local.x - lastX), 150f);
        lastX = local.x; hasLast = true;
        whetstone.anchoredPosition = new Vector2(Mathf.Clamp(local.x + 20f, -200f, 330f), 50);
        float p = total / RequiredDistance;
        blade.color = Color.Lerp(Dull, Shiny, p);
        SetProgress(p);
        if (total >= RequiredDistance) Finish("Razor sharp!");
    }
}
