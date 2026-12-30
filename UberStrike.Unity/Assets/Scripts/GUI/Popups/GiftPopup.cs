using System.Collections;
using UnityEngine;

/// <summary>
/// Shows a received gift: the bundle with all its items, who sent it, and the buttons to accept or decline it
/// </summary>
public class GiftPopup : LotteryPopupDialog
{
    public const int GridWidth = 384;

    private const int Border = 24;
    // Everything below the picture
    private const int FooterHeight = 136;
    private const int ButtonWidth = 170;
    private const int ButtonHeight = 42;
    private const int ButtonGap = 20;

    private readonly InboxGift _gift;
    private readonly LotteryItemGrid _grid;
    private readonly ItemToolTip _tooltip = new ItemToolTip();
    private readonly GUIStyle _textStyle;
    private readonly GUIStyle _acceptStyle;
    private readonly GUIStyle _declineStyle;
    private readonly int _imageWidth;
    private readonly int _imageHeight;

    public GiftPopup(InboxGift gift)
    {
        _gift = gift;
        Title = InboxGift.Title;
        Text = gift.Text;

        GetImageSize(gift.Bundle, 2 * Border + FooterHeight, out _imageWidth, out _imageHeight);

        // The sentence is as big as the screen allows
        float maxTextWidth = MobileMenuScale.VirtualWidth - 20 - 2 * Border;
        _textStyle = BlueStonez.label_interparkbold_32pt;
        if (_textStyle.CalcSize(new GUIContent(Text)).x > maxTextWidth) _textStyle = BlueStonez.label_interparkbold_18pt;
        int textWidth = (int)Mathf.Min(_textStyle.CalcSize(new GUIContent(Text)).x, maxTextWidth);

        Width = Mathf.Max(_imageWidth + 6, textWidth) + 2 * Border;
        Height = _imageHeight + 6 + Border + FooterHeight;

        _acceptStyle = CreateButtonStyle(BlueStonez.button_green);
        _declineStyle = CreateButtonStyle(BlueStonez.button_red);

        _grid = new LotteryItemGrid(gift.Bundle.BundleView.BundleItemViews, 0, 0) { Show = true, HideEmptySlots = true };
        _grid.SetTooltip(_tooltip);
    }

    /// <summary>
    /// The size of the bundle picture in a window that needs some more height around it
    /// </summary>
    public static void GetImageSize(MasBundleUnityView bundle, int otherHeight, out int width, out int height)
    {
        float aspect = bundle.Image.Aspect;
        float freeHeight = MobileMenuScale.VirtualHeight - GlobalUIRibbon.HEIGHT - 10 - otherHeight;
        float freeWidth = MobileMenuScale.VirtualWidth - 20 - 2 * Border;
        height = (int)Mathf.Clamp(Mathf.Min(freeHeight, freeWidth * aspect), 220, 560);
        width = (int)(height / aspect);
    }

    protected override void DrawPlayGUI(Rect rect)
    {
        int width = _imageWidth + 6;
        int height = _imageHeight + 6;
        GUI.BeginGroup(new Rect((int)(rect.width - width) / 2, Border, width, height), BlueStonez.item_slot_large);
        {
            _gift.Bundle.Image.Draw(new Rect(3, 3, _imageWidth, _imageHeight));

            int gridWidth = Mathf.Min(width, GridWidth);
            _grid.Draw(new Rect((width - gridWidth) / 2, 0, gridWidth, height));
        }
        GUI.EndGroup();

        GUITools.OutlineLabel(new Rect(0, Border + height + 12, rect.width, 44), Text, _textStyle, 1, Color.white, Color.black);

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
        _tooltip.OnGui();
    }

    public override LotteryWinningPopup ShowReward()
    {
        return new GiftWinningPopup(_gift);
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
