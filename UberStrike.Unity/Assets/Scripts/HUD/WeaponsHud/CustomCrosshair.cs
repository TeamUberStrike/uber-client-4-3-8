using UnityEngine;

/// <summary>
/// Draws the custom crosshair (CrosshairSettings): center dot, inner and outer lines, with outlines. Sizes are in 1080p
/// pixels and scale with the screen height, rounded to whole screen pixels so every edge stays sharp.
/// </summary>
public static class CustomCrosshair
{
    // How far the lines move apart at full movement / right after a shot, in crosshair pixels (times the multiplier).
    private const float MovementSpread = 8f;
    private const float FiringSpread = 6f;
    // Without "override firing error offset": how far from the center a shot pushes the lines.
    private const float FiringSpreadFromCenter = 12f;
    // A shot's spread is gone after 1 / FiringRecovery seconds.
    private const float FiringRecovery = 4f;

    private static Texture2D _white;
    private static float _firing;
    private static float _movement;

    /// <summary>A shot was fired: the lines with firing error jump apart and come back.</summary>
    public static void Trigger()
    {
        _firing = 1f;
    }

    public static void Update()
    {
        _firing = Mathf.MoveTowards(_firing, 0f, Time.deltaTime * FiringRecovery);

        float target = 0f;
        if (GameState.HasCurrentPlayer && GameState.LocalPlayer != null && GameState.LocalPlayer.MoveController != null)
        {
            Vector3 v = GameState.LocalPlayer.MoveController.Velocity;
            target = Mathf.Clamp01(new Vector2(v.x, v.z).magnitude / LevelEnviroment.PlayerWalkSpeed);
        }
        // Smooth, so the lines glide instead of jumping with every speed change.
        _movement = Mathf.MoveTowards(_movement, target, Time.deltaTime * 6f);
    }

    /// <summary>In-game: the crosshair in the middle of the screen (GUI.matrix is identity).</summary>
    public static void DrawOnScreen(CrosshairSettings s, Color? colorOverride)
    {
        Vector2 center = new Vector2(Mathf.Floor(Screen.width * 0.5f), Mathf.Floor(Screen.height * 0.5f));
        Draw(s, center, 1f, PixelScale, colorOverride, _movement, _firing);
    }

    /// <summary>Crosshair pixels to screen pixels: 1 at 1080p.</summary>
    public static float PixelScale { get { return Mathf.Max(0.5f, Screen.height / 1080f); } }

    /// <summary>
    /// Draws the crosshair around <paramref name="center"/> (GUI units: the top left of the center pixel).
    /// <paramref name="unit"/> is the size of one screen pixel in GUI units (1 / the GUI scale).
    /// </summary>
    public static void Draw(CrosshairSettings s, Vector2 center, float unit, float pixelScale, Color? colorOverride, float movement, float firing)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (_white == null)
        {
            _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
            _white.hideFlags = HideFlags.HideAndDontSave;
        }

        Color color = colorOverride.HasValue ? colorOverride.Value : s.Color;
        float alpha = GUI.color.a;
        Color prev = GUI.color;
        int outline = s.Outlines ? Px(s.OutlineThickness, pixelScale) : 0;
        Color outlineColor = new Color(0, 0, 0, s.OutlineOpacity * alpha);

        // Outlines of everything first, so an outline never covers another part's fill.
        for (int pass = 0; pass < 2; pass++)
        {
            bool fill = pass == 1;
            if (!fill && outline == 0) continue;

            if (s.CenterDot)
            {
                int t = Px(s.CenterDotThickness, pixelScale);
                int a = Start(t);
                Part(center, unit, a, a, t, t, fill, outline, outlineColor, color, s.CenterDotOpacity * alpha);
            }
            Lines(s.Inner, s.OverrideFiringErrorOffset, center, unit, pixelScale, movement, firing, fill, outline, outlineColor, color, alpha);
            Lines(s.Outer, s.OverrideFiringErrorOffset, center, unit, pixelScale, movement, firing, fill, outline, outlineColor, color, alpha);
        }
        GUI.color = prev;
    }

    private static void Lines(CrosshairLines l, bool overrideFiringOffset, Vector2 center, float unit, float pixelScale, float movement, float firing,
        bool fill, int outline, Color outlineColor, Color color, float alpha)
    {
        if (!l.Show) return;
        int t = Px(l.Thickness, pixelScale);
        int length = Px(l.Length, pixelScale);
        int vLength = Px(l.VerticalLengthOrLength, pixelScale);
        if (t <= 0) return;

        float spread = l.Offset;
        if (l.MovementError) spread += movement * MovementSpread * l.MovementErrorMultiplier;
        if (l.FiringError)
        {
            // Override on: the shot's spread adds to the offset. Off: the lines go out to the spread distance from
            // the center, so lines that are already further out stay put.
            if (overrideFiringOffset)
                spread += firing * FiringSpread * l.FiringErrorMultiplier;
            else
                spread = Mathf.Max(spread, firing * FiringSpreadFromCenter * l.FiringErrorMultiplier);
        }
        int offset = Mathf.RoundToInt(spread * pixelScale);
        int a = Start(t);
        float opacity = l.Opacity * alpha;

        // The center pixel spans [0, 1]: right/down lines start at offset, left/up lines end at 1 - offset.
        if (length > 0)
        {
            Part(center, unit, offset, a, length, t, fill, outline, outlineColor, color, opacity);
            Part(center, unit, 1 - offset - length, a, length, t, fill, outline, outlineColor, color, opacity);
        }
        if (vLength > 0)
        {
            Part(center, unit, a, offset, t, vLength, fill, outline, outlineColor, color, opacity);
            Part(center, unit, a, 1 - offset - vLength, t, vLength, fill, outline, outlineColor, color, opacity);
        }
    }

    private static void Part(Vector2 center, float unit, int x, int y, int w, int h, bool fill, int outline, Color outlineColor, Color color, float opacity)
    {
        if (fill)
        {
            GUI.color = new Color(color.r, color.g, color.b, opacity);
        }
        else
        {
            GUI.color = outlineColor;
            x -= outline;
            y -= outline;
            w += 2 * outline;
            h += 2 * outline;
        }
        GUI.DrawTexture(new Rect(center.x + x * unit, center.y + y * unit, w * unit, h * unit), _white);
    }

    // A size in crosshair pixels as whole screen pixels; anything set above 0 stays at least 1 pixel.
    private static int Px(float value, float pixelScale)
    {
        if (value <= 0) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(value * pixelScale));
    }

    // First pixel of something t pixels thick, centered on the center pixel.
    private static int Start(int t)
    {
        return Mathf.FloorToInt(1 - t * 0.5f);
    }
}
