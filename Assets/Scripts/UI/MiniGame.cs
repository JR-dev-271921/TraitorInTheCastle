using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Base for chore mini-games, built into a content rect of the chore window.</summary>
public abstract class MiniGame : MonoBehaviour
{
    protected RectTransform area;
    protected Text hint;
    RectTransform progressFill;
    Action onDone;
    public bool Finished { get; private set; }
    public float Progress { get; private set; }

    public void Setup(RectTransform contentArea, Action done)
    {
        area = contentArea;
        onDone = done;
        hint = UIKit.Label(area, "", 34, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.8f),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(-40, 60), true);
        var bar = UIKit.Image(area, "ProgressBg", new Color(0, 0, 0, 0.5f), new Vector2(0.1f, 0), new Vector2(0.9f, 0),
            new Vector2(0.5f, 0), new Vector2(0, 15), new Vector2(0, 22));
        progressFill = UIKit.Image(bar.transform, "Fill", new Color(0.95f, 0.75f, 0.25f), Vector2.zero, new Vector2(0, 1),
            new Vector2(0, 0.5f), Vector2.zero, Vector2.zero).rectTransform;
        Build();
    }

    protected abstract void Build();

    protected void SetProgress(float p)
    {
        Progress = Mathf.Clamp01(p);
        progressFill.anchorMax = new Vector2(Progress, 1);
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
}
