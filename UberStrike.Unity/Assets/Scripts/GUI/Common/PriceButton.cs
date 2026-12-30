using System.Collections.Generic;
using UnityEngine;

public static partial class GUITools
{
    private const float PriceIconSize = 20;
    private const float PriceIconGap = 6;

    private static readonly Dictionary<GUIStyle, GUIStyle> _priceTextStyles = new Dictionary<GUIStyle, GUIStyle>();

    /// <summary>
    /// A button with the currency icon and the price exactly in the middle
    /// </summary>
    public static bool PriceButton(Rect rect, GUIContent price, GUIStyle style)
    {
        bool isClicked = GUI.Button(rect, new GUIContent(string.Empty, price.tooltip), style);
        DrawPrice(rect, price, style);
        return isClicked;
    }

    /// <summary>
    /// The icon and the text of a price in the middle of a button that is already drawn
    /// </summary>
    public static void DrawPrice(Rect rect, GUIContent price, GUIStyle style)
    {
        if (Event.current.type != EventType.Repaint) return;

        GUIContent text = new GUIContent(price.text.Trim());
        GUIStyle textStyle = GetPriceTextStyle(style);

        float icon = price.image != null ? Mathf.Min(PriceIconSize, rect.height - 2) : 0;
        float gap = price.image != null ? PriceIconGap : 0;
        float textWidth = textStyle.CalcSize(text).x;
        float x = Mathf.Round(rect.x + (rect.width - icon - gap - textWidth) * 0.5f);

        if (price.image != null)
            GUI.DrawTexture(new Rect(x, Mathf.Round(rect.y + (rect.height - icon) * 0.5f), icon, icon), price.image);

        GUI.Label(new Rect(x + icon + gap, rect.y, textWidth, rect.height), text, textStyle);
    }

    /// <returns>the font of the button, without its background and its spacing</returns>
    private static GUIStyle GetPriceTextStyle(GUIStyle style)
    {
        GUIStyle textStyle;
        if (!_priceTextStyles.TryGetValue(style, out textStyle))
        {
            textStyle = new GUIStyle()
            {
                font = style.font,
                fontSize = style.fontSize,
                fontStyle = style.fontStyle,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Overflow,
            };
            textStyle.normal.textColor = style.normal.textColor;
            _priceTextStyles[style] = textStyle;
        }
        return textStyle;
    }
}
