using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;

/// <summary>
/// Builds the Victory Ceremony (Milestone 3):
///  - Assets/Audio/Ceremony/*.wav: synthesised PLACEHOLDER sounds (+ SoundSets in Assets/Ceremony/Sounds)
///  - Assets/Resources/Ceremony/JudgmentIcons.png: judgment card icons (SDF shapes, navy outline, like the UI kit)
///  - Assets/Ceremony/Timelines/*.playable: the ceremony intro + one Timeline per judgment (act clip + Cinemachine shots)
///  - Assets/Resources/Ceremony/Judgments/*.asset + JudgmentLibrary.asset
///  - Assets/Scenes/ThroneRoom.unity: the throne room (castle kit) + outdoor sets (wall & moat, river & waterfall,
///    bear pit, galleon, dungeon darkness), Cinemachine cameras and the CeremonyDirector.
/// Run: unity command script run --file AgentScripts/BuildThroneRoom.cs --entry BuildThroneRoom.All
/// </summary>
public static class BuildThroneRoom
{
    const string ScenePath = "Assets/Scenes/ThroneRoom.unity";
    const string AudioDir = "Assets/Audio/Ceremony";
    const string CerDir = "Assets/Ceremony";
    const string ResDir = "Assets/Resources/Ceremony";
    const string MatDir = "Assets/Materials/ThroneRoom";
    const string MeshDir = "Assets/Models/ThroneRoom";
    const string TexDir = "Assets/Textures/Ceremony";

    static Color H(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

    public static string All()
    {
        var log = new List<string>();
        foreach (var d in new[] { AudioDir, CerDir, CerDir + "/Sounds", CerDir + "/Timelines", ResDir, ResDir + "/Judgments", MatDir, MeshDir, TexDir })
            Directory.CreateDirectory(d);
        log.Add(Audio());
        log.Add(Icons());
        log.Add(Judgments());
        log.Add(Scene());
        AssetDatabase.SaveAssets();
        return string.Join("\n", log);
    }

    // =====================================================================================================
    // AUDIO: tiny synthesiser for cartoon placeholder sounds (22 kHz mono 16-bit WAV)
    // =====================================================================================================
    const int SR = 22050;
    enum W { Sine, Square, Saw, Tri }
    static System.Random rng = new System.Random(1);

    static float Wave(W w, double ph)
    {
        double p = ph - Math.Floor(ph);
        switch (w)
        {
            case W.Square: return p < 0.5 ? 0.6f : -0.6f;
            case W.Saw: return (float)(2 * p - 1) * 0.7f;
            case W.Tri: return (float)(1 - 4 * Math.Abs(p - 0.5));
            default: return (float)Math.Sin(2 * Math.PI * p);
        }
    }

    static float[] B(float secs) => new float[(int)(secs * SR)];

    /// <summary>Tone with a pitch sweep (f0 → f1, curve), vibrato, attack/release and exponential decay.</summary>
    static void Tone(float[] b, float t0, float dur, float f0, float f1, W w, float vol, float atk = 0.005f, float rel = 0.05f,
        float decay = 0f, float vibHz = 0f, float vib = 0f, float curve = 1f)
    {
        int s0 = (int)(t0 * SR), n = (int)(dur * SR);
        double ph = 0;
        for (int i = 0; i < n && s0 + i < b.Length; i++)
        {
            float tt = i / (float)SR, k = i / (float)n;
            float f = f0 + (f1 - f0) * Mathf.Pow(k, curve);
            f *= 1f + vib * Mathf.Sin(2 * Mathf.PI * vibHz * tt);
            ph += f / SR;
            float env = Mathf.Min(1f, tt / atk) * Mathf.Min(1f, (dur - tt) / rel) * Mathf.Exp(-decay * tt);
            b[s0 + i] += Wave(w, ph) * vol * env;
        }
    }

    /// <summary>Filtered noise (one-pole low-pass sweeping lp0 → lp1 Hz).</summary>
    static void Noise(float[] b, float t0, float dur, float vol, float lp0, float lp1, float atk = 0.005f, float rel = 0.05f, float decay = 0f, float amHz = 0f)
    {
        int s0 = (int)(t0 * SR), n = (int)(dur * SR);
        float y = 0f;
        for (int i = 0; i < n && s0 + i < b.Length; i++)
        {
            float tt = i / (float)SR, k = i / (float)n;
            float fc = Mathf.Lerp(lp0, lp1, k);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / SR);
            y += a * ((float)rng.NextDouble() * 2f - 1f - y);
            float env = Mathf.Min(1f, tt / atk) * Mathf.Min(1f, (dur - tt) / rel) * Mathf.Exp(-decay * tt);
            if (amHz > 0) env *= 0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * amHz * tt);
            b[s0 + i] += y * vol * env * 2.2f;
        }
    }

    static void Drum(float[] b, float t, float vol = 1f, float f = 70f) { Tone(b, t, 0.6f, f * 1.8f, f * 0.7f, W.Sine, vol, 0.002f, 0.1f, 6f, 0, 0, 0.25f); Noise(b, t, 0.08f, vol * 0.4f, 3000, 800, 0.001f, 0.05f, 30f); }
    static void Snare(float[] b, float t, float vol) => Noise(b, t, 0.09f, vol, 6000, 2500, 0.001f, 0.05f, 25f);
    static void Bell(float[] b, float t, float f, float vol, float len = 1.0f)
    {
        Tone(b, t, len, f, f, W.Sine, vol, 0.002f, 0.1f, 3.5f);
        Tone(b, t, len * 0.7f, f * 2.76f, f * 2.76f, W.Sine, vol * 0.35f, 0.002f, 0.1f, 6f);
        Tone(b, t, len * 0.5f, f * 5.4f, f * 5.4f, W.Sine, vol * 0.15f, 0.002f, 0.1f, 9f);
    }
    static void Pop(float[] b, float t, float f, float vol) => Tone(b, t, 0.08f, f, f * 2.2f, W.Sine, vol, 0.001f, 0.03f, 20f);
    static void Voice(float[] b, float t, float dur, float f0, float f1, float vol, float vibHz = 6f) // nasal cartoon "voice"
    {
        Tone(b, t, dur, f0, f1, W.Saw, vol * 0.5f, 0.02f, 0.06f, 0, vibHz, 0.02f);
        Tone(b, t, dur, f0 * 2, f1 * 2, W.Square, vol * 0.2f, 0.02f, 0.06f, 0, vibHz, 0.02f);
    }

    static readonly Dictionary<string, Func<float[]>> Recipes = new Dictionary<string, Func<float[]>>
    {
        ["drum"] = () => { var b = B(0.7f); Drum(b, 0, 1f, 60f); return b; },
        ["doom_drum"] = () => { var b = B(1.6f); Drum(b, 0, 1f, 55f); Drum(b, 0.5f, 0.9f, 52f); Drum(b, 1.0f, 1f, 48f); return b; },
        ["drumroll"] = () => { var b = B(2f); for (float t = 0; t < 2f; t += 1f / 18f) Snare(b, t, 0.5f + 0.15f * Mathf.Sin(t * 9f)); return b; },
        ["drumroll_short"] = () => { var b = B(1.3f); for (float t = 0; t < 1.1f; t += 1f / 20f) Snare(b, t, 0.2f + 0.6f * t); Drum(b, 1.1f, 0.9f); return b; },
        ["door_burst"] = () => { var b = B(1.3f); Drum(b, 0, 1f, 45f); Noise(b, 0, 0.5f, 0.8f, 2500, 300, 0.001f, 0.3f, 6f); Tone(b, 0.15f, 0.8f, 180, 120, W.Saw, 0.15f, 0.05f, 0.3f, 3f, 9f, 0.05f); return b; },
        ["torch_whoomp"] = () => { var b = B(0.8f); Noise(b, 0, 0.8f, 0.8f, 200, 2500, 0.05f, 0.4f, 2f); return b; },
        ["whoosh_slow"] = () => { var b = B(1.8f); Noise(b, 0, 1.8f, 0.6f, 300, 1500, 0.6f, 0.9f); Tone(b, 0, 1.8f, 90, 60, W.Sine, 0.25f, 0.4f, 0.8f); return b; },
        ["whoosh"] = () => { var b = B(0.6f); Noise(b, 0, 0.6f, 0.8f, 600, 4000, 0.1f, 0.3f); return b; },
        ["chatter"] = () => { var b = B(0.7f); for (float t = 0; t < 0.65f; t += 0.045f) Tone(b, t, 0.02f, 2400, 1800, W.Square, 0.4f, 0.001f, 0.01f); return b; },
        ["sit_thud"] = () => { var b = B(0.3f); Drum(b, 0, 0.6f, 110f); return b; },
        ["whistle_down"] = () => { var b = B(0.7f); Tone(b, 0, 0.7f, 1800, 700, W.Sine, 0.6f, 0.01f, 0.05f, 0, 7f, 0.01f); return b; },
        ["fanfare"] = () =>
        {
            var b = B(2f);
            float[] n = { 392, 523, 659, 784 }; float[] d = { 0.18f, 0.18f, 0.18f, 0.9f };
            float t = 0;
            for (int i = 0; i < n.Length; i++) { Tone(b, t, d[i], n[i], n[i], W.Saw, 0.35f, 0.02f, 0.08f, 0, 5.5f, i == 3 ? 0.012f : 0f); Tone(b, t, d[i], n[i] * 1.005f, n[i] * 1.005f, W.Square, 0.15f, 0.02f, 0.08f); t += d[i] + 0.03f; }
            return b;
        },
        ["ting"] = () => { var b = B(1.2f); Bell(b, 0, 1568, 0.5f, 1.2f); return b; },
        ["ding"] = () => { var b = B(1.4f); Bell(b, 0, 1046, 0.6f, 1.4f); return b; },
        ["gong"] = () => { var b = B(2.2f); foreach (var (f, v) in new[] { (110f, 0.5f), (163f, 0.3f), (227f, 0.25f), (298f, 0.18f), (395f, 0.1f) }) Tone(b, 0, 2.2f, f, f * 0.99f, W.Sine, v, 0.003f, 0.4f, 1.6f, 4f, 0.004f); Noise(b, 0, 0.1f, 0.3f, 3000, 600, 0.001f, 0.05f, 20f); return b; },
        ["gloat"] = () => { var b = B(0.9f); Voice(b, 0, 0.25f, 300, 240, 0.6f); Voice(b, 0.32f, 0.25f, 290, 230, 0.6f); Voice(b, 0.62f, 0.25f, 280, 200, 0.6f); return b; },
        ["laugh_king"] = () => { var b = B(1.0f); for (int i = 0; i < 4; i++) Voice(b, i * 0.22f, 0.16f, 260 - i * 15, 230 - i * 15, 0.6f); return b; },
        ["cheer"] = () => { var b = B(2.4f); Noise(b, 0, 2.4f, 0.5f, 900, 1600, 0.15f, 0.8f, 0, 3.5f); for (int i = 0; i < 9; i++) Voice(b, (float)rng.NextDouble() * 1.6f, 0.35f, 350 + i * 40, 500 + i * 40, 0.15f, 8f); return b; },
        ["crowd_ooh"] = () => { var b = B(1.4f); for (int i = 0; i < 5; i++) Tone(b, i * 0.02f, 1.3f, 180 + i * 37, 240 + i * 30, W.Saw, 0.12f, 0.15f, 0.5f, 0, 5f, 0.02f, 0.5f); Noise(b, 0, 1.3f, 0.12f, 400, 600, 0.2f, 0.5f); return b; },
        ["plead"] = () => { var b = B(0.8f); Voice(b, 0, 0.75f, 420, 620, 0.6f, 9f); return b; },
        ["blame"] = () => { var b = B(0.35f); Voice(b, 0, 0.12f, 500, 650, 0.7f); Voice(b, 0.16f, 0.15f, 600, 420, 0.7f); return b; },
        ["chat_pop"] = () => { var b = B(0.15f); Pop(b, 0, 700, 0.6f); return b; },
        ["card_pick"] = () => { var b = B(0.5f); Pop(b, 0, 600, 0.7f); Bell(b, 0.05f, 1760, 0.25f, 0.4f); return b; },
        ["locked"] = () => { var b = B(0.3f); Tone(b, 0, 0.25f, 140, 120, W.Square, 0.4f, 0.005f, 0.05f); return b; },
        ["tick"] = () => { var b = B(0.08f); Tone(b, 0, 0.05f, 1800, 1500, W.Square, 0.4f, 0.001f, 0.02f, 40f); return b; },
        ["click"] = () => { var b = B(0.06f); Noise(b, 0, 0.04f, 0.8f, 5000, 2000, 0.001f, 0.02f, 60f); Tone(b, 0, 0.03f, 900, 700, W.Square, 0.3f, 0.001f, 0.01f); return b; },
        ["wheel_start"] = () => { var b = B(0.6f); for (float t = 0; t < 0.55f; t += 0.03f) Noise(b, t, 0.02f, 0.5f, 4000, 2000, 0.001f, 0.01f); return b; },
        ["scream"] = () => { var b = B(1.3f); Tone(b, 0, 1.25f, 1400, 300, W.Sine, 0.5f, 0.02f, 0.15f, 0, 9f, 0.04f); Voice(b, 0, 1.2f, 700, 250, 0.35f, 11f); return b; },
        ["thud"] = () => { var b = B(0.4f); Drum(b, 0, 0.8f, 90f); Noise(b, 0, 0.12f, 0.4f, 900, 200, 0.001f, 0.05f, 15f); return b; },
        ["splat"] = () => { var b = B(0.35f); Noise(b, 0, 0.3f, 0.9f, 1800, 300, 0.001f, 0.15f, 9f); Tone(b, 0, 0.12f, 220, 90, W.Sine, 0.4f, 0.001f, 0.05f); return b; },
        ["splash"] = () => { var b = B(1.0f); Noise(b, 0, 0.9f, 0.9f, 5000, 900, 0.003f, 0.5f, 3.5f); Tone(b, 0, 0.15f, 160, 60, W.Sine, 0.5f, 0.001f, 0.05f); return b; },
        ["boing"] = () => { var b = B(0.8f); Tone(b, 0, 0.75f, 180, 520, W.Sine, 0.7f, 0.002f, 0.2f, 2f, 14f, 0.12f, 0.6f); return b; },
        ["snap"] = () => { var b = B(0.25f); Noise(b, 0, 0.06f, 1f, 6000, 3000, 0.001f, 0.03f, 40f); Tone(b, 0.01f, 0.1f, 400, 150, W.Square, 0.3f, 0.001f, 0.05f); return b; },
        ["bonk"] = () => { var b = B(0.4f); Tone(b, 0, 0.35f, 520, 380, W.Tri, 0.8f, 0.001f, 0.1f, 9f); Noise(b, 0, 0.03f, 0.5f, 4000, 2000); return b; },
        ["creak"] = () => { var b = B(1.0f); Tone(b, 0, 1.0f, 120, 170, W.Saw, 0.35f, 0.05f, 0.2f, 0, 23f, 0.15f); return b; },
        ["stretch"] = () => { var b = B(0.5f); Tone(b, 0, 0.5f, 200, 340, W.Saw, 0.35f, 0.02f, 0.1f, 0, 30f, 0.12f); return b; },
        ["clang"] = () => { var b = B(0.8f); Bell(b, 0, 330, 0.5f, 0.8f); Bell(b, 0, 470, 0.3f, 0.6f); Noise(b, 0, 0.05f, 0.5f, 6000, 3000); return b; },
        ["slam"] = () => { var b = B(1.0f); Drum(b, 0, 1f, 60f); Bell(b, 0, 220, 0.5f, 1f); Noise(b, 0, 0.2f, 0.7f, 4000, 500, 0.001f, 0.1f, 10f); return b; },
        ["rattle"] = () => { var b = B(1.0f); for (float t = 0; t < 1f; t += 0.05f) Bell(b, t, 300 + (float)rng.NextDouble() * 400, 0.15f, 0.15f); return b; },
        ["dizzy"] = () => { var b = B(1.6f); for (int i = 0; i < 6; i++) Tone(b, i * 0.26f, 0.18f, 2600, 3200, W.Sine, 0.25f, 0.01f, 0.05f, 0, 30f, 0.03f); return b; },
        ["squeak"] = () => { var b = B(0.25f); Tone(b, 0, 0.12f, 2600, 3400, W.Sine, 0.4f, 0.005f, 0.04f); Tone(b, 0.13f, 0.1f, 3000, 2500, W.Sine, 0.3f, 0.005f, 0.04f); return b; },
        ["lever"] = () => { var b = B(0.4f); Noise(b, 0, 0.08f, 0.7f, 3000, 900); Drum(b, 0.05f, 0.5f, 150f); return b; },
        ["trapdoor"] = () => { var b = B(0.8f); Tone(b, 0, 0.3f, 220, 140, W.Saw, 0.3f, 0.01f, 0.1f, 0, 20f, 0.1f); Drum(b, 0.25f, 0.9f, 70f); return b; },
        ["throw"] = () => { var b = B(0.3f); Noise(b, 0, 0.25f, 0.5f, 800, 3000, 0.05f, 0.1f); return b; },
        ["giggle"] = () => { var b = B(0.7f); for (int i = 0; i < 5; i++) Voice(b, i * 0.12f, 0.08f, 700 + i * 30, 800 + i * 30, 0.4f, 12f); return b; },
        ["heave"] = () => { var b = B(0.8f); Voice(b, 0, 0.75f, 160, 210, 0.5f, 18f); return b; },
        ["chop"] = () => { var b = B(0.6f); Noise(b, 0, 0.25f, 0.9f, 400, 6000, 0.08f, 0.05f); Drum(b, 0.22f, 1f, 80f); return b; },
        ["thunk"] = () => { var b = B(0.5f); Tone(b, 0, 0.4f, 300, 120, W.Tri, 0.7f, 0.001f, 0.1f, 8f); Noise(b, 0, 0.06f, 0.5f, 2500, 800); return b; },
        ["crows"] = () => { var b = B(1.4f); for (int i = 0; i < 4; i++) { float t = i * 0.3f; Tone(b, t, 0.22f, 620, 480, W.Saw, 0.3f, 0.01f, 0.06f, 0, 40f, 0.06f); Noise(b, t, 0.22f, 0.25f, 1800, 900, 0.01f, 0.06f); } return b; },
        ["growl"] = () => { var b = B(1.1f); Tone(b, 0, 1.1f, 90, 75, W.Saw, 0.5f, 0.05f, 0.3f, 0, 28f, 0.15f); Noise(b, 0, 1.1f, 0.4f, 500, 300, 0.05f, 0.3f, 0, 28f); return b; },
        ["roar_small"] = () => { var b = B(0.8f); Tone(b, 0, 0.8f, 140, 90, W.Saw, 0.5f, 0.03f, 0.3f, 0, 25f, 0.12f); Noise(b, 0, 0.8f, 0.5f, 1200, 400, 0.03f, 0.3f); return b; },
        ["roar"] = () => { var b = B(2.0f); Tone(b, 0, 2f, 120, 60, W.Saw, 0.6f, 0.08f, 0.6f, 0, 22f, 0.15f); Tone(b, 0, 2f, 240, 120, W.Square, 0.2f, 0.08f, 0.6f, 0, 22f, 0.1f); Noise(b, 0, 2f, 0.7f, 2000, 300, 0.08f, 0.6f); return b; },
        ["snore"] = () => { var b = B(1.6f); Noise(b, 0, 0.8f, 0.5f, 300, 600, 0.3f, 0.3f, 0, 35f); Tone(b, 0.9f, 0.5f, 900, 1300, W.Sine, 0.15f, 0.1f, 0.2f); return b; },
        ["fight"] = () => { var b = B(2.0f); Noise(b, 0, 2f, 0.4f, 600, 900, 0.05f, 0.1f, 0, 6f); for (float t = 0; t < 1.9f; t += 0.22f) { Drum(b, t, 0.4f, 100 + (float)rng.NextDouble() * 80); if (rng.NextDouble() < 0.4) Tone(b, t, 0.2f, 300, 600, W.Sine, 0.2f, 0.002f, 0.05f, 4f, 14f, 0.1f); } return b; },
        ["hmph"] = () => { var b = B(0.4f); Noise(b, 0, 0.3f, 0.4f, 800, 300, 0.01f, 0.1f); Voice(b, 0.02f, 0.2f, 140, 110, 0.4f); return b; },
        ["glub"] = () => { var b = B(0.6f); for (int i = 0; i < 4; i++) Tone(b, i * 0.12f, 0.1f, 300 + i * 80, 700 + i * 80, W.Sine, 0.4f, 0.005f, 0.03f); return b; },
        ["bloop"] = () => { var b = B(0.4f); Tone(b, 0, 0.18f, 250, 800, W.Sine, 0.6f, 0.005f, 0.05f); Tone(b, 0.2f, 0.15f, 350, 900, W.Sine, 0.4f, 0.005f, 0.05f); return b; },
        ["spit"] = () => { var b = B(0.4f); Noise(b, 0, 0.3f, 0.8f, 6000, 2000, 0.005f, 0.15f, 8f); return b; },
        ["ptoo"] = () => { var b = B(0.6f); Tone(b, 0, 0.1f, 200, 120, W.Square, 0.4f); Noise(b, 0.05f, 0.4f, 0.8f, 5000, 1500, 0.005f, 0.2f, 5f); Pop(b, 0.05f, 400, 0.5f); return b; },
        ["fish_flop"] = () => { var b = B(0.8f); for (int i = 0; i < 4; i++) { Pop(b, i * 0.18f, 300, 0.4f); Noise(b, i * 0.18f, 0.05f, 0.4f, 3000, 1000); } return b; },
        ["burp"] = () => { var b = B(0.8f); Tone(b, 0, 0.7f, 95, 80, W.Saw, 0.6f, 0.03f, 0.2f, 0, 30f, 0.12f); return b; },
        ["gasp"] = () => { var b = B(0.5f); Noise(b, 0, 0.4f, 0.6f, 1500, 3500, 0.05f, 0.1f); return b; },
        ["wind"] = () => { var b = B(3f); Noise(b, 0, 3f, 0.5f, 300, 300, 0.4f, 0.4f, 0, 0.4f); return b; },
        ["waterfall"] = () => { var b = B(3f); Noise(b, 0, 3f, 0.6f, 1800, 1800, 0.2f, 0.2f); return b; },
        ["waves"] = () => { var b = B(4f); Noise(b, 0, 4f, 0.5f, 700, 700, 0.5f, 0.5f, 0, 0.25f); return b; },
        ["shark"] = () => { var b = B(1.2f); Tone(b, 0, 0.35f, 82, 82, W.Saw, 0.6f, 0.01f, 0.1f); Tone(b, 0.6f, 0.35f, 87, 87, W.Saw, 0.6f, 0.01f, 0.1f); return b; },
        ["wings_far"] = () => { var b = B(1.2f); for (int i = 0; i < 3; i++) Noise(b, i * 0.4f, 0.3f, 0.4f, 500, 200, 0.1f, 0.15f); return b; },
        ["wing_flap"] = () => { var b = B(0.5f); Noise(b, 0, 0.4f, 0.8f, 700, 200, 0.08f, 0.2f); Tone(b, 0, 0.2f, 70, 50, W.Sine, 0.4f, 0.03f, 0.1f); return b; },
        ["poof"] = () => { var b = B(0.6f); Noise(b, 0, 0.5f, 0.7f, 3000, 400, 0.005f, 0.3f, 4f); return b; },
        ["catapult"] = () => { var b = B(0.8f); Noise(b, 0, 0.3f, 0.8f, 600, 3000, 0.02f, 0.1f); Drum(b, 0.25f, 0.9f, 75f); Tone(b, 0, 0.3f, 150, 260, W.Saw, 0.2f, 0.01f, 0.1f, 0, 30f, 0.1f); return b; },
        ["jester_bells"] = () => { var b = B(1.2f); for (int i = 0; i < 8; i++) Bell(b, i * 0.1f, 2000 + (i % 3) * 300, 0.2f, 0.4f); return b; },
    };

    static string Audio()
    {
        int n = 0;
        foreach (var kv in Recipes)
        {
            var b = kv.Value();
            float peak = b.Max(x => Mathf.Abs(x));
            if (peak > 0) for (int i = 0; i < b.Length; i++) b[i] = Mathf.Clamp(b[i] / peak * 0.85f, -1f, 1f);
            WriteWav($"{AudioDir}/{kv.Key}.wav", b);
            n++;
        }
        AssetDatabase.Refresh();
        return $"audio: {n} placeholder clips";
    }

    static void WriteWav(string path, float[] s)
    {
        using var f = new BinaryWriter(File.Create(path));
        int bytes = s.Length * 2;
        f.Write("RIFF".ToCharArray()); f.Write(36 + bytes); f.Write("WAVE".ToCharArray());
        f.Write("fmt ".ToCharArray()); f.Write(16); f.Write((short)1); f.Write((short)1); f.Write(SR); f.Write(SR * 2); f.Write((short)2); f.Write((short)16);
        f.Write("data".ToCharArray()); f.Write(bytes);
        foreach (var x in s) f.Write((short)(x * 32767));
    }

    static SoundSet MakeSet(string path, IEnumerable<string> keys)
    {
        var set = AssetDatabase.LoadAssetAtPath<SoundSet>(path);
        if (!set) { set = ScriptableObject.CreateInstance<SoundSet>(); AssetDatabase.CreateAsset(set, path); }
        set.entries = keys.Select(k => new SoundSet.Entry
        {
            key = k,
            clips = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{k}.wav") },
            volume = k == "wind" || k == "waterfall" || k == "waves" ? 0.6f : 1f,
            pitchJitter = k.Contains("loop") || k == "drumroll" ? 0f : 0.06f,
        }).Where(e => e.clips[0]).ToList();
        EditorUtility.SetDirty(set);
        return set;
    }

    // =====================================================================================================
    // ICONS (same SDF style as BuildUIAssets: fills + 7 px navy outline, 128 px cells)
    // =====================================================================================================
    static readonly Color Navy = H("14112a");
    const int IW = 640, IH = 512;
    static Color[] px;
    struct L { public Func<Vector2, float> sd; public Color c; public L(Func<Vector2, float> s, Color col) { sd = s; c = col; } }

    static string Icons()
    {
        px = new Color[IW * IH];
        var d = IconDefs();
        var rects = new List<(string, RectInt)>();
        int i = 0;
        foreach (var kv in d)
        {
            int cx = (i % 5) * 128, cy = (i / 5) * 128;
            DrawIcon(cx, cy, kv.Value);
            rects.Add((kv.Key, new RectInt(cx, cy, 128, 128)));
            i++;
        }
        var tex = new Texture2D(IW, IH, TextureFormat.RGBA32, false);
        tex.SetPixels(px); tex.Apply();
        string path = ResDir + "/JudgmentIcons.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.mipmapEnabled = false; ti.alphaIsTransparency = true; ti.textureCompression = TextureImporterCompression.Uncompressed;
#pragma warning disable 618
        ti.spritesheet = rects.Select(r => new SpriteMetaData { name = r.Item1, rect = new Rect(r.Item2.x, r.Item2.y, 128, 128), alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) }).ToArray();
#pragma warning restore 618
        ti.SaveAndReimport();
        return $"icons: {d.Count}";
    }

    static void DrawIcon(int ox, int oy, L[] layers)
    {
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float du = float.MaxValue;
                foreach (var l in layers) du = Mathf.Min(du, l.sd(p));
                var col = new Color(Navy.r, Navy.g, Navy.b, Mathf.Clamp01(0.5f - (du - 7f)));
                foreach (var l in layers)
                {
                    float a = Mathf.Clamp01(0.5f - l.sd(p)) * l.c.a;
                    if (a <= 0) continue;
                    float outA = a + col.a * (1 - a);
                    var rgb = (new Vector3(l.c.r, l.c.g, l.c.b) * a + new Vector3(col.r, col.g, col.b) * col.a * (1 - a)) / Mathf.Max(outA, 1e-5f);
                    col = new Color(rgb.x, rgb.y, rgb.z, outA);
                }
                px[(oy + y) * IW + ox + x] = col;
            }
    }

    static float SdRoundBox(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
    }
    static Func<Vector2, float> Bx(float cx, float cy, float hw, float hh, float r = 0) => p => SdRoundBox(p, new Vector2(cx, cy), new Vector2(hw, hh), r);
    static Func<Vector2, float> Ci(float cx, float cy, float r) => p => (p - new Vector2(cx, cy)).magnitude - r;
    static Func<Vector2, float> El(float cx, float cy, float rx, float ry) => p => { var q = new Vector2((p.x - cx) / rx, (p.y - cy) / ry); return (q.magnitude - 1f) * Mathf.Min(rx, ry); };
    static Func<Vector2, float> Sg(float ax, float ay, float bx, float by, float r) => p =>
    {
        var a = new Vector2(ax, ay); var b = new Vector2(bx, by); var pa = p - a; var ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
        return (pa - ba * h).magnitude - r;
    };
    static Func<Vector2, float> Po(params float[] xy)
    {
        var v = new Vector2[xy.Length / 2];
        for (int i = 0; i < v.Length; i++) v[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
        return p =>
        {
            float d = (p - v[0]).sqrMagnitude; float s = 1;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                var e = v[j] - v[i]; var w = p - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude);
                d = Mathf.Min(d, b.sqrMagnitude);
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        };
    }
    static Func<Vector2, float> Rd(Func<Vector2, float> f, float r) => p => f(p) - r;
    static Func<Vector2, float> U(params Func<Vector2, float>[] fs) => p => fs.Min(f => f(p));
    static Func<Vector2, float> Sub(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Max(a(p), -b(p));
    static Func<Vector2, float> X(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Max(a(p), b(p));
    static float[] Star(float cx, float cy, float R, float r, int n = 5, float rot = 90f)
    {
        var l = new List<float>();
        for (int i = 0; i < n * 2; i++) { float a = (rot + i * 180f / n) * Mathf.Deg2Rad; float rr = i % 2 == 0 ? R : r; l.Add(cx + Mathf.Cos(a) * rr); l.Add(cy + Mathf.Sin(a) * rr); }
        return l.ToArray();
    }

    static Dictionary<string, L[]> IconDefs()
    {
        Color wood = H("b97a45"), woodD = H("7a4a26"), woodL = H("d9a066"), iron = H("6b6a7a"), steel = H("c3cad6"), gold = H("ffc83d"), goldD = H("f2a922"),
            red = H("e8343f"), green = H("31c26b"), croc = H("5fae3c"), blue = H("3f9be0"), blueL = H("9fd6ff"), white = Color.white, black = H("1a1726"),
            eye = H("ffe88e"), bear = H("8a5a34"), bearL = H("c9955e"), purple = H("8a5cf0"), pink = H("ff6fae"), orange = H("ff8a24"), knight = H("2e7bf0"), dust = H("e9e1cf");
        var d = new Dictionary<string, L[]>();
        d["dungeon"] = new[] { new L(Bx(64, 46, 46, 34, 6), black), new L(Po(18, 80, 110, 80, 98, 116, 30, 116), wood), new L(Bx(64, 98, 28, 3), woodD),
            new L(Ci(50, 50, 8), eye), new L(Ci(78, 50, 8), eye), new L(Ci(30, 24, 4), H("ff4a4a")), new L(Ci(40, 24, 4), H("ff4a4a")) };
        d["stocks"] = new[] { new L(U(Bx(24, 46, 7, 40, 2), Bx(104, 46, 7, 40, 2)), woodD), new L(Bx(64, 76, 52, 14, 5), wood),
            new L(U(Ci(64, 76, 10), Ci(34, 76, 6), Ci(94, 76, 6)), black), new L(Ci(92, 30, 15), red), new L(Bx(92, 46, 5, 4, 2), green), new L(Ci(40, 26, 11), H("8fd45a")) };
        d["catapult"] = new[] { new L(Bx(58, 30, 42, 8, 3), wood), new L(Sg(42, 38, 98, 100, 6), woodL), new L(Ci(100, 102, 13), woodD),
            new L(Ci(30, 20, 11), woodD), new L(Ci(86, 20, 11), woodD), new L(Po(Star(26, 98, 16, 7)), gold) };
        d["croc_moat"] = new[] { new L(Bx(64, 22, 58, 16, 6), blue), new L(Po(10, 34, 70, 34, 118, 46, 118, 58, 70, 66, 26, 62), croc),
            new L(U(Po(76, 48, 82, 48, 79, 40), Po(90, 49, 96, 49, 93, 41), Po(104, 50, 110, 50, 107, 42)), white),
            new L(Ci(44, 72, 11), white), new L(Ci(46, 74, 5), black), new L(Sub(Ci(30, 98, 18), Bx(30, 86, 22, 10)), steel), new L(Bx(30, 92, 14, 3), black) };
        d["gallows"] = new[] { new L(U(Bx(22, 74, 6, 46), Bx(56, 114, 38, 6)), woodD), new L(Bx(64, 60, 48, 6, 2), wood), new L(Bx(66, 60, 14, 6), black),
            new L(Bx(64, 18, 56, 12, 5), blue), new L(U(Ci(58, 34, 6), Ci(74, 38, 5), Ci(66, 44, 4)), blueL) };
        d["executioner"] = new[] { new L(Po(Star(70, 64, 56, 30, 8, 0)), H("ffd84a")), new L(Sg(28, 16, 84, 104, 6), woodD),
            new L(X(Ci(98, 90, 30), Po(76, 56, 128, 70, 128, 128, 70, 120)), steel), new L(Sg(84, 104, 76, 112, 5), iron) };
        d["rack"] = new[] { new L(U(Bx(20, 64, 6, 52), Bx(108, 64, 6, 52)), woodD), new L(U(Bx(64, 116, 50, 7, 3), Bx(64, 12, 50, 7, 3)), wood),
            new L(Bx(64, 62, 13, 44, 13), knight), new L(Ci(64, 98, 14), knight), new L(Bx(64, 96, 10, 4, 2), black), new L(U(Ci(59, 97, 2), Ci(69, 97, 2)), eye) };
        d["iron_maiden"] = new[] { new L(Bx(64, 62, 32, 54, 16), iron), new L(Ci(64, 88, 16), gold), new L(U(Ci(58, 92, 3), Ci(70, 92, 3), Bx(64, 82, 6, 2)), black),
            new L(Sg(42, 40, 86, 40, 3), steel), new L(Po(Star(106, 104, 12, 5)), gold), new L(Po(Star(20, 100, 10, 4)), gold) };
        d["bear_pit"] = new[] { new L(U(Ci(28, 34, 18), Ci(100, 36, 18), Ci(64, 24, 20)), dust), new L(U(Ci(64, 66, 40), Ci(32, 100, 13), Ci(96, 100, 13)), bear),
            new L(El(64, 54, 20, 15), bearL), new L(El(64, 60, 7, 5), black), new L(U(Ci(48, 76, 5), Ci(80, 76, 5)), black),
            new L(U(Sg(38, 88, 54, 82, 3), Sg(90, 88, 74, 82, 3)), black) };
        d["dunking_chair"] = new[] { new L(Bx(64, 16, 58, 12, 5), blue), new L(Bx(26, 46, 6, 30), woodD), new L(Sg(10, 52, 110, 92, 5), wood),
            new L(U(Bx(100, 60, 14, 4), Bx(110, 72, 4, 14)), woodD), new L(El(52, 34, 14, 7), orange), new L(Po(36, 34, 28, 42, 28, 26), orange) };
        d["feathers"] = new[] { new L(Po(30, 16, 50, 40, 70, 74, 98, 110, 104, 116, 96, 92, 78, 56, 52, 26), pink), new L(Sg(22, 10, 92, 106, 2), white),
            new L(U(El(26, 84, 6, 9), El(40, 100, 5, 8)), blueL) };
        d["barrel_falls"] = new[] { new L(U(Bx(30, 64, 18, 62), Bx(104, 64, 14, 62)), blue), new L(U(Bx(30, 70, 3, 50), Bx(104, 60, 3, 50)), blueL),
            new L(Rd(X(Ci(66, 60, 40), Bx(66, 60, 30, 40)), 2), wood), new L(U(Bx(66, 82, 31, 4), Bx(66, 38, 31, 4)), iron), new L(Sub(Ci(66, 102, 14), Bx(66, 92, 16, 8)), knight) };
        d["dragon_swoop"] = new[] { new L(Po(10, 70, 50, 104, 56, 64), purple), new L(Po(118, 80, 74, 108, 70, 66), purple),
            new L(El(64, 56, 30, 24), red), new L(U(Po(46, 76, 40, 104, 54, 82), Po(82, 76, 88, 104, 74, 82)), H("f6e7c1")),
            new L(U(Ci(52, 62, 7), Ci(76, 62, 7)), white), new L(U(Ci(53, 63, 3), Ci(77, 63, 3)), black), new L(El(64, 42, 14, 8), gold), new L(Po(Star(110, 24, 12, 5)), gold) };
        d["walk_plank"] = new[] { new L(Bx(64, 22, 58, 16, 6), blue), new L(Po(8, 76, 92, 64, 92, 56, 8, 66), wood), new L(Bx(14, 90, 8, 26), woodD),
            new L(Po(74, 30, 100, 30, 92, 58), H("7d8aa0")) };
        d["wheel"] = new[] { new L(Ci(64, 64, 52), woodD),
            new L(X(Ci(64, 64, 44), Po(64, 64, 64, 130, 121, 97)), red), new L(X(Ci(64, 64, 44), Po(64, 64, 121, 97, 121, 31)), gold),
            new L(X(Ci(64, 64, 44), Po(64, 64, 121, 31, 64, -2)), blue), new L(X(Ci(64, 64, 44), Po(64, 64, 64, -2, 7, 31)), green),
            new L(X(Ci(64, 64, 44), Po(64, 64, 7, 31, 7, 97)), pink), new L(X(Ci(64, 64, 44), Po(64, 64, 7, 97, 64, 130)), purple),
            new L(Ci(64, 64, 11), gold), new L(Po(52, 124, 76, 124, 64, 104), red) };
        d["lock"] = new[] { new L(Sub(Sub(Ci(64, 78, 26), Ci(64, 78, 14)), Bx(64, 58, 30, 20)), steel), new L(Bx(64, 48, 36, 30, 8), gold),
            new L(U(Ci(64, 54, 7), Bx(64, 42, 3, 10)), Navy) };
        d["sparkle"] = new[] { new L(Po(64, 122, 76, 76, 122, 64, 76, 52, 64, 6, 52, 52, 6, 64, 52, 76), H("fff3b0")) };
        _ = goldD; _ = woodL;
        return d;
    }

    // =====================================================================================================
    // JUDGMENTS: definitions, sound sets, timelines, library
    // =====================================================================================================
    static readonly string[] CommonKeys =
    {
        "drum", "drumroll", "drumroll_short", "door_burst", "torch_whoomp", "whoosh_slow", "whoosh", "chatter", "sit_thud", "whistle_down",
        "fanfare", "ting", "gloat", "cheer", "crowd_ooh", "gong", "plead", "blame", "chat_pop", "card_pick", "locked", "tick", "click",
        "wheel_start", "ding", "scream", "boing", "splash", "dizzy", "thud",
    };

    // id, name, tier, price, currency, maps, sound keys, description
    static readonly (string id, string name, JudgmentTier tier, int price, ShopCurrency cur, string[] maps, string[] keys, string desc)[] Defs =
    {
        ("dungeon", "The Dungeon", JudgmentTier.Free, 0, ShopCurrency.Coins, new string[0], new[] { "lever", "trapdoor", "scream", "thud", "squeak" },
            "A trapdoor opens... down into the dark! Only blinking eyes remain."),
        ("stocks", "The Stocks", JudgmentTier.Free, 0, ShopCurrency.Coins, new string[0], new[] { "throw", "splat", "crowd_ooh", "laugh_king" },
            "Locked in the stocks and pelted with tomatoes and cabbages."),
        ("catapult", "Catapult Launch", JudgmentTier.Free, 0, ShopCurrency.Coins, new string[0], new[] { "creak", "catapult", "boing", "scream", "ding" },
            "Launched over the castle wall... ding! A new star in the sky."),
        ("croc_moat", "Crocodile Moat", JudgmentTier.Paid, 900, ShopCurrency.Coins, new string[0], new[] { "wind", "scream", "splash", "snap", "bloop", "burp" },
            "Off the wall into the moat. The crocodiles say hello!"),
        ("gallows", "Gallows Trapdoor", JudgmentTier.Paid, 900, ShopCurrency.Coins, new string[0], new[] { "lever", "trapdoor", "scream", "splash", "gasp", "bloop" },
            "The platform floor drops away... SPLASH! Straight into the moat."),
        ("executioner", "The Executioner", JudgmentTier.Paid, 1200, ShopCurrency.Coins, new string[0], new[] { "doom_drum", "heave", "drumroll", "chop", "thunk", "crows", "dizzy" },
            "A masked executioner with a VERY big axe. Don't look!"),
        ("rack", "The Rack", JudgmentTier.Paid, 800, ShopCurrency.Coins, new string[0], new[] { "creak", "stretch", "snap", "boing", "dizzy" },
            "Stretched long like rubber... then BOING!"),
        ("iron_maiden", "Iron Maiden", JudgmentTier.Paid, 1000, ShopCurrency.Coins, new string[0], new[] { "slam", "rattle", "clang", "creak", "dizzy" },
            "SLAM! Rattle rattle! Out they stumble, a bit tattered."),
        ("bear_pit", "The Bear Pit", JudgmentTier.Paid, 1100, ShopCurrency.Coins, new string[0], new[] { "snore", "thud", "growl", "roar_small", "fight", "bonk", "boing", "hmph" },
            "Dropped in with a grumpy bear. Big dust cloud!"),
        ("dunking_chair", "Dunking Chair", JudgmentTier.Paid, 800, ShopCurrency.Coins, new string[0], new[] { "splash", "glub", "spit", "ptoo", "fish_flop" },
            "Dunk! Dunk! Dunk! ...is that a fish?"),
        ("feathers", "Feather Torture", JudgmentTier.Paid, 700, ShopCurrency.Coins, new string[0], new[] { "jester_bells", "giggle" },
            "Jesters with giant feathers. Tickle tickle tickle!"),
        ("barrel_falls", "Barrel Over the Falls", JudgmentTier.Paid, 1000, ShopCurrency.Coins, new string[0], new[] { "waterfall", "scream", "bonk", "splash", "dizzy" },
            "Stuffed into barrels and sent over the waterfall."),
        ("dragon_swoop", "Dragon Swoop", JudgmentTier.Legendary, 300, ShopCurrency.Gems, new string[0], new[] { "wind", "wings_far", "roar", "wing_flap", "whoosh", "scream", "poof" },
            "The sky darkens... a dragon swoops down and carries them off!"),
        ("walk_plank", "Walk the Plank", JudgmentTier.Paid, 900, ShopCurrency.Coins, new[] { "RoyalGalleon" }, new[] { "shark", "waves", "scream", "splash", "bloop" },
            "Off the plank into shark waters! (Royal Galleon map)"),
    };

    static string Judgments()
    {
        var icons = AssetDatabase.LoadAllAssetsAtPath(ResDir + "/JudgmentIcons.png").OfType<Sprite>().ToDictionary(s => s.name);
        var common = MakeSet(CerDir + "/Sounds/CommonSounds.asset", CommonKeys);
        var lib = AssetDatabase.LoadAssetAtPath<JudgmentLibrary>(ResDir + "/JudgmentLibrary.asset");
        if (!lib) { lib = ScriptableObject.CreateInstance<JudgmentLibrary>(); AssetDatabase.CreateAsset(lib, ResDir + "/JudgmentLibrary.asset"); }
        lib.commonSounds = common;
        lib.ceremonyTimeline = MakeTimeline(CerDir + "/Timelines/Ceremony.playable", new[] { "doors", "walk", "crown" });
        lib.judgments = new List<JudgmentDefinition>();
        foreach (var d in Defs)
        {
            string p = $"{ResDir}/Judgments/{d.id}.asset";
            var j = AssetDatabase.LoadAssetAtPath<JudgmentDefinition>(p);
            if (!j) { j = ScriptableObject.CreateInstance<JudgmentDefinition>(); AssetDatabase.CreateAsset(j, p); }
            j.id = d.id; j.displayName = d.name; j.tier = d.tier; j.price = d.price; j.currency = d.cur; j.maps = d.maps; j.description = d.desc;
            j.actId = d.id;
            j.icon = icons.TryGetValue(d.id, out var ic) ? ic : null;
            j.sounds = MakeSet($"{CerDir}/Sounds/{d.id}.asset", d.keys);
            j.timeline = MakeTimeline($"{CerDir}/Timelines/{d.id}.playable", new[] { d.id });
            EditorUtility.SetDirty(j);
            lib.judgments.Add(j);
        }
        EditorUtility.SetDirty(lib);
        return $"judgments: {lib.judgments.Count} (+ ceremony timeline {lib.ceremonyTimeline.duration:F1}s)";
    }

    /// <summary>One Timeline: an act track (one clip per act, back to back) + a CinemachineTrack from each act's shot list.</summary>
    static TimelineAsset MakeTimeline(string path, string[] acts)
    {
        AssetDatabase.DeleteAsset(path);
        var tl = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(tl, path);
        var actTrack = tl.CreateTrack<CeremonyActTrack>(null, "Acts");
        var cmTrack = tl.CreateTrack<CinemachineTrack>(null, "Cameras");
        double start = 0;
        foreach (var id in acts)
        {
            var act = CeremonyActs.Create(id);
            var clip = actTrack.CreateClip<CeremonyActClip>();
            clip.start = start; clip.duration = act.Length; clip.displayName = id;
            ((CeremonyActClip)clip.asset).actId = id;
            var shots = act.Shots;
            for (int k = 0; k < shots.Length; k++)
            {
                double s = start + shots[k].at, e = start + (k + 1 < shots.Length ? shots[k + 1].at : act.Length);
                var c = cmTrack.CreateClip<CinemachineShot>();
                c.start = s; c.duration = e - s; c.displayName = $"{id}: {shots[k].cam}";
                var shot = (CinemachineShot)c.asset;
                shot.VirtualCamera = new ExposedReference<CinemachineVirtualCameraBase> { exposedName = new PropertyName(shots[k].cam) };
                shot.DisplayName = shots[k].cam;
            }
            start += act.Length;
        }
        foreach (var tr in tl.GetOutputTracks())
        {
            if (!AssetDatabase.Contains(tr)) AssetDatabase.AddObjectToAsset(tr, tl);
            foreach (var c in tr.GetClips()) if (c.asset && !AssetDatabase.Contains(c.asset)) AssetDatabase.AddObjectToAsset(c.asset, tl);
        }
        EditorUtility.SetDirty(tl);
        return tl;
    }

    // =====================================================================================================
    // SCENE
    // =====================================================================================================
    static Texture2D flatTint;
    static int meshCount;

    static Material M(string name, string hex, float outline = 3f)
    {
        string p = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("TITC/Knight")); AssetDatabase.CreateAsset(m, p); }
        m.shader = Shader.Find("TITC/Knight");
        m.SetTexture("_BaseMap", flatTint);
        m.SetColor("_BaseColor", H(hex));
        m.SetFloat("_OutlineWidth", outline);
        m.SetFloat("_ShadeStrength", 0.25f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Unlit(string name, Color c, Texture tex = null)
    {
        string p = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", c);
        if (tex) m.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material ParticleMat(string name, Texture2D tex)
    {
        string p = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Tex(string name, int w, int h, Func<float, float, Color> f, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        string p = $"{TexDir}/{name}.asset";
        AssetDatabase.DeleteAsset(p);
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = wrap };
        var c = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
        t.SetPixels(c); t.Apply();
        AssetDatabase.CreateAsset(t, p);
        return t;
    }

    // mesh helpers (as in BuildHome): toon meshes with outline normals, merged per material
    static Mesh Box(Vector3 c, Vector3 s)
    {
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var src = tmp.GetComponent<MeshFilter>().sharedMesh;
        var m = new Mesh();
        var v = src.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = c + Vector3.Scale(v[i], s);
        m.vertices = v; m.normals = src.normals; m.uv = src.uv; m.triangles = src.triangles;
        UnityEngine.Object.DestroyImmediate(tmp);
        return m;
    }

    static Mesh Prim(PrimitiveType t, Vector3 c, Vector3 s)
    {
        var tmp = GameObject.CreatePrimitive(t);
        var src = tmp.GetComponent<MeshFilter>().sharedMesh;
        var m = new Mesh();
        var v = src.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = c + Vector3.Scale(v[i], s);
        m.vertices = v; m.normals = src.normals; m.uv = src.uv; m.triangles = src.triangles;
        UnityEngine.Object.DestroyImmediate(tmp);
        return m;
    }

    /// <summary>Revolve a (radius, y) profile; flat-shaded sides, caps at radius 0.</summary>
    static Mesh Lathe((float r, float y)[] prof, int segs, bool closed = false)
    {
        var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
        int n = prof.Length;
        int edges = closed ? n : n - 1;
        for (int e = 0; e < edges; e++)
        {
            var a = prof[e]; var b = prof[(e + 1) % n];
            for (int i = 0; i < segs; i++)
            {
                float t0 = 2 * Mathf.PI * i / segs, t1 = 2 * Mathf.PI * (i + 1) / segs;
                var p00 = new Vector3(Mathf.Cos(t0) * a.r, a.y, Mathf.Sin(t0) * a.r);
                var p01 = new Vector3(Mathf.Cos(t1) * a.r, a.y, Mathf.Sin(t1) * a.r);
                var p10 = new Vector3(Mathf.Cos(t0) * b.r, b.y, Mathf.Sin(t0) * b.r);
                var p11 = new Vector3(Mathf.Cos(t1) * b.r, b.y, Mathf.Sin(t1) * b.r);
                int k = verts.Count;
                verts.AddRange(new[] { p00, p01, p11, p10 });
                var nrm = Vector3.Cross(p01 - p00, p10 - p00);
                if (nrm.sqrMagnitude < 1e-10f) nrm = Vector3.Cross(p11 - p01, p00 - p01);
                nrm = nrm.normalized;
                // orient outward / upward
                // profiles are counter-clockwise in (r, y): the outward normal of an edge is (dy, -dr)
                var mid = (p00 + p11) * 0.5f;
                var radial = new Vector3(mid.x, 0, mid.z).normalized;
                var outward = radial * (b.y - a.y) + Vector3.up * -(b.r - a.r);
                if (Vector3.Dot(nrm, outward) < 0) { nrm = -nrm; tris.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
                else tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                norms.AddRange(new[] { nrm, nrm, nrm, nrm });
            }
        }
        var m = new Mesh { indexFormat = IndexFormat.UInt32 };
        m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
        m.uv = new Vector2[verts.Count];
        m.RecalculateBounds();
        return m;
    }

    /// <summary>Extruded 2D polygon (XY plane, convex-ish fan), thickness along Z.</summary>
    static Mesh Prism(Vector2[] poly, float depth)
    {
        var verts = new List<Vector3>(); var tris = new List<int>(); var norms = new List<Vector3>();
        int n = poly.Length;
        float hz = depth / 2;
        // front (-Z) and back (+Z) caps as fans around the centroid
        var cen = poly.Aggregate(Vector2.zero, (s, p) => s + p) / n;
        foreach (var (z, nz) in new[] { (-hz, -1f), (hz, 1f) })
        {
            int c = verts.Count;
            verts.Add(new Vector3(cen.x, cen.y, z)); norms.Add(new Vector3(0, 0, nz));
            for (int i = 0; i < n; i++) { verts.Add(new Vector3(poly[i].x, poly[i].y, z)); norms.Add(new Vector3(0, 0, nz)); }
            for (int i = 0; i < n; i++)
            {
                int a = c + 1 + i, b = c + 1 + (i + 1) % n;
                if (nz < 0) tris.AddRange(new[] { c, a, b }); else tris.AddRange(new[] { c, b, a });
            }
        }
        for (int i = 0; i < n; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % n];
            int k = verts.Count;
            var nrm = new Vector3(b.y - a.y, -(b.x - a.x), 0).normalized;
            verts.AddRange(new[] { new Vector3(a.x, a.y, -hz), new Vector3(b.x, b.y, -hz), new Vector3(b.x, b.y, hz), new Vector3(a.x, a.y, hz) });
            norms.AddRange(new[] { nrm, nrm, nrm, nrm });
            tris.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
        }
        var m = new Mesh();
        m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
        // make every triangle face along its normal
        var t = m.triangles; var v = m.vertices; var nn = m.normals;
        for (int i = 0; i < t.Length; i += 3)
        {
            var fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            if (Vector3.Dot(fn, nn[t[i]]) < 0) { (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); }
        }
        m.triangles = t;
        m.uv = new Vector2[verts.Count];
        m.RecalculateBounds();
        return m;
    }

    /// <summary>Collects parts per material and writes one merged, outline-baked mesh per material.</summary>
    class Batch
    {
        public readonly Dictionary<Material, List<CombineInstance>> parts = new Dictionary<Material, List<CombineInstance>>();
        public void Add(Mesh m, Material mat, Vector3 pos = default, Quaternion? rot = null)
        {
            if (!parts.TryGetValue(mat, out var l)) parts[mat] = l = new List<CombineInstance>();
            l.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(pos, rot ?? Quaternion.identity, Vector3.one) });
        }
        public void Box(Vector3 c, Vector3 size, Material mat, Quaternion? rot = null) => Add(BuildThroneRoom.Box(Vector3.zero, size), mat, c, rot);
        public void Flush(string name, Transform parent)
        {
            foreach (var kv in parts)
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                foreach (var ci in kv.Value) UnityEngine.Object.DestroyImmediate(ci.mesh);
                OutlineNormals.Bake(m);
                m.name = $"{name}_{kv.Key.name}";
                AssetDatabase.CreateAsset(m, $"{MeshDir}/{name}_{kv.Key.name}_{meshCount++}.asset");
                var go = new GameObject($"{name} {kv.Key.name}", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                go.isStatic = true;
            }
            parts.Clear();
        }
    }

    static GameObject Kit(string piece, Transform parent, Vector3 pos, float yaw)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/CastleKit/{piece}.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = !t.GetComponent<ParticleSystem>();
        return go;
    }

    static Transform Anchor(Transform parent, string name, Vector3 pos, float yaw = 0f)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        return t;
    }

    static string Scene()
    {
        if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir);
        Directory.CreateDirectory(MeshDir);
        AssetDatabase.Refresh();
        flatTint = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/FlatTint.asset");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- lighting (realtime only: warm sun, purple-ish ambient like the Home screen)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = H("b0a8dc"); RenderSettings.ambientEquatorColor = H("948cc0"); RenderSettings.ambientGroundColor = H("6c6794");
        RenderSettings.skybox = null; RenderSettings.fog = false;
        Lightmapping.lightingSettings = new LightingSettings { bakedGI = false, realtimeGI = false };
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 0.95f; sun.color = H("fff1dc"); sun.shadows = LightShadows.None;
        sun.transform.rotation = Quaternion.Euler(52f, -30f, 0f);

        // ---- materials
        var carpet = M("Carpet", "c92a3a"); var gold = M("Gold", "ffc83d"); var dais = M("Dais", "9c86d6"); var daisD = M("DaisDark", "7d68bf");
        var throneRed = M("ThroneRed", "c92a3a"); var bannerBlue = M("BannerBlue", "2e7bf0"); var wood = M("Wood", "b97a45"); var woodD = M("WoodDark", "7a4a26");
        var plaster = M("Plaster", "efe0bd", 0); var stone = M("Stone", "b5a99a"); var stoneD = M("StoneDark", "8e8274"); var grass = M("Grass", "6fc76a", 0);
        var grassD = M("GrassDark", "58a955", 0); var water = M("Water", "3f9be0", 0); var waterL = M("WaterFall", "8fd0ff", 0); var foam = M("Foam", "f4fbff");
        var dirt = M("Dirt", "a07850", 0); var roof = M("Roof", "c94a4a"); var sail = M("Sail", "f4ecd8"); var iron = M("Iron", "4a4858"); var rock = M("Rock", "9a9aa6");
        var black = Unlit("Black", H("050408"));
        var doorGlow = Unlit("DoorGlow", H("ffe9a8"));
        var root = new GameObject("Throne Room").transform;

        // ================= THRONE HALL (castle kit) =================
        var hall = Anchor(root, "Hall", Vector3.zero);
        for (float x = -10; x < 10; x += 4) for (float z = -24; z < 20; z += 4) Kit("Floor_Stone", hall, new Vector3(x, 0, z), 0);
        for (int row = 0; row < 2; row++)
        {
            float y = row * 3.5f;
            // front wall with the big doors (z = -16)
            Kit("Wall_Straight", hall, new Vector3(-9, y, -16), 0); Kit("Wall_Short", hall, new Vector3(-5, y, -16), 0);
            if (row == 0) Kit("Wall_Archway_Wide", hall, new Vector3(-3, y, -16), 0); else { Kit("Wall_Straight", hall, new Vector3(-3, y, -16), 0); Kit("Wall_Short", hall, new Vector3(1, y, -16), 0); }
            Kit("Wall_Short", hall, new Vector3(3, y, -16), 0); Kit("Wall_Straight", hall, new Vector3(5, y, -16), 0);
            // back wall (z = 18)
            for (int i = 0; i < 4; i++) Kit(row == 1 && i % 2 == 1 ? "Wall_Window" : "Wall_Straight", hall, new Vector3(-9 + i * 4, y, 18), 0);
            Kit("Wall_Short", hall, new Vector3(7, y, 18), 0);
            // side walls (x = ±9), running +Z
            foreach (float x in new[] { -9f, 9f })
            {
                for (int i = 0; i < 8; i++) Kit(row == 1 && i % 3 == 1 ? "Wall_Window" : "Wall_Straight", hall, new Vector3(x, y, -16 + i * 4), -90);
                Kit("Wall_Short", hall, new Vector3(x, y, 16), -90);
            }
            foreach (var (x, z) in new[] { (-9f, -16f), (9f, -16f), (-9f, 18f), (9f, 18f) }) Kit("Wall_CornerPost", hall, new Vector3(x, y, z), 0);
        }
        foreach (float x in new[] { -5.8f, 5.8f }) foreach (float z in new[] { -10f, -3.5f, 2.5f }) Kit("Pillar_Stone", hall, new Vector3(x, 0, z), 0);

        var hb = new Batch();
        // red carpet with gold trim
        hb.Box(new Vector3(0, 0.02f, -6.5f), new Vector3(2.6f, 0.04f, 35f), carpet);
        foreach (float x in new[] { -1.25f, 1.25f }) hb.Box(new Vector3(x, 0.03f, -6.5f), new Vector3(0.12f, 0.05f, 35f), gold);
        // dais
        hb.Box(new Vector3(0, 0.175f, 14.5f), new Vector3(7f, 0.35f, 7f), dais);
        hb.Box(new Vector3(0, 0.525f, 15.2f), new Vector3(5f, 0.35f, 5.6f), daisD);
        // the big throne (faces -Z)
        var tp = new Vector3(0, 0.7f, 15.2f);
        hb.Box(tp + new Vector3(0, 0.5f, 0), new Vector3(2.2f, 1.0f, 1.8f), throneRed);
        hb.Add(Prism(new[] { new Vector2(-1.1f, 0), new Vector2(1.1f, 0), new Vector2(1.1f, 3.4f), new Vector2(0, 4.3f), new Vector2(-1.1f, 3.4f) }, 0.4f), throneRed, tp + new Vector3(0, 0, 0.75f));
        foreach (float x in new[] { -1.0f, 1.0f }) hb.Box(tp + new Vector3(x, 1.3f, 0), new Vector3(0.32f, 0.6f, 1.6f), throneRed);
        hb.Box(tp + new Vector3(0, 1.02f, 0), new Vector3(2.3f, 0.14f, 1.9f), gold);
        hb.Add(Lathe(new[] { (0f, 0f), (0.26f, 0f), (0.26f, 0.3f), (0f, 0.42f) }, 12), gold, tp + new Vector3(0, 4.25f, 0.75f));
        foreach (float x in new[] { -1.0f, 1.0f }) hb.Add(Prim(PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.32f), gold, tp + new Vector3(x, 1.65f, -0.65f));
        // banners on the back wall + side walls
        var banner = new[] { new Vector2(-0.9f, 0), new Vector2(0.9f, 0), new Vector2(0.9f, -4f), new Vector2(0, -3.3f), new Vector2(-0.9f, -4f) };
        var emblem = new[] { new Vector2(0, 0.45f), new Vector2(0.32f, 0), new Vector2(0, -0.45f), new Vector2(-0.32f, 0) };
        foreach (float x in new[] { -4.5f, 4.5f })
        {
            hb.Add(Prism(banner, 0.06f), x < 0 ? carpet : bannerBlue, new Vector3(x, 6.6f, 17.6f));
            hb.Add(Prism(emblem, 0.05f), gold, new Vector3(x, 4.4f, 17.55f));
            hb.Box(new Vector3(x, 6.65f, 17.6f), new Vector3(2.1f, 0.14f, 0.14f), woodD);
        }
        foreach (float z in new[] { -12f, -6.5f, 6f })
            foreach (float x in new[] { -8.62f, 8.62f })
                hb.Add(Prism(banner, 0.06f), z > 0 ? bannerBlue : carpet, new Vector3(x, 6.4f, z), Quaternion.Euler(0, 90, 0));
        // the plaster panel for the executioner's shadow play (left wall)
        hb.Box(new Vector3(-8.6f, 2.8f, -8.2f), new Vector3(0.06f, 5.2f, 7.5f), plaster);
        hb.Flush("Hall", hall);

        // torches (kit sconces) + realtime point lights
        var fires = new List<Transform>(); var lights = new List<Light>();
        foreach (var (x, z, yaw) in new[] { (-8.65f, -12.5f, 90f), (-8.65f, -4f, 90f), (-8.65f, 4f, 90f), (-8.65f, 11f, 90f), (8.65f, -12.5f, -90f), (8.65f, -4f, -90f), (8.65f, 4f, -90f), (8.65f, 11f, -90f), (-6.5f, 17.65f, 180f), (6.5f, 17.65f, 180f) })
        {
            var s = Kit("Torch_Sconce", hall, new Vector3(x, 2.4f, z), yaw);
            foreach (var l in s.GetComponentsInChildren<Light>(true)) l.gameObject.SetActive(false);
            var fl = s.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Fire");
            if (fl) { fires.Add(fl); foreach (var t in fl.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false; }
            if (lights.Count < 8)
            {
                var l = new GameObject("TorchLight").AddComponent<Light>();
                l.transform.SetParent(s.transform, false);
                l.transform.localPosition = new Vector3(0, 0.5f, 0.6f);
                l.type = LightType.Point; l.range = 9f; l.intensity = 1.6f; l.color = H("ffb35a"); l.shadows = LightShadows.None;
                lights.Add(l);
            }
        }
        var shadowLight = new GameObject("ShadowLight").AddComponent<Light>();
        shadowLight.transform.SetParent(hall, false);
        shadowLight.transform.position = new Vector3(-5.5f, 2.5f, -8.2f);
        shadowLight.type = LightType.Point; shadowLight.range = 7f; shadowLight.intensity = 2.2f; shadowLight.color = H("ffc070"); shadowLight.shadows = LightShadows.None;

        // the big doors (hinges at the edges of the 4 m opening) + daylight beyond
        Transform Leaf(string n, float hingeX, float dir)
        {
            var hinge = Anchor(hall, n, new Vector3(hingeX, 0, -16.1f));
            var go = new GameObject(n + " Planks", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(hinge, false);
            var b = new Batch();
            b.Box(new Vector3(dir * 1f, 1.5f, 0), new Vector3(2f, 3f, 0.18f), woodD);
            foreach (float y in new[] { 0.6f, 1.5f, 2.4f }) b.Box(new Vector3(dir * 1f, y, -0.1f), new Vector3(1.9f, 0.16f, 0.05f), iron);
            b.Box(new Vector3(dir * 1.6f, 1.4f, -0.14f), new Vector3(0.18f, 0.18f, 0.06f), gold);
            UnityEngine.Object.DestroyImmediate(go);
            b.Flush(n, hinge);
            foreach (Transform t in hinge) t.gameObject.isStatic = false;
            return hinge;
        }
        var doorL = Leaf("DoorLeft", -2f, 1f);
        var doorR = Leaf("DoorRight", 2f, -1f);
        var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = "Daylight"; glow.transform.SetParent(hall, false);
        UnityEngine.Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.transform.SetPositionAndRotation(new Vector3(0, 3, -24f), Quaternion.identity);
        glow.transform.localScale = new Vector3(20, 10, 1);
        glow.GetComponent<MeshRenderer>().sharedMaterial = doorGlow;

        // anchors
        var throne = Anchor(hall, "Throne", tp, 180);
        var seat = Anchor(hall, "ThroneSeat", tp + new Vector3(0, 1.0f, -0.25f), 180);
        var walkStart = Anchor(hall, "WalkStart", new Vector3(0, 0, -18.5f), 0);
        var walkEnd = Anchor(hall, "WalkEnd", new Vector3(0, 0, 10.4f), 0);
        var kneel = new List<Transform>();
        float[] kz = { 8.6f, 6.5f, 4.4f, 2.3f, 0.2f };
        foreach (float z in kz) foreach (float x in new[] { -2.3f, 2.3f }) kneel.Add(Anchor(hall, "Kneel", new Vector3(x, 0, z), x < 0 ? 90 : -90));
        var advisors = new[] { Anchor(hall, "Advisor", new Vector3(-2.2f, 0.7f, 14.4f), 180), Anchor(hall, "Advisor", new Vector3(2.2f, 0.7f, 14.4f), 180) };
        var guards = new List<Transform>();
        foreach (var (x, z) in new[] { (4.3f, 12.4f), (5.7f, 11.9f), (7.0f, 11.3f), (4.6f, 10.3f) })
            foreach (float sx in new[] { -1f, 1f }) guards.Add(Anchor(hall, "Guard", new Vector3(sx * x, 0, z), 180 + sx * 30));
        var hallStage = Anchor(hall, "HallStage", new Vector3(0, 0, 5.5f), 180);
        var shadowWall = Anchor(hall, "ShadowWall", new Vector3(-8.57f, 0, -8.2f), 90);

        // dungeon darkness (far below the hall)
        var dark = Anchor(root, "DarkStage", new Vector3(0, -40, 0), 180);
        var db = new Batch();
        db.Box(new Vector3(0, -40, 2.5f), new Vector3(40, 30, 1), black);
        db.Box(new Vector3(0, -40.6f, 0), new Vector3(40, 1, 30), black);
        db.Flush("Dark", root);

        // ================= CASTLE WALL, MOAT, COURTYARD (x ≈ 100) =================
        var ow = Anchor(root, "WallSet", Vector3.zero);
        var wb = new Batch();
        wb.Box(new Vector3(100, -0.1f, 18), new Vector3(70, 0.2f, 33), grass);
        wb.Box(new Vector3(100, 4, 0), new Vector3(64, 8, 3), stone);
        for (float y = 1.4f; y < 8f; y += 1.4f) wb.Box(new Vector3(100, y, -1.52f), new Vector3(64, 0.08f, 0.05f), stoneD);
        wb.Box(new Vector3(100, 8.175f, -1.3f), new Vector3(16, 0.35f, 0.4f), stoneD);       // low parapet (where the losers stand)
        for (float x = 70f; x <= 130f; x += 2f) if (Mathf.Abs(x - 100f) > 8.5f) wb.Box(new Vector3(x, 8.5f, -1.2f), new Vector3(1.1f, 1.0f, 0.6f), stone);
        foreach (float x in new[] { 68f, 132f })
        {
            wb.Add(Lathe(new[] { (3.4f, 0f), (3.4f, 12f), (3.8f, 12f), (3.8f, 13f), (0f, 13f) }, 20), stone, new Vector3(x, 0, 0));
            wb.Add(Lathe(new[] { (4.0f, 0f), (0f, 4.5f) }, 20), roof, new Vector3(x, 13f, 0));
        }
        wb.Box(new Vector3(100, 0.2f, -7.75f), new Vector3(110, 0.4f, 12.5f), water);
        wb.Box(new Vector3(100, 0.5f, -28f), new Vector3(110, 1f, 28f), grass);
        for (int i = 0; i < 8; i++) wb.Add(Prim(PrimitiveType.Sphere, Vector3.zero, new Vector3(2.2f, 1.6f, 2.2f)), grassD, new Vector3(76 + i * 7.3f, 1f, -18f - (i % 3) * 4f));
        // courtyard props: hay and barrels
        foreach (var (x, z) in new[] { (88f, 16f), (113f, 14f), (92f, 24f) }) wb.Add(Prim(PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.6f, 0.6f, 1.6f)), M("Hay", "e9c45a"), new Vector3(x, 0.6f, z));
        wb.Flush("Wall", ow);
        var wallStage = Anchor(ow, "WallStage", new Vector3(100, 8.35f, -1.3f), 180);
        var moat = Anchor(ow, "Moat", new Vector3(100, 0.4f, -7.5f), 180);
        var courtyard = Anchor(ow, "Courtyard", new Vector3(100, 0, 10f), 180);

        // ================= RIVER + WATERFALL (x ≈ 200) =================
        var rv = Anchor(root, "RiverSet", Vector3.zero);
        var rb = new Batch();
        foreach (var (x0, x1) in new[] { (170f, 194f), (206f, 230f) }) { rb.Box(new Vector3((x0 + x1) / 2, 3.9f, 20), new Vector3(x1 - x0, 7.8f, 40), stone); rb.Box(new Vector3((x0 + x1) / 2, 7.95f, 20), new Vector3(x1 - x0, 0.3f, 40), grass); }
        rb.Box(new Vector3(200, 3.7f, 20), new Vector3(12, 7.4f, 40), stoneD);
        rb.Box(new Vector3(200, 7.55f, 20), new Vector3(12, 0.3f, 40), water);
        rb.Box(new Vector3(200, 4.05f, -0.25f), new Vector3(12, 7.3f, 0.5f), waterL);
        for (int i = 0; i < 6; i++) rb.Box(new Vector3(195 + i * 2f, 4.2f, -0.52f), new Vector3(0.25f, 6.6f, 0.05f), foam);
        rb.Box(new Vector3(200, 0.2f, -9), new Vector3(60, 0.4f, 18), water);
        rb.Box(new Vector3(200, 0.5f, -32), new Vector3(80, 1f, 28), grass);
        foreach (float x in new[] { 160f, 240f }) rb.Box(new Vector3(x, 0.5f, -9), new Vector3(20, 1f, 18), grass);
        for (int i = 0; i < 7; i++) rb.Add(Prim(PrimitiveType.Sphere, Vector3.zero, new Vector3(1.4f, 0.9f, 1.4f)), foam, new Vector3(195 + i * 1.7f, 0.45f, -0.9f - (i % 2) * 0.6f));
        foreach (var (x, y) in new[] { (197f, 4f), (203.5f, 3.2f) }) rb.Add(Prim(PrimitiveType.Sphere, Vector3.zero, new Vector3(1.4f, 1.1f, 1.2f)), rock, new Vector3(x, y, -0.7f));
        for (int i = 0; i < 6; i++) rb.Add(Prim(PrimitiveType.Sphere, Vector3.zero, new Vector3(2.4f, 2f, 2.4f)), grassD, new Vector3(176 + i * 9.5f, 2f, -22f - (i % 2) * 3f));
        rb.Flush("River", rv);
        var riverStage = Anchor(rv, "RiverStage", new Vector3(200, 7.45f, 12f), 180);
        var fallsBase = Anchor(rv, "FallsBase", new Vector3(200, 0.4f, -3.5f), 180);
        var dunkStage = Anchor(rv, "DunkStage", new Vector3(200, 1.0f, -19.2f), 0);

        // ================= BEAR PIT (x ≈ -60) =================
        var pit = Anchor(root, "PitSet", Vector3.zero);
        var pb = new Batch();
        var pc = new Vector3(-60, 0, 0);
        pb.Add(Lathe(new[] { (6.6f, 0f), (0f, 0f) }, 32), dirt, pc);
        pb.Add(Lathe(new[] { (7.4f, 4f), (6.6f, 4f), (6.6f, 0f) }, 32), stone, pc);
        pb.Add(Lathe(new[] { (18f, 0f), (18f, 4f), (7.4f, 4f) }, 32), grass, pc);
        for (int i = 0; i < 4; i++) pb.Add(Prim(PrimitiveType.Sphere, Vector3.zero, new Vector3(1.1f, 0.4f, 0.7f)), M("Bone", "f4ecd8"), pc + Quaternion.Euler(0, i * 83f, 0) * new Vector3(5.4f, 0.15f, 0));
        pb.Flush("Pit", pit);
        var pitStage = Anchor(pit, "PitStage", pc, 0);

        // ================= ROYAL GALLEON (x ≈ 300, for the future map) =================
        var gal = Anchor(root, "GalleonSet", Vector3.zero);
        var gb = new Batch();
        gb.Box(new Vector3(300, -0.5f, -10), new Vector3(110, 1f, 110), water);
        gb.Box(new Vector3(300, 1.5f, 0), new Vector3(16, 3, 5.2f), wood);
        gb.Add(Prism(new[] { new Vector2(0, 0), new Vector2(4, 1.5f), new Vector2(0, 3) }, 5.2f), wood, new Vector3(308, 0, 0), Quaternion.Euler(0, 0, 0));
        gb.Box(new Vector3(300, 3.02f, 0), new Vector3(16, 0.05f, 5.2f), M("Deck", "d9a066"));
        foreach (float z in new[] { -2.5f, 2.5f }) gb.Box(new Vector3(300, 3.4f, z), new Vector3(16, 0.8f, 0.2f), woodD);
        gb.Add(Prim(PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.4f, 5f, 0.4f)), woodD, new Vector3(300, 8f, 0.8f));
        gb.Box(new Vector3(300, 9f, 0.8f), new Vector3(6f, 4.4f, 0.1f), sail);
        gb.Box(new Vector3(300, 12.8f, 0.8f), new Vector3(1.4f, 0.9f, 0.05f), M("Flag", "1a1726"));
        gb.Box(new Vector3(300, 3.06f, -4.8f), new Vector3(0.8f, 0.12f, 4.8f), woodD);
        gb.Flush("Galleon", gal);
        var galleonStage = Anchor(gal, "GalleonStage", new Vector3(300, 3.08f, -2.0f), 180);

        // ================= sky clouds (reuse the Home cumulus meshes) =================
        var cloudMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Home/Cloud.mat");
        var cloudMeshes = Directory.GetFiles("Assets/Models/Home", "Cloud_*.asset").Select(p => AssetDatabase.LoadAssetAtPath<Mesh>(p.Replace('\\', '/'))).Where(m => m).ToList();
        var sky = Anchor(root, "Clouds", Vector3.zero);
        var cloudSpots = new[] { (90f, 24f, -55f), (112f, 30f, -60f), (78f, 18f, -48f), (125f, 36f, 40f), (145f, 40f, 48f), (105f, 26f, 55f), (210f, 20f, -50f), (185f, 16f, -45f), (310f, 14f, -50f), (-60f, 16f, 40f) };
        for (int i = 0; i < cloudSpots.Length && cloudMeshes.Count > 0; i++)
        {
            var c = new GameObject("Cloud", typeof(MeshFilter), typeof(MeshRenderer));
            c.transform.SetParent(sky, false);
            c.transform.position = new Vector3(cloudSpots[i].Item1, cloudSpots[i].Item2, cloudSpots[i].Item3);
            c.transform.localScale = Vector3.one * (2.2f + (i % 3) * 0.5f);
            c.GetComponent<MeshFilter>().sharedMesh = cloudMeshes[i % cloudMeshes.Count];
            c.GetComponent<MeshRenderer>().sharedMaterial = cloudMat;
            c.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ================= runtime materials / textures =================
        var propToon = M("PropToon", "ffffff");
        var propUnlit = Unlit("PropGlow", Color.white);
        var dot = Tex("Dot", 64, 64, (u, v) => { float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f; return new Color(1, 1, 1, Mathf.Clamp01((1f - d) * 3f)); });
        var star = Tex("Star", 64, 64, (u, v) =>
        {
            var p = new Vector2(u - 0.5f, v - 0.5f); float a = Mathf.Atan2(p.y, p.x); float r = 0.28f + 0.2f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f)), 3f);
            return new Color(1, 1, 1, Mathf.Clamp01((r - p.magnitude) * 30f));
        });
        var square = Tex("Square", 16, 16, (u, v) => Color.white);
        var feather = Tex("Feather", 64, 32, (u, v) => { float d = new Vector2((u - 0.5f) * 2f, (v - 0.5f) * 4f).magnitude; return new Color(1, 1, 1, Mathf.Clamp01((1f - d) * 4f)); });
        var chainTex = Tex("Chain", 32, 16, (u, v) => { float ring = Mathf.Abs(new Vector2((u - 0.5f) * 1.2f, (v - 0.5f) * 2f).magnitude - 0.55f); return Color.Lerp(H("8a8a9a"), H("2b2a36"), Mathf.Clamp01(ring * 5f)); }, TextureWrapMode.Repeat);
        var chainMat = Unlit("Chain", Color.white, chainTex);
        chainMat.SetTextureScale("_BaseMap", new Vector2(1, 1));

        // ================= cameras =================
        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = H("6fb6f2"); cam.farClipPlane = 260; cam.nearClipPlane = 0.1f;
        camGo.AddComponent<UniversalAdditionalCameraData>();
        var brain = camGo.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        CinemachineCamera Cm(string n, int prio)
        {
            var go = new GameObject(n);
            go.transform.SetParent(root, false);
            var c = go.AddComponent<CinemachineCamera>();
            c.Priority = prio;
            var lens = c.Lens; lens.FieldOfView = 40f; lens.NearClipPlane = 0.1f; lens.FarClipPlane = 260f; c.Lens = lens;
            return c;
        }
        var camA = Cm("CamA", 0); var camB = Cm("CamB", 0); var camC = Cm("CamC", 0); var camMenu = Cm("CamMenu", 10);
        camMenu.transform.SetPositionAndRotation(new Vector3(4.2f, 4.9f, -1.3f), Quaternion.LookRotation(new Vector3(-4.2f, -2.8f, 10f)));
        camA.transform.SetPositionAndRotation(new Vector3(0, 1.4f, -6.5f), Quaternion.LookRotation(new Vector3(0, 0.1f, -1f)));
        camGo.transform.SetPositionAndRotation(camA.transform.position, camA.transform.rotation);

        // ================= director =================
        var dirGo = new GameObject("CeremonyDirector");
        var pd = dirGo.AddComponent<PlayableDirector>();
        pd.playOnAwake = false; pd.timeUpdateMode = DirectorUpdateMode.GameTime;
        dirGo.AddComponent<Sfx>().common = AssetDatabase.LoadAssetAtPath<SoundSet>(CerDir + "/Sounds/CommonSounds.asset");
        var fx = dirGo.AddComponent<CeremonyFX>();
        fx.dotMat = ParticleMat("FX_Dot", dot); fx.starMat = ParticleMat("FX_Star", star); fx.squareMat = ParticleMat("FX_Square", square); fx.featherMat = ParticleMat("FX_Feather", feather);
        var cd = dirGo.AddComponent<CeremonyDirector>();
        cd.library = AssetDatabase.LoadAssetAtPath<JudgmentLibrary>(ResDir + "/JudgmentLibrary.asset");
        cd.knightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/SalletKnight.prefab");
        cd.propMaterial = propToon; cd.unlitMaterial = propUnlit; cd.chainMaterial = chainMat;
        cd.playable = pd; cd.brain = brain; cd.camA = camA; cd.camB = camB; cd.camC = camC; cd.camMenu = camMenu;
        cd.doorLeft = doorL; cd.doorRight = doorR; cd.torchLights = lights.ToArray(); cd.torchFires = fires.ToArray();
        cd.throne = throne; cd.throneSeat = seat; cd.walkStart = walkStart; cd.walkEnd = walkEnd;
        cd.kneelSpots = kneel.ToArray(); cd.advisorSlots = advisors; cd.guardSlots = guards.ToArray();
        cd.hallStage = hallStage; cd.shadowWall = shadowWall; cd.darkStage = dark;
        cd.wallStage = wallStage; cd.moat = moat; cd.courtyard = courtyard; cd.riverStage = riverStage; cd.fallsBase = fallsBase; cd.dunkStage = dunkStage;
        cd.pitStage = pitStage; cd.galleonStage = galleonStage; cd.sun = sun;
        cd.propsRoot = Anchor(root, "Props", Vector3.zero);

        EditorSceneManager.SaveScene(scene, ScenePath);
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        return $"scene saved: {ScenePath}; build scenes: {string.Join(", ", EditorBuildSettings.scenes.Select(s => Path.GetFileNameWithoutExtension(s.path)))}";
    }
}
