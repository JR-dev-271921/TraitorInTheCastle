using UnityEngine.Timeline;

/// <summary>Timeline track whose clips run code-driven ceremony acts (see <see cref="CeremonyActClip"/>).</summary>
[TrackColor(0.95f, 0.66f, 0.13f)]
[TrackClipType(typeof(CeremonyActClip))]
public class CeremonyActTrack : TrackAsset { }
