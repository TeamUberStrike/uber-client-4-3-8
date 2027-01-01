using UberStrike.DataCenter.Common.Entities;
using UberStrike.Realtime.Common;
using UnityEngine;
using UberStrike.Core.Types;

public class ReticleHud : Singleton<ReticleHud>
{
    private enum ReticleState
    {
        None,
        Enemy,
        Friend,
    }

    private class ReticleConfiguration
    {
        public Reticle Primary;
        public Reticle Secondary;
    }

    public bool Enabled { get; set; }

    public void ConfigureReticle(WeaponItemConfiguration weapon)
    {
        var reticle = ReticleRepository.Instance.GetReticle(weapon.ItemClass);

        _reticle = new ReticleConfiguration()
        {
            Primary = weapon.ShowReticleForPrimaryAction ? reticle : null,
            Secondary = (weapon.SecondaryActionReticle == ReticuleForSecondaryAction.Default) ? reticle : null,
        };
        _weaponClass = weapon.ItemClass;
    }

    public void Draw()
    {
        if (_reticle == null) return;
        if (!WeaponController.Instance.HasAnyWeapon) return;

        // Machine guns and the Spiteful Stinger (handgun) aim down their iron sights when zoomed: no crosshair
        // then, it is back as soon as the zoom ends. Spinning guns (Battlesnake) and the other handguns never
        // iron-sight, so they keep theirs.
        if ((_weaponClass == UberstrikeItemClass.WeaponMachinegun || _weaponClass == UberstrikeItemClass.WeaponHandgun)
            && WeaponController.Instance.IsSecondaryAction && WeaponFeedbackManager.Instance.IsIronSighted)
            return;

        //check if we are focusing on a friend
        if (_curState == ReticleState.Friend)
            GUI.color = Color.green;
        //if we hit an enemy in the last second
        else if (_isDisplayingEnemyReticle)
            GUI.color = Color.red;
        else
            GUI.color = Color.white;

        // draw sniper recticle
        // Fix me: Better move this part to WeaponDecorator to remove HudManager's dependcy on WeaponController
        if (WeaponController.Instance.IsSecondaryAction)
        {
            if (_reticle.Secondary != null)
            {
                DrawReticle(_reticle.Secondary);
            }
            else if (!WeaponFeedbackManager.Instance.IsIronSighted)
            {
                float size = Mathf.Min(Screen.width, Screen.height);
                float w = (Screen.width - size) * 0.5f;
                float h = (Screen.height - size) * 0.5f;

                // draw the reticle
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(w, h, size, size), HudTextures.ReticleSRZoom);

                // draw two black quad to cover the rest of the screen
                if (Screen.width > Screen.height)
                {
                    GUI.DrawTexture(new Rect(0, 0, w, Screen.height), BlueStonez.box_black.normal.background);
                    GUI.DrawTexture(new Rect(size + w, 0, w, Screen.height), BlueStonez.box_black.normal.background);
                }
                else
                {
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, h), BlueStonez.box_black.normal.background);
                    GUI.DrawTexture(new Rect(0, h + size, Screen.width, h), BlueStonez.box_black.normal.background);
                }
            }
            else if (_reticle.Primary != null)
            {
                // Fallback for issue #50 (public repo): weapons whose server
                // config has SecondaryActionReticle == None AND whose secondary
                // action is IronSight (e.g. Vlad) hit neither of the above
                // branches, so the player got no crosshair at all during ADS.
                // Fall back to the primary reticle so there's always something
                // to aim with. The !IsIronSighted gate on the full SR zoom
                // overlay is intentional — you don't want a big scope overlay
                // on a weapon that already renders iron sights in the model —
                // but "no overlay" shouldn't also mean "no crosshair".
                DrawReticle(_reticle.Primary);
            }
        }
        else
        {
            if (_reticle.Primary != null)
            {
                DrawReticle(_reticle.Primary);
            }
        }

        GUI.color = Color.white;
    }

    // The weapon's legacy UberStrike reticle, or the player's custom crosshair (Options > Crosshair).
    private void DrawReticle(Reticle reticle)
    {
        CrosshairSettings settings = CrosshairSettings.Current;
        // The custom crosshair is used for every weapon (shotguns too); the legacy switch brings back all the old reticles.
        if (settings.Legacy)
        {
            reticle.Draw(new Rect((Screen.width - 64) * 0.5f, (Screen.height - 64) * 0.5f, 64, 64));
            return;
        }

        // Same hit feedback as the legacy reticle: green on a teammate, red after hitting an enemy.
        Color? hitColor = null;
        if (settings.HitColors && _curState == ReticleState.Friend)
            hitColor = Color.green;
        else if (settings.HitColors && _isDisplayingEnemyReticle)
            hitColor = Color.red;

        Color prev = GUI.color;
        GUI.color = Color.white;
        CustomCrosshair.DrawOnScreen(settings, hitColor);
        GUI.color = prev;
    }

    public void Update()
    {
        CustomCrosshair.Update();
        if (_isDisplayingEnemyReticle && Time.time > _enemyReticleHideTime)
        {
            _isDisplayingEnemyReticle = false;
        }

        ReticleRepository.Instance.UpdateAllReticles();
    }

    public void TriggerReticle(UberstrikeItemClass type)
    {
        Reticle reticle = ReticleRepository.Instance.GetReticle(type);

        if (reticle != null)
        {
            reticle.Trigger();
            CustomCrosshair.Trigger();
        }
        else
        {
            Debug.LogError("The weapon class: " + type.ToString() + " is not configured!");
        }
    }

    public void FocusCharacter(TeamID teamId)
    {
        if (GameState.CurrentGameMode == GameMode.TeamDeathMatch)
        {
            if (GameState.HasCurrentPlayer && teamId == GameState.LocalCharacter.TeamID)
                _curState = ReticleState.Friend;
            else if (_isDisplayingEnemyReticle)
                _curState = ReticleState.Enemy;
            else
                _curState = ReticleState.None;
        }
        else
        {
            if (_isDisplayingEnemyReticle)
                _curState = ReticleState.Enemy;
            else
                _curState = ReticleState.None;
        }
    }

    public void UnFocusCharacter()
    {
        _curState = ReticleState.None;
    }

    public void EnableEnemyReticle()
    {
        _isDisplayingEnemyReticle = true;
        _enemyReticleHideTime = Time.time + 1;
    }

    #region Private
    private ReticleHud()
    {
        Enabled = false;
    }

    private ReticleConfiguration _reticle;
    private UberstrikeItemClass _weaponClass;
    private ReticleState _curState;
    private bool _isDisplayingEnemyReticle;
    private float _enemyReticleHideTime;
    #endregion
}

