﻿using UnityEngine;

public static class GuiManager
{
    public static void DrawTooltip()
    {
        // Not during a finger scroll (stale pointer).
        if (!string.IsNullOrEmpty(GUI.tooltip) && !GUITools.IsHoverSuppressedByTouchScroll)
        {
            Matrix4x4 currentMatrix = GUI.matrix;

            // the mouse in screen pixels (the caller may draw with a scaled matrix)
            Vector2 mouse = currentMatrix.MultiplyPoint3x4(Event.current.mousePosition);

            // draw in "tooltip space": the 1080p tooltip, scaled like the menus
            GUIStyle style = TooltipStyle;
            float m = _tooltipDrawScale;
            float k = _tooltipScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(m, m, 1f));
            mouse /= m;
            float width = Screen.width / m;
            float height = Screen.height / m;

            Vector2 tipSize = style.CalcSize(new GUIContent(GUI.tooltip));
            Rect position = new Rect(Mathf.Clamp(mouse.x, 14 * k, width - (tipSize.x + 14 * k)), mouse.y + 24 * k, tipSize.x, tipSize.y + 16 * k);

            //check bounds
            if (position.yMax > height)
            {
                position.x += 30 * k;
                position.y += (height - position.yMax);
            }
            if (position.xMax > width)
            {
                position.x += (width - position.xMax);
            }
            GUI.Label(position, GUI.tooltip, style);
            GUI.matrix = currentMatrix;
        }
    }

    // Tooltips: the same size relative to the screen at every resolution, like the menus.
    // At 1080p the text is 16 px (bold). Taller screens scale that by the menu scale
    // (height / 1080, at most width / 960): ~21 px at 1440p, 32 px at 4K. To stay sharp, the closest
    // fixed-size bold font is used and only the small rest is scaled (1440p: 18 px font x 1.19,
    // 4K: 32 px font x 1). The bubble's edge and spacing grow with the text. Mobile unchanged.
    private const float TooltipTextHeight = 16f;

    private static GUIStyle _tooltipStyle;
    // The menu style the tooltip font comes from. Its font is read again on every draw: with sharp menu fonts
    // (CrispMenuFonts) the skin styles get a new font copy when the glyph atlas is rebuilt, and the old copy would
    // show scrambled glyphs.
    private static GUIStyle _tooltipFontStyle;
    private static int _tooltipStyleWidth;
    private static int _tooltipStyleHeight;
    private static float _tooltipScale = 1f;     // font size / the old 11 px font (bubble edge, spacing)
    private static float _tooltipDrawScale = 1f; // GUI matrix scale for the rest

    private static float DesktopMenuScale
    {
        get { return Mathf.Clamp(Mathf.Min(Screen.height / 1080f, Screen.width / 960f), 1f, 4f); }
    }

    private static GUIStyle TooltipStyle
    {
        get
        {
            if (ApplicationDataManager.IsMobile || BlueStonez.tooltip.font == null)
            {
                _tooltipScale = 1f;
                _tooltipDrawScale = 1f;
                return BlueStonez.tooltip;
            }
            if (_tooltipStyle != null && _tooltipStyleWidth == Screen.width && _tooltipStyleHeight == Screen.height)
            {
                if (_tooltipFontStyle != null && _tooltipFontStyle.font != null) _tooltipStyle.font = _tooltipFontStyle.font;
                return _tooltipStyle;
            }

            _tooltipStyleWidth = Screen.width;
            _tooltipStyleHeight = Screen.height;
            float target = TooltipTextHeight * DesktopMenuScale;
            Font font = BlueStonez.tooltip.font;
            _tooltipFontStyle = BlueStonez.tooltip;
            float bestDiff = float.MaxValue;
            foreach (GUIStyle s in new[] { BlueStonez.label_interparkbold_13pt, BlueStonez.label_interparkbold_16pt, BlueStonez.label_interparkbold_18pt, BlueStonez.label_interparkbold_32pt })
            {
                if (s == null || s.font == null || s.font.fontSize <= 0) continue;
                float diff = Mathf.Abs(s.font.fontSize - target);
                if (diff < bestDiff) { bestDiff = diff; font = s.font; _tooltipFontStyle = s; }
            }

            int fontSize = Mathf.Max(1, font.fontSize);
            _tooltipScale = (float)fontSize / Mathf.Max(1, BlueStonez.tooltip.font.fontSize);
            _tooltipDrawScale = target / fontSize;
            float k = _tooltipScale;
            _tooltipStyle = new GUIStyle(BlueStonez.tooltip);
            _tooltipStyle.font = font;
            RectOffset o = BlueStonez.tooltip.overflow;
            _tooltipStyle.overflow = new RectOffset(Mathf.RoundToInt(o.left * k), Mathf.RoundToInt(o.right * k), Mathf.RoundToInt(o.top * k), Mathf.RoundToInt(o.bottom * k));
            return _tooltipStyle;
        }
    }
}
