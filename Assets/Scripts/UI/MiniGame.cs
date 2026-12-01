using TMPro;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Base for chore mini-games, built into a content rect of the chore window. Games that use
/// free-form gestures call EnablePointer() and override OnDown/OnMove/OnUp, which receive positions
/// local to the content centre. SimDown/SimMove/SimUp drive the same code from tests.
/// </summary>
public abstract class MiniGame : MonoBehaviour
{
    protected RectTransform area;
    protected TMP_Text hint;
    RectTransform progressFill;
    Action onDone;
    public Action<float> onProgress;
    public bool Finished { get; private set; }
    public float Progress { get; private set; }
    protected bool pointerHeld;

    public void Setup(RectTransform contentArea, Action done)
    {
        area = contentArea;
        onDone = done;
        hint = UIKit.Label(area, "", 36, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.8f),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(-40, 60), true);
        var bar = UIKit.Image(area, "ProgressBg", new Color(0, 0, 0, 0.5f), new Vector2(0.1f, 0), new Vector2(0.9f, 0),
            new Vector2(0.5f, 0), new Vector2(0, 15), new Vector2(0, 22));
        bar.raycastTarget = false;
        var fill = UIKit.Image(bar.transform, "Fill", new Color(0.95f, 0.75f, 0.25f), Vector2.zero, new Vector2(0, 1),
            new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
        fill.raycastTarget = false;
        progressFill = fill.rectTransform;
        Build();
    }

    protected abstract void Build();

    protected void SetProgress(float p)
    {
        Progress = Mathf.Clamp01(p);
        progressFill.anchorMax = new Vector2(Progress, 1);
        onProgress?.Invoke(Progress);
    }

    protected void Finish(string msg)
    {
        if (Finished) return;
        Finished = true;
        SetProgress(1);
        hint.text = msg;
        StartCoroutine(DoneAfterDelay());
    }

    IEnumerator DoneAfterDelay()
    {
        yield return new WaitForSeconds(0.8f);
        onDone?.Invoke();
    }

    protected Vector2 Local(RectTransform rt, UnityEngine.EventSystems.PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local);
        return local;
    }

    // ---------- Free-form pointer surface ----------

    protected void EnablePointer()
    {
        var hit = UIKit.Stretch(area, "PointerSurface", new Color(1, 1, 1, 0.001f));
        hit.transform.SetAsFirstSibling();
        UIKit.Relay(hit.gameObject,
            e => SimDown(Local(area, e)),
            e => SimMove(Local(area, e)),
            e => SimUp(Local(area, e)));
    }

    public void SimDown(Vector2 p) { if (Finished) return; pointerHeld = true; OnDown(p); }
    public void SimMove(Vector2 p) { if (Finished) return; OnMove(p); }
    public void SimUp(Vector2 p) { pointerHeld = false; if (!Finished) OnUp(p); }

    protected virtual void OnDown(Vector2 p) { }
    protected virtual void OnMove(Vector2 p) { }
    protected virtual void OnUp(Vector2 p) { }

    // ---------- Decoration helpers (never block the pointer surface) ----------

    protected Image Deco(Transform parent, string name, Color c, Vector2 pos, Vector2 size, Sprite sprite = null)
    {
        var img = UIKit.CImage(parent, name, c, pos, size, sprite);
        img.raycastTarget = false;
        return img;
    }

    static System.Collections.Generic.Dictionary<string, Sprite> art;

    /// <summary>Illustrated chore sprite from Resources/UI/ChoreArt (built by AgentScripts/BuildChoreArt.cs).</summary>
    public static Sprite ArtSprite(string name)
    {
        if (art == null)
        {
            art = new System.Collections.Generic.Dictionary<string, Sprite>();
            foreach (var s in Resources.LoadAll<Sprite>("UI/ChoreArt")) art[s.name] = s;
        }
        return art.TryGetValue(name, out var sp) ? sp : null;
    }

    /// <summary>Decoration drawn with chore art (tint multiplies the sprite; white = as drawn).</summary>
    protected Image Art(Transform parent, string name, string sprite, Vector2 pos, Vector2 size, Color? tint = null)
    {
        var img = Deco(parent, name, tint ?? Color.white, pos, size, ArtSprite(sprite));
        return img;
    }

    /// <summary>Rounded navy meter frame (gauges).</summary>
    protected Image Meter(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var img = Deco(parent, name, Candy.Navy, pos, size, Candy.S("RR16"));
        img.type = Image.Type.Sliced;
        return img;
    }

    protected TMP_Text DecoText(Transform parent, string text, int size, Color c, Vector2 pos, Vector2 sizeDelta)
    {
        return UIKit.CLabel(parent, text, size, c, pos, sizeDelta, true);
    }

    /// <summary>Signed angle change (degrees) of a point orbiting <paramref name="center"/>.</summary>
    protected static float AngleDelta(Vector2 center, Vector2 from, Vector2 to)
    {
        float a0 = Mathf.Atan2(from.y - center.y, from.x - center.x) * Mathf.Rad2Deg;
        float a1 = Mathf.Atan2(to.y - center.y, to.x - center.x) * Mathf.Rad2Deg;
        return Mathf.DeltaAngle(a0, a1);
    }
}
