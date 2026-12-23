using UnityEngine;

/// <summary>
/// The picture of an amount of points: one coin, or stacks of coins for a bigger amount
/// </summary>
public static class PointsIcon
{
    private const int MaxForOneCoin = 500;

    private static Texture2D _stack;

    public static Texture2D Get(int points)
    {
        if (points <= MaxForOneCoin) return UberstrikeTextures.Points48x48;

        if (_stack == null) _stack = Resources.Load<Texture2D>("Lottery/PointsStack");
        return _stack != null ? _stack : UberstrikeTextures.Points48x48;
    }
}
