using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using Cmune.Util;
using UberStrike.Realtime.Common;
using UnityEngine;

public class EndOfRoundPageGUI : PageGUI
{
    const float WeaponRecommendHeight = 265;

    public override void DrawGUI(Rect rect)
    {
        if (Instakill.IsActive)
        {
            DrawInstakill(rect);
            return;
        }

        float playerListHeight = Mathf.Min(_playerListGui.Height, rect.height - WeaponRecommendHeight) - 2.0f;
        float recommendY = Mathf.Min(_playerListGui.Height, rect.height - WeaponRecommendHeight);

        GUI.BeginGroup(rect, GUIContent.none, BlueStonez.window_standard_grey38);
        {
            _playerListGui.Draw(new Rect(2, 2, rect.width - 4, playerListHeight));
            DrawWeaponRecommend(new Rect(2, 2 + recommendY, rect.width - 4, WeaponRecommendHeight));
        }
        GUI.EndGroup();
    }

    #region Private

    #region Mono Functions
    private void Awake()
    {
        _weaponRecomGui = new WeaponRecommendListGUI(BuyingLocationType.EndOfRound);
        _weaponDetailGui = new WeaponDetailGUI();
        _playerListGui = new ValuablePlayerListGUI();
        _playerDetailGui = new ValuablePlayerDetailGUI();
        _playerListGui.OnSelectionChange = OnValuablePlayerListSelectionChange;
        _weaponRecomGui.OnSelectionChange = OnRecomListSelectionChange;
    }

    private void OnEnable()
    {
        OnUpdateRecommendationEvent(null);

        CmuneEventHandler.AddListener<UpdateRecommendationEvent>(OnUpdateRecommendationEvent);

        if (EndOfMatchStats.Instance.Data.MostValuablePlayers.Count > 0)
        {
            _playerListGui.SetSelection(0);
        }
        else
        {
            _playerDetailGui.SetValuablePlayer(null);
        }

        _weaponRecomGui.Enabled = true;
        _playerListGui.Enabled = true;
    }

    private void OnDisabled()
    {
        _weaponRecomGui.Enabled = false;
        _playerListGui.Enabled = false;
        _playerListGui.ClearSelection();
        _playerDetailGui.StopBadgeShow();

        CmuneEventHandler.RemoveListener<UpdateRecommendationEvent>(OnUpdateRecommendationEvent);
    }

    private void OnUpdateRecommendationEvent(UpdateRecommendationEvent ev)
    {
        List<KeyValuePair<RecommendType, IUnityItem>> recommendations = new List<KeyValuePair<RecommendType, IUnityItem>>(3);
        recommendations.Add(new KeyValuePair<RecommendType, IUnityItem>(RecommendType.StaffPick, ItemManager.Instance.GetRecommendedItem(GameState.CurrentSpace.MapId)));
        recommendations.Add(new KeyValuePair<RecommendType, IUnityItem>(RecommendType.RecommendedArmor, ShopUtils.GetRecommendedArmor(PlayerDataManager.PlayerLevelSecure, LoadoutManager.Instance.GetItemOnSlot<HoloGearItem>(LoadoutSlotType.GearHolo), LoadoutManager.Instance.GetItemOnSlot<GearItem>(LoadoutSlotType.GearUpperBody), LoadoutManager.Instance.GetItemOnSlot<GearItem>(LoadoutSlotType.GearLowerBody))));

        //if there is no "most efficient weapon" we fallback to the map based recommendation
        IUnityItem mostEfficientWeapon = ItemManager.Instance.GetItemInShop(EndOfMatchStats.Instance.Data.MostEffecientWeaponId);
        if (mostEfficientWeapon == null)
        {
            var recommendation = RecommendationUtils.GetRecommendedWeapon(PlayerDataManager.PlayerLevelSecure, GameState.CurrentSpace.CombatRangeTiers);
            mostEfficientWeapon = recommendation.ItemWeapon ?? RecommendationUtils.FallBackWeapon;
            recommendations.Add(new KeyValuePair<RecommendType, IUnityItem>(RecommendType.RecommendedWeapon, mostEfficientWeapon));
        }
        else
        {
            recommendations.Add(new KeyValuePair<RecommendType, IUnityItem>(RecommendType.MostEfficient, mostEfficientWeapon));
        }

        _weaponRecomGui.UpdateRecommendedList(recommendations);
    }

    #endregion

    // Instakill: the classic page (scoreboard with the medals, the player medal box), but the recommended loadout
    // always shows three "COMING SOON" slots (nothing to buy or equip in this mode), and under the page the lance
    // picker for the next match, as wide as the page (smaller only if the screen is too short for it).
    private void DrawInstakill(Rect rect)
    {
        const float Gap = 10;
        const float MinListHeight = 90;
        float pickerWidth = rect.width - 4;
        float pickerHeight = InstakillPickerGUI.FittedHeight(pickerWidth);
        float room = rect.height - WeaponRecommendHeight - Gap - 4 - MinListHeight;
        if (pickerHeight > room && room > 0)
        {
            pickerWidth *= room / pickerHeight;
            pickerHeight = room;
        }

        float listSpace = Mathf.Min(_playerListGui.Height, rect.height - WeaponRecommendHeight - Gap - 4 - pickerHeight);
        GUI.BeginGroup(rect, GUIContent.none, BlueStonez.window_standard_grey38);
        {
            _playerListGui.Draw(new Rect(2, 2, rect.width - 4, listSpace - 2));
            DrawComingSoon(new Rect(2, 2 + listSpace, rect.width - 4, WeaponRecommendHeight));
        }
        GUI.EndGroup();

        if (_instakillPicker == null) _instakillPicker = new InstakillPickerGUI();
        _instakillPicker.DrawFitted(new Rect(rect.x + 2 + (rect.width - 4 - pickerWidth) * 0.5f,
            rect.y + 2 + listSpace + WeaponRecommendHeight + Gap, pickerWidth, pickerHeight));
    }

    private void DrawComingSoon(Rect rect)
    {
        GUI.BeginGroup(rect);
        {
            GUI.Label(new Rect(0, 2, rect.width, 20.0f), LocalizedStrings.RecommendedLoadoutCaps, BlueStonez.label_interparkbold_18pt);
            Rect content = new Rect(0, 25, rect.width, rect.height - 25);
            GUI.BeginGroup(content);
            {
                _playerDetailGui.Draw(new Rect(0, 0, 200, content.height));
                DrawComingSoonList(new Rect(200 - 1, 0, content.width - 200 + 1, content.height));
            }
            GUI.EndGroup();
        }
        GUI.EndGroup();
    }

    // Three empty slots like the recommended items (same panel, icon place and yellow title), for later updates.
    private void DrawComingSoonList(Rect rect)
    {
        if (_comingSoonStyle == null)
        {
            _comingSoonStyle = new GUIStyle(StormFront.GrayPanelBlankBox);
            _comingSoonStyle.overflow.left = 5;
        }

        GUI.BeginGroup(rect);
        {
            const int Slots = 3;
            float itemHeight = rect.height / Slots;
            Rect item = new Rect(5.0f, 0, rect.width - 10, itemHeight);
            for (int i = 0; i < Slots; i++)
            {
                GUI.Label(new Rect(item.x, item.y, rect.width - 5, itemHeight), GUIContent.none, _comingSoonStyle);

                Rect icon = new Rect(item.x + 4, item.y + (itemHeight - 48) / 2, 48, 48);
                Color old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.35f);
                GUI.DrawTexture(icon, Texture2D.whiteTexture);
                GUI.color = old;

                GUI.contentColor = ColorScheme.UberStrikeYellow;
                GUI.Label(new Rect(item.x + 60, item.y + itemHeight / 2 - 9, item.width - 60, 18), "COMING SOON", BlueStonez.label_interparkbold_16pt_left);
                GUI.contentColor = Color.white;
                item.y += itemHeight - 1;
            }
        }
        GUI.EndGroup();
    }

    private GUIStyle _comingSoonStyle;
    private InstakillPickerGUI _instakillPicker;

    private void DrawWeaponRecommend(Rect rect)
    {
        GUI.BeginGroup(rect);
        {
            GUI.Label(new Rect(0, 2, rect.width, 20.0f), LocalizedStrings.RecommendedLoadoutCaps, BlueStonez.label_interparkbold_18pt);
            DrawRecommendContent(new Rect(0, 25, rect.width, rect.height - 25));
        }
        GUI.EndGroup();
    }

    private void DrawRecommendContent(Rect rect)
    {
        GUI.BeginGroup(rect);
        {
            if (_weaponRecomGui.SelectedItem != null)
            {
                _weaponDetailGui.Draw(new Rect(0, 0, 200, rect.height));
            }
            else
            {
                _playerDetailGui.Draw(new Rect(0, 0, 200, rect.height));
            }
            _weaponRecomGui.Draw(new Rect(200 - 1, 0, rect.width - 200 + 1, rect.height));
        }
        GUI.EndGroup();
    }

    private void OnRecomListSelectionChange(IUnityItem item, RecommendType type)
    {
        _playerListGui.ClearSelection();
        _playerDetailGui.StopBadgeShow();
        _weaponDetailGui.SetWeaponItem(item, type);
    }

    private void OnValuablePlayerListSelectionChange(StatsSummary playerStats)
    {
        _weaponRecomGui.ClearSelection();
        _playerDetailGui.SetValuablePlayer(playerStats);
    }

    private WeaponDetailGUI _weaponDetailGui;
    private ValuablePlayerDetailGUI _playerDetailGui;
    private ValuablePlayerListGUI _playerListGui;
    private WeaponRecommendListGUI _weaponRecomGui;
    #endregion
}