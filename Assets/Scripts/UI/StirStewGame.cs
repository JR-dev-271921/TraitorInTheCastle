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
        var potImg = UIKit.CImage(area, "Pot", new Color(0.16f, 0.16f, 0.18f), new Vector2(0, 40), new Vector2(430, 430), UIKit.Circle);
        pot = potImg.rectTransform;
        var stew = UIKit.CImage(pot, "Stew", new Color(0.55f, 0.32f, 0.14f), Vector2.zero, new Vector2(370, 370), UIKit.Circle);
        stew.raycastTarget = false;
        swirl = UIKit.CImage(stew.transform, "Swirl", new Color(0.72f, 0.48f, 0.22f), new Vector2(0, 90), new Vector2(110, 110), UIKit.Circle).rectTransform;
        swirl.GetComponent<Image>().raycastTarget = false;
        swirl.pivot = UIKit.C;
        var carrot = UIKit.CImage(stew.transform, "Carrot", new Color(0.95f, 0.5f, 0.1f), new Vector2(-80, -70), new Vector2(50, 50), UIKit.Circle);
        carrot.raycastTarget = false;
        spoon = UIKit.CImage(pot, "Spoon", new Color(0.88f, 0.74f, 0.48f), new Vector2(0, 130), new Vector2(80, 80), UIKit.Circle).rectTransform;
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
