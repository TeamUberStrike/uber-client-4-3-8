using UberStrike.Core.Types;
using UberStrike.Realtime.Common;

// "Head Hunt" (Create Game option for Deathmatch, Team Deathmatch and Team Elimination, FpsGameMode.HeadOnlyFlag):
// - only headshots hurt other players (normal headshot damage); a hit anywhere else does nothing.
// - players keep only the sniper rifles of their own loadout; a loadout without any sniper rifle gets the basic
//   Sniper Rifle as its primary weapon (owned or not).
// - no quick items from the loadout, no weapon pickups and no dropped weapons; with "Enable SG" free spring
//   grenades (like Instakill), otherwise no quick items at all.
// The player's own loadout and inventory are not changed.
public static class HeadOnly
{
    public const string Name = "Head Hunt";
    public const int BasicSniperRifle = 1004;   // the shop's "Sniper Rifle"

    private static readonly LoadoutSlotType[] WeaponSlots =
    {
        LoadoutSlotType.WeaponMelee, LoadoutSlotType.WeaponPrimary, LoadoutSlotType.WeaponSecondary, LoadoutSlotType.WeaponTertiary
    };

    public static bool IsActive
    {
        get { return GameState.HasCurrentGame && FpsGameMode.IsHeadOnly(GameState.CurrentGame.GameData); }
    }

    // "Enable SG": free spring grenades in the first quick slot.
    public static bool GrenadesEnabled
    {
        get { return GameState.HasCurrentGame && FpsGameMode.IsHeadOnlyGrenades(GameState.CurrentGame.GameData); }
    }

    public static bool IsSniper(IUnityItem item)
    {
        return item != null && item.ItemClass == UberstrikeItemClass.WeaponSniperRifle;
    }

    // The weapon of loadout weapon slot slotIndex (0 melee, 1 primary, 2 secondary, 3 tertiary): only sniper rifles,
    // and the basic Sniper Rifle as the primary weapon when the loadout has no sniper rifle at all.
    public static WeaponItem GetSlotWeapon(int slotIndex, IUnityItem loadoutWeapon)
    {
        if (IsSniper(loadoutWeapon))
            return loadoutWeapon as WeaponItem;
        if (slotIndex == 1 && !LoadoutHasSniper())
            return ItemManager.Instance.GetItemInShop(BasicSniperRifle) as WeaponItem;
        return null;
    }

    private static bool LoadoutHasSniper()
    {
        foreach (LoadoutSlotType slot in WeaponSlots)
        {
            InventoryItem item;
            if (LoadoutManager.Instance.TryGetItemInSlot(slot, out item) && IsSniper(item.Item))
                return true;
        }
        return false;
    }

    // A hit on another player that does nothing: anywhere but the head.
    public static bool IgnoresHit(BodyPart part)
    {
        return IsActive && part != BodyPart.Head;
    }
}
