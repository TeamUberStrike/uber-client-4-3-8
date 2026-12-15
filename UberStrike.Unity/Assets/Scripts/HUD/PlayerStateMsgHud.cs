using Cmune.Util;
using DeviceApplication = UnityEngine.Device.Application;
using UberStrike.Realtime.Common;
using UnityEngine;

public class PlayerStateMsgHud : Singleton<PlayerStateMsgHud>
{
    public delegate void OnButtonClickedDelegate();

    public float PermanentMsgHeight
    {
        get { return Screen.height * 0.05f; }
    }

    public float TemporaryMsgHeight
    {
        get { return Screen.height * 0.08f; }
    }

    public Vector2 PermanentMsgPosition
    {
        get
        {
            return new Vector2(Screen.width / 2,
                Screen.height * 0.42f + Screen.height * 0.58f * (1 - CameraRectController.Instance.Width));
        }
    }

    public Vector2 TemporaryMsgPosition
    {
        get
        {
            return new Vector2(Screen.width / 2,
                Screen.height * 0.5f + Screen.height * 0.6f * (1 - CameraRectController.Instance.Width));
        }
    }

    public Vector2 KillerMsgPosition
    {
        get { return new Vector2(Screen.width / 2, Screen.height * 0.8f); }
    }

    public bool TemporaryMsgEnabled
    {
        get { return _temporaryMsgText.IsVisible; }
        set
        {
            if (value) { _temporaryMsgText.Show(); _killerMsgText.Show(); _killerHpText.Show(); _killerApText.Show(); }
            else { _temporaryMsgText.Hide(); _killerMsgText.Hide(); _killerHpText.Hide(); _killerApText.Hide(); }
        }
    }

    public bool PermanentMsgEnabled
    {
        get { return _permanentMsgText.IsVisible; }
        set
        {
            if (value) _permanentMsgText.Show();
            else _permanentMsgText.Hide();
        }
    }

    public OnButtonClickedDelegate OnButtonClicked { get; set; }

    public bool ButtonEnabled { get; set; }

    public string ButtonCaption { get; set; }

    public void Draw()
    {
#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
        bool controlsEditing = MobileControlLayout.EditMode;
#else
        bool controlsEditing = false;
#endif

#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
        if (MobileControlLayout.EditMode)
        {
            _temporaryMsgText.Hide();
            _permanentMsgText.Hide();
        }
#endif

        // The JS chat keyboard is transparent in-game, so the mid-screen
        // messages (waiting for players etc.) would show through it.
        if (TouchInput.IsSupported && TouchInput.Exists && TouchInput.IsChatKeyboardOpen)
        {
            _temporaryMsgText.Hide();
            _permanentMsgText.Hide();
        }

        // The buttons are laid out in menu units, inside the same scaled and safe-area shifted space
        // as the menus, so they match the ribbon's size on phones. On PC menu units are screen pixels.
        Matrix4x4 scaleMatrix = MobileMenuScale.Begin();
        float virtualHeight = MobileMenuScale.VirtualHeight;
        float cameraWidth = CameraRectController.Instance.Width;

        if (GameState.HasCurrentGame && !PopupSystem.IsAnyPopupOpen)
        {
            if (TouchInput.IsSupported && TouchInput.Exists)
            {
#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
                if (!PanelManager.IsAnyPanelOpen && !TabScreenPanelGUI.Enabled &&
                    !InGameChatHud.Instance.CanInput && !controlsEditing &&
                    !GamePageManager.IsCurrentPage(PageType.EndOfMatch) &&
                    !TouchInput.IsChatKeyboardOpen)
                {
                    // Row 0 of the column is TouchInput's Loadout button. The buttons below it stack with no
                    // gaps: a hidden button (Change Team outside team modes or while alive) takes no row.
                    float rowY = TouchStackTop + TouchStackRowPitch;
                    bool pausedOrDead = GameState.LocalPlayer.IsGamePaused || GameState.LocalPlayer.IsDead;

                    if (pausedOrDead)
                    {
                        if (GUITools.Button(new Rect(TouchStackX, rowY, TouchStackButtonWidth, TouchStackButtonHeight),
                            new GUIContent(ApplicationDataManager.ApplicationOptions.UseMultiTouch ? "Use Single Input" : LocalizedStrings.UseMultiTouchInput), StormFront.ButtonBlue))
                        {
                            TouchInput.Instance.ToggleMovementMode();
                        }
                        rowY += TouchStackRowPitch;
                    }

                    TeamDeathMatchGameMode teamMode = GameState.CurrentGame as TeamDeathMatchGameMode;
                    if (GameState.LocalPlayer.IsDead && teamMode != null)
                    {
                        if (GUITools.Button(new Rect(TouchStackX, rowY, TouchStackButtonWidth, TouchStackButtonHeight),
                            new GUIContent(LocalizedStrings.ChangeTeam), StormFront.ButtonBlue))
                        {
                            teamMode.ChangeTeam();
                        }
                        rowY += TouchStackRowPitch;
                    }

                    if (pausedOrDead &&
                        GUITools.Button(new Rect(TouchStackX, rowY, TouchStackButtonWidth, TouchStackButtonHeight),
                            new GUIContent("Edit Controls"), StormFront.ButtonBlue))
                    {
                        MobileControlLayout.EditMode = true;
                    }
                }
#endif
            }
            else if (GameState.LocalPlayer.IsGamePaused &&
                GUITools.Button(new Rect(ScreenToMenuX(Screen.width * cameraWidth) - 240, virtualHeight - 150, 220, 50),
                    new GUIContent(LocalizedStrings.Chat), StormFront.ButtonBlue))
            {
                SceneGuiController.OpenChat();
            }
        }
        if (ButtonEnabled && !PanelManager.IsAnyPanelOpen && !TabScreenPanelGUI.Enabled && !controlsEditing &&
            !(TouchInput.IsSupported && TouchInput.Exists && TouchInput.IsChatKeyboardOpen))
        {
            // Centred on the camera view (the part of the screen left of an open side panel).
            if (GameState.CurrentSpace != null && GUITools.Button(new Rect(ScreenToMenuX(Screen.width * cameraWidth * 0.5f) - 100,
                virtualHeight * 0.5f + virtualHeight * 0.6f * (1 - cameraWidth), 200, 50),
                    new GUIContent(ButtonCaption), _buttonGuiStyle))
            {
                if (OnButtonClicked != null)
                {
                    OnButtonClicked();
                }
            }
        }

        MobileMenuScale.End(scaleMatrix);

        // killer HP/AP icons (4.7.1 HUD sprites) next to the numbers; screen pixels like the killer text,
        // so drawn after the menu scale is undone
        if (_killerHp.Length > 0 && _killerMsgText.IsVisible && _killerMsgText.Text.Length > 0)
        {
            if (_layoutScreen.x != Screen.width || _layoutScreen.y != Screen.height) ResetTransform();
            if (_hpIcon == null) _hpIcon = Resources.Load<Texture2D>("KillerHud/HealthIcon");
            if (_apIcon == null) _apIcon = Resources.Load<Texture2D>("KillerHud/ArmorIcon");
            // With the loadout open the game view is narrower and the HUD texts move into its middle
            // (by half the width given up, see InGameHelpHud); the icons follow the same shift.
            float shift = -Screen.width * (1 - CameraRectController.Instance.Width) / 2;
            Rect hpRect = _hpIconRect;
            Rect apRect = _apIconRect;
            hpRect.x += shift;
            apRect.x += shift;
            Color previous = GUI.color;
            GUI.color = KillerHpColor;
            if (_hpIcon != null) GUI.DrawTexture(hpRect, _hpIcon);
            GUI.color = KillerApColor;
            if (_apIcon != null) GUI.DrawTexture(apRect, _apIcon);
            GUI.color = previous;
        }
    }

    // Respawn button replaces the countdown text; the killer lines stay until the player respawns.
    public void HideRespawnText()
    {
        _temporaryMsgText.Hide();
    }

    // ---------------------------------------------------------------------------------------------
    // Left-hand button column on touch devices, in menu units: Loadout (a TouchInput button), input
    // mode, Change Team, Edit Controls. Hidden buttons take no row.
    // ---------------------------------------------------------------------------------------------

    public const float TouchStackX = 20f;
    public const float TouchStackButtonWidth = 200f;
    public const float TouchStackButtonHeight = 50f;
    public const float TouchStackRowPitch = 62f;
    private const int TouchStackRows = 4;
    private const float TouchStackBottomMargin = 12f;

    /// <summary>
    /// Top of the column: 60% down the screen, moved up when the rows would otherwise run off the
    /// bottom (a phone only has 540 units of height).
    /// </summary>
    public static float TouchStackTop
    {
        get
        {
            float virtualHeight = MobileMenuScale.VirtualHeight;
            float columnHeight = (TouchStackRows - 1) * TouchStackRowPitch + TouchStackButtonHeight;
            return Mathf.Min(virtualHeight * 0.6f, virtualHeight - columnHeight - TouchStackBottomMargin);
        }
    }

    /// <summary>Screen pixel x to menu-space x (inside Begin/End). Identity on PC.</summary>
    private static float ScreenToMenuX(float screenX)
    {
        return MobileMenuScale.ScreenToMenu(new Vector2(screenX, 0f)).x;
    }

    public void DisplayNone()
    {
        _temporaryMsgText.Text = "";
        _permanentMsgText.Text = "";
        _killerMsgText.Text = "";
        _killerHpText.Text = "";
        _killerApText.Text = "";
    }

    public void SetKiller(UberStrike.Realtime.Common.CharacterInfo killer)
    {
        if (killer == null)
        {
            ClearKiller();
            return;
        }
        _killerStats = string.Format(LocalizedStrings.NKilledYou, killer.PlayerName);
        _killerHp = Mathf.Max(0, (int)killer.Health).ToString();
        _killerAp = killer.Armor.ArmorPoints.ToString();
    }

    private void ClearKiller()
    {
        _killerStats = "";
        _killerHp = "";
        _killerAp = "";
        _killerMsgText.Text = "";
        _killerHpText.Text = "";
        _killerApText.Text = "";
    }

    public void DisplayRespawnTimeMsg(int remainingSeconds)
    {
        _temporaryMsgText.Text = LocalizedStrings.Respawn + ": " + remainingSeconds;
        _temporaryMsgText.Color = Color.white;
        _temporaryMsgText.Position = TemporaryMsgPosition;
        DisplayKillerMsg();
        ButtonEnabled = false;
    }

    public void DisplayClickToRespawnMsg()
    {
        if (ApplicationDataManager.IsMobile)
        {
            _temporaryMsgText.Text = LocalizedStrings.TapToRespawn;
        }
        else
        {
            _temporaryMsgText.Text = LocalizedStrings.ClickToRespawn;
        }
        _temporaryMsgText.Color = Color.white;
        _temporaryMsgText.Position = TemporaryMsgPosition;
        DisplayKillerMsg();
        ButtonEnabled = false;
    }

    // "Aries killed you", below it: [HP icon] 45   [AP icon] 20
    private void DisplayKillerMsg()
    {
        _killerMsgText.Text = _killerStats;
        _killerMsgText.Color = Color.white;
        _killerMsgText.Position = KillerMsgPosition;
        _killerHpText.Text = _killerHp;
        _killerApText.Text = _killerAp;
        _killerHpText.Color = KillerHpColor;
        _killerApText.Color = KillerApColor;
        LayoutKillerStats();
    }

    // HP in the turquoise of the health pickups (HealthPickups.psd), AP in the orange of the armor pickups.
    private static readonly Color KillerHpColor = ColorConverter.RgbToColor(76, 212, 185);
    private static readonly Color KillerApColor = ColorConverter.RgbToColor(255, 128, 34);

    // Stats line size and spacing match the 4.7.1 (Steam) killed-by panel: numbers 0.6x the name line.
    private const float KillerStatsScale = 0.6f;

    private void LayoutKillerStats()
    {
        _layoutScreen = new Vector2(Screen.width, Screen.height);
        float icon = PermanentMsgHeight * 0.54f;
        float gap = icon * 0.3f;
        float groupGap = icon * 1.05f;
        float total = icon + gap + _killerHpText.Size.x + groupGap + icon + gap + _killerApText.Size.x;
        Vector2 line = KillerMsgPosition + new Vector2(0, PermanentMsgHeight * 1.6f);
        float x = line.x - total * 0.5f;
        _hpIconRect = new Rect(x, line.y - icon * 0.5f, icon, icon);
        _killerHpText.Position = new Vector2(x + icon + gap, line.y);
        x += icon + gap + _killerHpText.Size.x + groupGap;
        _apIconRect = new Rect(x, line.y - icon * 0.5f, icon, icon);
        _killerApText.Position = new Vector2(x + icon + gap, line.y);
    }

    public void DisplayDisconnectionTimeoutMsg(int remainingSeconds)
    {
        _temporaryMsgText.Show();
        _temporaryMsgText.Text = LocalizedStrings.DisconnectionIn + " " + remainingSeconds;
        _temporaryMsgText.Color = Color.red;
        _temporaryMsgText.Position = TemporaryMsgPosition;
    }

    public void DisplayWaitingForOtherPlayerMsg()
    {
        _permanentMsgText.Text = LocalizedStrings.WaitingForOtherPlayers;
        _permanentMsgText.Color = Color.white;
        _permanentMsgText.Position = PermanentMsgPosition;
    }

    public void DisplayFullHouseWaitingMsg(int joined, int max)
    {
        _permanentMsgText.Text = string.Format("Waiting for players {0}/{1}", joined, max);
        _permanentMsgText.Color = Color.white;
        _permanentMsgText.Position = PermanentMsgPosition;
    }

    public void DisplaySpectatorFollowingMsg(UberStrike.Realtime.Common.CharacterInfo info)
    {
        string playerName = info == null ? LocalizedStrings.Nobody : info.PlayerName;
        _permanentMsgText.Text = string.Format("{0} {1}", LocalizedStrings.Following, playerName);
        _permanentMsgText.Color = Color.white;
        _permanentMsgText.Position = PermanentMsgPosition;
    }

    public void DisplaySpectatorModeMsg()
    {
        _permanentMsgText.Text = LocalizedStrings.SpectatorMode;
        _permanentMsgText.Color = Color.white;
        _permanentMsgText.Position = PermanentMsgPosition;
    }

    #region Private
    private PlayerStateMsgHud()
    {
        _temporaryMsgText = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleCenter);
        _permanentMsgText = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleCenter);
        _killerMsgText = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleCenter);
        _killerHpText = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleLeft);
        _killerApText = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleLeft);

        ResetHud();
        TemporaryMsgEnabled = true;
        PermanentMsgEnabled = true;

        CmuneEventHandler.AddListener<OnPlayerRespawnEvent>(ev => ClearKiller());
        CmuneEventHandler.AddListener<OnSetPlayerTeamEvent>(OnTeamChange);
        CmuneEventHandler.AddListener<CameraWidthChangeEvent>(OnCameraRectChange);
        // fullscreen <-> window: texts and icons are placed in screen pixels, so lay them out again
        CmuneEventHandler.AddListener<ScreenResolutionEvent>(ev => ResetTransform());
    }

    private void ResetHud()
    {
        ResetStyle();
        ResetTransform();
    }

    private void ResetStyle()
    {
        HudStyleUtility.Instance.SetNoShadowStyle(_temporaryMsgText);
        _temporaryMsgText.Color = Color.white;
        _temporaryMsgText.ShadowColorAnim.Alpha = 0.0f;
        HudStyleUtility.Instance.SetNoShadowStyle(_permanentMsgText);
        _permanentMsgText.Color = Color.white;
        _permanentMsgText.ShadowColorAnim.Alpha = 0.0f;
        HudStyleUtility.Instance.SetNoShadowStyle(_killerMsgText);
        _killerMsgText.Color = Color.white;
        _killerMsgText.ShadowColorAnim.Alpha = 0.0f;
        foreach (MeshGUIText t in new MeshGUIText[] { _killerHpText, _killerApText })
        {
            HudStyleUtility.Instance.SetNoShadowStyle(t);
            t.Color = Color.white;
            t.ShadowColorAnim.Alpha = 0.0f;
        }
        _buttonGuiStyle = StormFront.ButtonBlue;
    }

    private void OnTeamChange(OnSetPlayerTeamEvent ev)
    {
        switch (ev.TeamId)
        {
            case TeamID.BLUE:
            case TeamID.NONE:
                _buttonGuiStyle = StormFront.ButtonBlue;
                break;
            case TeamID.RED:
                _buttonGuiStyle = StormFront.ButtonRed;
                break;
        }
    }

    private void OnCameraRectChange(CameraWidthChangeEvent ev)
    {
        ResetTransform();
    }

    private void ResetTransform()
    {
        float tmpMsgScale = TemporaryMsgHeight / _temporaryMsgText.TextBounds.y;
        _temporaryMsgText.Scale = new Vector2(tmpMsgScale, tmpMsgScale);
        _temporaryMsgText.Position = TemporaryMsgPosition;
        float pmtMsgScale = PermanentMsgHeight / _temporaryMsgText.TextBounds.y;
        _permanentMsgText.Scale = new Vector2(pmtMsgScale, pmtMsgScale);
        _permanentMsgText.Position = PermanentMsgPosition;
        _killerMsgText.Scale = new Vector2(pmtMsgScale, pmtMsgScale);
        _killerMsgText.Position = KillerMsgPosition;
        _killerHpText.Scale = new Vector2(pmtMsgScale, pmtMsgScale) * KillerStatsScale;
        _killerApText.Scale = new Vector2(pmtMsgScale, pmtMsgScale) * KillerStatsScale;
        LayoutKillerStats();
    }

    private MeshGUIText _temporaryMsgText;
    private MeshGUIText _permanentMsgText;
    private MeshGUIText _killerMsgText;
    private string _killerStats = "";
    private MeshGUIText _killerHpText;
    private MeshGUIText _killerApText;
    private string _killerHp = "";
    private string _killerAp = "";
    private Rect _hpIconRect;
    private Vector2 _layoutScreen;
    private Rect _apIconRect;
    private Texture2D _hpIcon;
    private Texture2D _apIcon;
    private GUIStyle _buttonGuiStyle;

    #endregion
}
