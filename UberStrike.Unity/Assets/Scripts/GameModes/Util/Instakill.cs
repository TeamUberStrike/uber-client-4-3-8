using System;
using UberStrike.Core.Models.Views;
using UberStrike.Core.Types;

// "Instakill": a Deathmatch (or Team Deathmatch) room with the Instakill flag. Before joining, each player
// picks a lance: the Particle Lance or the Fusion Lance (free for everyone), or the Dragon if they own it. They
// play with only that gun plus free spring grenades (no other quick items). Every hit with
// it kills (999 damage, armor does not matter) and all lances fire at the Particle Lance's rate.
// The player's own loadout and inventory are not changed: the weapons come from the shop list and only
// replace the loadout while the match sets up the player (WeaponController, QuickItemController,
// LocalPlayer.UpdateLocalCharacterLoadout).
public static class Instakill
{
    public const int ParticleLance = 1147;
    public const int ParticleLanceDragon = 1316;
    public const int FusionLance = 1246;

    public static readonly int[] WeaponIds = { ParticleLance, ParticleLanceDragon, FusionLance };

    public const short Damage = 999;

    public static int SelectedWeaponId { get; private set; }

    public static bool IsActive
    {
        get { return GameState.HasCurrentGame && FpsGameMode.IsInstakill(GameState.CurrentGame.GameData); }
    }

    // Instakill or Head Hunt: no quick items from the loadout (Instakill: free spring grenades instead; Head Hunt:
    // the same with "Enable SG", otherwise none), no weapon pickups and no dropped weapons.
    public static bool IsLimitedLoadout
    {
        get { return IsActive || HeadOnly.IsActive; }
    }

    public static bool HasPicked
    {
        get { return SelectedWeaponId != 0; }
    }

    public static bool IsLance(int itemId)
    {
        return Array.IndexOf(WeaponIds, itemId) >= 0;
    }

    // every match starts with the Particle Lance picked
    public static void Reset()
    {
        SelectedWeaponId = ParticleLance;
    }

    // The Particle Lance and the Fusion Lance are free for everyone; the Dragon only for players who own it.
    public static bool IsUnlocked(int itemId)
    {
        return itemId == ParticleLance || itemId == FusionLance || (IsLance(itemId) && InventoryManager.Instance.IsItemInInventory(itemId));
    }

    public static void Pick(int itemId)
    {
        if (IsUnlocked(itemId))
            SelectedWeaponId = itemId;
    }

    public static WeaponItem GetWeapon(int itemId)
    {
        return ItemManager.Instance.GetItemInShop(itemId) as WeaponItem;
    }

    // The weapon of a loadout weapon slot (0 melee, 1 primary, 2 secondary, 3 tertiary) in an Instakill
    // match: the picked lance as the primary weapon, nothing else.
    public static WeaponItem GetSlotWeapon(int slotIndex)
    {
        if (slotIndex != 1) return null;
        return GetWeapon(HasPicked && IsUnlocked(SelectedWeaponId) ? SelectedWeaponId : ParticleLance);
    }

    // Spring grenades are free for everyone in an Instakill match (like the Particle Lance): every life starts
    // with SpringGrenadesPerLife of them in the first quick slot. They are not taken from the inventory.
    public const int SpringGrenade = 1247;
    public const int SpringGrenadesPerLife = 3;

    private static QuickItem _localSpringGrenade;

    public static bool IsAllowedQuickItem(IUnityItem item)
    {
        QuickItem quickItem = item as QuickItem;
        return quickItem != null && quickItem.Configuration is SpringGrenadeConfiguration;
    }

    // The spring grenade of the shop list; while the shop does not sell spring grenades yet, a local one
    // built from the spring grenade prefab (same id, so the other players' games find it too).
    public static QuickItem GetSpringGrenade()
    {
        QuickItem shopGrenade = ItemManager.Instance.GetItemInShop(SpringGrenade) as QuickItem;
        if (IsAllowedQuickItem(shopGrenade))
            return shopGrenade;
        foreach (IUnityItem item in ItemManager.Instance.ShopItems)
        {
            if (IsAllowedQuickItem(item))
                return (QuickItem)item;
        }

        if (_localSpringGrenade == null)
        {
            try
            {
                _localSpringGrenade = new QuickItem(new UberStrikeItemQuickView
                {
                    ID = SpringGrenade,
                    Name = "Spring Grenade",
                    ItemClass = UberstrikeItemClass.QuickUseGrenade,
                    IsConsumable = true,
                    BehaviourType = QuickItemLogic.SpringGrenade,
                    UsesPerLife = SpringGrenadesPerLife,
                });
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError("Instakill: no spring grenade: " + e.Message);
            }
        }
        return _localSpringGrenade;
    }

    // A quick item thrown in a match: from the shop list, or the local spring grenade.
    public static IUnityItem GetThrownQuickItem(int itemId)
    {
        IUnityItem item = ItemManager.Instance.GetItemInShop(itemId);
        if (item == null && itemId == SpringGrenade)
            item = GetSpringGrenade();
        return item;
    }

    // Seconds between two shots of a weapon: in an Instakill match every lance fires at the Particle Lance's rate.
    public static float GetRateOfFire(int itemId, float rateOfFire)
    {
        if (IsActive && IsLance(itemId))
        {
            WeaponItem lance = GetWeapon(ParticleLance);
            if (lance != null)
                return WeaponConfigurationHelper.GetRateOfFire(lance.Configuration);
        }
        return rateOfFire;
    }

    // The damage of a hit: one hit with a lance kills.
    public static short GetDamage(int weaponId, short damage)
    {
        return IsActive && IsLance(weaponId) ? Damage : damage;
    }
}
