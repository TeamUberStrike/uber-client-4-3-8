using Cmune.DataCenter.Common.Entities;
using UberStrike.Core.Models.Views;
using UnityEngine;

public class MasBundleUnityView
{
    public BundleView BundleView { get; private set; }
    public string CurrencySymbol { get; set; }
    public string Price { get; set; }
    /// <summary>
    /// The price in points or credits, null when the bundle is paid with real money
    /// </summary>
    public ItemPrice Cost { get; set; }
    public DynamicTexture Icon { get; private set; }
    public DynamicTexture Image { get; private set; }
    public bool IsOwned { get; set; }
    public bool IsValid { get { return !string.IsNullOrEmpty(Price); } }

    public GUIContent PriceTag
    {
        get { return Cost != null ? Cost.PriceTag(false, BundleView.Description) : new GUIContent(CurrencySymbol + Price, BundleView.Description); }
    }

    public BundleCategoryType Category { get { return BundleView.Category; } }

    public MasBundleUnityView(BundleView bundleView)
    {
        BundleView = bundleView;
        Icon = new DynamicTexture(BundleView.IconUrl);
        Image = new DynamicTexture(BundleView.ImageUrl);
    }
}