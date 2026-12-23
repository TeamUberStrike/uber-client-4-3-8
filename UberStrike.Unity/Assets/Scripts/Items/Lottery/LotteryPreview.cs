using System;
using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using UnityEngine;

/// <summary>
/// The boxes and prizes of Resources/Lottery/boxes.json. The server is meant to be filled with the
/// same list. Until it has any, a development build shows these and rolls them on the client, so the
/// screens can be tried out. Nothing is paid and nothing is won in the preview.
/// </summary>
public static class LotteryPreview
{
    private const string ResourceName = "Lottery/boxes";

    private static readonly TimeSpan DailyInterval = TimeSpan.FromHours(24);

    private static readonly Dictionary<int, Box> _boxes = new Dictionary<int, Box>();

    public static bool IsAllowed
    {
        get { return ApplicationDataManager.BuildType == BuildType.Dev; }
    }

    public static void Load(List<MysteryBoxUnityView> mysteryBoxes, List<LuckyDrawUnityView> luckyDraws)
    {
        var text = Resources.Load<TextAsset>(ResourceName);
        if (text == null)
        {
            Debug.LogError("[Lottery] " + ResourceName + " is missing");
            return;
        }

        var data = JsonUtility.FromJson<BoxList>(text.text);

        _boxes.Clear();
        foreach (var box in data.MysteryBoxes)
        {
            if (!HasPrizes(box.Name, box.MysteryBoxItems)) continue;

            _boxes[box.Id] = box;
            mysteryBoxes.Add(new MysteryBoxUnityView()
            {
                Id = box.Id,
                Name = box.Name,
                Description = box.Description,
                Price = box.Price,
                UberStrikeCurrencyType = Parse<UberStrikeCurrencyType>(box.Currency),
                IconUrl = box.IconUrl,
                ImageUrl = box.ImageUrl,
                Category = Parse<BundleCategoryType>(box.Category),
                IsAvailableInShop = box.IsAvailableInShop,
                ExposeItemsToPlayers = box.ExposeItemsToPlayers,
                ItemsAttributed = box.ItemsAttributed,
                PointsAttributed = box.PointsAttributed,
                PointsAttributedWeight = box.PointsAttributedWeight,
                CreditsAttributed = box.CreditsAttributed,
                CreditsAttributedWeight = box.CreditsAttributedWeight,
                MysteryBoxItems = ToViews(box.MysteryBoxItems),
            });
        }

        foreach (var draw in data.LuckyDraws)
        {
            if (!draw.LuckyDrawSets.TrueForAll(s => HasPrizes(draw.Name, s.LuckyDrawSetItems))) continue;

            var sets = new List<LuckyDrawSetUnityView>();
            foreach (var set in draw.LuckyDrawSets)
            {
                sets.Add(new LuckyDrawSetUnityView()
                {
                    Id = set.Id,
                    LuckyDrawId = draw.Id,
                    SetWeight = set.SetWeight,
                    ImageUrl = set.ImageUrl,
                    ExposeItemsToPlayers = set.ExposeItemsToPlayers,
                    PointsAttributed = set.PointsAttributed,
                    CreditsAttributed = set.CreditsAttributed,
                    LuckyDrawSetItems = ToViews(set.LuckyDrawSetItems),
                });
            }

            luckyDraws.Add(new LuckyDrawUnityView()
            {
                Id = draw.Id,
                Name = draw.Name,
                Description = draw.Description,
                Price = draw.Price,
                UberStrikeCurrencyType = Parse<UberStrikeCurrencyType>(draw.Currency),
                IconUrl = draw.IconUrl,
                Category = Parse<BundleCategoryType>(draw.Category),
                IsAvailableInShop = draw.IsAvailableInShop,
                LuckyDrawSets = sets,
            });
        }
    }

    /// <summary>
    /// The daily draw is back 24 hours after the last spin of this account. Only for the preview: the
    /// real limit is on the server, which sends the daily draw with the login when it is available.
    /// </summary>
    public static bool IsDailyAvailable(int cmid, DateTime now)
    {
        long ticks;
        if (!long.TryParse(PlayerPrefs.GetString(DailyKey(cmid), string.Empty), out ticks)) return true;

        var passed = TimeSpan.FromTicks(now.Ticks - ticks);
        return passed >= DailyInterval || passed < TimeSpan.Zero;
    }

    public static void SetDailySpin(int cmid, DateTime now)
    {
        PlayerPrefs.SetString(DailyKey(cmid), now.Ticks.ToString());
        PlayerPrefs.Save();
    }

    private static string DailyKey(int cmid)
    {
        return "LotteryPreview_DailySpin_" + cmid;
    }

    /// <returns>the id of the set that was won, like the server</returns>
    public static int Roll(LuckyDrawUnityView draw)
    {
        var weights = new List<int>();
        foreach (var set in draw.LuckyDrawSets)
            weights.Add(set.SetWeight);

        return draw.LuckyDrawSets[Pick(weights)].Id;
    }

    /// <returns>the prizes that were won, like the server</returns>
    public static List<MysteryBoxWonItemUnityView> Roll(MysteryBoxUnityView view)
    {
        var prizes = new List<MysteryBoxWonItemUnityView>();
        var weights = new List<int>();

        foreach (var item in _boxes[view.Id].MysteryBoxItems)
        {
            prizes.Add(new MysteryBoxWonItemUnityView() { ItemIdWon = item.ItemId });
            weights.Add(item.ItemWeight);
        }
        if (view.PointsAttributed > 0)
        {
            prizes.Add(new MysteryBoxWonItemUnityView() { PointWon = view.PointsAttributed });
            weights.Add(view.PointsAttributedWeight);
        }
        if (view.CreditsAttributed > 0)
        {
            prizes.Add(new MysteryBoxWonItemUnityView() { CreditWon = view.CreditsAttributed });
            weights.Add(view.CreditsAttributedWeight);
        }

        var won = new List<MysteryBoxWonItemUnityView>();
        for (int i = 0; i < view.ItemsAttributed && prizes.Count > 0; i++)
        {
            int index = Pick(weights);
            won.Add(prizes[index]);
            prizes.RemoveAt(index);
            weights.RemoveAt(index);
        }
        return won;
    }

    private static int Pick(List<int> weights)
    {
        int total = 0;
        foreach (int weight in weights)
            total += weight;

        int roll = UnityEngine.Random.Range(0, total);
        for (int i = 0; i < weights.Count; i++)
        {
            roll -= weights[i];
            if (roll < 0) return i;
        }
        return weights.Count - 1;
    }

    /// <summary>
    /// A prize can be newer than this client. Its box is left out then, as the prize could not be shown.
    /// </summary>
    private static bool HasPrizes(string name, List<Item> items)
    {
        foreach (var item in items)
        {
            if (ItemManager.Instance.GetItemInShop(item.ItemId) == null)
            {
                Debug.LogWarning("[Lottery] " + name + " is left out, item " + item.ItemId + " is not in this client");
                return false;
            }
        }
        return true;
    }

    private static List<BundleItemView> ToViews(List<Item> items)
    {
        var views = new List<BundleItemView>();
        foreach (var item in items)
        {
            views.Add(new BundleItemView()
            {
                ItemId = item.ItemId,
                Amount = item.Amount,
                Duration = Parse<BuyingDurationType>(item.Duration),
            });
        }
        return views;
    }

    private static T Parse<T>(string value)
    {
        return (T)Enum.Parse(typeof(T), value);
    }

#pragma warning disable 0649
    [Serializable]
    private class BoxList
    {
        public List<Box> MysteryBoxes;
        public List<Draw> LuckyDraws;
    }

    [Serializable]
    private class Box
    {
        public int Id;
        public string Name;
        public string Description;
        public int Price;
        public string Currency;
        public string Category;
        public bool IsAvailableInShop;
        public string IconUrl;
        public string ImageUrl;
        public bool ExposeItemsToPlayers;
        public int ItemsAttributed;
        public int PointsAttributed;
        public int PointsAttributedWeight;
        public int CreditsAttributed;
        public int CreditsAttributedWeight;
        public List<Item> MysteryBoxItems;
    }

    [Serializable]
    private class Draw
    {
        public int Id;
        public string Name;
        public string Description;
        public int Price;
        public string Currency;
        public string Category;
        public bool IsAvailableInShop;
        public string IconUrl;
        public List<Set> LuckyDrawSets;
    }

    [Serializable]
    private class Set
    {
        public int Id;
        public int SetWeight;
        public string ImageUrl;
        public bool ExposeItemsToPlayers;
        public int PointsAttributed;
        public int CreditsAttributed;
        public List<Item> LuckyDrawSetItems;
    }

    [Serializable]
    private class Item
    {
        public int ItemId;
        public int Amount;
        public string Duration;
        public int ItemWeight;
    }
#pragma warning restore 0649
}
