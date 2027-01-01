using System;
using System.Collections;
using System.Collections.Generic;
using Cmune.Realtime.Common.Security;
using Cmune.Realtime.Photon.Client;
using UberStrike.Helper;
using UberStrike.Realtime.Common;
using UberStrike.Realtime.NakamaAdapter;
using UnityEngine;
using Cmune.Util;

public class CheatDetection : MonoBehaviour
{
    // Weapon values are only written when the shop loads (ItemManager.AddItemToShop) and the movement values of a level
    // never, except StopSpeed. A different checksum = a cheat changed them.
    private static readonly Dictionary<WeaponItemConfiguration, int> _weapons = new Dictionary<WeaponItemConfiguration, int>();
    private static SecureMemory<int> _weaponSum; // of all weapons: to decrypt one for each of them costs 3 ms in every check
    private static EnviromentSettings _enviroment;
    private static SecureMemory<int> _enviromentSum;

    public static void Protect(WeaponItemConfiguration weapon)
    {
#if !UNITY_IPHONE && !UNITY_WEBGL // the other builds never run the check (StartCheckSecureMemory)
        if (weapon == null)
            return;
        int old;
        _weapons.TryGetValue(weapon, out old);
        _weapons[weapon] = Checksum(weapon);
        _weaponSum = new SecureMemory<int>((_weaponSum != null ? _weaponSum.ReadData(true) : 0) - old + _weapons[weapon], false);
#endif
    }

    private static int Checksum(WeaponItemConfiguration w)
    {
        return Checksum(w.DamagePerProjectile, w.ProjectilesPerShot, w.RateOfFire, w.AccuracySpread, w.RecoilKickback, w.RecoilMovement,
            w.SplashRadius, w.ProjectileSpeed, w.MaxAmmo, w.StartAmmo, w.DamageKnockback, w.CriticalStrikeBonus);
    }

    private static int Checksum(EnviromentSettings e)
    {
        return Checksum(e.GroundAcceleration, e.GroundFriction, e.AirAcceleration, e.WaterAcceleration, e.WaterFriction,
            e.FlyAcceleration, e.FlyFriction, e.Gravity);
    }

    private static int Checksum(params float[] values)
    {
        int sum = 17;
        foreach (float v in values)
            sum = unchecked(sum * 31 + v.GetHashCode());
        return sum;
    }

    // what a cheat changed, null = nothing
    private static string FindChangedValue()
    {
        int sum = 0;
        foreach (var w in _weapons)
        {
            if (w.Value != Checksum(w.Key))
                return "weapon " + w.Key.ID + " (damage " + w.Key.DamagePerProjectile + ", rate of fire " + w.Key.RateOfFire + ")";
            sum += w.Value;
        }
        if (_weaponSum != null && _weaponSum.ReadData(true) != sum)
            return "weapon checksums";

        EnviromentSettings now = LevelEnviroment.Instance != null ? LevelEnviroment.Instance.Settings : null;
        if (now != _enviroment)
        {
            _enviroment = now;
            _enviromentSum = now != null ? new SecureMemory<int>(Checksum(now), false) : null;
        }
        else if (now != null && _enviromentSum.ReadData(true) != Checksum(now))
            return "movement (gravity " + now.Gravity + ", acceleration " + now.GroundAcceleration + ")";

        // set from the room's flags when the player joins, never anywhere else
        if (GameState.HasCurrentGame && GameState.CurrentGame.HasAvatarLoaded(GameState.CurrentGame.MyActorId) && GameState.LocalPlayer.MoveController.IsLowGravity
            && !GameFlags.IsFlagSet(GameFlags.GAME_FLAGS.LowGravity, GameState.CurrentGame.GameData.GameModifierFlags))
            return "movement (low gravity)";
        return null;
    }

#if !UNITY_IPHONE && !UNITY_WEBGL
    private static int _gameTime;
    private static DateTime _dateTime;

    /// <summary>
    /// We are using the difference between the System time and the 
    /// Process (Game) time to detect if a player is speed hacking.
    /// Unfortunately, sometimes they can get out of sync!
    /// Use this method to sync the system time and the process time in regular intervals.
    /// </summary>
    public static void SyncSystemTime()
    {
        _gameTime = SystemTime.Running;
        _dateTime = DateTime.Now;
    }

    public static int GameTime { get { return SystemTime.Running - _gameTime; } }
    public static int RealTime { get { return (int)((DateTime.Now - _dateTime).TotalMilliseconds); } }

    void Start()
    {
        StartCoroutine(StartNewSpeedhackDetection());
        StartCoroutine(StartCheckSecureMemory());
    }

    private IEnumerator StartCheckSecureMemory()
    {
        while (true)
        {
            try
            {
                SecureMemoryMonitor.Instance.PerformCheck();
            }
            catch (Exception e)
            {
                if (e.Message.Contains("corrupted memory")) // ammo or player data differs from its encrypted copy; any other error is not a cheat
                    EasyAntiCheat.ReportCheat("changed memory");
                CommConnectionManager.CommCenter.OnDisconnectAndDisablePhoton("You have been disconnected. Please restart UberStrike.");
            }
            try
            {
                string found = FindChangedValue();
                if (found != null)
                    EasyAntiCheat.ReportCheat("changed " + found);
            }
            catch (Exception e)
            {
                Debug.LogException(e); // an error in the check is not a cheat
            }
            yield return new WaitForSeconds(5);
        }
    }

    private IEnumerator StartNewSpeedhackDetection()
    {
        //wait a bit until game is properly loaded
        yield return new WaitForSeconds(5);

        SyncSystemTime();

        LimitedQueue<float> timeDifference = new LimitedQueue<float>(5);

        while (true)
        {
            yield return new WaitForSeconds(5);

            if (GameState.HasCurrentGame)
            {
                timeDifference.Enqueue(GameTime / (float)RealTime);
                SyncSystemTime();

                if (timeDifference.Count == 5 && IsSpeedHacking(timeDifference))
                {
                    CommConnectionManager.CommCenter.SendSpeedhackDetection(timeDifference);
                    //CommConnectionManager.CommCenter.OnDisconnectAndDisablePhoton("You were temporarily banned for Speedhacking");
                    break;
                }
            }
        }
    }

    private bool IsSpeedHacking(IEnumerable<float> list)
    {
        int count = 0;
        float mean = 0;
        foreach (float f in list)
        {
            mean += f;
            count++;
        }
        mean /= count;

        float variance = 0;
        foreach (float f in list)
        {
            variance += Mathf.Pow(f - mean, 2);
        }
        variance *= 100;

        if (mean > 2) return true;
        else if (mean > 1.1f && variance < 0.05f) return true;
        else return false;
    }
#endif
}