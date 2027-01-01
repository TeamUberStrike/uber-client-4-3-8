using UnityEngine;

/// <summary>
/// The congratulations after a gift was accepted
/// </summary>
public class GiftWinningPopup : LotteryWinningPopup
{
    private static readonly Color Green = new Color(0.36f, 0.92f, 0.30f);
    private static readonly Color DarkGreen = new Color(0.04f, 0.28f, 0.05f);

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
        float freeHeight = MobileMenuScale.VirtualHeight - GlobalUIRibbon.HEIGHT - 10 - otherHeight - 6;
        GiftPopup.GetImageSize(gift.Bundle, MobileMenuScale.VirtualWidth - 80, freeHeight, out ImageWidth, out ImageHeight);
        SlotWidth = ImageWidth + 6;
        SlotHeight = ImageHeight + 6;
        Width = Mathf.Max(SlotWidth + 60, 420);
        Height = SlotHeight + otherHeight;
    }

    // The player has just seen the items, so the picture stays free
    protected override void DrawItemGrid(Rect rect, bool showItems)
    {
    }
}
