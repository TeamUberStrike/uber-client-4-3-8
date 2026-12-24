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

    public bool TemporaryMsgEnabled
    {
        get { return _temporaryMsgText.IsVisible; }
        set
        {
            if (value) _temporaryMsgText.Show();
            else _temporaryMsgText.Hide();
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

        // The kill message leaves the row without any event, so look every time.
        if (TouchPanelOpen > 0f) PlacePermanentMsg();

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
            float buttonX = ScreenToMenuX(Screen.width * cameraWidth * 0.5f) - 100;
            float buttonY = virtualHeight * 0.5f + virtualHeight * 0.6f * (1 - cameraWidth);
            float panelOpen = TouchPanelOpen;
            if (panelOpen > 0f)
            {
                float rowY = StackRowY(StackRow.Respawn);
                float halfHeight = 25f * MobileMenuScale.Scale;
                float clearOfRound = RoundButtonsRight(rowY - halfHeight, rowY + halfHeight, Screen.width * cameraWidth * 0.5f);
                buttonX = Mathf.Max(buttonX, ScreenToMenuX(clearOfRound) + StackGap);
                buttonY = Mathf.Lerp(virtualHeight * 0.5f, rowY / MobileMenuScale.Scale - 25f, panelOpen);
            }
            if (GameState.CurrentSpace != null && GUITools.Button(new Rect(buttonX, buttonY, 200, 50),
                    new GUIContent(ButtonCaption), _buttonGuiStyle))
            {
                if (OnButtonClicked != null)
                {
                    OnButtonClicked();
                }
            }
        }

        MobileMenuScale.End(scaleMatrix);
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

    // ---------------------------------------------------------------------------------------------
    // Message stack, touch devices only: dead or paused with a side panel open (Loadout), the camera view
    // is narrow and the button column fills its lower half. The messages and the Respawn / Continue button
    // then go right below the scoreboard, in two rows, so none of them can cover another one.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// From the top: one message (disconnect warning, else kill message, else waiting / following), then the
    /// countdown or the button.
    /// </summary>
    public enum StackRow { Message, Respawn }

    private const float StackGap = 8f;
    private const float ScoreboardBottom = 0.09f; // of the screen height, see MatchStatusHud

    /// <summary>How far the side panel is open, 0 to 1. Always 0 on PC, and while playing.</summary>
    public static float TouchPanelOpen
    {
        get
        {
            if (!TouchInput.IsSupported || !TouchInput.Exists || !GameState.HasCurrentGame) return 0f;
            if (!GameState.LocalPlayer.IsGamePaused && !GameState.LocalPlayer.IsDead) return 0f;
            if (GamePageManager.IsCurrentPage(PageType.PreGame) || GamePageManager.IsCurrentPage(PageType.EndOfMatch)) return 0f;

            // The open panel takes at least 40% of the screen on every device.
            return Mathf.Clamp01((1f - CameraRectController.Instance.Width) / 0.4f);
        }
    }

    /// <summary>
    /// Centre of a text (HUD pixels) on its way from its normal height to its row. Clear of the round
    /// buttons; fit is below 1 when the text has to shrink to fit its row or the space beside them.
    /// </summary>
    public static Vector2 StackPosition(StackRow row, float normalY, Vector2 size, out float fit)
    {
        float gap = StackGap * MobileMenuScale.Scale;
        float viewWidth = Screen.width * CameraRectController.Instance.Width;
        float y = Mathf.Lerp(normalY, StackRowY(row), TouchPanelOpen);
        float left = RoundButtonsRight(y - size.y * 0.5f, y + size.y * 0.5f, viewWidth * 0.5f) + gap;
        float right = viewWidth - gap;

        fit = size.x > right - left ? (right - left) / size.x : 1f;
        if (row == StackRow.Message && size.y > MessageRowHeight)
            fit = Mathf.Min(fit, Mathf.Lerp(1f, MessageRowHeight / size.y, TouchPanelOpen));
        float halfWidth = size.x * fit * 0.5f;
        float x = Mathf.Clamp(viewWidth * 0.5f, left + halfWidth, right - halfWidth);

        // HUD x is measured from the middle of the camera view, which sits at half the screen width.
        return new Vector2(Screen.width * 0.5f + x - viewWidth * 0.5f, y);
    }

    private static float MessageRowHeight { get { return Screen.height * 0.05f; } }

    /// <summary>Centre height of a row, in screen pixels.</summary>
    private static float StackRowY(StackRow row)
    {
        float scale = MobileMenuScale.Scale;
        float gap = StackGap * scale;

        // Below the scoreboard, or below the top bar while that covers it.
        float top = Screen.height * ScoreboardBottom;
        if (GlobalUIRibbon.Exists) top = Mathf.Max(top, GlobalUIRibbon.Instance.GetHeight() * scale);
        top += gap;

        if (row == StackRow.Message) return top + MessageRowHeight * 0.5f;
        return top + MessageRowHeight + gap + Mathf.Max(Screen.height * 0.08f, 50f * scale) * 0.5f;
    }

    /// <summary>Lower end of the stack, in screen pixels.</summary>
    public static float StackBottom
    {
        get { return StackRowY(StackRow.Respawn) + Mathf.Max(Screen.height * 0.08f, 50f * MobileMenuScale.Scale) * 0.5f; }
    }

    // Right edge of the pause, chat and score buttons between two heights, left of maxCenterX. Screen pixels.
    private static float RoundButtonsRight(float top, float bottom, float maxCenterX)
    {
        float right = MobileMenuScale.SafeLeftPixels;
        if (TouchInput.Instance.Buttons == null) return right;

        foreach (TouchInput.TouchKeyType key in _roundButtons)
        {
            TouchButton button;
            if (!TouchInput.Instance.Buttons.TryGetValue((int)key, out button)) continue;
            Rect rect = button.Boundary;
            if (rect.yMax > top && rect.yMin < bottom && rect.center.x < maxCenterX)
                right = Mathf.Max(right, rect.xMax);
        }
        return right;
    }

    private static readonly TouchInput.TouchKeyType[] _roundButtons =
        { TouchInput.TouchKeyType.Menu, TouchInput.TouchKeyType.Chat, TouchInput.TouchKeyType.Score };

    /// <summary>Screen pixel x to menu-space x (inside Begin/End). Identity on PC.</summary>
    private static float ScreenToMenuX(float screenX)
    {
        return MobileMenuScale.ScreenToMenu(new Vector2(screenX, 0f)).x;
    }

    public void DisplayNone()
    {
        _temporaryMsgText.Text = "";
        _permanentMsgText.Text = "";
    }

    public void DisplayRespawnTimeMsg(int remainingSeconds)
    {
        _temporaryMsgText.Text = LocalizedStrings.Respawn + ": " + remainingSeconds;
        _temporaryMsgText.Color = Color.white;
        PlaceTemporaryMsg();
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
        PlaceTemporaryMsg();
        ButtonEnabled = false;
    }

    public void DisplayDisconnectionTimeoutMsg(int remainingSeconds)
    {
        _temporaryMsgText.Show();
        _temporaryMsgText.Text = LocalizedStrings.DisconnectionIn + " " + remainingSeconds;
        _temporaryMsgText.Color = Color.red;
        PlaceTemporaryMsg();
    }

    public void DisplayWaitingForOtherPlayerMsg()
    {
        _permanentMsgText.Text = LocalizedStrings.WaitingForOtherPlayers;
        _permanentMsgText.Color = Color.white;
        PlacePermanentMsg();
    }

    public void DisplaySpectatorFollowingMsg(UberStrike.Realtime.Common.CharacterInfo info)
    {
        string playerName = info == null ? LocalizedStrings.Nobody : info.PlayerName;
        _permanentMsgText.Text = string.Format("{0} {1}", LocalizedStrings.Following, playerName);
        _permanentMsgText.Color = Color.white;
        PlacePermanentMsg();
    }

    public void DisplaySpectatorModeMsg()
    {
        _permanentMsgText.Text = LocalizedStrings.SpectatorMode;
        _permanentMsgText.Color = Color.white;
        PlacePermanentMsg();
    }

    #region Private
    private PlayerStateMsgHud()
    {
        _temporaryMsgText = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleCenter);
        _permanentMsgText = new MeshGUIText("", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleCenter);

        ResetHud();
        TemporaryMsgEnabled = true;
        PermanentMsgEnabled = true;

        CmuneEventHandler.AddListener<OnSetPlayerTeamEvent>(OnTeamChange);
        CmuneEventHandler.AddListener<CameraWidthChangeEvent>(OnCameraRectChange);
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
        _temporaryMsgScale = tmpMsgScale;
        PlaceTemporaryMsg();
        float pmtMsgScale = PermanentMsgHeight / _temporaryMsgText.TextBounds.y;
        _permanentMsgText.Scale = new Vector2(pmtMsgScale, pmtMsgScale);
        _permanentMsgScale = pmtMsgScale;
        PlacePermanentMsg();
    }

    private void PlaceTemporaryMsg()
    {
        _temporaryMsgText.Position = TemporaryMsgPosition;
        // The countdown and the button take turns in the same row. The disconnect warning shows together with
        // the button, so it goes to the message row.
        if (TouchPanelOpen > 0f)
            PlaceInStack(_temporaryMsgText, _temporaryMsgScale, ButtonEnabled ? StackRow.Message : StackRow.Respawn, 0.5f);
    }

    private void PlacePermanentMsg()
    {
        _permanentMsgText.Position = PermanentMsgPosition;
        if (TouchPanelOpen > 0f)
        {
            PlaceInStack(_permanentMsgText, _permanentMsgScale, StackRow.Message, 0.42f);
            // Last in line for the message row. Zero size, as other code shows and hides this text.
            bool warning = ButtonEnabled && _temporaryMsgText.IsVisible && !string.IsNullOrEmpty(_temporaryMsgText.Text);
            if (warning || EventFeedbackHud.Instance.IsShowing) _permanentMsgText.Scale = Vector2.zero;
        }
    }

    private static void PlaceInStack(MeshGUIText msg, float scale, StackRow row, float normalHeight)
    {
        float fit;
        msg.Position = StackPosition(row, Screen.height * normalHeight, msg.TextBounds * scale, out fit);
        msg.Scale = new Vector2(scale * fit, scale * fit);
    }

    private MeshGUIText _temporaryMsgText;
    private MeshGUIText _permanentMsgText;
    private float _temporaryMsgScale;
    private float _permanentMsgScale;
    private GUIStyle _buttonGuiStyle;

    #endregion
}
