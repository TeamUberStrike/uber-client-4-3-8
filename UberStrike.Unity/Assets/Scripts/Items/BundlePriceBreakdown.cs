using System;
using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using UberStrike.Core.Models.Views;

/// <summary>
/// What the items of a bundle cost one by one in the shop, to compare with the price of the bundle.
/// Bundles are sold for credits only.
/// </summary>
public class BundlePriceBreakdown
{
    public class Row
    {
        public IUnityItem Item;
        public int Amount;
        /// <summary>null when the shop does not sell the item for credits</summary>
        public ItemPrice Price;
    }

    public const UberStrikeCurrencyType Currency = UberStrikeCurrencyType.Credits;

    public readonly List<Row> Rows = new List<Row>();
    public readonly int Total;

    public BundlePriceBreakdown(List<BundleItemView> items)
    {
        foreach (var view in items)
        {
            var item = ItemManager.Instance.GetItemInShop(view.ItemId);
            if (item == null) continue;

            var row = new Row()
            {
                Item = item,
                Amount = Math.Max(1, view.Amount),
                Price = GetPrice(item, view.Duration, Currency) ?? GetPlaceholder(item, view.Duration),
            };
            Rows.Add(row);

            if (row.Price != null) Total += row.Price.Price * row.Amount;
        }
    }

    public int GetSavings(ItemPrice bundlePrice)
    {
        if (bundlePrice == null || bundlePrice.Currency != Currency) return 0;
        return Math.Max(0, Total - bundlePrice.Price);
    }

    /// <returns>null when nothing of the bundle has a price</returns>
    public ItemPrice GetDiscounted(int percent)
    {
        if (Total == 0) return null;
        return new ItemPrice() { Price = (int)((long)Total * (100 - percent) / 100), Currency = Currency };
    }

    // The dev server has no credit prices yet (all are 0). The preview shows its points numbers as credits.
    private static ItemPrice GetPlaceholder(IUnityItem item, BuyingDurationType duration)
    {
        if (!BundlePreview.IsAllowed) return null;

        var points = GetPrice(item, duration, UberStrikeCurrencyType.Points);
        return points != null ? new ItemPrice() { Price = points.Price, Currency = Currency } : null;
    }

    private static ItemPrice GetPrice(IUnityItem item, BuyingDurationType duration, UberStrikeCurrencyType currency)
    {
        if (item.ItemView.Prices == null) return null;

        ItemPrice withoutDuration = null;
        foreach (var price in item.ItemView.Prices)
        {
            if (price.Currency != currency || price.Price <= 0) continue;
            if (price.Duration == duration) return price;
            if (price.Duration == BuyingDurationType.None) withoutDuration = price;
        }
        return withoutDuration;
    }
}
