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
        var frame = Deco(area, "Gate Frame", new Color(0.25f, 0.22f, 0.2f), new Vector2(230, 40), new Vector2(380, 420));
        Deco(frame.transform, "Opening", new Color(0.05f, 0.05f, 0.08f), Vector2.zero, new Vector2(320, 380));
        gate = Deco(frame.transform, "Portcullis", new Color(0.3f, 0.3f, 0.34f), Vector2.zero, new Vector2(320, 380)).rectTransform;
        for (int i = 0; i < 7; i++) Deco(gate, "Bar", new Color(0.55f, 0.55f, 0.6f), new Vector2(-150 + i * 50, 0), new Vector2(14, 380));
        for (int i = 0; i < 4; i++) Deco(gate, "Rail", new Color(0.55f, 0.55f, 0.6f), new Vector2(0, -150 + i * 100), new Vector2(320, 12));
        wheel = Deco(area, "Crank Wheel", new Color(0.45f, 0.3f, 0.15f), Crank, new Vector2(260, 260), UIKit.Circle).rectTransform;
        Deco(wheel, "Hub", new Color(0.25f, 0.15f, 0.08f), Vector2.zero, new Vector2(60, 60), UIKit.Circle);
        Deco(wheel, "Spoke", new Color(0.25f, 0.15f, 0.08f), Vector2.zero, new Vector2(240, 18));
        Deco(wheel, "Handle", new Color(0.85f, 0.75f, 0.5f), new Vector2(105, 0), new Vector2(50, 50), UIKit.Circle);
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
