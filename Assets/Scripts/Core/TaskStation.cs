using UnityEngine;

/// <summary>Which mini-game a chore opens.</summary>
public enum MiniGameKind
{
    Placeholder, StirStew, SharpenSword, RingBells,
    Chandelier, CopyScroll, CountCoins, PumpBellows, OilChains,
    WaterHerbs, NailHorseshoe, RaisePortcullis, RaiseBanner, DrawWater
}

/// <summary>A place in the castle where a chore is done.</summary>
public class TaskStation : MonoBehaviour
{
    public string choreName = "Chore";
    public string roomName = "Room";
    public MiniGameKind kind = MiniGameKind.Placeholder;
    public string placeholderAction = "Tap to work";
    public Transform standPoint;
    [Tooltip("Set for VISIBLE tasks: others can watch it happen, which proves the doer is loyal.")]
    public VisualTask visual;

    public bool IsVisual => visual != null;
    public Vector3 StandPosition => standPoint ? standPoint.position : transform.position;
    public string Label => $"{choreName} ({roomName})";
}
