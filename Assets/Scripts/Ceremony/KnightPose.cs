using UnityEngine;

/// <summary>
/// Procedural pose layer on top of the Sallet Knight's clips (applied in LateUpdate, after the Animator):
/// kneeling, begging arms, lean, cartoon squash-and-stretch, dizzy spin with the KO stars, hiding.
/// Used by the Victory Ceremony, where the knight needs poses the clip set doesn't have.
/// </summary>
[DefaultExecutionOrder(100)]
public class KnightPose : MonoBehaviour
{
    [Range(0, 1)] public float kneel;
    [Range(0, 1)] public float beg;
    [Tooltip("Forward lean of the whole knight in degrees (negative = back).")]
    public float lean;
    [Tooltip("Sideways tilt in degrees.")]
    public float roll;
    public float spin;
    public Vector3 stretch = Vector3.one;
    public float lift;
    public bool dizzy;
    public bool hidden;
    [Range(0, 1)] public float armsUp;

    Transform model, hips, legL, legR, armL, armR, spine, starsBone;
    GameObject stars;
    Vector3 modelScale, modelPos;
    Renderer[] renderers;
    bool wasHidden;
    float starSpin;

    void Awake()
    {
        model = transform.Find("Model");
        if (!model) model = transform;
        modelScale = model.localScale;
        modelPos = model.localPosition;
        hips = Find("Hips"); legL = Find("Leg.L"); legR = Find("Leg.R"); armL = Find("Arm.L"); armR = Find("Arm.R");
        spine = Find("Spine"); starsBone = Find("Stars");
        var ka = GetComponent<KnightAnimator>();
        stars = ka ? ka.stars : null;
    }

    Transform Find(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    public void ResetPose()
    {
        kneel = beg = lean = roll = spin = lift = armsUp = 0f;
        stretch = Vector3.one;
        dizzy = hidden = false;
    }

    void LateUpdate()
    {
        if (!model) return;
        model.localScale = Vector3.Scale(modelScale, stretch);
        model.localRotation = Quaternion.Euler(lean, spin, roll);
        // kneel: drop the hips, fold the stubby legs back under the knight
        float drop = kneel * 0.17f;
        model.localPosition = modelPos + Vector3.up * (lift - drop * modelScale.y * stretch.y);
        var right = model.right;
        if (kneel > 0f)
        {
            if (legL) legL.rotation = Quaternion.AngleAxis(-85f * kneel, right) * legL.rotation;
            if (legR) legR.rotation = Quaternion.AngleAxis(-85f * kneel, right) * legR.rotation;
            if (spine) spine.rotation = Quaternion.AngleAxis(8f * kneel, right) * spine.rotation;
        }
        if (beg > 0f)
        {
            float wob = Mathf.Sin(Time.time * 14f) * 6f * beg;
            if (armL) armL.rotation = Quaternion.AngleAxis(-70f * beg + wob, right) * Quaternion.AngleAxis(25f * beg, model.forward) * armL.rotation;
            if (armR) armR.rotation = Quaternion.AngleAxis(-70f * beg + wob, right) * Quaternion.AngleAxis(-25f * beg, model.forward) * armR.rotation;
        }
        if (armsUp > 0f)
        {
            if (armL) armL.rotation = Quaternion.AngleAxis(-120f * armsUp, right) * armL.rotation;
            if (armR) armR.rotation = Quaternion.AngleAxis(-120f * armsUp, right) * armR.rotation;
        }
        if (stars && dizzy)
        {
            stars.SetActive(true);
            starSpin += Time.deltaTime * 360f;
            if (starsBone) starsBone.localRotation = Quaternion.Euler(0, starSpin, 0);
        }
        if (hidden != wasHidden)
        {
            renderers ??= GetComponentsInChildren<Renderer>(true);
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = !hidden;
            wasHidden = hidden;
        }
    }
}
