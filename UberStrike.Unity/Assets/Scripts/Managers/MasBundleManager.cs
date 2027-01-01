using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using Cmune.DataCenter.Common.Entities;
using Cmune.Util;
using UberStrike.DataCenter.Common.Entities;
using UberStrike.WebService.Unity;
using UnityEngine;

public class MasBundleManager : Singleton<MasBundleManager>
{
#if UNITY_STANDALONE_OSX
    [System.Runtime.InteropServices.DllImport("StoreKitReceiptValidator")]
    private static extern string GetReceipt(string receiptPath, string verNumber, bool debugMode);
#endif

    private BasePopupDialog _appStorePopup;

    private Dictionary<BundleCategoryType, List<MasBundleUnityView>> _bundlesPerCategory = new Dictionary<BundleCategoryType, List<MasBundleUnityView>>();

    public int Count { get; private set; }

    /// <summary>
    /// True while the bundles come from the client because the server has none (development builds only)
    /// </summary>
    public bool IsPreview { get; private set; }

    private bool _canMakeMasPayments = false;
    public bool CanMakeMasPayments
    {
        get
        {
            if (!_canMakeMasPayments)
            {
                RefreshCanMakeMasPayments();
            }
            return _canMakeMasPayments;
        }
    }

    public List<MasBundleUnityView> GetBundlesInCategory(BundleCategoryType category)
    {
        List<MasBundleUnityView> boxes;
        if (_bundlesPerCategory.TryGetValue(category, out boxes))
            return boxes;
        else
            return new List<MasBundleUnityView>(0);
    }

    public IEnumerable<MasBundleUnityView> AllItemBundles
    {
        get
        {
            foreach (var category in _bundlesPerCategory)
                if (category.Key != BundleCategoryType.None)
                {
                    foreach (var box in category.Value)
                        yield return box;
                }
        }
    }

    public IEnumerable<MasBundleUnityView> AllBundles
    {
        get
        {
            foreach (var category in _bundlesPerCategory.Values)
                foreach (var box in category)
                    yield return box;
        }
    }

    private MasBundleManager()
    {
#if UNITY_STANDALONE_OSX
        StoreKitMacManager.productListReceived += OnMasProductListReceived;
        StoreKitMacManager.productListRequestFailed += OnMasProductListRequestFailed;
        StoreKitMacManager.purchaseFailed += OnMasPurchaseFailed;
        StoreKitMacManager.purchaseCancelled += OnMasPurchaseCancelled;
        StoreKitMacManager.purchaseSuccessful += OnMasPurchaseSuccessful;
#elif UNITY_IPHONE
        StoreKitManager.productListReceived += OniOSProductListReceived;
        StoreKitManager.productListRequestFailed += OnMasProductListRequestFailed;
        StoreKitManager.purchaseFailed += OnMasPurchaseFailed;
        StoreKitManager.purchaseCancelled += OnMasPurchaseCancelled;
        StoreKitManager.purchaseSuccessful += OniOSPurchaseSuccessful;
#elif UNITY_EDITOR
        _canMakeMasPayments = true;
#endif
    }

    public void Initialize()
    {
        // Runs on every login
        _bundlesPerCategory.Clear();
        Count = 0;
        IsPreview = false;

        // The other channels have no store, so there is nothing to ask the server for
        if (!HasStore)
        {
            if (BundlePreview.IsAllowed) SetPreviewBundles();
            return;
        }

        // Get the Mac App Store packs 
        if (Application.isEditor || ApplicationDataManager.Channel == ChannelType.MacAppStore)
        {
            ShopWebServiceClient.GetBundles(ChannelType.MacAppStore,
                (bundles) => SetBundles(bundles),
                (exception) => CmuneDebug.LogError("Error getting bundles from the server."));
        }
        if (ApplicationDataManager.Channel == ChannelType.IPad || ApplicationDataManager.Channel == ChannelType.IPhone)
        {
            ShopWebServiceClient.GetBundles(ChannelType.IPad,
                (bundles) => SetBundles(bundles),
                (exception) => CmuneDebug.LogError("Error getting bundles from the server."));
        }
    }

    public static bool HasStore
    {
        get
        {
            return Application.isEditor
                || ApplicationDataManager.Channel == ChannelType.MacAppStore
                || ApplicationDataManager.Channel == ChannelType.IPad
                || ApplicationDataManager.Channel == ChannelType.IPhone;
        }
    }

    private void SetPreviewBundles()
    {
        IsPreview = true;
        foreach (var bundle in BundlePreview.Load())
        {
            bundle.IsOwned = IsItemPackOwned(bundle.BundleView.BundleItemViews);
            AddBundle(bundle);
            Count++;
        }
        Debug.Log("[Bundles] The server has no bundles, showing the preview: " + Count);
    }

    private void AddBundle(MasBundleUnityView bundle)
    {
        List<MasBundleUnityView> bundles;
        if (!_bundlesPerCategory.TryGetValue(bundle.Category, out bundles))
        {
            bundles = new List<MasBundleUnityView>();
            _bundlesPerCategory[bundle.Category] = bundles;
        }

        bundles.Add(bundle);
    }

    public void ShowPreviewMessage(MasBundleUnityView bundle)
    {
        PopupSystem.ShowMessage(bundle.BundleView.Name, "This is a preview. The server has no bundles yet, so nothing is paid and nothing is added to your inventory.", PopupSystem.AlertType.Cancel, null, string.Empty, null, LocalizedStrings.OkCaps);
    }

    /// <summary>
    /// Opens a bundle on its shop page. The shop has to be the current page.
    /// </summary>
    public static void ShowInShop(MasBundleUnityView bundle)
    {
        CmuneEventHandler.Route(new SelectShopAreaEvent() { ShopArea = ShopArea.Packs });
        PopupSystem.Show(new MasBundlePopup(bundle));
    }

    /// <summary>
    /// The server has no call to give a bundle to another player yet, so there is only the preview
    /// </summary>
    public bool CanGift { get { return IsPreview; } }

    public void GiftBundle(MasBundleUnityView bundle, PublicProfileView friend)
    {
        if (!CanGift) return;

        InboxManager.Instance.AddGiftPreview(bundle.BundleView.Id);
        PopupSystem.ShowMessage(bundle.BundleView.Name, string.Format("This is a preview. The server can not send gifts yet, so nothing is paid and {0} gets nothing. Your own inbox shows what {0} would get.", friend.Name), PopupSystem.AlertType.Cancel, null, string.Empty, null, LocalizedStrings.OkCaps);
    }

    private void SetBundles(List<BundleView> bundleViews)
    {
        if (bundleViews != null && bundleViews.Count > 0)
        {
            foreach (var view in bundleViews)
            {
                string uniqueId = "";
                if (ApplicationDataManager.Channel == ChannelType.IPad || ApplicationDataManager.Channel == ChannelType.IPhone)
                {
                    uniqueId = view.IosAppStoreUniqueId;
                }
                else
                {
                    uniqueId = view.MacAppStoreUniqueId;
                }

                if (!string.IsNullOrEmpty(uniqueId))
                {
                    AddBundle(new MasBundleUnityView(view));
                }
            }

            GetStoreKitProductData();
        }
        else if (BundlePreview.IsAllowed)
        {
            SetPreviewBundles();
        }
        else
        {
            CmuneDebug.LogError("SetServerBundles: Bundles received from the server were null or empty!");
        }
    }

    private float dialogTimer = 0.0f;

    public IEnumerator StartCancelDialogTimer()
    {
        if (dialogTimer < 5.0f) dialogTimer = 5.0f;

        while (_appStorePopup != null && dialogTimer > 0.0f)
        {
            dialogTimer -= Time.deltaTime;
            yield return new WaitForEndOfFrame();
        }

        if (_appStorePopup != null)
            _appStorePopup.SetAlertType(PopupSystem.AlertType.Cancel);
    }

    public void BuyStoreKitItem(BundleView bundle)
    {
        _appStorePopup = PopupSystem.ShowMessage("In App Purchase", "Opening the App Store, please wait...", PopupSystem.AlertType.None) as BasePopupDialog;
        MonoRoutine.Start(StartCancelDialogTimer());
#if UNITY_STANDALONE_OSX
        StoreKitMacBinding.purchaseProduct(bundle.MacAppStoreUniqueId, 1);
#elif UNITY_IPHONE
        StoreKitiOSBinding.purchaseProduct(bundle.IosAppStoreUniqueId, 1);
#endif
    }

    public void RefreshCanMakeMasPayments()
    {
#if UNITY_STANDALONE_OSX
        _canMakeMasPayments = StoreKitMacBinding.canMakePayments();
#elif UNITY_IPHONE
        _canMakeMasPayments = StoreKitiOSBinding.canMakePayments();
#endif
        Debug.Log("Refreshing payment support: " + _canMakeMasPayments);
    }

    private void GetStoreKitProductData()
    {
#if UNITY_EDITOR
#elif UNITY_IPHONE
        string[] productIdentifiers = new string[AllBundles.Count()];
        int i = 0;
        foreach (var bundle in AllBundles)
        {
            productIdentifiers[i] = bundle.BundleView.IosAppStoreUniqueId;
            i++;
        }
        StoreKitiOSBinding.requestProductData(productIdentifiers);
        Count = 0;
        foreach (var bundle in AllBundles)
        {
            bundle.CurrencySymbol = "$";
            bundle.Price = bundle.BundleView.USDPrice.ToString("N2");
            bundle.IsOwned = IsItemPackOwned(bundle.BundleView.BundleItemViews);
            Count++;
        }
#elif UNITY_STANDALONE_OSX
        // Get the Mas Bundles
        // Comma delimited list of product ID's from iTunesConnect. MUST match exactly what you have there!
        string productIdentifiers = string.Empty;
        foreach (var bundle in AllBundles)
        {
            productIdentifiers += bundle.BundleView.MacAppStoreUniqueId + ",";
        }
        StoreKitMacBinding.requestProductData(productIdentifiers);
#endif
    }

    private void BuyMasBundle(MasBundleUnityView bundle, string transactionIdentifier)
    {
        MonoRoutine.Start(StartBuyMasBundle(transactionIdentifier, bundle.BundleView.Id));
    }

    private IEnumerator StartBuyMasBundle(string transactionIdentifier, int bundleId)
    {
        yield return new WaitForSeconds(1.0f);

        var popupDialog = PopupSystem.ShowMessage("Updating", "Completing your In App Purchase, please wait...", PopupSystem.AlertType.None);

        if (ApplicationDataManager.Channel == ChannelType.MacAppStore)
        {
            // Attribute the item and record the receipt
            yield return UberStrike.WebService.Unity.ShopWebServiceClient.BuyMasBundle(PlayerDataManager.CmidSecure,
                bundleId,
                transactionIdentifier,
                UberStrikeCommonConfig.ApplicationId,
                (success) =>
                {
                    PopupSystem.HideMessage(popupDialog);
                    if (success)
                    {
                        OnBundlePurchased(bundleId);
                    }
                    else
                    {
                        PopupSystem.HideMessage(popupDialog);
                        PopupSystem.ShowMessage(LocalizedStrings.Error, "There was an error completing your purchase.\nPlease contact support@cmune.com");
                    }
                },
                (exception) =>
                {
                    PopupSystem.HideMessage(popupDialog);
                    CmuneDebug.LogError("Error - ShopWebServiceClient.BuyMasBundle(): " + exception.Message);
                });
        }
        else if (ApplicationDataManager.Channel == ChannelType.IPad)
        {
            yield return UberStrike.WebService.Unity.ShopWebServiceClient.BuyiPadBundle(PlayerDataManager.CmidSecure,
                bundleId,
                transactionIdentifier,
                UberStrikeCommonConfig.ApplicationId,
                (success) =>
                {
                    PopupSystem.HideMessage(popupDialog);
                    if (success)
                    {
                        OnBundlePurchased(bundleId);
                    }
                    else
                    {
                        PopupSystem.HideMessage(popupDialog);
                        PopupSystem.ShowMessage(LocalizedStrings.Error, "There was an error completing your purchase.\nPlease contact support@cmune.com");
                    }
                },
                (exception) =>
                {
                    PopupSystem.HideMessage(popupDialog);
                    CmuneDebug.LogError("Error - ShopWebServiceClient.BuyMasBundle(): " + exception.Message);
                });
        }
        else if (ApplicationDataManager.Channel == ChannelType.IPad)
        {
            yield return UberStrike.WebService.Unity.ShopWebServiceClient.BuyiPhoneBundle(PlayerDataManager.CmidSecure,
                bundleId,
                transactionIdentifier,
                UberStrikeCommonConfig.ApplicationId,
                (success) =>
                {
                    PopupSystem.HideMessage(popupDialog);
                    if (success)
                    {
                        OnBundlePurchased(bundleId);
                    }
                    else
                    {
                        PopupSystem.HideMessage(popupDialog);
                        PopupSystem.ShowMessage(LocalizedStrings.Error, "There was an error completing your purchase.\nPlease contact support@cmune.com");
                    }
                },
                (exception) =>
                {
                    PopupSystem.HideMessage(popupDialog);
                    CmuneDebug.LogError("Error - ShopWebServiceClient.BuyMasBundle(): " + exception.Message);
                });
        }
    }

    private void OnBundlePurchased(int bundleId)
    {
        var bundle = AllBundles.FirstOrDefault(p => p.BundleView.Id == bundleId);

        if (bundle != null)
        {
            // We bought a credits or points pack
            if (bundle.BundleView.Credits > 0 || bundle.BundleView.Points > 0)
            {
                // Show the animation in the global UI ribbon if points or credits are attributed
                if (bundle.BundleView.Credits > 0)
                    GlobalUIRibbon.Instance.AddCreditsEvent(bundle.BundleView.Credits);
                if (bundle.BundleView.Points > 0)
                    GlobalUIRibbon.Instance.AddPointsEvent(bundle.BundleView.Points);

                // Refresh the players points / credits balance
                ApplicationDataManager.Instance.RefreshWallet();
            }
            else // We bought a bundle of items
            {
                // Show items attributed in a popup dialog
                List<IUnityItem> items = new List<IUnityItem>(8);
                for (int i = 0; i < bundle.BundleView.BundleItemViews.Count && i < 8; i++)
                {
                    items.Add(ItemManager.Instance.GetItemInShop(bundle.BundleView.BundleItemViews[i].ItemId));
                }
                PopupSystem.ShowItems("Purchase Successful", "New Items have been added to your inventory!", items);

                // Update the players inventory
                UberStrike.WebService.Unity.UserWebServiceClient.GetInventory(
                     PlayerDataManager.CmidSecure,
                     (inventory) =>
                     {
                         InventoryManager.Instance.UpdateInventoryItems(inventory);

                         // Update the IsOwned status of all bundles
                         foreach (MasBundleUnityView masBundle in AllBundles)
                         {
                             masBundle.IsOwned = IsItemPackOwned(masBundle.BundleView.BundleItemViews);
                         }
                     },
                     (exception) => CmuneDebug.LogError("Exception getting inventory: " + exception.Message)
                     );
            }
        }
        else
        {
            Debug.LogError("No MasBundle found with ID: " + bundleId);
        }
    }

    private bool IsItemPackOwned(List<BundleItemView> items)
    {
        // If there are no items in the list, let's assume the player doesn't "own" the bundle - used for credits and points bundles
        if (items.Count > 0)
        {
            foreach (var item in items)
            {
                if (!InventoryManager.Instance.IsItemInInventory(item.ItemId))
                {
                    return false;
                }
            }
            return true;
        }
        else
        {
            return false;
        }
    }

    private List<InAppPurchase> GetInAppPurchases(List<KeyValuePair<string, string>> receiptList)
    {
        // Iterate through all In App Purchases and put into a list
        List<InAppPurchase> inAppPurchases = new List<InAppPurchase>();
        if (receiptList.Exists(p => p.Key == "InApp"))
        {
            foreach (KeyValuePair<string, string> kvp in receiptList.FindAll(p => p.Key == "InApp"))
            {
                inAppPurchases.Add(ParseInAppPurchase(kvp.Value));
            }
        }
        return inAppPurchases;
    }

    private List<KeyValuePair<string, string>> ParseXmlReceipt(string receiptXml)
    {
        List<KeyValuePair<string, string>> receiptList = new List<KeyValuePair<string, string>>();

        if (string.IsNullOrEmpty(receiptXml) || receiptXml.Contains("<MASRECEIPT>Invalid</MASRECEIPT>"))
        {
            CmuneDebug.LogError("Receipt XML is invalid.");
        }
        else
        {
            try
            {
                XmlReader xmlReader = XmlReader.Create(new StringReader(receiptXml));
                while (xmlReader.Read())
                {
                    if (xmlReader.NodeType == XmlNodeType.Element && xmlReader.Name != "MASRECEIPT")
                    {
                        receiptList.Add(new KeyValuePair<string, string>(xmlReader.Name, xmlReader.ReadString()));
                    }
                }
            }
            catch (Exception ex)
            {
                CmuneDebug.LogError("Receipt XML was malformed.\n" + ex.Message);
            }
        }

        return receiptList;
    }

    private InAppPurchase ParseInAppPurchase(string inAppPurchaseText)
    {
        InAppPurchase inAppPurchase = new InAppPurchase();

        try
        {
            // Remove unwanted chars
            string cleanedData = inAppPurchaseText.Replace("(", "").Replace(")", "").Replace("{", "").Replace("}", "");
            cleanedData = cleanedData.Trim();

            // Split the data into an array and trim
            string[] fields = cleanedData.Split(';');
            fields = TrimStringArray(fields);

            foreach (string str in fields)
            {
                string[] row = str.Split('=');
                row = TrimStringArray(row);
                if (!string.IsNullOrEmpty(row[0]))
                {
                    switch (row[0])
                    {
                        case "PurchaseDate":
                            inAppPurchase.PurchaseDate = row[1].Replace("\"", "");
                            break;
                        case "ProductIdentifier":
                            inAppPurchase.ProductIdentifier = row[1].Replace("\"", "");
                            break;
                        case "TransactionIdentifier":
                            inAppPurchase.TransactionIdentifier = row[1];
                            break;
                        case "Quantity":
                            inAppPurchase.Quantity = row[1];
                            break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            CmuneDebug.LogError("Unable to parse In App Purchase.\n" + ex.Message);
        }

        return inAppPurchase;
    }

    private string[] TrimStringArray(string[] stringArray)
    {
        string[] returnArray = stringArray;

        for (int i = 0; i < returnArray.Length; i++)
        {
            returnArray[i] = returnArray[i].Trim();
        }
        return returnArray;
    }

    public MasBundleUnityView GetNextItem(MasBundleUnityView currentItem)
    {
        var boxes = new List<MasBundleUnityView>(AllItemBundles);
        if (boxes.Count > 0)
        {
            int index = boxes.FindIndex(i => i == currentItem);

            //take a random item if the current item doesn't exist (e.g. daily login)
            if (index < 0)
            {
                return boxes[UnityEngine.Random.Range(0, boxes.Count)];
            }
            //otherwise just take the next one in the list
            else
            {
                int next = (index + 1) % boxes.Count;
                return boxes[next];
            }
        }
        else
        {
            return currentItem;
        }
    }

    public MasBundleUnityView GetPreviousItem(MasBundleUnityView currentItem)
    {
        var boxes = new List<MasBundleUnityView>(AllItemBundles);
        if (boxes.Count > 0)
        {
            int index = boxes.FindIndex(i => i == currentItem);

            //take a random item if the current item doesn't exist (e.g. daily login)
            if (index < 0)
            {
                return boxes[UnityEngine.Random.Range(0, boxes.Count)];
            }
            //otherwise just take the next one in the list
            else
            {
                int next = (index - 1 + boxes.Count) % boxes.Count;
                return boxes[next];
            }
        }
        else
        {
            return currentItem;
        }
    }

    #region MAS callback functions

    private void OnMasPurchaseFailed(string error)
    {
        if (_appStorePopup != null)
            PopupSystem.HideMessage(_appStorePopup);

        PopupSystem.ShowMessage("Purchase Failed", "Sorry, it seems your purchase failed.\n Please contact support@cmune.com");
    }

    private void OnMasPurchaseCancelled(string error)
    {
        if (_appStorePopup != null)
            PopupSystem.HideMessage(_appStorePopup);

        PopupSystem.ShowMessage("Purchase Cancelled", "Your purchase was cancelled.");
    }

    private void OniOSPurchaseSuccessful(StoreKitiOSTransaction transaction)
    {
        if (_appStorePopup != null)
            PopupSystem.HideMessage(_appStorePopup);

        CmuneDebug.Log(string.Format("OniOSPurchaseSuccessful: ProductIdenitifier={0} Receipt={1} Quantity={2}", transaction.productIdentifier, transaction.base64EncodedTransactionReceipt, transaction.quantity));

        // Attribute the pack to the player
        var bundle = AllBundles.FirstOrDefault(p => p.BundleView.IosAppStoreUniqueId == transaction.productIdentifier);
        if (bundle != null)
        {
            BuyMasBundle(bundle, transaction.base64EncodedTransactionReceipt);
        }
        else
        {
            Debug.LogError("No MasBundle found with ProductIdentifier: " + transaction.productIdentifier);
        }
    }

    private void OnMasPurchaseSuccessful(string productIdentifier, string unusedReceipt, int unusedQuantity)
    {
        if (_appStorePopup != null)
            PopupSystem.HideMessage(_appStorePopup);

        //CmuneDebug.Log(string.Format("OnMasPurchaseSuccessful: ProductIdenitifier={0} Receipt={1} Quantity={2}", productIdentifier, unusedReceipt, unusedQuantity));

        // Read the receipt from disk and load
        List<KeyValuePair<string, string>> receiptList = new List<KeyValuePair<string, string>>();

#if UNITY_STANDALONE_OSX
        receiptList = ParseXmlReceipt(GetReceipt(Application.dataPath + "/_MASReceipt/receipt", ApplicationDataManager.VersionShort, false));
#endif

        // Get all the In App Purchases we can find in the receipt
        List<InAppPurchase> inAppPurchases = GetInAppPurchases(receiptList);

        // Match the productIdentifier sent by the StoreKit callback with the one in our receipt
        InAppPurchase inAppPurchase = new InAppPurchase();
        if (inAppPurchases.Exists(p => p.ProductIdentifier == productIdentifier))
            inAppPurchase = inAppPurchases.Find(p => p.ProductIdentifier == productIdentifier);
        else
            CmuneDebug.LogError("Unable to find any In App Purchases in the receipt.");

        // Ensure that we have valid data (i.e. ProductId, Transaction
        if (!string.IsNullOrEmpty(inAppPurchase.TransactionIdentifier))
        {
            // Find the bundle we just purchased from the storeKitBundles, we'll use it's ID later
            var bundle = AllBundles.FirstOrDefault(p => p.BundleView.MacAppStoreUniqueId == productIdentifier);
            if (bundle != null)
            {
                // Attribute the pack to the player
                BuyMasBundle(bundle, inAppPurchase.TransactionIdentifier);
            }
            else
            {
                Debug.LogError("No MasBundle found with ProductIdentifier: " + productIdentifier);
            }
        }
        else
        {
            PopupSystem.ShowMessage(LocalizedStrings.Error, "There was an error completing your purchase.\nPlease contact support@cmune.com");
        }
    }

    private void OnMasProductListRequestFailed(string error)
    {
        CmuneDebug.LogError("Error Getting MAS Product List (" + error + ")");
    }

    void OniOSProductListReceived(List<StoreKitiOSProduct> productList)
    {
        productList.Sort(delegate(StoreKitiOSProduct s1, StoreKitiOSProduct s2) { return s1.price.CompareTo(s2.price); });

        foreach (StoreKitiOSProduct storeKitiOSProduct in productList)
        {
            Count = 0;
            var bundleView = AllBundles.FirstOrDefault(b => b.BundleView.IosAppStoreUniqueId == storeKitiOSProduct.productIdentifier);
            if (bundleView != null)
            {
                bundleView.CurrencySymbol = storeKitiOSProduct.currencySymbol;
                bundleView.Price = storeKitiOSProduct.price;
                bundleView.IsOwned = IsItemPackOwned(bundleView.BundleView.BundleItemViews);
                Count++;
            }
            else
            {
                CmuneDebug.LogWarning("Could not find matching Server Bundle: " + storeKitiOSProduct.productIdentifier);
            }
        }
    }

    private void OnMasProductListReceived(List<StoreKitMacProductModel> productList)
    {
        productList.Sort(delegate(StoreKitMacProductModel s1, StoreKitMacProductModel s2) { return s1.Price.CompareTo(s2.Price); });

        foreach (StoreKitMacProductModel storeKitMacProduct in productList)
        {
            Count = 0;
            var bundleView = AllBundles.FirstOrDefault(b => b.BundleView.MacAppStoreUniqueId == storeKitMacProduct.ProductIdentifier);
            if (bundleView != null)
            {
                bundleView.CurrencySymbol = storeKitMacProduct.CurrencySymbol;
                bundleView.Price = storeKitMacProduct.Price;
                bundleView.IsOwned = IsItemPackOwned(bundleView.BundleView.BundleItemViews);
                Count++;
            }
            else
            {
                CmuneDebug.LogWarning("Could not find matching Server Bundle: " + storeKitMacProduct.ProductIdentifier);
            }
        }
    }

    #endregion

    public class InAppPurchase
    {
        public string PurchaseDate = string.Empty;
        public string TransactionIdentifier = string.Empty;
        public string ProductIdentifier = string.Empty;
        public string Quantity = string.Empty;

        public InAppPurchase()
        {
            PurchaseDate = string.Empty;
            TransactionIdentifier = string.Empty;
            ProductIdentifier = string.Empty;
            Quantity = string.Empty;
        }

        public InAppPurchase(string purchaseDate, string transactionIdentifier, string productIdentifier, string quantity)
        {
            PurchaseDate = purchaseDate;
            TransactionIdentifier = transactionIdentifier;
            ProductIdentifier = productIdentifier;
            Quantity = quantity;
        }

        public override string ToString()
        {
            return string.Format("PurchaseDate={0} TransactionIdentifier={1} ProductIdentifier={2} Quantity={3}", PurchaseDate, TransactionIdentifier, ProductIdentifier, Quantity);
        }
    }
}