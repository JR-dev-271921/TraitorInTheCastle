using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Watch the bells, then ring them back in order.</summary>
public class RingBellsGame : MiniGame
{
    static readonly int[] RoundLengths = { 3, 4 };
    static readonly Color[] BellColors =
    {
        new Color(0.80f, 0.25f, 0.20f), new Color(0.25f, 0.45f, 0.85f),
        new Color(0.30f, 0.65f, 0.30f), new Color(0.90f, 0.75f, 0.20f)
    };

    readonly Image[] bells = new Image[4];
    readonly System.Collections.Generic.List<int> seq = new System.Collections.Generic.List<int>();
    int round, idx;
    public bool Accepting { get; private set; }
    public int[] CurrentSequence => seq.ToArray();

    protected override void Build()
    {
        for (int i = 0; i < 4; i++)
        {
            int n = i;
            var b = UIKit.CButton(area, new[] { "I", "II", "III", "IV" }[i], 48, BellColors[i],
                new Vector2(-330 + i * 220, 60), new Vector2(190, 190), () => Press(n), ArtSprite("bell"));
            bells[i] = b.GetComponent<Image>();
            bells[i].preserveAspect = true;
            var label = b.GetComponentInChildren<TMPro.TMP_Text>();
            label.rectTransform.anchoredPosition = new Vector2(0, -6);
        }
        StartCoroutine(StartRound());
    }

    IEnumerator StartRound()
    {
        seq.Clear();
        for (int i = 0; i < RoundLengths[round]; i++) seq.Add(UnityEngine.Random.Range(0, 4));
        yield return ShowSequence();
    }

    IEnumerator ShowSequence()
    {
        Accepting = false;
        hint.text = $"Round {round + 1}/{RoundLengths.Length}: watch the bells...";
        yield return new WaitForSeconds(0.7f);
        foreach (var i in seq)
        {
            StartCoroutine(Flash(i));
            yield return new WaitForSeconds(0.7f);
        }
        idx = 0;
        Accepting = true;
        hint.text = "Your turn! Ring them in the same order";
    }

    IEnumerator Flash(int i)
    {
        var img = bells[i];
        img.color = Color.Lerp(BellColors[i], Color.white, 0.7f);
        img.rectTransform.localScale = Vector3.one * 1.15f;
        yield return new WaitForSeconds(0.4f);
        img.color = BellColors[i];
        img.rectTransform.localScale = Vector3.one;
    }

    public void Press(int i)
    {
        if (!Accepting || Finished) return;
        StartCoroutine(Flash(i));
        if (seq[idx] != i)
        {
            Accepting = false;
            hint.text = "Wrong bell! Watch again...";
            StartCoroutine(ReplayAfter(1f));
            return;
        }
        idx++;
        int before = 0; for (int r = 0; r < round; r++) before += RoundLengths[r];
        int all = 0; foreach (var l in RoundLengths) all += l;
        SetProgress((before + idx) / (float)all);
        if (idx < seq.Count) return;
        Accepting = false;
        round++;
        if (round >= RoundLengths.Length) Finish("The bells ring out true!");
        else StartCoroutine(NextRoundAfter(0.8f));
    }

    IEnumerator ReplayAfter(float t) { yield return new WaitForSeconds(t); yield return ShowSequence(); }
    IEnumerator NextRoundAfter(float t) { yield return new WaitForSeconds(t); yield return StartRound(); }
}
