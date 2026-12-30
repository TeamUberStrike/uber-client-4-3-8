using System.Collections;
using UnityEngine;

/// <summary>
/// Shows a received gift: the bundle, who sent it, all its items on the right, and the buttons to accept or
/// decline it. The menu is hidden for as long as it is open.
/// </summary>
public class GiftPopup : LotteryPopupDialog
{
    private const int Border = 24;
    // Everything below the picture
    private const int FooterHeight = 176;
    private const int ButtonWidth = 180;
    private const int ButtonHeight = 46;
    private const int ButtonGap = 20;

    private const int ListGap = 28;
    private const int MinListWidth = 260;
    private const int MaxListWidth = 440;
    private const int MaxRowHeight = 78;

    private static readonly Color NameColor = new Color(0.36f, 0.82f, 1f);

    private static int _lastFrame = -10;

    private readonly InboxGift _gift;
    private readonly BundlePriceBreakdown _items;
    private readonly ItemToolTip _tooltip = new ItemToolTip();
    private readonly GUIStyle _acceptStyle;
    private readonly GUIStyle _declineStyle;
    private readonly int _imageWidth;
    private readonly int _imageHeight;

    /// <summary>
    /// True while a gift is on the screen
    /// </summary>
    public static bool IsOpen { get { return Time.frameCount - _lastFrame <= 1; } }

    public GiftPopup(InboxGift gift)
    {
        _gift = gift;
        _items = new BundlePriceBreakdown(gift.Bundle.BundleView.BundleItemViews);
        Title = InboxGift.Title;
        Text = gift.Text;

        float freeWidth = MobileMenuScale.VirtualWidth - 2 * Border - 20 - MinListWidth - 2 * ListGap;
        float freeHeight = MobileMenuScale.VirtualHeight - 20 - 2 * Border - FooterHeight;
        GetImageSize(gift.Bundle, freeWidth, freeHeight, out _imageWidth, out _imageHeight);

        Width = _imageWidth + 6 + 2 * Border;
        Height = _imageHeight + 6 + Border + FooterHeight;

        _acceptStyle = CreateButtonStyle(BlueStonez.button_green);
        _declineStyle = CreateButtonStyle(BlueStonez.button_red);

        _lastFrame = Time.frameCount;
    }

    /// <summary>
    /// The biggest size of the bundle picture that fits
    /// </summary>
    public static void GetImageSize(MasBundleUnityView bundle, float freeWidth, float freeHeight, out int width, out int height)
    {
        float aspect = bundle.Image.Aspect;
        height = (int)Mathf.Clamp(Mathf.Min(freeHeight, freeWidth * aspect), 200, 620);
        width = (int)(height / aspect);
    }

    // The window is in the middle of the screen. Only when there is no space for the items next to it, the window
    // and the items are centered together.
    protected override Rect GetPosition()
    {
        float x = (MobileMenuScale.VirtualWidth - Width) * 0.5f;
        if (x < MinListWidth + 2 * ListGap) x = Mathf.Max(5, (MobileMenuScale.VirtualWidth - Width - ListGap - MinListWidth) * 0.5f);
        return new Rect((int)x, (int)((MobileMenuScale.VirtualHeight - Height) * 0.5f), Width, Height);
    }

    // The items belong to the window
    protected override bool IsInside(Rect window, Vector2 position)
    {
        return window.Contains(position) || GetListRect(window).Contains(position);
    }

    protected override void DrawPlayGUI(Rect rect)
    {
        _lastFrame = Time.frameCount;

        int width = _imageWidth + 6;
        int height = _imageHeight + 6;
        GUI.BeginGroup(new Rect((int)(rect.width - width) / 2, Border, width, height), BlueStonez.item_slot_large);
        {
            _gift.Bundle.Image.Draw(new Rect(3, 3, _imageWidth, _imageHeight));
        }
        GUI.EndGroup();

        float textTop = Border + height + 10;
        DrawSender(new Rect(0, textTop, rect.width, 36));

        var bundleText = new GUIContent(_gift.BundleText);
        GUIStyle bundleStyle = BlueStonez.label_interparkbold_48pt;
        if (bundleStyle.CalcSize(bundleText).x > rect.width - 20) bundleStyle = BlueStonez.label_interparkbold_32pt;
        if (bundleStyle.CalcSize(bundleText).x > rect.width - 20) bundleStyle = BlueStonez.label_interparkbold_18pt;
        DrawText(new Rect(0, textTop + 36, rect.width, 50), bundleText, bundleStyle, NameColor);

        float left = (int)(rect.width - 2 * ButtonWidth - ButtonGap) / 2;
        float top = rect.height - ButtonHeight - 18;
        if (GUITools.Button(new Rect(left, top, ButtonWidth, ButtonHeight), new GUIContent("Accept"), _acceptStyle))
        {
            InboxManager.Instance.AnswerGift(_gift);
            MonoRoutine.Start(ShowCongratulations());
        }
        if (GUITools.Button(new Rect(left + ButtonWidth + ButtonGap, top, ButtonWidth, ButtonHeight), new GUIContent("Decline"), _declineStyle))
        {
            InboxManager.Instance.AnswerGift(_gift);
            ClosePopup();
        }
    }

    public override void OnAfterGUI()
    {
        DrawItems(GetListRect(GetPosition()));
        _tooltip.OnGui();
    }

    public override LotteryWinningPopup ShowReward()
    {
        return new GiftWinningPopup(_gift);
    }

    private static Rect GetListRect(Rect window)
    {
        float width = Mathf.Min(MobileMenuScale.VirtualWidth - window.xMax - ListGap - 10, MaxListWidth);
        return new Rect(window.xMax + ListGap, window.y, width, window.height);
    }

    // The items stand next to the window without a background
    private void DrawItems(Rect rect)
    {
        int count = Mathf.Max(1, _items.Rows.Count);
        int rowHeight = (int)Mathf.Min(MaxRowHeight, rect.height / count);
        float y = rect.y + (int)((rect.height - rowHeight * count) * 0.5f);
        float icon = rowHeight - 10;
        float nameWidth = rect.width - icon - 16;
        GUIStyle style = GetNameStyle(nameWidth);

        foreach (var row in _items.Rows)
        {
            var rowRect = new Rect(rect.x, y, rect.width, rowHeight);
            GUI.DrawTexture(new Rect(rowRect.x, rowRect.y + 5, icon, icon), row.Item.Icon, ScaleMode.ScaleToFit);

            DrawText(new Rect(rowRect.x + icon + 16, rowRect.y, nameWidth, rowHeight), GetName(row), style, Color.white);

            GUI.Label(new Rect(rowRect.x, rowRect.yMax - 1, rowRect.width, 1), GUIContent.none, BlueStonez.horizontal_line_grey95);

            if (rowRect.Contains(Event.current.mousePosition)) _tooltip.SetItem(row.Item, rowRect, PopupViewSide.Left);
            y += rowHeight;
        }
    }

    private static GUIContent GetName(BundlePriceBreakdown.Row row)
    {
        return new GUIContent(row.Amount > 1 ? row.Amount + "x " + row.Item.Name : row.Item.Name);
    }

    // The biggest letters that fit for all items
    private GUIStyle GetNameStyle(float width)
    {
        var styles = new GUIStyle[] { BlueStonez.label_interparkbold_32pt_left, BlueStonez.label_interparkbold_18pt_left, BlueStonez.label_interparkbold_16pt_left };
        foreach (var style in styles)
        {
            if (_items.Rows.TrueForAll(row => style.CalcSize(GetName(row)).x <= width)) return style;
        }
        return BlueStonez.label_interparkbold_13pt_left;
    }

    // The name of the sender has another color than the rest of the line
    private void DrawSender(Rect rect)
    {
        var sender = new GUIContent(_gift.SenderName);
        var text = new GUIContent("has gifted you");
        GUIStyle style = BlueStonez.label_interparkbold_32pt_left;
        const float space = 9;

        float senderWidth = Mathf.Ceil(style.CalcSize(sender).x) + 1;
        float textWidth = Mathf.Ceil(style.CalcSize(text).x) + 1;
        float x = (int)(rect.x + (rect.width - senderWidth - space - textWidth) * 0.5f);

        DrawText(new Rect(x, rect.y, senderWidth, rect.height), sender, style, NameColor);
        DrawText(new Rect(x + senderWidth + space, rect.y, textWidth, rect.height), text, style, Color.white);
    }

    // With a soft shadow, an outline would make the letters too thick
    private static void DrawText(Rect rect, GUIContent text, GUIStyle style, Color color)
    {
        Color styleColor = style.normal.textColor;
        TextAnchor alignment = style.alignment;
        bool isWrapped = style.wordWrap;

        style.wordWrap = false;
        if (alignment == TextAnchor.UpperLeft) style.alignment = TextAnchor.MiddleLeft;
        style.normal.textColor = new Color(0, 0, 0, 0.6f);
        GUI.Label(new Rect(rect.x + 1, rect.y + 2, rect.width, rect.height), text, style);
        style.normal.textColor = color;
        GUI.Label(rect, text, style);

        style.normal.textColor = styleColor;
        style.alignment = alignment;
        style.wordWrap = isWrapped;
    }

    // The same effect, sound and movement as a win in the gacha
    private IEnumerator ShowCongratulations()
    {
        IsUIDisabled = true;

        PrefabManager.Instance.InstantiateLotteryEffect();
        SfxManager.Play2dAudioClip(SoundEffectType.UIMysteryBoxWin);
        MonoRoutine.Start(ItemManager.Instance.StartGetInventory(false));
        yield return new WaitForSeconds(2);

        LotteryWinningPopup winningPopup = ShowReward();
        PopupSystem.HideMessage(this);
        PopupSystem.Show(winningPopup);

        var animation = PrefabManager.Instance.GetLotteryUIAnimation();
        animation.Play("mainPopup");
        while (animation.isPlaying)
        {
            winningPopup.SetYOffset(animation.transform.position.y);
            yield return new WaitForEndOfFrame();
        }
        Object.Destroy(animation.gameObject);
    }

    private static GUIStyle CreateButtonStyle(GUIStyle style)
    {
        return new GUIStyle(style)
        {
            font = BlueStonez.label_interparkbold_18pt.font,
            fontSize = BlueStonez.label_interparkbold_18pt.fontSize,
            alignment = TextAnchor.MiddleCenter,
            contentOffset = Vector2.zero,
            padding = new RectOffset(0, 0, 0, 0),
        };
    }
}
