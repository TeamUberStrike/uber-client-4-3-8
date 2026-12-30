using UnityEngine;
using Cmune.DataCenter.Common.Entities;

public abstract class LotteryWinningPopup : IPopupDialog
{
    protected int Width = 100 + ItemPackGuiUtil.Columns * 48;
    protected int Height = ApplicationDataManager.MinimalHeight - GlobalUIRibbon.HEIGHT - 10;
    protected int SlotWidth = ItemPackGuiUtil.Columns * 48;
    protected int SlotHeight = 323;
    protected int ImageWidth = LotteryManager.IMG_WIDTH;
    protected int ImageHeight = LotteryManager.IMG_HEIGHT;
    protected Color TitleColor = Color.white;
    protected Color TitleOutlineColor = ColorScheme.GuiTeamBlue;

    private float _deltaY;
    private DynamicTexture _bkImage;
    protected ItemToolTip _tooltip;
    private LotteryShopItem _shopItem;
    private readonly PopupEscapeKey _escapeKey = new PopupEscapeKey();

    public string Text { get; set; }

    public string Title { get; set; }

    public GuiDepth Depth
    {
        get { return GuiDepth.Event; }
    }

    public LotteryWinningPopup(DynamicTexture image, LotteryShopItem shopItem)
    {
        Title = LocalizedStrings.Congratulations.ToUpper();
        Text = LotteryManager.Instance.IsPreview ?
            "Preview: nothing is added to your inventory" :
            "You find your winnings in the inventory!";

        _bkImage = image;
        _shopItem = shopItem;
        _tooltip = new ItemToolTip();
    }

    public void OnGUI()
    {
        if (_escapeKey.IsPressed())
        {
            Close();
            return;
        }

        // Both-sides safe area, so the popup is centred on the screen.
        Matrix4x4 scaleMatrix = MobileMenuScale.BeginBothSides();

        Rect rect = GetPosition();

        GUI.Box(rect, GUIContent.none, BlueStonez.window);
        GUI.BeginGroup(rect);
        {
            if (GUI.Button(new Rect(rect.width - 20, 0, 20, 20), "X", BlueStonez.friends_hidden_button))
            {
                Close();
            }

            //title
            GUI.color = ColorScheme.HudTeamBlue;
            float titleWidth = BlueStonez.label_interparkbold_18pt.CalcSize(new GUIContent(Title)).x * 2.5f;
            GUI.DrawTexture(new Rect((rect.width - titleWidth) * 0.5f, -29, titleWidth, 100), HudTextures.WhiteBlur128);
            GUI.color = Color.white;
            GUITools.OutlineLabel(new Rect(0, 15, rect.width, 30), Title, BlueStonez.label_interparkbold_32pt, 1, TitleColor, TitleOutlineColor);

            //text
            GUI.Label(new Rect(30, 40, rect.width - 60, 40), Text, BlueStonez.label_interparkbold_16pt);

            int width = SlotWidth;
            int offset = (Width - width - 6) / 2;
            int height = SlotHeight;
            GUI.BeginGroup(new Rect(offset, 75, width, height), BlueStonez.item_slot_large);
            {
                _bkImage.Draw(new Rect((width - ImageWidth) / 2, (height - ImageHeight) / 2, ImageWidth, ImageHeight));

                var gridRect = new Rect(0, 0, width, height);
                DrawItemGrid(gridRect, true);
            }
            GUI.EndGroup();

            // A gift has no shop item
            if (_shopItem != null && GUI.Button(new Rect(offset, rect.height - 55, 120, 32), "PLAY AGAIN", BlueStonez.button_green))
            {
                PopupSystem.HideMessage(this);
                if (_shopItem.Category == BundleCategoryType.Login || _shopItem.Category == BundleCategoryType.Signup)
                    LotteryManager.Instance.ShowNextItem(_shopItem);
                else
                    _shopItem.Use();
            }

            if (GUI.Button(new Rect(_shopItem != null ? rect.width - 126 - offset : (rect.width - 120) / 2, rect.height - 55, 120, 32), "DONE", BlueStonez.button))
            {
                Close();
            }
        }
        GUI.EndGroup();

        _tooltip.OnGui();

        MobileMenuScale.EndBothSides(scaleMatrix);
    }

    private void Close()
    {
        PopupSystem.HideMessage(this);
        LotteryAudioPlayer.Instance.Stop();
        BackgroundMusicPlayer.Instance.Play();
    }

    public void OnHide()
    {
    }

    public void SetYOffset(float offset)
    {
        _deltaY = offset;
    }

    protected abstract void DrawItemGrid(Rect rect, bool showItems);

    private Rect GetPosition()
    {
        //center against the virtual (scaled) screen
        float offsetX = (MobileMenuScale.VirtualWidth - Width) * 0.5f;
        float offsetY = GlobalUIRibbon.HEIGHT + (MobileMenuScale.VirtualHeight - GlobalUIRibbon.HEIGHT - Height) * 0.5f;

        return new Rect(offsetX, offsetY - _deltaY, Width, Height);
    }
}