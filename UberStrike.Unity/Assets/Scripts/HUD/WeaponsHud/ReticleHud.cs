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

    public bool Enabled
    {
        get { return _enabled; }
        set
        {
            _enabled = value;
            // The mobile scope is a HUD mesh, which stays on screen until it is hidden.
            if (!value) HideMobileScope();
        }
    }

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
        _mobileScopeDrawn = false;
        DrawReticle();
        // The mobile scope is a HUD mesh, which stays on screen until it is hidden.
        if (!_mobileScopeDrawn) HideMobileScope();
    }

    private void DrawReticle()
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
                _reticle.Secondary.Draw(new Rect((Screen.width - 64) * 0.5f, (Screen.height - 64) * 0.5f, 64, 64));
            }
            else if (!WeaponFeedbackManager.Instance.IsIronSighted && DrawMobileScope())
            {
                // Mobile: the scope is drawn behind the HUD by DrawMobileScope.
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
                _reticle.Primary.Draw(new Rect((Screen.width - 64) * 0.5f, (Screen.height - 64) * 0.5f, 64, 64));
            }
        }
        else
        {
            if (_reticle.Primary != null)
            {
                _reticle.Primary.Draw(new Rect((Screen.width - 64) * 0.5f, (Screen.height - 64) * 0.5f, 64, 64));
            }
        }

        GUI.color = Color.white;
    }

    public void Update()
    {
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

    // Mobile only: the sniper scope as HUD quads BEHIND every other HUD element, so health, ammo and
    // score stay readable on top of it like in the original mobile game. Drawn with the GUI, the scope
    // covers them all, as the HUD meshes are rendered before the GUI. Same square scope and black side
    // bars as the GUI scope. Returns false where it does not apply (PC), so the GUI scope is drawn.
    private bool DrawMobileScope()
    {
        if (!ApplicationDataManager.IsMobile || !MeshGUIManager.Exists || HudTextures.ReticleSRZoom == null)
            return false;

        if (_mobileScope == null)
        {
            _mobileScope = new MeshGUIQuad(HudTextures.ReticleSRZoom);
            _mobileScope.Name = "MobileScope";
            _mobileScope.Depth = MobileScopeDepth;
            _mobileScopeBars = new MeshGUIQuad[2];
            for (int i = 0; i < _mobileScopeBars.Length; i++)
            {
                _mobileScopeBars[i] = new MeshGUIQuad(Texture2D.whiteTexture);
                _mobileScopeBars[i].Name = "MobileScopeBar";
                _mobileScopeBars[i].Color = Color.black;
                _mobileScopeBars[i].Depth = MobileScopeDepth + 0.5f;
            }
        }

        float size = Mathf.Min(Screen.width, Screen.height);
        float w = (Screen.width - size) * 0.5f;
        float h = (Screen.height - size) * 0.5f;

        PlaceMobileScopeQuad(_mobileScope, new Rect(w, h, size, size));

        // The bars reach 1 pixel under the scope, so no seam shows between them.
        if (Screen.width > Screen.height)
        {
            PlaceMobileScopeQuad(_mobileScopeBars[0], new Rect(0, 0, w + 1, Screen.height));
            PlaceMobileScopeQuad(_mobileScopeBars[1], new Rect(size + w - 1, 0, w + 1, Screen.height));
        }
        else
        {
            PlaceMobileScopeQuad(_mobileScopeBars[0], new Rect(0, 0, Screen.width, h + 1));
            PlaceMobileScopeQuad(_mobileScopeBars[1], new Rect(0, h + size - 1, Screen.width, h + 1));
        }

        _mobileScopeDrawn = true;
        return true;
    }

    private static void PlaceMobileScopeQuad(MeshGUIQuad quad, Rect rect)
    {
        Texture tex = quad.Texture;
        quad.Position = new Vector2(rect.x, rect.y);
        quad.Scale = new Vector2(rect.width / tex.width, rect.height / tex.height);
        quad.Show();
        quad.Draw();
    }

    private void HideMobileScope()
    {
        if (_mobileScope == null) return;
        _mobileScope.Hide();
        for (int i = 0; i < _mobileScopeBars.Length; i++)
            _mobileScopeBars[i].Hide();
    }

    // Behind every HUD mesh: those use depths 0 to 8 (a larger depth is further back).
    private const float MobileScopeDepth = 9.5f;

    private ReticleConfiguration _reticle;
    private UberstrikeItemClass _weaponClass;
    private ReticleState _curState;
    private bool _isDisplayingEnemyReticle;
    private float _enemyReticleHideTime;
    private bool _enabled;
    private bool _mobileScopeDrawn;
    private MeshGUIQuad _mobileScope;
    private MeshGUIQuad[] _mobileScopeBars;
    #endregion
}

