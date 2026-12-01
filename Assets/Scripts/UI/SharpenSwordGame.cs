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
        var hit = UIKit.CImage(area, "BladeHitArea", new Color(1, 1, 1, 0.001f), new Vector2(40, 50), new Vector2(760, 280));
        hitArea = hit.rectTransform;
        blade = UIKit.CImage(area, "Blade", Dull, new Vector2(90, 50), new Vector2(660, 80), ArtSprite("blade"));
        blade.raycastTarget = false;
        var tip = UIKit.CImage(area, "Tip", Dull, new Vector2(370, 50), new Vector2(60, 60));
        tip.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); tip.raycastTarget = false; tip.enabled = false;   // the blade sprite has its point
        UIKit.CImage(area, "Grip", Color.white, new Vector2(-322, 50), new Vector2(120, 50), ArtSprite("grip")).raycastTarget = false;
        UIKit.CImage(area, "Guard", Color.white, new Vector2(-250, 50), new Vector2(42, 200), ArtSprite("crossguard")).raycastTarget = false;
        UIKit.CImage(area, "Pommel", Color.white, new Vector2(-390, 50), new Vector2(56, 56), ArtSprite("pommel")).raycastTarget = false;
        whetstone = UIKit.CImage(area, "Whetstone", Color.white, new Vector2(60, 50), new Vector2(104, 134), ArtSprite("whetstone")).rectTransform;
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
