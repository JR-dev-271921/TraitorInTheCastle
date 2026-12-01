using UnityEngine;

/// <summary>Fits a RectTransform to Screen.safeArea (notches, rounded corners, gesture bars).</summary>
[RequireComponent(typeof(RectTransform))]
public class SafeArea : MonoBehaviour
{
    public float extraMargin = 0.01f; // fraction of the screen kept free on every side
    Rect last;
    Vector2Int lastScreen;

    void Update()
    {
        var sa = Screen.safeArea;
        if (sa == last && lastScreen.x == Screen.width && lastScreen.y == Screen.height) return;
        last = sa; lastScreen = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0) return;
        var rt = (RectTransform)transform;
        var min = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        var max = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        rt.anchorMin = min + Vector2.one * extraMargin;
        rt.anchorMax = max - Vector2.one * extraMargin;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
