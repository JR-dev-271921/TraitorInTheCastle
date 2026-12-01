using UnityEngine;

/// <summary>Courtyard: circle-crank the bucket up the well, then drag it to the trough.</summary>
public class DrawWaterGame : MiniGame
{
    public static readonly Vector2 Crank = new Vector2(-330, 60);
    public static readonly Vector2 Trough = new Vector2(310, -130);
    public const float TurnsNeeded = 2f;
    public float Raised { get; private set; }
    public bool BucketUp => Raised >= 1f;
    public Vector2 BucketPos => bucket.anchoredPosition;
    RectTransform wheel, bucket, rope;
    Vector2 last; bool cranking, carrying;

    protected override void Build()
    {
        EnablePointer();
        hint.text = "Spin the crank to wind the bucket up";
        Art(area, "Well Shaft", "wellshaft", new Vector2(-40, -120), new Vector2(230, 170));
        Art(area, "Well Wall", "wellwall", new Vector2(-40, -210), new Vector2(310, 44));
        Art(area, "Beam", "beam", new Vector2(-40, 200), new Vector2(310, 26));
        rope = Art(area, "Rope", "rope", new Vector2(-40, 60), new Vector2(10, 280)).rectTransform;
        bucket = Art(area, "Bucket", "bucket", new Vector2(-40, -130), new Vector2(100, 90)).rectTransform;
        Art(bucket, "Water", "water", new Vector2(0, 24), new Vector2(70, 16));
        wheel = Art(area, "Crank", "wheel", Crank, new Vector2(180, 180)).rectTransform;
        Art(wheel, "Crank Handle", "knob", new Vector2(70, 0), new Vector2(42, 42));
        Art(area, "Trough", "trough", Trough, new Vector2(230, 84));
        DecoText(area, "Trough", 28, Color.white, Trough + new Vector2(0, -70), new Vector2(200, 40));
    }

    protected override void OnDown(Vector2 p)
    {
        last = p;
        cranking = !BucketUp && Vector2.Distance(p, Crank) < 150f;
        carrying = BucketUp && Vector2.Distance(p, bucket.anchoredPosition) < 90f;
    }

    protected override void OnMove(Vector2 p)
    {
        if (cranking)
        {
            if (Vector2.Distance(p, Crank) < 25f) { last = p; return; }
            float d = AngleDelta(Crank, last, p); last = p;
            Raised = Mathf.Clamp01(Raised + Mathf.Abs(d) / (360f * TurnsNeeded));
            wheel.localRotation *= Quaternion.Euler(0, 0, d);
            bucket.anchoredPosition = new Vector2(-40, Mathf.Lerp(-130, 120, Raised));
            rope.sizeDelta = new Vector2(10, Mathf.Lerp(280, 60, Raised));
            rope.anchoredPosition = new Vector2(-40, Mathf.Lerp(60, 170, Raised));
            SetProgress(Raised * 0.6f);
            if (BucketUp) { cranking = false; hint.text = "Now drag the bucket to the trough"; }
        }
        else if (carrying)
        {
            bucket.anchoredPosition = p;
            float k = 1f - Mathf.Clamp01(Vector2.Distance(p, Trough) / 450f);
            SetProgress(0.6f + 0.35f * k);
        }
    }

    protected override void OnUp(Vector2 p)
    {
        if (carrying && Vector2.Distance(bucket.anchoredPosition, Trough) < 100f) Finish("Fresh water for the castle!");
        else if (carrying) hint.text = "Bring it all the way to the trough";
        cranking = carrying = false;
    }
}
