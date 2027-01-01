using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using UnityEngine;

/// <summary>
/// Picks the friend who gets a bundle as a gift
/// </summary>
public class GiftBundlePopup : LotteryPopupDialog
{
    private const int Columns = 3;
    private const int CellHeight = 40;
    private const int CellGap = 6;
    private const int Border = 20;
    private const int ScrollbarWidth = 18;

    private readonly MasBundleUnityView _bundle;
    private readonly SearchBarGUI _searchBar = new SearchBarGUI("SearchGiftFriend");
    private readonly List<PublicProfileView> _friends = new List<PublicProfileView>();

    private PublicProfileView _selected;
    private Vector2 _scroll;
    private string _lastFilter = string.Empty;
    private float _nextListUpdate;

    public GiftBundlePopup(MasBundleUnityView bundle)
    {
        _bundle = bundle;
        Title = "Gift " + bundle.BundleView.Name;
        Text = "Choose a friend who gets this bundle.";

        Width = 700;
        Height = (int)Mathf.Clamp(MobileMenuScale.VirtualHeight - GlobalUIRibbon.HEIGHT - 10, 320, 500);

        if (PlayerDataManager.IsPlayerLoggedIn && Time.time > CommsManager.Instance.NextFriendsRefresh)
        {
            MonoRoutine.Start(CommsManager.Instance.GetContactsByGroups());
        }
    }

    protected override void DrawPlayGUI(Rect rect)
    {
        GUITools.OutlineLabel(new Rect(0, 10, rect.width, 30), Title, BlueStonez.label_interparkbold_18pt, 1, Color.white, ColorScheme.GuiTeamBlue.SetAlpha(0.5f));
        GUI.Label(new Rect(30, 35, rect.width - 60, 30), Text, BlueStonez.label_interparkbold_13pt);

        // The clear button of the search bar sits at y = 8
        GUI.BeginGroup(new Rect(Border, 62, 260, 36));
        _searchBar.Draw(new Rect(0, 8, 260, 20));
        GUI.EndGroup();

        DrawFriends(new Rect(Border, 100, rect.width - 2 * Border, rect.height - 160));

        string receiver = _selected != null ? "To: " + GetName(_selected) : "To: -";
        GUI.Label(new Rect(Border, rect.height - 47, 300, 30), receiver, BlueStonez.label_interparkbold_16pt_left);

        if (GUITools.Button(new Rect(rect.width - Border - 140 - 100, rect.height - 47, 90, 30), new GUIContent(LocalizedStrings.Cancel), BlueStonez.button))
        {
            PopupSystem.HideMessage(this);
        }

        GUITools.PushGUIState();
        GUI.enabled &= _selected != null && _bundle.IsValid;
        Rect priceRect = new Rect(rect.width - Border - 140, rect.height - 47, 140, 30);
        if (GUITools.Button(priceRect, GUIContent.none, BlueStonez.buttongold_large_price))
        {
            Confirm(_selected);
        }
        GUITools.DrawPrice(priceRect, _bundle.PriceTag, BlueStonez.buttongold_large_price);
        GUITools.PopGUIState();
    }

    private void DrawFriends(Rect rect)
    {
        UpdateList();

        GUI.Box(rect, GUIContent.none, BlueStonez.box_grey38);

        if (_friends.Count == 0)
        {
            GUI.Label(rect, _searchBar.IsSearching ? "No friend with this name." : LocalizedStrings.YouHaveNoFriends, BlueStonez.label_interparkbold_13pt);
            return;
        }

        int rows = (_friends.Count + Columns - 1) / Columns;
        float width = (rect.width - ScrollbarWidth - (Columns + 1) * CellGap) / Columns;

        _scroll = GUITools.BeginScrollView(rect, _scroll, new Rect(0, 0, rect.width - ScrollbarWidth, rows * (CellHeight + CellGap) + CellGap));
        for (int i = 0; i < _friends.Count; i++)
        {
            DrawFriend(new Rect(CellGap + i % Columns * (width + CellGap), CellGap + i / Columns * (CellHeight + CellGap), width, CellHeight), _friends[i]);
        }
        GUITools.EndScrollView();
    }

    private void DrawFriend(Rect rect, PublicProfileView friend)
    {
        bool isSelected = _selected != null && _selected.Cmid == friend.Cmid;

        if (GUITools.Button(rect, GUIContent.none, BlueStonez.box_grey50))
        {
            _selected = friend;
        }
        if (isSelected)
        {
            GUI.color = ColorScheme.UberStrikeYellow.SetAlpha(0.35f);
            GUI.DrawTexture(rect, UberstrikeIcons.White);
            GUI.color = Color.white;
        }

        GUI.DrawTexture(new Rect(rect.x + 10, rect.y + (rect.height - 20) / 2, 14, 20), ChatManager.GetPresenceIcon(GetPresence(friend)));
        GUI.Label(new Rect(rect.x + 34, rect.y, rect.width - 40, rect.height), GetName(friend), BlueStonez.label_interparkbold_13pt_left);
    }

    private void UpdateList()
    {
        // Not between the Layout and the Repaint of the same frame
        if (Event.current.type != EventType.Layout) return;
        if (Time.time < _nextListUpdate && _lastFilter == _searchBar.FilterText) return;

        _nextListUpdate = Time.time + 1;
        _lastFilter = _searchBar.FilterText;

        _friends.Clear();
        foreach (var friend in PlayerDataManager.Instance.FriendList)
        {
            if (_searchBar.CheckIfPassFilter(friend.Name)) _friends.Add(friend);
        }

        // Online friends first
        _friends.Sort((a, b) =>
        {
            int byPresence = (GetPresence(a) == PresenceType.Offline).CompareTo(GetPresence(b) == PresenceType.Offline);
            return byPresence != 0 ? byPresence : string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase);
        });
    }

    private static PresenceType GetPresence(PublicProfileView friend)
    {
        CommUser user;
        return ChatManager.Instance.TryGetFriend(friend.Cmid, out user) && user != null ? user.PresenceIndex : PresenceType.Offline;
    }

    private static string GetName(PublicProfileView friend)
    {
        return string.IsNullOrEmpty(friend.GroupTag) ? friend.Name : string.Format("[{0}] {1}", friend.GroupTag, friend.Name);
    }

    private void Confirm(PublicProfileView friend)
    {
        string price = _bundle.Cost != null ? string.Format("{0:N0} {1}", _bundle.Cost.Price, _bundle.Cost.Currency) : _bundle.CurrencySymbol + _bundle.Price;

        PopupSystem.ShowMessage("Send Gift", string.Format("Do you want to give {0} to {1}?\n\nPrice: {2}", _bundle.BundleView.Name, friend.Name, price), PopupSystem.AlertType.OKCancel,
            () =>
            {
                PopupSystem.HideMessage(this);
                MasBundleManager.Instance.GiftBundle(_bundle, friend);
            }, "Send",
            null, LocalizedStrings.Cancel,
            PopupSystem.ActionType.Positive);
    }

    public override LotteryWinningPopup ShowReward()
    {
        return null;
    }
}
