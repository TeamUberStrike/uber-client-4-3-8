using UnityEngine;

public static class WaitingTexture
{
    public static void Draw(Vector2 position, int size = 0)
    {
        if (size <= 0)
            size = 32;
        else
            size = Mathf.Clamp(size, 1, 32);

        // Rotate about the centre of the texture so it spins in place. The rotation goes inside the current
        // matrix (menu scale), and the pivot is the position without that matrix, but with the GUI groups around it.
        Matrix4x4 prev = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        Vector3 pivot = GUIUtility.GUIToScreenPoint(position);
        GUI.matrix = prev
            * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, Angle), Vector3.one)
            * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        GUI.DrawTexture(new Rect(position.x - size * 0.5f, position.y - size * 0.5f, size, size), UberstrikeTextures.Waiting);
        GUI.matrix = prev;
    }

    public static int Angle
    {
        get { return Mathf.RoundToInt(Time.time * 10) * 30; }
    }
}