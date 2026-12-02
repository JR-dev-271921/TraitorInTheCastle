using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ceremony sound player: a small pool of 2D AudioSources. Keys are looked up in the playing judgment's
/// <see cref="SoundSet"/> first, then in the common ceremony set. Missing keys are silently ignored.
/// </summary>
public class Sfx : MonoBehaviour
{
    public static Sfx I { get; private set; }
    public SoundSet common;
    public SoundSet current;
    const int PoolSize = 14;
    readonly List<AudioSource> pool = new List<AudioSource>();
    readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
    int next;

    void Awake()
    {
        I = this;
        for (int i = 0; i < PoolSize; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0f;
            pool.Add(s);
        }
    }

    void OnDestroy() { if (I == this) I = null; }

    SoundSet.Entry Find(string key) => (current ? current.Find(key) : null) ?? (common ? common.Find(key) : null);

    /// <summary>Play a one-shot by key (random variation, slight pitch jitter).</summary>
    public static void Play(string key, float volume = 1f, float pitch = 1f)
    {
        if (!I) return;
        var e = I.Find(key);
        if (e == null) return;
        var s = I.pool[I.next++ % PoolSize];
        if (loopsContain(s)) s = I.pool[I.next++ % PoolSize];
        s.loop = false;
        s.clip = e.clips[Random.Range(0, e.clips.Length)];
        s.volume = e.volume * volume * GameSettings.SfxVolume;
        s.pitch = pitch * (1f + Random.Range(-e.pitchJitter, e.pitchJitter));
        s.Play();
    }

    static bool loopsContain(AudioSource s) => I.loops.ContainsValue(s);

    /// <summary>Start a looping sound (drum roll, wind, waterfall). Calling again with the same key does nothing.</summary>
    public static void Loop(string key, float volume = 1f, float pitch = 1f)
    {
        if (!I || I.loops.ContainsKey(key)) return;
        var e = I.Find(key);
        if (e == null) return;
        var s = I.gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false; s.spatialBlend = 0f; s.loop = true;
        s.clip = e.clips[0];
        s.volume = e.volume * volume * GameSettings.SfxVolume;
        s.pitch = pitch;
        s.Play();
        I.loops[key] = s;
    }

    public static void StopLoop(string key)
    {
        if (!I || !I.loops.TryGetValue(key, out var s)) return;
        I.loops.Remove(key);
        if (s) Destroy(s);
    }

    public static void StopAllLoops()
    {
        if (!I) return;
        foreach (var s in I.loops.Values) if (s) Destroy(s);
        I.loops.Clear();
    }
}
