using UnityEngine;

/// <summary>
/// Points a guard's pike from its (animated) hand at a target, with the tip <see cref="pen"/> metres past the target
/// along <see cref="dir"/>. Applied in LateUpdate so it wins over the Attack clip's arm swing.
/// <see cref="blend"/> fades between the animated hold (0) and the aimed pose (1).
/// </summary>
public class PikeAimer : MonoBehaviour
{
    public Transform pike;
    public Vector3 target, dir;
    public float pen, blend;
    public bool active;

    Vector3 lp0; Quaternion lr0;
    Vector3 axisL, tipL;
    float scale;

    public void Setup(Transform p)
    {
        pike = p;
        lp0 = p.localPosition; lr0 = p.localRotation;
        var r0 = p.rotation;
        axisL = Quaternion.Inverse(r0) * Vector3.up;                 // the pike's own axis (it is held upright)
        var mf = p.GetComponent<MeshFilter>();
        var b = mf.sharedMesh.bounds;
        var ax = new Vector3(Mathf.Abs(axisL.x), Mathf.Abs(axisL.y), Mathf.Abs(axisL.z));
        tipL = b.center + axisL * Vector3.Dot(b.extents, ax);
        scale = p.lossyScale.x;
    }

    public void Release()
    {
        active = false;
        if (pike) { pike.localPosition = lp0; pike.localRotation = lr0; }
    }

    void LateUpdate()
    {
        if (!active || !pike) return;
        pike.localPosition = lp0; pike.localRotation = lr0;          // animated hold pose this frame
        var held = pike.rotation; var heldPos = pike.position;
        var hand = pike.parent.position;
        var tip = target + dir * pen;
        var d = (tip - hand).normalized;
        var rot = Quaternion.FromToRotation(held * axisL, d) * held;
        var pos = tip - rot * (tipL * scale);
        pike.SetPositionAndRotation(Vector3.Lerp(heldPos, pos, blend), Quaternion.Slerp(held, rot, blend));
    }
}
