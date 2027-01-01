using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using UnityEngine;
using System.Linq;
using System;
using Cmune.Util;

public class LotteryManager : Singleton<LotteryManager>
{
    public const int IMG_WIDTH = 282;
    public const int IMG_HEIGHT = 317;

    private Dictionary<BundleCategoryType, List<LotteryShopItem>> _lotteryItems;
    private List<LuckyDrawShopItem> _luckyDrawItems;

    private LotteryPopupTask2 _task;
    private int _refreshId;
    private int _emptyLists;
    private LuckyDrawShopItem _dailyPreview;
    private bool _isDailyPreviewRequested;

    /// <summary>
    /// True while the boxes come from the client because the server has none (development builds only)
    /// </summary>
    public bool IsPreview { get; private set; }

    private LotteryManager()
    {
        _luckyDrawItems = new List<LuckyDrawShopItem>();
        _lotteryItems = new Dictionary<BundleCategoryType, List<LotteryShopItem>>();
    }

    private IEnumerable<LotteryShopItem> GetAllItemsOfType(Type type)
    {
        foreach (var list in _lotteryItems.Values)
        {
            foreach (var item in list)
            {
                if (item.GetType() == type)
                    yield return item;
            }
        }
    }

    public void RefreshLotteryItems()
    {
        // This runs on every login, so start from an empty list and ignore answers to an older request
        _lotteryItems.Clear();
        _luckyDrawItems.Clear();
        IsPreview = false;
        _emptyLists = 0;
        _dailyPreview = null;
        _isDailyPreviewRequested = false;
        _refreshId++;

        GetAllLuckyDraws(_refreshId);
        GetAllMysteryBoxes(_refreshId);
    }

    public void RollLuckyDraw(LuckyDrawShopItem item, Action<int> onResult, Action<Exception> onError)
    {
        if (IsPreview)
        {
            if (item == _dailyPreview) LotteryPreview.SetDailySpin(PlayerDataManager.CmidSecure, ApplicationDataManager.ServerDateTime);
            onResult(LotteryPreview.Roll(item.View));
        }
        else
            UberStrike.WebService.Unity.ShopWebServiceClient.RollLuckyDraw(PlayerDataManager.CmidSecure, item.View.Id, ApplicationDataManager.Channel, onResult, onError);
    }

    public void RollMysteryBox(MysteryBoxShopItem item, Action<List<MysteryBoxWonItemUnityView>> onResult, Action<Exception> onError)
    {
        if (IsPreview)
            onResult(LotteryPreview.Roll(item.View));
        else
            UberStrike.WebService.Unity.ShopWebServiceClient.RollMysteryBox(PlayerDataManager.CmidSecure, item.View.Id, ApplicationDataManager.Channel, onResult, onError);
    }

    public bool TryGetBundle(BundleCategoryType bundle, out List<LotteryShopItem> items)
    {
        return _lotteryItems.TryGetValue(bundle, out items);
    }

    public void ShowNextItem(LotteryShopItem currentItem)
    {
        var boxes = new List<LotteryShopItem>(GetAllItemsOfType(currentItem.GetType()));
        if (boxes.Count > 0)
        {
            int index = boxes.FindIndex(i => i == currentItem);

            //take a random item if the current item doesn't exist (e.g. daily login)
            if (index < 0)
            {
                boxes[UnityEngine.Random.Range(0, boxes.Count)].Use();
            }
            //otherwise just take the next one in the list
            else
            {
                int next = (index + 1) % boxes.Count;
                boxes[next].Use();
            }
        }
    }

    public void ShowPreviousItem(LotteryShopItem currentItem)
    {
        var boxes = new List<LotteryShopItem>(GetAllItemsOfType(currentItem.GetType()));
        if (boxes.Count > 0)
        {
            int index = boxes.FindIndex(i => i == currentItem);

            //take a random item if the current item doesn't exist (e.g. daily login)
            if (index < 0)
            {
                boxes[UnityEngine.Random.Range(0, boxes.Count)].Use();
            }
            //otherwise just take the next one in the list
            else
            {
                int next = (index - 1 + boxes.Count) % boxes.Count;
                boxes[next].Use();
            }
        }
    }

    public LuckyDrawPopup RunLuckyDraw(LuckyDrawShopItem item)
    {
        var popup = new LuckyDrawPopup(item);
        StartTask(popup);
        return popup;
    }

    /// <summary>
    /// The free draw that opens after the login
    /// </summary>
    public void RunDailyLuckyDraw(LuckyDrawShopItem item)
    {
        var popup = RunLuckyDraw(item);
        popup.ShowNavigationArrows = false;
        popup.HelpText = string.IsNullOrEmpty(item.View.Description) ? "CLAIM YOUR DAILY LUCK" : item.View.Description;
    }

    /// <summary>
    /// The login had no daily draw. Show the one of the preview, as soon as it is clear that there is a preview.
    /// </summary>
    public void RequestDailyPreview()
    {
        _isDailyPreviewRequested = true;
        ShowDailyPreview();
    }

    private void ShowDailyPreview()
    {
        if (!_isDailyPreviewRequested || _dailyPreview == null) return;

        _isDailyPreviewRequested = false;

        //the player could already be somewhere else when the lists arrive late
        if (MenuPageManager.IsCurrentPage(PageType.Home) && LotteryPreview.IsDailyAvailable(PlayerDataManager.CmidSecure, ApplicationDataManager.ServerDateTime))
            RunDailyLuckyDraw(_dailyPreview);
    }

    public void RunMysteryBox(MysteryBoxShopItem item)
    {
        StartTask(new MysteryBoxPopup(item));
    }

    private void StartTask(LotteryPopupDialog dialog)
    {
        _task = new LotteryPopupTask2(dialog);

        PopupSystem.Show(dialog);
    }

    private void AddItem(LotteryShopItem item)
    {
        List<LotteryShopItem> items;
        if (!_lotteryItems.TryGetValue(item.Category, out items))
        {
            items = new List<LotteryShopItem>();
            _lotteryItems[item.Category] = items;
        }

        // cheap boxes first, boxes with the same price keep their order
        int index = items.FindIndex(i => i.Price.Price > item.Price.Price);
        items.Insert(index < 0 ? items.Count : index, item);
    }

    private void AddMysteryBoxes(List<MysteryBoxUnityView> list)
    {
        foreach (var mysteryBox in list)
        {
            if (mysteryBox.IsAvailableInShop)
                AddItem(mysteryBox.ToUnityItem());
        }
    }

    private void AddLuckyDraws(List<LuckyDrawUnityView> list)
    {
        foreach (var luckyDraw in list)
        {
            if (!luckyDraw.IsAvailableInShop) continue;

            var unityItem = luckyDraw.ToUnityItem();
            AddItem(unityItem);
            _luckyDrawItems.Add(unityItem);
        }
    }

    private void OnListReceived(int count)
    {
        if (count == 0) _emptyLists++;

        // Both lists came back empty: the server has no boxes yet
        if (_emptyLists == 2 && LotteryPreview.IsAllowed)
        {
            Debug.Log("[Lottery] The server has no boxes, showing the preview");
            IsPreview = true;

            var mysteryBoxes = new List<MysteryBoxUnityView>();
            var luckyDraws = new List<LuckyDrawUnityView>();
            LotteryPreview.Load(mysteryBoxes, luckyDraws);
            AddMysteryBoxes(mysteryBoxes);
            AddLuckyDraws(luckyDraws);

            var daily = luckyDraws.Find(d => d.Category == BundleCategoryType.Login);
            if (daily != null) _dailyPreview = daily.ToUnityItem();
            ShowDailyPreview();
        }
    }

    private void GetAllMysteryBoxes(int refreshId)
    {
        UberStrike.WebService.Unity.ShopWebServiceClient.GetAllMysteryBoxs(
            (list) =>
            {
                if (refreshId != _refreshId) return;

                AddMysteryBoxes(list);
                OnListReceived(list.Count);
            },
            (ex) =>
            {
                Debug.LogError("MysteryBoxManager failed with: " + ex.Message);
            });
    }

    private void GetAllLuckyDraws(int refreshId)
    {
        UberStrike.WebService.Unity.ShopWebServiceClient.GetAllLuckyDraws(
            (list) =>
            {
                if (refreshId != _refreshId) return;

                AddLuckyDraws(list);
                OnListReceived(list.Count);
            },
            (ex) =>
            {
                Debug.LogError("GetAllLuckyDraws failed with: " + ex.Message);
            });
    }
}