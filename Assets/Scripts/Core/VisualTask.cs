using UnityEngine;

/// <summary>
/// A chore other players can watch: the banner rises up the Watchtower pole, the chapel bells swing
/// and ring. Only loyal knights make it move, so seeing it proves innocence.
/// </summary>
public class VisualTask : MonoBehaviour
{
    public enum Kind { Banner, Bells }
    public Kind kind;
    [Tooltip("Banner cloth (moves up the pole) or the bells (swing).")]
    public Transform[] parts;
    public float bannerBottom = 1.2f, bannerTop = 5.8f;
    public AudioSource audioSource;

    float progress, shown, holdTimer, lastRingProgress = -1f;
    Vector3[] baseLocal;
    float[] swing;
    static AudioClip bellClip;

    void Awake()
    {
        baseLocal = new Vector3[parts.Length];
        swing = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++) baseLocal[i] = parts[i].localPosition;
        if (kind == Kind.Bells && audioSource && !audioSource.clip) audioSource.clip = BellClip();
    }

    /// <summary>Report how far a loyal knight has got with the chore (0..1).</summary>
    public void SetProgress(float p)
    {
        if (kind == Kind.Bells && p > lastRingProgress + 0.01f) Ring(Random.Range(0, parts.Length));
        lastRingProgress = p;
        progress = Mathf.Max(progress, Mathf.Clamp01(p));
        holdTimer = 15f;
    }

    public void ResetProgress() { progress = 0f; lastRingProgress = -1f; }

    public void Ring(int bell)
    {
        if (bell >= 0 && bell < swing.Length) swing[bell] = 1f;
        if (audioSource) { audioSource.pitch = 0.8f + bell * 0.12f; audioSource.PlayOneShot(audioSource.clip ? audioSource.clip : BellClip()); }
    }

    void Update()
    {
        if (kind == Kind.Banner)
        {
            // Hold at the top for a while, then slowly lower so it can be raised again.
            if (holdTimer > 0f) holdTimer -= Time.deltaTime;
            else progress = Mathf.Max(0f, progress - Time.deltaTime * 0.05f);
            shown = Mathf.MoveTowards(shown, progress, Time.deltaTime * 0.8f);
            foreach (var t in parts)
            {
                var lp = t.localPosition;
                lp.y = Mathf.Lerp(bannerBottom, bannerTop, shown);
                t.localPosition = lp;
            }
        }
        else
        {
            for (int i = 0; i < parts.Length; i++)
            {
                swing[i] = Mathf.MoveTowards(swing[i], 0f, Time.deltaTime * 0.8f);
                parts[i].localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 9f + i) * 35f * swing[i], 0, 0);
            }
        }
    }

    public float ShownProgress => kind == Kind.Banner ? shown : progress;

    /// <summary>A synthetic church-bell tone (no audio assets needed).</summary>
    static AudioClip BellClip()
    {
        if (bellClip) return bellClip;
        const int rate = 22050; float len = 2.2f;
        var data = new float[(int)(rate * len)];
        float[] partials = { 1f, 2.0f, 2.4f, 3.0f, 4.2f }; float[] amps = { 0.5f, 0.25f, 0.2f, 0.12f, 0.08f };
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate, v = 0f;
            for (int k = 0; k < partials.Length; k++) v += amps[k] * Mathf.Sin(2f * Mathf.PI * 440f * partials[k] * t) * Mathf.Exp(-t * (1.4f + k * 0.6f));
            data[i] = v * 0.6f;
        }
        bellClip = AudioClip.Create("Bell", data.Length, 1, rate, false);
        bellClip.SetData(data, 0);
        return bellClip;
    }
}
