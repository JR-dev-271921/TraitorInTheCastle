using UnityEngine;
using UnityEngine.AI;

/// <summary>Named area of the castle (rooms, corridors, secret passage).</summary>
public class Room : MonoBehaviour
{
    public string roomName = "Room";
    public Vector3 size = new Vector3(10, 3, 10);
    /// <summary>Main rooms are places bots like to wander to.</summary>
    public bool isMainRoom = true;

    public bool ContainsXZ(Vector3 p)
    {
        var c = transform.position;
        return Mathf.Abs(p.x - c.x) <= size.x * 0.5f && Mathf.Abs(p.z - c.z) <= size.z * 0.5f;
    }

    public bool RandomPoint(out Vector3 point)
    {
        for (int i = 0; i < 10; i++)
        {
            var c = transform.position;
            var p = c + new Vector3(Random.Range(-size.x * 0.5f + 1.5f, size.x * 0.5f - 1.5f), 0,
                                    Random.Range(-size.z * 0.5f + 1.5f, size.z * 0.5f - 1.5f));
            if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) { point = hit.position; return true; }
        }
        point = transform.position;
        return false;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = isMainRoom ? new Color(1, 0.8f, 0.2f, 0.4f) : new Color(0.6f, 0.2f, 1f, 0.4f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * size.y * 0.5f, size);
    }
}
