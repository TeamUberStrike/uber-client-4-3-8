using UberStrike.Core.Types;
using UberStrike.Realtime.Common;

// "Head only" (Create Game option for Deathmatch, Team Deathmatch and Team Elimination, FpsGameMode.HeadOnlyFlag):
// - only headshots hurt other players (normal headshot damage); a hit anywhere else does nothing.
// - players keep only the sniper rifles of their own loadout; with no sniper they play without a weapon.
// - like Instakill: free spring grenades are the only quick item, no weapon pickups and no dropped weapons.
// The player's own loadout and inventory are not changed.
public static class HeadOnly
{
    public static bool IsActive
    {
        get { return GameState.HasCurrentGame && FpsGameMode.IsHeadOnly(GameState.CurrentGame.GameData); }
    }

    public static bool IsSniper(IUnityItem item)
    {
        return item != null && item.ItemClass == UberstrikeItemClass.WeaponSniperRifle;
    }

    // The weapon of a loadout weapon slot: only sniper rifles.
    public static WeaponItem FilterWeapon(WeaponItem weapon)
    {
        return IsSniper(weapon) ? weapon : null;
    }

    // A hit on another player that does nothing: anywhere but the head.
    public static bool IgnoresHit(BodyPart part)
    {
        return IsActive && part != BodyPart.Head;
    }
}
