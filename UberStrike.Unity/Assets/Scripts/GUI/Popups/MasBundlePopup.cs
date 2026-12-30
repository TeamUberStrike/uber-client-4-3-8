using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Cmune.DataCenter.Common.Entities;
using UberStrike.Core.Models.Views;
using UberStrike.Core.Types;

public class MasBundlePopup : LotteryPopupDialog
{
    private MasBundleUnityView masBundle;
    private ItemToolTip itemTooltip = new ItemToolTip();
    private LotteryItemGrid _lotteryItemGrid;

    // Everything above and below the picture
    private const int FrameHeight = 137;
    private const int MaxWideImageHeight = 480;
    private const int ItemGridWidth = 384;
    private const int BreakdownWidth = 320;
    private static readonly Color SavingsColor = new Color(0.45f, 0.85f, 0.3f);

    private static readonly Color PreviewBoxColor = new Color(0.02f, 0.02f, 0.025f);
    private static readonly Color PreviewBorderColor = new Color(0.2f, 0.2f, 0.21f);
    private static readonly Color PreviewTextColor = new Color(0.82f, 0.82f, 0.84f);

    private static Texture2D _previewIcon;

    private readonly BundlePriceBreakdown _breakdown;
    private readonly bool _hasWeapon;

    private int _imageWidth = LotteryManager.IMG_WIDTH;
    private int _imageHeight = LotteryManager.IMG_HEIGHT;

    public MasBundlePopup(MasBundleUnityView masBundle)
    {
        this.masBundle = masBundle;
        this.Title = masBundle.BundleView.Name;
        this.Text = masBundle.BundleView.Description;

        Width = 100 + ItemPackGuiUtil.Columns * 48;
        Height = ApplicationDataManager.MinimalHeight - GlobalUIRibbon.HEIGHT - 10;

        // A wide picture gets a wide window, as big as the screen allows
        if (masBundle.Image.Aspect < 1)
        {
            float freeHeight = MobileMenuScale.VirtualHeight - GlobalUIRibbon.HEIGHT - 10 - FrameHeight;
            float freeWidth = MobileMenuScale.VirtualWidth - 20 - 106 - BreakdownWidth;
            _imageHeight = (int)Mathf.Clamp(Mathf.Min(freeHeight, freeWidth * masBundle.Image.Aspect), LotteryManager.IMG_HEIGHT, MaxWideImageHeight);
            _imageWidth = (int)(_imageHeight / masBundle.Image.Aspect);
            Width = _imageWidth + 106;
            Height = _imageHeight + 6 + FrameHeight;
        }
        Width += BreakdownWidth;

        _breakdown = new BundlePriceBreakdown(masBundle.BundleView.BundleItemViews);
        _hasWeapon = _breakdown.Rows.Any(row => IsWeapon(row.Item));

        _lotteryItemGrid = new LotteryItemGrid(masBundle.BundleView.BundleItemViews, 0, 0);
        _lotteryItemGrid.SetTooltip(itemTooltip);
        _lotteryItemGrid.HideEmptySlots = true;
        _lotteryItemGrid.OnItemClicked = AskTryWeapon;
    }

    protected override void DrawPlayGUI(Rect rect)
    {
        // The prices are on the right, everything else is centered in the space next to them
        DrawBreakdown(new Rect(rect.width - BreakdownWidth, 0, BreakdownWidth, rect.height));
        rect.width -= BreakdownWidth;

        //title
        GUI.color = ColorScheme.HudTeamBlue;
        float titleWidth = BlueStonez.label_interparkbold_18pt.CalcSize(new GUIContent(Title)).x * 2.5f;
        GUI.DrawTexture(new Rect((rect.width - titleWidth) * 0.5f, -29, titleWidth, 100), HudTextures.WhiteBlur128);
        GUI.color = Color.white;
        GUITools.OutlineLabel(new Rect(0, 10, rect.width, 30), Title, BlueStonez.label_interparkbold_18pt, 1, Color.white, ColorScheme.GuiTeamBlue.SetAlpha(0.5f));

        //text
        GUI.Label(new Rect(30, 35, rect.width - 60, 40), Text, BlueStonez.label_interparkbold_13pt);

        int width = _imageWidth + 6;
        int offset = ((int)rect.width - width) / 2;
        int height = _imageHeight + 6;
        GUI.BeginGroup(new Rect(offset, 75, width, height), BlueStonez.item_slot_large);
        {
            //image
            Rect imgRect = new Rect((width - _imageWidth) / 2, (height - _imageHeight) / 2, _imageWidth, _imageHeight);
            masBundle.Image.Draw(imgRect);

            _lotteryItemGrid.Show = imgRect.Contains(Event.current.mousePosition) || ApplicationDataManager.IsMobile;

            int gridWidth = Mathf.Min(width, ItemGridWidth);
            _lotteryItemGrid.Draw(new Rect((width - gridWidth) / 2, 0, gridWidth, height));
        }
        GUI.EndGroup();

        bool canGift = MasBundleManager.Instance.CanGift;
        int buttonsWidth = canGift ? 140 + 8 + 90 : 140;

        if (GUI.Button(new Rect(rect.width * 0.5f - buttonsWidth * 0.5f - 25, rect.height - 42, 20, 20), GUIContent.none, BlueStonez.button_left))
        {
            SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
            PopupSystem.HideMessage(this);
            var next = MasBundleManager.Instance.GetPreviousItem(masBundle);
            if (next != null) PopupSystem.Show(new MasBundlePopup(next));
        }

        if (GUI.Button(new Rect(rect.width * 0.5f + buttonsWidth * 0.5f + 5, rect.height - 42, 20, 20), GUIContent.none, BlueStonez.button_right))
        {
            SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
            PopupSystem.HideMessage(this);
            var next = MasBundleManager.Instance.GetNextItem(masBundle);
            if (next != null) PopupSystem.Show(new MasBundlePopup(next));
        }

        GUI.enabled = !masBundle.IsOwned && masBundle.IsValid && GUITools.SaveClickIn(1);
        if (GUITools.PriceButton(new Rect((rect.width - buttonsWidth) * 0.5f, rect.height - 47, 140, 30), (masBundle.IsOwned) ? new GUIContent("Purchased") : masBundle.PriceTag, BlueStonez.buttongold_large_price))
        {
            BuyBundle();
        }

        // A bundle you own can still be a gift
        GUI.enabled = masBundle.IsValid && GUITools.SaveClickIn(1);
        if (canGift && GUI.Button(new Rect((rect.width + buttonsWidth) * 0.5f - 90, rect.height - 47, 90, 30), new GUIContent("GIFT"), BlueStonez.button_green))
        {
            GUITools.Clicked();
            SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
            PopupSystem.Show(new GiftBundlePopup(masBundle));
        }
        GUI.enabled = true;
    }

    private void DrawBreakdown(Rect rect)
    {
        const int border = 16;
        const int listTop = 75;
        const int sumHeight = 112;

        GUI.BeginGroup(rect);
        {
            float width = rect.width - border;
            float sumTop = rect.height - sumHeight;

            GUI.Label(new Rect(0, 35, width, 20), "PRICE BREAKDOWN", BlueStonez.label_interparkbold_16pt_left);

            int hintHeight = _hasWeapon ? 74 : 0;
            float rowHeight = Mathf.Min(38, (sumTop - listTop - 8 - hintHeight) / Mathf.Max(1, _breakdown.Rows.Count));
            for (int i = 0; i < _breakdown.Rows.Count; i++)
            {
                DrawBreakdownRow(new Rect(0, listTop + i * rowHeight, width, rowHeight), _breakdown.Rows[i]);
            }

            if (_hasWeapon)
            {
                // Always the same distance to the sum, so it stays in place from bundle to bundle
                float listBottom = listTop + _breakdown.Rows.Count * rowHeight;
                DrawWeaponPreviewHint(new Rect(0, Mathf.Max(listBottom + 8, sumTop - 97), width, 62));
            }

            int savings = _breakdown.GetSavings(masBundle.Cost);

            GUI.Label(new Rect(0, sumTop, width, 1), GUIContent.none, BlueStonez.horizontal_line_grey95);
            DrawSum(new Rect(0, sumTop + 8, width, 20), "Price of individual items", Tag(_breakdown.Total), Color.white);
            if (savings > 0)
            {
                DrawSum(new Rect(0, sumTop + 30, width, 20), string.Format("You save {0}%", Mathf.RoundToInt(100f * savings / _breakdown.Total)), new GUIContent("-" + savings.ToString("N0")), SavingsColor);
            }
            GUI.Label(new Rect(0, sumTop + 56, width, 1), GUIContent.none, BlueStonez.horizontal_line_grey95);

            GUI.Label(new Rect(0, sumTop + 68, width, 26), "BUNDLE PRICE", BlueStonez.label_interparkbold_13pt_left);
            GUI.Label(new Rect(0, sumTop + 68, width, 26), masBundle.PriceTag, BlueStonez.label_interparkbold_18pt_right);
        }
        GUI.EndGroup();
    }

    private static void DrawWeaponPreviewHint(Rect rect)
    {
        if (_previewIcon == null) _previewIcon = Resources.Load<Texture2D>("Bundles/WeaponPreviewIcon");

        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, PreviewBoxColor, 0, 8);
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, PreviewBorderColor, 1, 8);

        GUI.DrawTexture(new Rect(rect.x + 12, rect.y + 11, 18, 18), _previewIcon);
        GUI.Label(new Rect(rect.x + 37, rect.y + 9, rect.width - 47, 22), "WEAPON PREVIEW", BlueStonez.label_interparkbold_13pt_left);
        GUI.color = PreviewTextColor;
        GUI.Label(new Rect(rect.x + 12, rect.y + 34, rect.width - 16, 18), "Click any weapon to test it out before purchasing!", BlueStonez.label_interparkbold_11pt_left);
        GUI.color = Color.white;
    }

    private void DrawBreakdownRow(Rect rect, BundlePriceBreakdown.Row row)
    {
        if (IsWeapon(row.Item) && rect.Contains(Event.current.mousePosition) && GUI.Button(rect, GUIContent.none, BlueStonez.box_grey50))
        {
            AskTryWeapon(row.Item);
        }

        float icon = rect.height - 6;
        GUI.DrawTexture(new Rect(rect.x, rect.y + 3, icon, icon), row.Item.Icon);

        string name = row.Amount > 1 ? row.Amount + "x " + row.Item.Name : row.Item.Name;
        GUI.Label(new Rect(rect.x + icon + 6, rect.y, rect.width - icon - 6 - 90, rect.height), name, BlueStonez.label_interparkbold_11pt_left_wrap);
        GUI.Label(new Rect(rect.xMax - 90, rect.y, 90, rect.height), row.Price != null ? Tag(row.Price.Price * row.Amount) : new GUIContent("-"), BlueStonez.label_interparkbold_11pt_right);

        GUI.Label(new Rect(rect.x, rect.yMax - 1, rect.width, 1), GUIContent.none, BlueStonez.horizontal_line_grey95);
    }

    private static bool IsWeapon(IUnityItem item)
    {
        return item != null && item.ItemType == UberstrikeItemType.Weapon;
    }

    private void AskTryWeapon(IUnityItem item)
    {
        if (!IsWeapon(item)) return;

        SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
        PopupSystem.ShowMessage(item.Name, "Do you want to test this weapon?", PopupSystem.AlertType.OKCancel,
            () => TryWeapon(item), "Try weapon",
            null, LocalizedStrings.Cancel,
            PopupSystem.ActionType.Positive);
    }

    private void TryWeapon(IUnityItem item)
    {
        var bundle = masBundle;
        PopupSystem.HideMessage(this);
        GameStateController.Instance.LoadTryWeaponMode(item.ItemId, () => MasBundleManager.ShowInShop(bundle));
    }

    private static void DrawSum(Rect rect, string text, GUIContent price, Color color)
    {
        GUI.color = color;
        GUI.Label(rect, text, BlueStonez.label_interparkbold_11pt_left);
        GUI.Label(rect, price, BlueStonez.label_interparkbold_11pt_right);
        GUI.color = Color.white;
    }

    private GUIContent Tag(int price)
    {
        return new ItemPrice() { Price = price, Currency = BundlePriceBreakdown.Currency }.PriceTag();
    }

    public override void OnAfterGUI()
    {
        itemTooltip.OnGui();
    }

    private void BuyBundle()
    {
        PopupSystem.HideMessage(this);
        if (MasBundleManager.Instance.IsPreview)
        {
            MasBundleManager.Instance.ShowPreviewMessage(masBundle);
        }
        else if (MasBundleManager.Instance.CanMakeMasPayments)
        {
            GUITools.Clicked();
            if (ScreenResolutionManager.IsFullScreen) ScreenResolutionManager.IsFullScreen = false;
            MasBundleManager.Instance.BuyStoreKitItem(masBundle.BundleView);
        }
        else
        {
            PopupSystem.ShowMessage(LocalizedStrings.Error, "Sorry, it appears you are unable to make Mac App Store payments at this time.", PopupSystem.AlertType.OK);
        }
    }

    public override LotteryWinningPopup ShowReward()
    {
        return null;
    }
}