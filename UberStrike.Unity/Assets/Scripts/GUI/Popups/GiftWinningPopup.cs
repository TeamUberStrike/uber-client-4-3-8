using UnityEngine;

/// <summary>
/// The congratulations after a gift was accepted
/// </summary>
public class GiftWinningPopup : LotteryWinningPopup
{
    private static readonly Color Green = new Color(0.36f, 0.92f, 0.30f);
    private static readonly Color DarkGreen = new Color(0.04f, 0.28f, 0.05f);

    private readonly LotteryItemGrid _grid;

    public GiftWinningPopup(InboxGift gift)
        : base(gift.Bundle.Image, null)
    {
        Text = MasBundleManager.Instance.IsPreview ?
            "Preview: nothing is added to your inventory" :
            "You find your gift in the inventory!";

        TitleColor = Green;
        TitleOutlineColor = DarkGreen;

        // The title above and the button below the picture
        const int otherHeight = 75 + 70;
        GiftPopup.GetImageSize(gift.Bundle, otherHeight + 6, out ImageWidth, out ImageHeight);
        SlotWidth = ImageWidth + 6;
        SlotHeight = ImageHeight + 6;
        Width = Mathf.Max(SlotWidth + 60, 420);
        Height = SlotHeight + otherHeight;

        _grid = new LotteryItemGrid(gift.Bundle.BundleView.BundleItemViews, 0, 0) { HideEmptySlots = true };
        _grid.SetTooltip(_tooltip);
    }

    protected override void DrawItemGrid(Rect rect, bool showItems)
    {
        float width = Mathf.Min(rect.width, GiftPopup.GridWidth);
        _grid.Show = showItems;
        _grid.Draw(new Rect((rect.width - width) / 2, 0, width, rect.height));
    }
}
