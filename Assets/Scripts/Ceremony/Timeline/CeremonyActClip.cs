using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>
/// A Timeline clip that drives one ceremony act (doors, Walk of Doom, crown, or a judgment) by its id.
/// The act is evaluated from the clip's local time, so the animation follows Timeline (scrubbing, pausing).
/// </summary>
[System.Serializable]
public class CeremonyActClip : PlayableAsset, ITimelineClipAsset
{
    public string actId;
    public ClipCaps clipCaps => ClipCaps.None;

    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
    {
        var p = ScriptPlayable<CeremonyActBehaviour>.Create(graph);
        p.GetBehaviour().actId = actId;
        return p;
    }
}

public class CeremonyActBehaviour : PlayableBehaviour
{
    public string actId;

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        if (!Application.isPlaying || CeremonyDirector.I == null) return;
        CeremonyDirector.I.EvaluateAct(actId, (float)playable.GetTime(), (float)playable.GetDuration());
    }

    public override void OnBehaviourPause(Playable playable, FrameData info)
    {
        if (!Application.isPlaying || CeremonyDirector.I == null) return;
        // Paused because the clip ended (not because the graph is being torn down mid-clip).
        if (playable.GetTime() >= playable.GetDuration() - 0.05f || info.effectivePlayState == PlayState.Paused)
            CeremonyDirector.I.EndAct(actId);
    }
}
