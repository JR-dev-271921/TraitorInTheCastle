using UnityEngine;

/// <summary>
/// The Sallet Knight's world size. In the castle the knight is 1.1 m to the helmet top (art pass: matches the 1 m knight
/// of the concept sheets, slightly bigger to read on phones). Staged scenes built around the old 1.92 m knight
/// (Home / Lobby menus, the Throne Room ceremony) enlarge the visual model with <see cref="Enlarge"/>.
/// </summary>
public static class KnightSize
{
    public const float Height = 1.1f;
    public const float OldHeight = 1.92f;
    /// <summary>Scale that makes a 1.1 m knight look like the old 1.92 m one.</summary>
    public const float StagedScale = OldHeight / Height;

    /// <summary>Scale a knight's visual model (the "Model" child), leaving the root, colliders and labels alone.</summary>
    public static void Enlarge(GameObject knight, float k = StagedScale)
    {
        var m = knight ? knight.transform.Find("Model") : null;
        if (m) m.localScale *= k;
    }
}
