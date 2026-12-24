using UnityEngine;

public static class WaitingTexture
{
    public static void Draw(Vector2 position, int size = 0)
    {
        if (size <= 0)
            size = 32;
        else
            size = Mathf.Clamp(size, 1, 32);

        // Spin about the texture's centre: the pivot in top-level GUI units (inside any groups), rotated after
        // the current matrix so it also spins in place under the mobile menu scale.
        Vector2 pivot = GUITools.ToTopLevel(new Rect(position.x, position.y, 0, 0)).position;
        Matrix4x4 prev = GUI.matrix;
        GUI.matrix = prev * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, Angle), Vector3.one) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        GUI.DrawTexture(new Rect(position.x - size * 0.5f, position.y - size * 0.5f, size, size), UberstrikeTextures.Waiting);
        GUI.matrix = prev;
    }

    public static int Angle
    {
        get { return Mathf.RoundToInt(Time.time * 10) * 30; }
    }
}