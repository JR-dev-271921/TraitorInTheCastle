using UnityEngine;

/// <summary>Gatehouse: hold and spin the crank wheel to winch the portcullis up. Let go and it slips.</summary>
public class RaisePortcullisGame : MiniGame
{
    public static readonly Vector2 Crank = new Vector2(-260, 30);
    public const float TurnsNeeded = 2.5f, SlipRate = 0.12f;
    public float Height { get; private set; }
    RectTransform wheel, gate;
    Vector2 last; bool cranking; float idle;

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Hold the crank handle and spin it round";
        var frame = Deco(area, "Gate Frame", new Color(0, 0, 0, 0), new Vector2(230, 40), new Vector2(380, 420));
        Deco(frame.transform, "Opening", new Color(0.09f, 0.07f, 0.16f), new Vector2(0, -10), new Vector2(320, 380));
        var mask = Deco(frame.transform, "Gate Mask", Color.white, new Vector2(0, -10), new Vector2(320, 380));
        mask.gameObject.AddComponent<UnityEngine.UI.RectMask2D>(); mask.color = new Color(0, 0, 0, 0);
        gate = Art(mask.transform, "Portcullis", "portcullis", Vector2.zero, new Vector2(320, 400)).rectTransform;
        Art(frame.transform, "Stone Arch", "stonearch", Vector2.zero, new Vector2(380, 420));
        wheel = Art(area, "Crank Wheel", "wheel", Crank, new Vector2(260, 260)).rectTransform;
        Art(wheel, "Handle", "knob", new Vector2(105, 0), new Vector2(54, 54));
    }

    protected override void OnDown(Vector2 p)
    {
        cranking = Vector2.Distance(p, Crank) < 170f;
        last = p;
    }

    protected override void OnMove(Vector2 p)
    {
        if (!cranking) return;
        if (Vector2.Distance(p, Crank) < 30f) { last = p; return; }
        float d = AngleDelta(Crank, last, p);
        last = p;
        Height = Mathf.Clamp01(Height + Mathf.Abs(d) / (360f * TurnsNeeded));
        wheel.localRotation *= Quaternion.Euler(0, 0, d);
        idle = 0f;
        UpdateVisual();
        if (Height >= 1f) Finish("The portcullis is up!");
    }

    protected override void OnUp(Vector2 p) => cranking = false;

    void Update()
    {
        if (Finished || area == null) return;
        idle += Time.deltaTime;
        if ((!cranking || idle > 0.4f) && Height > 0f)
        {
            Height = Mathf.Max(0f, Height - SlipRate * Time.deltaTime);
            if (!cranking) hint.text = "It's slipping! Keep cranking";
            UpdateVisual();
        }
    }

    void UpdateVisual()
    {
        gate.anchoredPosition = new Vector2(0, Height * 330f);
        SetProgress(Height);
    }
}
