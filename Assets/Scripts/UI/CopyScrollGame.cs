using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Library: trace 3 letters with your finger, dot by dot.</summary>
public class CopyScrollGame : MiniGame
{
    static readonly Dictionary<char, Vector2[]> Glyphs = new Dictionary<char, Vector2[]>
    {
        { 'L', new[] { new Vector2(0, 1), new Vector2(0, 0), new Vector2(0.75f, 0) } },
        { 'V', new[] { new Vector2(0, 1), new Vector2(0.5f, 0), new Vector2(1, 1) } },
        { 'Z', new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) } },
        { 'N', new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 0), new Vector2(1, 1) } },
        { 'M', new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.45f), new Vector2(1, 1), new Vector2(1, 0) } },
        { 'W', new[] { new Vector2(0, 1), new Vector2(0.25f, 0), new Vector2(0.5f, 0.6f), new Vector2(0.75f, 0), new Vector2(1, 1) } },
        { 'U', new[] { new Vector2(0, 1), new Vector2(0, 0.15f), new Vector2(0.2f, 0), new Vector2(0.8f, 0), new Vector2(1, 0.15f), new Vector2(1, 1) } },
    };
    const float BoxSize = 300f, Spacing = 38f, HitRadius = 42f;
    static readonly Vector2 BoxCenter = new Vector2(0, 70);

    readonly List<char> letters = new List<char>();
    readonly List<Image> dots = new List<Image>();
    public List<Vector2> Checkpoints { get; } = new List<Vector2>();
    int letterIndex, next;
    TMP_Text title;
    RectTransform quill;

    protected override void Build()
    {
        EnablePointer();
        Art(area, "Parchment", "parchment", BoxCenter, new Vector2(500, 456));
        title = DecoText(area, "", 34, new Color(1f, 0.9f, 0.7f), new Vector2(0, 300), new Vector2(600, 50));
        quill = Art(area, "Quill", "quill", new Vector2(-600, 0), new Vector2(70, 105)).rectTransform;
        quill.pivot = new Vector2(0.06f, 0.02f);          // the nib sits on the pointer
        var pool = new List<char>(Glyphs.Keys);
        for (int i = 0; i < 3; i++) { int k = Random.Range(0, pool.Count); letters.Add(pool[k]); pool.RemoveAt(k); }
        ShowLetter();
    }

    void ShowLetter()
    {
        foreach (var d in dots) if (d) Destroy(d.gameObject);
        dots.Clear(); Checkpoints.Clear(); next = 0;
        var g = Glyphs[letters[letterIndex]];
        Vector2 ToLocal(Vector2 u) => BoxCenter + (u - new Vector2(0.5f, 0.5f)) * BoxSize;
        Checkpoints.Add(ToLocal(g[0]));
        for (int s = 1; s < g.Length; s++)
        {
            Vector2 a = ToLocal(g[s - 1]), b = ToLocal(g[s]);
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / Spacing));
            for (int k = 1; k <= n; k++) Checkpoints.Add(Vector2.Lerp(a, b, k / (float)n));
        }
        for (int i = 0; i < Checkpoints.Count; i++)
            dots.Add(Deco(area, "Dot", i == 0 ? new Color(0.8f, 0.2f, 0.1f) : new Color(0.55f, 0.48f, 0.38f), Checkpoints[i], Vector2.one * (i == 0 ? 30 : 18), UIKit.Circle));
        title.text = $"Letter {letterIndex + 1}/3:  \"{letters[letterIndex]}\"";
        hint.text = "Trace the letter: start at the red dot";
    }

    protected override void OnDown(Vector2 p) => Trace(p);
    protected override void OnMove(Vector2 p) => Trace(p);

    void Trace(Vector2 p)
    {
        quill.anchoredPosition = p;
        if (next >= Checkpoints.Count || Vector2.Distance(p, Checkpoints[next]) > HitRadius) return;
        quill.SetAsLastSibling();
        dots[next].color = new Color(0.12f, 0.08f, 0.25f);
        dots[next].rectTransform.sizeDelta = Vector2.one * 24;
        next++;
        SetProgress((letterIndex + next / (float)Checkpoints.Count) / 3f);
        if (next < Checkpoints.Count) return;
        letterIndex++;
        if (letterIndex >= 3) Finish("A perfect copy!");
        else ShowLetter();
    }

    public int LetterIndex => letterIndex;
}
