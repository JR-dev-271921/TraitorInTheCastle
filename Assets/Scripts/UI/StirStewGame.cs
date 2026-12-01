using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Circle-swipe around the pot three times.</summary>
public class StirStewGame : MiniGame
{
    public const float RequiredDegrees = 1080f;
    RectTransform pot, spoon, swirl;
    float total, lastAngle;
    bool hasLast;

    protected override void Build()
    {
        hint.text = "Swirl your finger around the pot 3 times";
        var potImg = UIKit.CImage(area, "Pot", Color.white, new Vector2(0, 40), new Vector2(460, 430), ArtSprite("cauldron"));
        pot = potImg.rectTransform;
        var stew = UIKit.CImage(pot, "Stew", Color.white, Vector2.zero, new Vector2(350, 350), ArtSprite("stew"));
        stew.raycastTarget = false;
        swirl = UIKit.CImage(stew.transform, "Swirl", Color.white, new Vector2(0, 0), new Vector2(260, 260), ArtSprite("swirl")).rectTransform;
        swirl.GetComponent<Image>().raycastTarget = false;
        swirl.pivot = UIKit.C;
        var carrot = UIKit.CImage(swirl, "Carrot", Color.white, new Vector2(-80, -70), new Vector2(54, 54), ArtSprite("carrot"));
        UIKit.CImage(swirl, "Carrot", Color.white, new Vector2(90, 40), new Vector2(46, 46), ArtSprite("carrot")).raycastTarget = false;
        carrot.raycastTarget = false;
        spoon = UIKit.CImage(pot, "Spoon", Color.white, new Vector2(0, 130), new Vector2(110, 110), ArtSprite("ladle")).rectTransform;
        spoon.GetComponent<Image>().raycastTarget = false;
        UIKit.Relay(potImg.gameObject, e => { hasLast = false; StirAt(Local(pot, e)); }, e => StirAt(Local(pot, e)));
    }

    /// <summary>Feed a pointer position local to the pot's centre.</summary>
    public void StirAt(Vector2 local)
    {
        if (Finished) return;
        if (local.magnitude < 45f) { hasLast = false; return; }
        float a = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        if (hasLast) total += Mathf.DeltaAngle(lastAngle, a);
        lastAngle = a; hasLast = true;
        spoon.anchoredPosition = local.normalized * Mathf.Min(local.magnitude, 175f);
        swirl.parent.localRotation = Quaternion.Euler(0, 0, total);
        SetProgress(Mathf.Abs(total) / RequiredDegrees);
        if (Mathf.Abs(total) >= RequiredDegrees) Finish("Smells delicious!");
    }
}
