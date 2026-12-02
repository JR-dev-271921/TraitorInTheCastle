using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Timeline;

/// <summary>Every judgment + the shared ceremony assets (Resources/Ceremony/JudgmentLibrary).</summary>
[CreateAssetMenu(menuName = "Traitor in the Castle/Judgment Library", fileName = "JudgmentLibrary")]
public class JudgmentLibrary : ScriptableObject
{
    public List<JudgmentDefinition> judgments = new List<JudgmentDefinition>();
    [Tooltip("Doors burst open → Walk of Doom → crown.")]
    public TimelineAsset ceremonyTimeline;
    public SoundSet commonSounds;

    static JudgmentLibrary cached;
    public static JudgmentLibrary Load() => cached ? cached : (cached = Resources.Load<JudgmentLibrary>("Ceremony/JudgmentLibrary"));

    public JudgmentDefinition Get(string id) => judgments.FirstOrDefault(j => j && j.id == id);

    /// <summary>Judgments usable on this map, in menu order (Free, Paid, Legendary).</summary>
    public IEnumerable<JudgmentDefinition> ForMap(string map) => judgments.Where(j => j && j.AvailableOn(map)).OrderBy(j => (int)j.tier);
}

/// <summary>Who owns which judgment. Free ones belong to everyone; Paid/Legendary are shop placeholders for the player.</summary>
public static class JudgmentOwnership
{
    const string Key = "TITC.Judgment.Owned.";
    /// <summary>Development: unlock everything (debug menu).</summary>
    public static bool UnlockAll
    {
        get => PlayerPrefs.GetInt(Key + "*", 0) == 1;
        set { PlayerPrefs.SetInt(Key + "*", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool Owns(CeremonyKnight k, JudgmentDefinition j)
    {
        if (j == null) return false;
        if (j.tier == JudgmentTier.Free) return true;
        if (k == null || k.isPlayer) return UnlockAll || PlayerPrefs.GetInt(Key + j.id, 0) == 1;
        // Bots: a stable pseudo-random collection (about half the paid ones, a quarter of the legendary ones).
        int h = Hash(k.name + "/" + j.id);
        return j.tier == JudgmentTier.Paid ? h % 2 == 0 : h % 4 == 0;
    }

    static int Hash(string s) { unchecked { int h = 23; foreach (char c in s) h = h * 31 + c; return h & 0x7fffffff; } }
}
