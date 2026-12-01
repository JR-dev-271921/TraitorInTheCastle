using UnityEngine;

/// <summary>Keeps a world-space label facing the camera.</summary>
public class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam) transform.rotation = cam.transform.rotation;
    }
}
