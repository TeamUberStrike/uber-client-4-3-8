using System;
using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using UnityEngine;

/// <summary>
/// The item bundles of Resources/Bundles/bundles.json, for as long as the server has none. Development
/// builds only: the shop shows them, but nothing is paid and nothing is added to the inventory.
/// </summary>
public static class BundlePreview
{
    private const string ResourceName = "Bundles/bundles";

    public static bool IsAllowed
    {
        get { return LotteryPreview.IsAllowed; }
    }

    public static List<MasBundleUnityView> Load()
    {
        var views = new List<MasBundleUnityView>();

        var text = Resources.Load<TextAsset>(ResourceName);
        if (text == null)
        {
            Debug.LogError("[Bundles] " + ResourceName + " is missing");
            return views;
        }

        foreach (var bundle in JsonUtility.FromJson<BundleList>(text.text).Bundles)
        {
            if (!LotteryPreview.HasItems(bundle.Name, bundle.BundleItemViews)) continue;

            var items = LotteryPreview.ToViews(bundle.BundleItemViews);
            views.Add(new MasBundleUnityView(new BundleView()
            {
                Id = bundle.Id,
                Name = bundle.Name,
                Description = bundle.Description,
                Category = LotteryPreview.Parse<BundleCategoryType>(bundle.Category),
                IconUrl = bundle.IconUrl,
                ImageUrl = bundle.ImageUrl,
                IsOnSale = true,
                IsPromoted = bundle.IsNew,
                BundleItemViews = items,
            })
            {
                CurrencySymbol = string.Empty,
                Price = "FREE",
                Cost = new BundlePriceBreakdown(items).GetDiscounted(bundle.Discount),
            });
        }
        return views;
    }

#pragma warning disable 0649
    [Serializable]
    private class BundleList
    {
        public List<Bundle> Bundles;
    }

    [Serializable]
    private class Bundle
    {
        public int Id;
        public string Name;
        public string Description;
        public string Category;
        public bool IsNew;
        public int Discount;
        public string IconUrl;
        public string ImageUrl;
        public List<LotteryPreview.Item> BundleItemViews;
    }
#pragma warning restore 0649
}
