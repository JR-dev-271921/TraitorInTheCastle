using UnityEngine;
using UnityEngine.Timeline;

public enum JudgmentTier { Free, Paid, Legendary }
public enum ShopCurrency { Coins, Gems }

/// <summary>
/// One punishment the King can pass at the Victory Ceremony. All judgments are cartoon slapstick (no blood, no gore).
/// The Timeline holds a <see cref="CeremonyActClip"/> (the code-driven animation, by <see cref="actId"/>) plus the
/// Cinemachine shots; the sound set holds the judgment's own sounds (falls back to the common ceremony set).
/// New judgments: add an act class (see CeremonyActs), then a definition + timeline (AgentScripts/BuildThroneRoom.cs).
/// </summary>
[CreateAssetMenu(menuName = "Traitor in the Castle/Judgment", fileName = "Judgment")]
public class JudgmentDefinition : ScriptableObject
{
    public string id;
    public string displayName;
    public Sprite icon;
    [TextArea(2, 4)] public string description;
    public JudgmentTier tier;
    [Tooltip("Shop price placeholder (no real purchases yet).")]
    public int price;
    public ShopCurrency currency;
    [Tooltip("Maps this judgment can be used on. Empty = every map (e.g. Walk the Plank: RoyalGalleon only).")]
    public string[] maps = new string[0];
    public TimelineAsset timeline;
    public SoundSet sounds;
    [Tooltip("Code-driven animation played by the timeline's CeremonyActClip.")]
    public string actId;

    public bool AvailableOn(string map) => maps == null || maps.Length == 0 || System.Array.IndexOf(maps, map) >= 0;
    public float Duration => timeline ? (float)timeline.duration : 7f;
}
