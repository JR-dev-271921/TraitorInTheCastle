using System.Collections.Generic;
using UnityEngine;

/// <summary>Named sounds (several variations each). Placeholder clips are synthesised by AgentScripts/BuildThroneRoom.cs.</summary>
[CreateAssetMenu(menuName = "Traitor in the Castle/Sound Set", fileName = "Sounds")]
public class SoundSet : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string key;
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 1f;
        public float pitchJitter = 0.06f;
    }

    public List<Entry> entries = new List<Entry>();

    public Entry Find(string key)
    {
        foreach (var e in entries) if (e.key == key && e.clips != null && e.clips.Length > 0) return e;
        return null;
    }
}
