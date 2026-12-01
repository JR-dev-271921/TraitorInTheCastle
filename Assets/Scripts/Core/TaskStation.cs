using UnityEngine;

/// <summary>Which mini-game a chore opens.</summary>
public enum MiniGameKind { Placeholder, StirStew, SharpenSword, RingBells }

/// <summary>A place in the castle where a chore is done.</summary>
public class TaskStation : MonoBehaviour
{
    public string choreName = "Chore";
    public string roomName = "Room";
    public MiniGameKind kind = MiniGameKind.Placeholder;
    [Tooltip("Verb shown in the placeholder mini-game, e.g. 'Tap to feed the horses'.")]
    public string placeholderAction = "Tap to work";
    public Transform standPoint;

    public Vector3 StandPosition => standPoint ? standPoint.position : transform.position;
    public string Label => $"{choreName} ({roomName})";
}
