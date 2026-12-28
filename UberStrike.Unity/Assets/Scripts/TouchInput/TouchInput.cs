using System;
using System.Collections;
using System.Collections.Generic;
using Cmune.Util;
using UberStrike.Core.Types;
using UberStrike.Realtime.Common;
using UnityEngine;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public class TouchInput : MonoSingleton<TouchInput>
{
    public enum TouchKeyType
    {
        None,
        Look,
        Move,
        PrimaryFire,
        SecondaryFire,
        MultiSecondaryFire,
        Forward,
        Backward,
        Left,
        Right,
        Jump,
        Crouch,
        Zoom,
        Score,
        Menu,
        Chat,
        Loadout,
    }

    public enum TouchState
    {
        None,
        Playing,
        Chatting,
        Sniping,
        Death,
        Paused,
        Scoreboard
    }

    public static Vector2 WishLook;
    public static Vector2 WishDirection;
    public static bool WishJump;
    public static bool WishCrouch;
    public static bool IsFiring;

    // Diagnostic: log every fire trigger to pinpoint accidental auto-fire in the Editor preview.
    public static bool LogFireEvents = false;

    public static bool IsSupported
    {
        get
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer ||
                Application.platform == RuntimePlatform.WindowsEditor)
                return false;

            if (ApplicationDataManager.IsMobile) return true;
#if UNITY_EDITOR
            return MobileMenuScale.ForcePreviewInEditor;
#else
            return false;
#endif
        }
    }

    /// <summary>
    /// Right edge of the pause, chat and score column at its default place (see DefaultGuiCenterFor), wherever
    /// the player moved the buttons. Screen pixels.
    /// </summary>
    public static float RoundButtonColumnRight
    {
        get
        {
#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
            if (Exists)
                return MobileMenuScale.SafeLeftPixels + (30f + TexSize(MobileIcons.MenuIcon, 64) * 0.5f) * Instance.DefaultButtonScale();
#endif
            return MobileMenuScale.SafeLeftPixels;
        }
    }

    public static bool IsChatKeyboardOpen
    {
        get
        {
            if (!Exists) return false;
            TouchInput ti = Instance;
            return ti != null && ti._stateMachine != null &&
                ti._stateMachine.CurrentStateId == (int)TouchState.Chatting;
        }
    }

    public Dictionary<int, TouchButton> Buttons;
    public TouchDPad Dpad;
    public TouchShooter Shooter;
    public TouchJoystick Joystick;
    public TouchSwipeBar ScopeSwipe;
    public TouchWeaponChanger WeaponChanger;
    public TouchConsumableChanger ConsumableChanger;

    public MeshGUIText AimHelpText;
    public MeshGUIText ShootHelpText;

    [SerializeField]
    private GUISkin guiSkin;
    [SerializeField]
    private float leftSideRatio = 0.4f;
    [SerializeField]
    private Vector2 lookInteriaRolloff = new Vector2(10.0f, 12.0f);

    public static bool UseMultiTouch;

    // Screen rects of the default (reset) placements seeded so far. Every new default is
    // checked against these by distance and pushed away when they would overlap, so no two
    // default marker rects in the controls editor can ever intersect. Cleared by
    // MobileControlLayout.ResetAll so a reset re-seeds cleanly.
    private static readonly List<KeyValuePair<string, Rect>> _defaultSeedRects =
        new List<KeyValuePair<string, Rect>>();

    public static void ClearDefaultSeedRects()
    {
        _defaultSeedRects.Clear();
    }

    // Gap kept between neighbouring default markers (in pixels).
    private const float DefaultMarkerGap = 24f;

    // Pairs that are never visible at the same time (per input mode) may share a spot: the
    // single/multi scope buttons, and the D-pad versus the standalone fire / jump / crouch /
    // single-input scope buttons (the D-pad only exists in multi-touch mode, those buttons
    // only in single-input mode).
    private static bool AreModeSiblings(string a, string b)
    {
        if ((a == "secondaryFire" && b == "multiSecondaryFire") ||
            (a == "multiSecondaryFire" && b == "secondaryFire"))
            return true;

        bool aSingleOnly = a == "fire" || a == "jump" || a == "crouch" || a == "secondaryFire";
        bool bSingleOnly = b == "fire" || b == "jump" || b == "crouch" || b == "secondaryFire";
        return (a == "dpad" && bSingleOnly) || (b == "dpad" && aSingleOnly);
    }

    // Slides the given rect away from every previously seeded default rect it intersects.
    // Pushes are tried in an order that keeps the marker on screen (up, left, down, right)
    // and the pass repeats until the rect no longer touches any of its neighbours.
    private static Vector2 SeparateFromSeeded(string id, Vector2 c, float halfW, float halfH)
    {
        Rect r = new Rect(c.x - halfW, c.y - halfH, halfW * 2f, halfH * 2f);

        int maxPasses = _defaultSeedRects.Count * 2 + 4;
        for (int pass = 0; pass < maxPasses; pass++)
        {
            bool moved = false;

            for (int i = 0; i < _defaultSeedRects.Count; i++)
            {
                if (AreModeSiblings(id, _defaultSeedRects[i].Key)) continue;
                Rect o = _defaultSeedRects[i].Value;
                if (!r.Overlaps(o)) continue;
                PushApart(ref r, o);
                moved = true;
            }

            if (!moved) break;
        }

        return r.center;
    }

    private static void PushApart(ref Rect r, Rect o)
    {
        // Up first (tall screens have room), then left / down / right — first candidate whose
        // resulting rect stays fully inside the safe area wins.
        float safeLeft = MobileMenuScale.SafeLeftPixels;
        float safeRight = MobileMenuScale.SafeRightPixels;
        float ny = o.yMin - r.height - DefaultMarkerGap;
        if (ny >= 0f) { r.y = ny; return; }

        float nx = o.xMin - r.width - DefaultMarkerGap;
        if (nx >= safeLeft) { r.x = nx; return; }

        ny = o.yMax + DefaultMarkerGap;
        if (ny + r.height <= Screen.height) { r.y = ny; return; }

        nx = o.xMax + DefaultMarkerGap;
        if (nx + r.width <= safeRight) { r.x = nx; return; }

        // No fully on-screen escape — fall back to the axis of least penetration (the final
        // screen clamp may leave a residual overlap, but it is the best possible).
        float left = r.xMax - o.xMin;
        float right = o.xMax - r.xMin;
        float top = r.yMax - o.yMin;
        float bottom = o.yMax - r.yMin;
        float min = Mathf.Min(left, Mathf.Min(right, Mathf.Min(top, bottom)));
        if (min == top) r.y = o.yMin - r.height - DefaultMarkerGap;
        else if (min == bottom) r.y = o.yMax + DefaultMarkerGap;
        else if (min == left) r.x = o.xMin - r.width - DefaultMarkerGap;
        else r.x = o.xMax + DefaultMarkerGap;
    }

    // Records the rect of a freshly seeded default so later defaults keep their distance.
    // DefaultGuiCenterFor runs as a GetOrDefault argument on every
    // ApplyLayout even after their control is seeded, so skip ids that are already recorded.
    private static void RegisterSeededRect(string id, Vector2 c, float halfW, float halfH)
    {
        for (int i = 0; i < _defaultSeedRects.Count; i++)
        {
            if (_defaultSeedRects[i].Key == id) return;
        }
        _defaultSeedRects.Add(new KeyValuePair<string, Rect>(id,
            new Rect(c.x - halfW, c.y - halfH, halfW * 2f, halfH * 2f)));
    }

    private static Rect FindSeededRect(string id)
    {
        for (int i = 0; i < _defaultSeedRects.Count; i++)
        {
            if (_defaultSeedRects[i].Key == id)
                return _defaultSeedRects[i].Value;
        }
        return new Rect(0f, 0f, 0f, 0f);
    }

    // Keeps a control's center such that its whole footprint (half extents given) stays inside the
    // safe area on X and on screen on Y. If the control is bigger than the available width, its
    // center is forced to the left edge of that range. On iOS WebGL the top of the screen is the
    // system status-bar dead zone, so controls are also kept below it.
    public static Vector2 ClampCenterToSafeArea(Vector2 center, float halfW, float halfH)
    {
        float minX = MobileMenuScale.SafeLeftPixels + halfW;
        float maxX = Mathf.Max(minX, MobileMenuScale.SafeRightPixels - halfW);
        float maxY = Mathf.Max(halfH, Screen.height - TopDeadZonePixels - halfH);
        center.x = Mathf.Clamp(center.x, Mathf.Min(minX, maxX), maxX);
        center.y = Mathf.Clamp(center.y, Mathf.Min(halfH, maxY), maxY);
        return center;
    }

    /// <summary>
    /// Height of the untouchable strip at the top of the screen on iOS WebGL (system status bar /
    /// Safari tap-to-reveal zone). 0 everywhere else.
    /// </summary>
    public static float TopDeadZonePixels
    {
        get { return MobileMenuScale.TopDeadZonePixels; }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern int UberGetDeviceType();

    [DllImport("__Internal")]
    private static extern void UberOpenTextKeyboard(string text, string gameObjectName, string methodName, bool masked, int maxLength);

    [DllImport("__Internal")]
    private static extern void UberCloseKeyboard();

    [DllImport("__Internal")]
    private static extern int UberIsKeyboardVisible();
#endif


    public void CheckKeyboardDone()
    {
        // if keyboard is open, detect if it was done
        if (_keyboard != null && _keyboard.done)
        {
            string text = _keyboard.text;
            _keyboard = null;

            try
            {
                InGameChatHud.Instance.PushMessage(text);
            }
            catch (Exception e)
            {
                Debug.LogWarning("TouchInput: chat PushMessage threw: " + e);
            }

            // pop state, but use set to force OnEnter
            _stateMachine.SetState(_previousState);
        }
        else if (_keyboard != null && _keyboard.active == false)
        {
            _keyboard = null;

            // pop state, but use set to force OnEnter
            CancelChatAndRestoreState();
        }
    }

    private static bool TryGetLocalPlayer(out LocalPlayer player)
    {
        try
        {
            player = GameState.LocalPlayer;
            return player != null;
        }
        catch
        {
            player = null;
            return false;
        }
    }

    private static void SetWeaponsHudVisible(bool visible)
    {
        try
        {
            if (visible)
                HudDrawFlagGroup.Instance.BaseDrawFlag = HudDrawFlagGroup.Instance.BaseDrawFlag | HudDrawFlags.Weapons;
            else
                HudDrawFlagGroup.Instance.BaseDrawFlag = HudDrawFlagGroup.Instance.BaseDrawFlag & ~HudDrawFlags.Weapons;
        }
        catch (Exception e)
        {
            Debug.LogWarning("TouchInput: failed to toggle weapons HUD visibility: " + e.Message);
        }
    }

    private void CancelChatAndRestoreState()
    {
        _webGLKeyboardOpen = false;

        try
        {
            InGameChatHud.Instance.CancelChat();
        }
        catch (Exception e)
        {
            Debug.LogWarning("TouchInput: chat CancelChat threw: " + e);
        }

        _stateMachine.SetState(_previousState);
    }


    private void Start()
    {
        if (!IsSupported)
        {
            gameObject.SetActive(false);
            return;
        }

#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
        if (GetComponent<MobileControlLayoutEditor>() == null)
            gameObject.AddComponent<MobileControlLayoutEditor>();
#endif

        UseMultiTouch = ApplicationDataManager.ApplicationOptions.UseMultiTouch;

        _screenLeftRect = new Rect(0, 0, Screen.width * leftSideRatio, Screen.height);

        CmuneEventHandler.AddListener<ScreenResolutionEvent>(OnScreenResolutionChanged);

        _currWeapon = 0;
        IsFiring = false;

        SetupRects();

        Buttons = new Dictionary<int, TouchButton>();

        TouchButtonCircle menu = new TouchButtonCircle(MobileIcons.MenuIcon);
        menu.CenterPosition = _backButtonPos;
        menu.OnPushed += OnMenu;
        menu.ShowEffect = false;
        menu.MinGUIAlpha = 1.0f;
        Buttons.Add((int)TouchKeyType.Menu, menu);

        TouchButtonCircle chat = new TouchButtonCircle(MobileIcons.ChatIcon);
        chat.CenterPosition = _chatPos;
        chat.OnPushed += OnChatBegan;
        chat.ShowEffect = false;
        chat.MinGUIAlpha = 1.0f;
        Buttons.Add((int)TouchKeyType.Chat, chat);

        TouchButtonCircle score = new TouchButtonCircle(MobileIcons.ScoreboardIcon);
        score.CenterPosition = _scoreButtonPos;
        score.OnTouchBegan += OnScoreTouchBegan;
        score.OnTouchEnded += OnScoreTouchEnd;
        score.ShowEffect = false;
        score.MinGUIAlpha = 0.5f;
        Buttons.Add((int)TouchKeyType.Score, score);

        WeaponChanger = new TouchWeaponChanger(MobileIcons.WeaponIcons);
        WeaponChanger.Position = _nextWeaponPos;
        WeaponChanger.OnNextWeapon += OnNextWeapon;
        WeaponChanger.OnPrevWeapon += OnPrevWeapon;

        ConsumableChanger = new TouchConsumableChanger();
        ConsumableChanger.OnNextConsumable += OnNextConsumable;
        ConsumableChanger.OnPrevConsumable += OnPrevConsumable;
        ConsumableChanger.OnStartUseConsumable += OnStartUseConsumable;
        ConsumableChanger.OnEndUseConsumable += OnEndUseConsumable;

        ScopeSwipe = new TouchSwipeBar(MobileIcons.SniperSwipeIcon);
        ScopeSwipe.Boundary = _scopeSwipeRect;
        ScopeSwipe.OnSwipeUp += new Action(OnScopeUp);
        ScopeSwipe.OnSwipeDown += new Action(OnScopeDown);

        // set up multi touch controls
        Dpad = new TouchDPad(MobileIcons.KeyboardDpad);
        Dpad.TopLeftPosition = new Vector2(25, Screen.height - 256);
        Dpad.Rotation = 15.0f;
        Dpad.JumpButton.OnTouchBegan += OnJump;
        Dpad.JumpButton.OnTouchEnded += OnJumpTouchEnded;
        // Crouch behaves identically in both modes: tap to toggle, like the single-input
        // crouch circle (the D-pad crouch zone must NOT be a hold-to-crouch).
        Dpad.CrouchButton.OnTouchBegan += OnCrouchPushed;
        Dpad.CrouchLitIcon = MobileIcons.CrouchIconActive;

        TouchButtonCircle jump = new TouchButtonCircle(MobileIcons.JumpIcon);
        jump.CenterPosition = _jumpPos;
        jump.OnTouchBegan += OnJump;
        jump.OnTouchEnded += OnJumpTouchEnded;
        jump.MinGUIAlpha = 1.0f;
        Buttons.Add((int)TouchKeyType.Jump, jump);

        TouchButtonCircle crouch = new TouchButtonCircle(MobileIcons.CrouchIcon);
        crouch.CenterPosition = _crouchPos;
        crouch.OnTouchBegan += OnCrouchPushed;
        crouch.ActiveIcon = MobileIcons.CrouchIconActive;
        crouch.MinGUIAlpha = 1.0f;
        Buttons.Add((int)TouchKeyType.Crouch, crouch);

        // set up single touch controls
        Joystick = new TouchJoystick(MobileIcons.JoystickInner, MobileIcons.JoystickOuter);
        Joystick.Boundary = _joystickRect;
        Joystick.OnJoystickMoved += OnJoystickMoved;
        Joystick.OnJoystickStopped += OnJoystickStopped;

        TouchButtonCircle fire = new TouchButtonCircle(MobileIcons.FireIcon);
        fire.CenterPosition = _firePos;
        fire.OnTouchBegan += OnFireTouchBegan;
        fire.OnTouchEnded += OnFireTouchEnded;
        fire.MinGUIAlpha = 1.0f;
        Buttons.Add((int)TouchKeyType.PrimaryFire, fire);

        TouchButtonCircle secondaryFire = new TouchButtonCircle(MobileIcons.SecondFireIcon);
        secondaryFire.CenterPosition = _secondFirePos;
        secondaryFire.OnTouchBegan += OnSecondaryFireTouchBegan;
        secondaryFire.MinGUIAlpha = 1.0f;
        Buttons.Add((int)TouchKeyType.SecondaryFire, secondaryFire);

        TouchButtonCircle multiSecondaryFire = new TouchButtonCircle(MobileIcons.SecondFireIcon);
        multiSecondaryFire.CenterPosition = _secondFireMultiPos;
        multiSecondaryFire.OnTouchBegan += OnSecondaryFireTouchBegan;
        multiSecondaryFire.MinGUIAlpha = 1.0f;
        Buttons.Add((int)TouchKeyType.MultiSecondaryFire, multiSecondaryFire);

        TouchButton loadout = new TouchButton("Loadout", guiSkin.GetStyle("ButtonBlue"));
        // Row 0 of the left-hand button column, laid out in menu units like the rest of it.
        loadout.MenuRect = () => new Rect(PlayerStateMsgHud.TouchStackX, PlayerStateMsgHud.TouchStackTop,
            PlayerStateMsgHud.TouchStackButtonWidth, PlayerStateMsgHud.TouchStackButtonHeight);
        loadout.OnPushed += new Action(OnLoadoutPushed);
        Buttons.Add((int)TouchKeyType.Loadout, loadout);

        Shooter = new TouchShooter();
        Shooter.Boundary = new Rect(0, 0, Screen.width, Screen.height);
        // Tap-anywhere-to-fire is intentionally not hooked: firing is always the on-screen Fire
        // button in both joystick and D-pad modes.
        // Button/D-pad/joystick/quick-item zones are fed to the Shooter by RefreshShooterIgnores()
        // (on state changes and layout edits) so they always match the current state, mode and layout.

        AimHelpText = new MeshGUIText("Drag finger to aim", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleCenter);
        HudStyleUtility.Instance.SetDefaultStyle(AimHelpText);
        AimHelpText.Position = new Vector2(Screen.width / 2, Screen.height * 0.29f);
        AimHelpText.Scale = new Vector2(0.6f, 0.6f);
        AimHelpText.Alpha = 0.0f;

        ShootHelpText = new MeshGUIText("Tap the fire button to shoot", HudAssets.Instance.InterparkBitmapFont, TextAnchor.MiddleCenter);
        HudStyleUtility.Instance.SetDefaultStyle(ShootHelpText);
        ShootHelpText.Position = new Vector2(Screen.width / 2, Screen.height * 0.36f);
        ShootHelpText.Scale = new Vector2(0.6f, 0.6f);
        ShootHelpText.Alpha = 0.0f;

        UpdateHelpTexts(UseMultiTouch);

        _stateMachine = new StateMachine();
        _stateMachine.RegisterState((int)TouchState.None, new TouchStateNone());
        _stateMachine.RegisterState((int)TouchState.Playing, new TouchStatePlaying());
        _stateMachine.RegisterState((int)TouchState.Sniping, new TouchStateSniping());
        _stateMachine.RegisterState((int)TouchState.Chatting, new TouchStateChatting());
        _stateMachine.RegisterState((int)TouchState.Paused, new TouchStatePaused());
        _stateMachine.RegisterState((int)TouchState.Death, new TouchStateDead());
        _stateMachine.RegisterState((int)TouchState.Scoreboard, new TouchStateScoreboard());

        _stateMachine.SetState((int)TouchState.None);

#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
        // Apply any saved custom on-screen layout (positions/scales) over the default placement.
        ApplyLayout();
#endif
    }

#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
    #region Customizable Layout

    public class LayoutHandle
    {
        public string Id;
        public string DisplayName;
        public Rect Boundary;   // GUI-space rect of the control
        public Texture Icon;    // icon to draw in the editor (may be null)
        public float Scale;
    }

    // Maps a stable layout id -> the button it controls. Only round (TouchButtonCircle) buttons
    // plus the weapon changer are repositionable; the joystick/D-pad/swipe are region-based and
    // keep their default placement (tracked as a follow-up).
    private static readonly KeyValuePair<string, TouchKeyType>[] _layoutKeyMap =
        new KeyValuePair<string, TouchKeyType>[]
    {
        new KeyValuePair<string, TouchKeyType>("fire", TouchKeyType.PrimaryFire),
        new KeyValuePair<string, TouchKeyType>("secondaryFire", TouchKeyType.SecondaryFire),
        new KeyValuePair<string, TouchKeyType>("multiSecondaryFire", TouchKeyType.MultiSecondaryFire),
        new KeyValuePair<string, TouchKeyType>("jump", TouchKeyType.Jump),
        new KeyValuePair<string, TouchKeyType>("crouch", TouchKeyType.Crouch),
        new KeyValuePair<string, TouchKeyType>("menu", TouchKeyType.Menu),
        new KeyValuePair<string, TouchKeyType>("chat", TouchKeyType.Chat),
        new KeyValuePair<string, TouchKeyType>("score", TouchKeyType.Score),
    };

    private float DefaultButtonScale()
    {
        // Comfortably big default controls: ~1.25x the old size, clamped to the same
        // MinScale..MaxScale limits the layout editor enforces.
        return Mathf.Clamp(Screen.height / 720f * 1.25f, MobileControlLayout.MinScale, MobileControlLayout.MaxScale);
    }

    // The D-pad's default scale: the regular button scale, capped so the D-pad's rotated
    // footprint (plus a small margin) still fits across the screen width. On a tall phone the
    // height-based scale reaches 3.75x — a D-pad marker wider than the display that overlapped
    // every other marker in the editor.
    public static float DefaultDpadScale(float baseScale)
    {
        float dw = (MobileIcons.KeyboardDpad != null) ? MobileIcons.KeyboardDpad.width : 399f;
        float dh = (MobileIcons.KeyboardDpad != null) ? MobileIcons.KeyboardDpad.height : 209f;
        float rad = 15f * Mathf.Deg2Rad;
        float aabbW = dw * Mathf.Cos(rad) + dh * Mathf.Sin(rad) + 16f;
        return Mathf.Clamp(baseScale, MobileControlLayout.MinScale,
            Mathf.Min(MobileControlLayout.MaxScale, MobileMenuScale.SafeWidthPixels / aabbW));
    }

    // The joystick's size at layout scale 1: the original mobile game drew its textures 1:1 on a
    // 768-pixel-tall iPad screen, so keep that share of the screen height on every device.
    private static float JoystickBaseScale()
    {
        return Screen.height / 768f;
    }

    // Where the layout editor shows the joystick for resizing: the middle of the area it starts in.
    private Vector2 JoystickPreviewCenter()
    {
        return (Joystick != null) ? Joystick.Boundary.center : ComputeJoystickRect().center;
    }

    // The original put the zoom bar just above the scope button, a little right of its centre (on the
    // iPad: 2 px above the button and 26.5 px right of its centre). Keep that, scaled with the scope
    // button, and follow the button wherever the layout puts it. The swipe step grows with it, so a
    // zoom step stays the same share of the bar.
    private void PlaceScopeSwipe()
    {
        if (ScopeSwipe == null || MobileIcons.SniperSwipeIcon == null) return;

        TouchButton b;
        TouchKeyType scopeKey = UseMultiTouch ? TouchKeyType.MultiSecondaryFire : TouchKeyType.SecondaryFire;
        if (!Buttons.TryGetValue((int)scopeKey, out b)) return;
        TouchButtonCircle scope = b as TouchButtonCircle;
        if (scope == null) return;

        float s = scope.LayoutScale;
        float w = MobileIcons.SniperSwipeIcon.width * s;
        float h = MobileIcons.SniperSwipeIcon.height * s;
        Rect button = scope.Boundary;
        float x = button.center.x + 26.5f * s - w / 2f;
        float y = button.y - 2f * s - h;
        if (y < TopDeadZonePixels)
            y = button.yMax + 2f * s; // no room above the button: put it below
        x = Mathf.Clamp(x, MobileMenuScale.SafeLeftPixels, Mathf.Max(MobileMenuScale.SafeLeftPixels, MobileMenuScale.SafeRightPixels - w));
        y = Mathf.Clamp(y, TopDeadZonePixels, Mathf.Max(TopDeadZonePixels, Screen.height - h));

        ScopeSwipe.Picture = new Rect(x, y, w, h);

        // The bar is thin, so its touch area is 24 px wider, as on the iPad: up to 24 px to the right, the rest to
        // the left where the screen ends before that.
        float right = Mathf.Min(x + w + 24f * s, Mathf.Max(x + w, MobileMenuScale.SafeRightPixels));
        _scopeSwipeRect = new Rect(right - w - 24f * s, y, w + 24f * s, h);
        ScopeSwipe.Boundary = _scopeSwipeRect;
        ScopeSwipe.SwipeThreshold = Mathf.RoundToInt(60f * s);
    }

    private Vector2 DefaultGuiCenterFor(string id)
    {
        // Worked out once per screen size: a second time the marker would dodge the others, and itself.
        Rect known = FindSeededRect(id);
        if (known.width > 0f) return known.center;

        // Spread the default positions with the same scale as the button sizes, so bigger
        // buttons do not overlap each other. Every center is anchored to the safe-area edges
        // (clear of camera cutouts) and then clamped so the control's full footprint stays
        // inside that area on any resolution/scale.
        float s = DefaultButtonScale();
        float left = MobileMenuScale.SafeLeftPixels;
        float right = MobileMenuScale.SafeRightPixels;
        Vector2 c;
        float halfW, halfH;
        switch (id)
        {
            case "fire":
                c = new Vector2(right - 160 * s, Screen.height - 156 * s);
                halfW = TexSize(MobileIcons.FireIcon, 128) * s * 0.5f; halfH = halfW;
                break;
            case "secondaryFire":
                // Slightly further right than the classic spot so its rect stays clear of the
                // fire button's rect.
                c = new Vector2(right - 48 * s, Screen.height - 206 * s);
                halfW = TexSize(MobileIcons.SecondFireIcon, 128) * s * 0.5f; halfH = halfW;
                break;
            case "multiSecondaryFire":
                c = new Vector2(right - 60 * s, 440 * s);
                halfW = TexSize(MobileIcons.SecondFireIcon, 128) * s * 0.5f; halfH = halfW;
                break;
            case "jump":
                // Hugs the bottom-right corner.
                c = new Vector2(right - 50 * s, Screen.height - 50 * s);
                halfW = TexSize(MobileIcons.JumpIcon, 128) * s * 0.5f; halfH = halfW;
                break;
            case "crouch":
                // Slightly further left than the classic spot so its rect stays clear of the
                // fire button's rect.
                c = new Vector2(right - 272 * s, Screen.height - 88 * s);
                halfW = TexSize(MobileIcons.CrouchIcon, 128) * s * 0.5f; halfH = halfW;
                break;
            case "menu":
                c = new Vector2(left + 30 * s, 140 * s);
                halfW = TexSize(MobileIcons.MenuIcon, 64) * s * 0.5f; halfH = halfW;
                break;
            case "chat":
                c = new Vector2(left + 30 * s, 200 * s);
                halfW = TexSize(MobileIcons.ChatIcon, 64) * s * 0.5f; halfH = halfW;
                break;
            case "score":
                c = new Vector2(left + 30 * s, 260 * s);
                halfW = TexSize(MobileIcons.ScoreboardIcon, 64) * s * 0.5f; halfH = halfW;
                break;
            case "weaponChanger":
            {
                c = new Vector2(right - 95 * s, 105 * s);
                Vector2 wd = WeaponIconDimensions();
                halfW = wd.x * s * 0.5f;
                halfH = wd.y * s * 0.5f;
                break;
            }
            case MobileControlLayout.QuickItemsId:
            {
                // Right below the weapon icon, as on the iPad.
                float qs = DefaultQuickItemsScale();
                c = new Vector2(right - 53 * qs, (105 + WeaponIconDimensions().y * 0.5f) * s + (16.5f + QuickItemCircleSize * 0.5f) * qs);
                halfW = 49 * qs;
                halfH = 35 * qs;
                break;
            }
            case "dpad":
            {
                float dw = (MobileIcons.KeyboardDpad != null) ? MobileIcons.KeyboardDpad.width : 399f;
                float dh = (MobileIcons.KeyboardDpad != null) ? MobileIcons.KeyboardDpad.height : 209f;
                // The D-pad's default scale is additionally capped by the safe-area width: the
                // height-based scale reaches 3.75x on a tall phone, making the D-pad marker
                // wider than the display. Seeding happens before the other controls, so they
                // separate around this (capped) footprint.
                float ds = DefaultDpadScale(s);
                c = new Vector2(left + 25f + dw * ds / 2f, Screen.height - 256f + dh * ds / 2f);
                // The default D-pad sits at 15°. Its axis-aligned footprint is wider than the
                // unrotated rect, so clamp with the rotated extents to guarantee it stays
                // fully inside the display at any scale/resolution.
                float rad = 15f * Mathf.Deg2Rad;
                float cosR = Mathf.Cos(rad);
                float sinR = Mathf.Sin(rad);
                halfW = (dw * cosR + dh * sinR) * ds * 0.5f;
                halfH = (dh * cosR + dw * sinR) * ds * 0.5f;
                break;
            }
            default:
                return new Vector2((left + right) * 0.5f, Screen.height * 0.5f);
        }
        // Keep every freshly seeded default marker away from the ones seeded before it, then
        // clamp inside the safe area and remember its rect for the next default.
        c = SeparateFromSeeded(id, c, halfW, halfH);

        // The left column keeps its classic top-to-bottom order even when separation moves the
        // buttons around on short screens: pause (menu) highest, chat in the middle,
        // screen (score) lowest.
        if (id == "chat" || id == "score")
        {
            Rect sibling = FindSeededRect(id == "chat" ? "menu" : "chat");
            if (sibling.width > 0f && c.y < sibling.yMax + 16f * s + halfH)
                c.y = sibling.yMax + 16f * s + halfH;
        }

        c = ClampCenterToSafeArea(c, halfW, halfH);
        RegisterSeededRect(id, c, halfW, halfH);
        return c;
    }

    // Diameter of the quick item circle on the iPad (a 64 pixel texture drawn at 0.8).
    private const float QuickItemCircleSize = 51.2f;

    // Like DefaultButtonScale, but without its lower limit, see MobileControlLayout.QuickItemsId.
    private static float DefaultQuickItemsScale()
    {
        return Mathf.Clamp(Screen.height / 720f * 1.25f, MobileControlLayout.QuickItemsMinScale, MobileControlLayout.MaxScale);
    }

    /// <summary>Where the quick item circle goes, from the controls layout. Screen pixels.</summary>
    public Rect QuickItemCircle(out float scale)
    {
        string id = MobileControlLayout.QuickItemsId;
        MobileControlLayout.Placement p = MobileControlLayout.GetOrDefault(id, DefaultGuiCenterFor(id), DefaultQuickItemsScale());
        scale = p.Scale;
        float size = QuickItemCircleSize * scale;
        Vector2 center = ClampCenterToSafeArea(MobileControlLayout.ToPixels(p), size * 0.5f, size * 0.5f);
        return new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
    }

    // The touch area of the original: 63 x 60 pixels from the circle's corner, plus the arrows.
    private void PlaceConsumableChanger()
    {
        if (ConsumableChanger == null) return;
        float scale;
        Rect circle = QuickItemCircle(out scale);
        ConsumableChanger.LayoutScale = scale;
        ConsumableChanger.Boundary = new Rect(circle.x, circle.y, 63 * scale, 60 * scale);
    }

    private static float TexSize(Texture tex, float fallback)
    {
        return (tex != null) ? tex.width : fallback;
    }

    private static Vector2 WeaponIconDimensions()
    {
        if (MobileIcons.WeaponIcons != null && MobileIcons.WeaponIcons.Length > 0 && MobileIcons.WeaponIcons[0] != null)
            return new Vector2(MobileIcons.WeaponIcons[0].width, MobileIcons.WeaponIcons[0].height);
        return new Vector2(64f, 64f);
    }

    // The layout editor draws the weapon changer with the machinegun icon as a generic symbol.
    private static Texture MachineGunIcon()
    {
        if (MobileIcons.WeaponIcons != null && MobileIcons.WeaponIcons.Length > (int)UberstrikeItemClass.WeaponMachinegun)
            return MobileIcons.WeaponIcons[(int)UberstrikeItemClass.WeaponMachinegun];
        return null;
    }

    private static string DisplayNameFor(string id)
    {
        switch (id)
        {
            case "fire": return "Fire";
            case "secondaryFire": return "Scope";
            case "multiSecondaryFire": return "Scope (multi)";
            case "jump": return "Jump";
            case "crouch": return "Crouch";
            case "menu": return "Menu";
            case "chat": return "Chat";
            case "score": return "Scores";
            case "weaponChanger": return "Weapons";
            case "dpad": return "D-Pad";
            case MobileControlLayout.JoystickId: return "Joystick";
            case MobileControlLayout.QuickItemsId: return "Quick Items";
            default: return id;
        }
    }

    public void ToggleMovementMode()
    {
        OnModeChangePushed();
        UseMultiTouch = ApplicationDataManager.ApplicationOptions.UseMultiTouch;
        UpdateHelpTexts(UseMultiTouch);
        ApplicationDataManager.ApplicationOptions.SaveApplicationOptions();
        ApplyLayout();

        if (_stateMachine != null)
        {
            int state = _stateMachine.CurrentStateId;
            _stateMachine.SetState(state);
        }
    }

    // Re-applies the saved (or default) placement to every customizable control.
    public void ApplyLayout()
    {
        if (Buttons == null) return;

        // High-DPI phones report big pixel resolutions, so fixed-size buttons look tiny. Scale the
        // default button size with the screen height (same idea as the mobile menu scale).
        float baseScale = DefaultButtonScale();

        // Seed the D-pad FIRST: it is the biggest default marker, so the other controls
        // separate around it instead of the D-pad being pushed into the screen edge.
        if (Dpad != null)
        {
            // The D-pad is editable like the buttons: stored placement (id "dpad") drives its
            // top-left position, its uniform Scale (layout editor drag + pinch) and its
            // Rotation (layout editor twist), seeded with the classic 15° tilt.
            MobileControlLayout.Placement dp = MobileControlLayout.GetOrDefault("dpad", DefaultGuiCenterFor("dpad"), DefaultDpadScale(baseScale), 15f);
            Vector2 c = MobileControlLayout.ToPixels(dp);
            float dw = (MobileIcons.KeyboardDpad != null) ? MobileIcons.KeyboardDpad.width : 399f;
            float dh = (MobileIcons.KeyboardDpad != null) ? MobileIcons.KeyboardDpad.height : 209f;

            // Clamp with the ROTATED footprint (AABB at the D-pad's current degree) so the
            // whole cluster stays inside the display at any scale.
            float rad = dp.Rotation * Mathf.Deg2Rad;
            float cosR = Mathf.Abs(Mathf.Cos(rad));
            float sinR = Mathf.Abs(Mathf.Sin(rad));
            float dHalfW = (dw * cosR + dh * sinR) * dp.Scale * 0.5f;
            float dHalfH = (dh * cosR + dw * sinR) * dp.Scale * 0.5f;
            c = ClampCenterToSafeArea(c, dHalfW, dHalfH);

            Dpad.Scale = dp.Scale;
            Dpad.TopLeftPosition = new Vector2(c.x - dw * dp.Scale / 2f, c.y - dh * dp.Scale / 2f);
            Dpad.Rotation = dp.Rotation;
        }

        foreach (var entry in _layoutKeyMap)
        {
            TouchButton b;
            if (!Buttons.TryGetValue((int)entry.Value, out b)) continue;
            TouchButtonCircle circle = b as TouchButtonCircle;
            if (circle == null) continue;

            MobileControlLayout.Placement p = MobileControlLayout.GetOrDefault(entry.Key, DefaultGuiCenterFor(entry.Key), baseScale);
            Vector2 center = MobileControlLayout.ToPixels(p);

            // Scale can now reach 3.75x, so a saved center near an edge could push the button
            // off-screen. Clamp the applied center by the button's real (scaled) footprint so
            // every button stays fully on screen at any scale/resolution.
            Texture icon = (circle.Content != null) ? circle.Content.image : null;
            float halfW = ((icon != null) ? icon.width : 64f) * p.Scale * 0.5f;
            float halfH = ((icon != null) ? icon.height : 64f) * p.Scale * 0.5f;
            center = ClampCenterToSafeArea(center, halfW, halfH);
            circle.SetLayout(center, p.Scale);
        }

        if (WeaponChanger != null)
        {
            MobileControlLayout.Placement wp = MobileControlLayout.GetOrDefault("weaponChanger", DefaultGuiCenterFor("weaponChanger"), baseScale);
            Vector2 wc = MobileControlLayout.ToPixels(wp);
            // Use the icon's REAL half extents per axis (width/height differ: 155x77), matching
            // the drag clamp — clamping with the width for both axes pulled the changer back down.
            Vector2 wd = WeaponIconDimensions();
            wc = ClampCenterToSafeArea(wc, wd.x * wp.Scale * 0.5f, wd.y * wp.Scale * 0.5f);
            WeaponChanger.LayoutScale = wp.Scale;
            WeaponChanger.Position = wc;
        }

        if (Joystick != null)
        {
            // Only the size is stored: the joystick still starts wherever the finger lands in its area.
            MobileControlLayout.Placement jp = MobileControlLayout.GetOrDefault(MobileControlLayout.JoystickId, JoystickPreviewCenter(), 1f);
            Joystick.Scale = JoystickBaseScale() * jp.Scale;
        }

        // The zoom bar follows the scope button, which was placed above.
        PlaceScopeSwipe();

        if (HudAssets.Exists && WeaponsHud.Instance.QuickItems.Group != null)
        {
            WeaponsHud.Instance.QuickItems.RefreshPosition();
        }
        PlaceConsumableChanger();

        // Control positions/scales may have changed (layout editor, mode toggle, resolution),
        // so rebuild the Shooter's ignore zones once here.
        RefreshShooterIgnores();
    }

    // Snapshot of every editable control for the layout editor (id, current rect, icon, scale).
    public List<LayoutHandle> GetLayoutHandles()
    {
        var list = new List<LayoutHandle>();
        if (Buttons == null) return list;

        bool multi = UseMultiTouch;

        if (Joystick != null && !multi)
        {
            // Single input only. Shown at its real size in the middle of its area, to be pinched
            // bigger or smaller; it is not dragged, as it starts wherever the finger lands. Listed
            // first, so a button drawn over it is picked before it.
            MobileControlLayout.Placement jp = MobileControlLayout.GetOrDefault(MobileControlLayout.JoystickId, JoystickPreviewCenter(), 1f);
            float ringSize = TexSize(MobileIcons.JoystickOuter, 181f) * Joystick.Scale;
            Vector2 jc = JoystickPreviewCenter();
            list.Add(new LayoutHandle
            {
                Id = MobileControlLayout.JoystickId,
                DisplayName = DisplayNameFor(MobileControlLayout.JoystickId),
                Boundary = new Rect(jc.x - ringSize / 2f, jc.y - ringSize / 2f, ringSize, ringSize),
                Icon = MobileIcons.JoystickOuter,
                Scale = jp.Scale,
            });
        }

        foreach (var entry in _layoutKeyMap)
        {
            // In D-pad mode fire / jump / crouch live on the D-pad or tap-anywhere, so their
            // standalone buttons do not exist in the live layout; hide their editor handles too.
            if (multi && (entry.Value == TouchKeyType.PrimaryFire ||
                          entry.Value == TouchKeyType.Jump ||
                          entry.Value == TouchKeyType.Crouch))
                continue;

            // The scope button is per-mode: single input edits its own, multi input its own.
            if (multi && entry.Value == TouchKeyType.SecondaryFire) continue;
            if (!multi && entry.Value == TouchKeyType.MultiSecondaryFire) continue;

            TouchButton b;
            if (!Buttons.TryGetValue((int)entry.Value, out b)) continue;
            TouchButtonCircle circle = b as TouchButtonCircle;
            if (circle == null) continue;

            list.Add(new LayoutHandle
            {
                Id = entry.Key,
                DisplayName = DisplayNameFor(entry.Key),
                Boundary = circle.Boundary,
                Icon = (circle.Content != null) ? circle.Content.image : null,
                Scale = circle.LayoutScale,
            });
        }

        if (WeaponChanger != null)
        {
            list.Add(new LayoutHandle
            {
                Id = "weaponChanger",
                DisplayName = DisplayNameFor("weaponChanger"),
                Boundary = WeaponChanger.Boundary,
                Icon = MachineGunIcon(),
                Scale = WeaponChanger.LayoutScale,
            });
        }

        if (Dpad != null && UseMultiTouch)
        {
            // The D-pad only exists in multi-touch (D-pad) mode — single-input uses the joystick
            // instead, so don't offer a D-Pad handle there.
            MobileControlLayout.Placement dp = MobileControlLayout.GetOrDefault("dpad", DefaultGuiCenterFor("dpad"), DefaultDpadScale(DefaultButtonScale()));
            list.Add(new LayoutHandle
            {
                Id = "dpad",
                DisplayName = DisplayNameFor("dpad"),
                Boundary = Dpad.DpadBoundary,
                Icon = MobileIcons.KeyboardDpad,
                Scale = dp.Scale,
            });
        }

        if (HudAssets.Exists && WeaponsHud.Instance.QuickItems.Group != null)
        {
            float itemScale;
            Rect circle = QuickItemCircle(out itemScale);
            list.Add(new LayoutHandle
            {
                Id = MobileControlLayout.QuickItemsId,
                DisplayName = DisplayNameFor(MobileControlLayout.QuickItemsId),
                Boundary = circle,
                Icon = WeaponsHud.Instance.QuickItems.SelectedIcon,
                Scale = itemScale,
            });
        }

        return list;
    }

    #endregion
#endif

    void OnIdleTime()
    {
        ShootHelpText.FadeAlphaTo(1.0f, 1.0f);
        AimHelpText.FadeAlphaTo(1.0f, 1.0f);
        CheckIdleTime = false;
    }

    void OnStartUseConsumable()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.UseQuickItem, 1));
    }

    void OnEndUseConsumable()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.UseQuickItem, 0));
    }

    void OnPrevConsumable()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrevQuickItem, 1));
    }

    void OnNextConsumable()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.NextQuickItem, 1));
    }

    void OnJoystickStopped()
    {
        WishDirection = Vector2.zero;
        _playerMoving = false;
    }

    void OnJoystickMoved(Vector2 dir)
    {
        if (!_playerMoving)
            _playerMoving = true;
        WishDirection = dir;
    }

    void OnScoreTouchEnd(Vector2 obj)
    {
        // need to push state as popping does not engage OnEnter
        _stateMachine.PopState();
        _stateMachine.PushState(StateAfterScoreboard());
        TabScreenPanelGUI.Instance.ForceShow = false;
    }

    // The player may have died, respawned or been paused while the scoreboard was held, so go by the player
    // now, not by the state from before: a dead player got the playing controls back, without Loadout.
    private int StateAfterScoreboard()
    {
        LocalPlayer player;
        if (!TryGetLocalPlayer(out player)) return _previousState;
        if (player.IsGamePaused) return (int)TouchState.Paused;
        return player.IsDead ? (int)TouchState.Death : (int)TouchState.Playing;
    }

    // A dead player keeps the Loadout button while paused (focus loss, the pause button, the chat tab), like
    // the buttons below it in PlayerStateMsgHud.
    private bool ShowLoadoutButton()
    {
        if (GamePageManager.IsCurrentPage(PageType.PreGame)) return false;
        if (_stateMachine.CurrentStateId == (int)TouchState.Death) return true;

        LocalPlayer player;
        return _stateMachine.CurrentStateId == (int)TouchState.Paused && TryGetLocalPlayer(out player) && player.IsDead;
    }

    void OnScoreTouchBegan(Vector2 obj)
    {
        _previousState = _stateMachine.CurrentStateId;
        _stateMachine.PushState((int)TouchState.Scoreboard);
        TabScreenPanelGUI.Instance.ForceShow = true;
    }

    /// <summary>
    /// The end-of-match screen stops touch processing, so a scoreboard held as the match ends never sees its
    /// finger lift. Release it here instead: into Paused, as every mode pauses the player at match end (when
    /// the player was paused already, no pause event comes to do it), and drop the finger so a later touch
    /// that reuses its id can't count as the lift.
    /// </summary>
    public void ReleaseScoreboardForEndOfMatch()
    {
        TouchButton score;
        if (Buttons != null && Buttons.TryGetValue((int)TouchKeyType.Score, out score) && score != null && score.IsActive)
            score.CancelTouch();

        if (_stateMachine != null && _stateMachine.CurrentStateId == (int)TouchState.Scoreboard)
            _stateMachine.SetState((int)TouchState.Paused);

        if (TabScreenPanelGUI.Exists) TabScreenPanelGUI.Instance.ForceShow = false;
    }

    void OnWeaponChanged()
    {
        TouchInput.Instance.WeaponChanger.CheckWeaponChanged();
        if (WeaponController.Instance.GetCurrentWeapon().Item.Configuration.SecondaryAction != WeaponSecondaryAction.None
            && _stateMachine.CurrentStateId == (int)TouchState.Playing)
        {
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = !UseMultiTouch;
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = UseMultiTouch;
        }
        else
        {
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = false;
        }

        // The scope buttons may have flipped on/off; rebuild the Shooter's ignore zones.
        RefreshShooterIgnores();
    }

    // Compact corner zone for the single-input movement wheel, scaled like the other default
    // controls. Kept self-contained (no layout-editor constants) so it also compiles on
    // non-touch platforms, where it is simply unused.
    private static Rect ComputeJoystickRect()
    {
        // Lower-left corner of the safe area, so the wheel is never started under a cutout.
        return new Rect(MobileMenuScale.SafeLeftPixels, Screen.height / 2,
            MobileMenuScale.SafeWidthPixels * 0.4f, Screen.height / 2);
    }

    private static Rect ComputeScopeSwipeRect()
    {
        // Right edge of the safe area, so the swipe bar follows the notch when the phone is flipped.
        return new Rect(MobileMenuScale.SafeRightPixels - MobileIcons.SniperSwipeIcon.width - 24,
            Screen.height - 274 - MobileIcons.SniperSwipeIcon.height,
            MobileIcons.SniperSwipeIcon.width,
            MobileIcons.SniperSwipeIcon.height);
    }

    private void OnScreenResolutionChanged(ScreenResolutionEvent ev)
    {
        RefreshLayoutAnchors();
    }

    // Called when the screen size, orientation or safe area changes. The joystick/scope zones are
    // anchored in pixels, so they must be recomputed; the customizable layout is re-applied because
    // its X positions are normalized to the safe area (the notch can switch sides when the phone is
    // flipped). The 3D view/shooter boundary deliberately stays full-screen.
    private void RefreshLayoutAnchors()
    {
        _joystickRect = ComputeJoystickRect();
        if (Joystick != null)
            Joystick.Boundary = _joystickRect;

        _scopeSwipeRect = ComputeScopeSwipeRect();
        if (ScopeSwipe != null)
            ScopeSwipe.Boundary = _scopeSwipeRect;

#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
        ClearDefaultSeedRects();
        ApplyLayout();
#endif
    }

    private void RefreshLayoutIfEnvironmentChanged()
    {
        Rect safeArea = MobileMenuScale.SafeAreaPixels;
        float insetLeft = MobileMenuScale.InsetLeftPixels;
        float insetRight = MobileMenuScale.InsetRightPixels;

        // The one-sided inset swaps when the notch changes sides, so no separate orientation check
        // is needed; this also catches a changed manual edge margin.
        if (_layoutEnvironmentInitialized
            && safeArea == _lastLayoutSafeArea
            && insetLeft == _lastLayoutInsetLeft
            && insetRight == _lastLayoutInsetRight)
            return;

        _layoutEnvironmentInitialized = true;
        _lastLayoutSafeArea = safeArea;
        _lastLayoutInsetLeft = insetLeft;
        _lastLayoutInsetRight = insetRight;
        RefreshLayoutAnchors();
    }

    private void SetupRects()
    {
        // Anchor the single-input movement wheel to the lower-left corner: a compact corner
        // zone instead of the whole lower-left quarter.
        _joystickRect = ComputeJoystickRect();

        _backButtonPos = new Vector2(30, 200);
        _chatPos = new Vector2(30, 260);
        _scoreButtonPos = new Vector2(30, 320);

        _nextWeaponPos = new Vector2(Screen.width - 95, 105);
        _secondFireMultiPos = new Vector2(Screen.width - 60, 440);
        _scopeSwipeRect = ComputeScopeSwipeRect();

        // single finger
        _firePos = new Vector2(Screen.width - 160, Screen.height - 170);
        _secondFirePos = new Vector2(Screen.width - 64, Screen.height - 234);
        _jumpPos = new Vector2(Screen.width - 88, Screen.height - 72);
        _crouchPos = new Vector2(Screen.width - 255, Screen.height - 116);
    }

    public float IdleTimeBeforeHelp = 10;

    private void Update()
    {
        RefreshLayoutIfEnvironmentChanged();

        if (InputManager.Instance.IsDown(GameInputKey.UseQuickItem))
        {
            Debug.Log("Button down: TRUE");
        }
        _stateMachine.Update();

        if (GameState.HasCurrentGame)
        {
            bool showLoadout = ShowLoadoutButton();
            if (Buttons[(int)TouchKeyType.Loadout].Enabled != showLoadout)
            {
                Buttons[(int)TouchKeyType.Loadout].Enabled = showLoadout;
                RefreshShooterIgnores();
            }
        }

        if (!GameState.HasCurrentGame)
        {
            if (_stateMachine.CurrentStateId != (int)TouchState.None)
            {
                _stateMachine.SetState((int)TouchState.None);
                CheckIdleTime = false;
                ShootHelpText.Alpha = 0.0f;
                AimHelpText.Alpha = 0.0f;
            }
            return;
        }

        if (CheckIdleTime && !HasDisplayedFireHelp && LastFireTime + IdleTimeBeforeHelp < Time.time)
        {
            OnIdleTime();
        }

        // update help text
        AimHelpText.Draw();
        ShootHelpText.Draw();


        // check for change in weapons
        WeaponSlot slot = WeaponController.Instance.GetCurrentWeapon();
        if (slot != null && slot.Item.ItemClass != _currWeapon)
        {
            OnWeaponChanged();
            _currWeapon = slot.Item.ItemClass;
        }

        if (UseMultiTouch != ApplicationDataManager.ApplicationOptions.UseMultiTouch)
        {
            UseMultiTouch = ApplicationDataManager.ApplicationOptions.UseMultiTouch;
            UpdateHelpTexts(UseMultiTouch);

            TouchInput.WishDirection = Vector2.zero;
            TouchInput.WishLook = Vector2.zero;

            // Detach tap-anywhere-to-fire defensively; the state re-entry below re-hooks it
            // when the new mode needs it (D-pad mode).
            Shooter.OnFireStart -= OnFireStart;
            Shooter.OnFireEnd -= OnFireEnd;

            // force state update
            int state = _stateMachine.CurrentStateId;
            _stateMachine.SetState(state);
        }
    }

    // Rebuilds the Shooter's ignore zones from every on-screen control that is currently
    // enabled. Triggered on discrete events only — entering a state, layout changes
    // (ApplyLayout), walking/input toggles, weapon changes and the loadout-button flip — so
    // the zones always match the current state, input mode and custom layout without any
    // per-frame cost. Fingers that start on the D-pad, joystick, fire/jump/... buttons,
    // quick items, weapon changer or scope swipe belong to those controls and must never count
    // as the look (first) or shoot (second) finger.
    private void RefreshShooterIgnores()
    {
        if (Shooter == null) return;

        _shooterIgnoreBuffer.Clear();

        if (Buttons != null)
        {
            // Iterate ALL buttons rather than a fixed key list: the pause/menu button, chat,
            // score, fire, jump, crouch, secondary, loadout — every button claims its current
            // (layout-editor-variable) area while enabled, so a finger that starts on any of
            // them never counts as the aim or fire finger.
            foreach (TouchButton b in Buttons.Values)
            {
                if (b != null && b.Enabled)
                    _shooterIgnoreBuffer.Add(b.Boundary);
            }
        }

        if (WeaponChanger != null && WeaponChanger.Enabled)
            _shooterIgnoreBuffer.Add(WeaponChanger.Boundary);
        if (ConsumableChanger != null && ConsumableChanger.Enabled)
            _shooterIgnoreBuffer.Add(ConsumableChanger.Boundary);
        if (Dpad != null && Dpad.Enabled)
        {
            Rect[] dpadRects;
            Vector2[] dpadCircleCenters;
            float[] dpadCircleRadii;
            Vector2 dpadPivot;
            float dpadRotation;
            Dpad.GetIgnoreZones(out dpadRects, out dpadCircleCenters, out dpadCircleRadii,
                out dpadPivot, out dpadRotation);
            Shooter.SetDpadIgnoreZones(dpadRects, dpadCircleCenters, dpadCircleRadii,
                dpadPivot, dpadRotation);
        }
        else
        {
            Shooter.SetDpadIgnoreZones(null, null, null, Vector2.zero, 0f);
        }
        if (Joystick != null && Joystick.Enabled)
            _shooterIgnoreBuffer.Add(Joystick.Boundary);
        if (ScopeSwipe != null && ScopeSwipe.Enabled)
            _shooterIgnoreBuffer.Add(ScopeSwipe.Boundary);

        Shooter.SetIgnoreRects(_shooterIgnoreBuffer);
    }

    private void LateUpdate()
    {
        // Dying, pausing or opening the chat switches the jump button off while it is held, so its finger never
        // lifts there. Left on, the player hopped by itself afterwards and the next jump tap was ignored.
        if (WishJump && !IsJumpHeld) WishJump = false;

        // Like 4.3.11: the crouch button is lit while crouched.
        TouchButton crouch;
        if (Buttons != null && Buttons.TryGetValue((int)TouchKeyType.Crouch, out crouch))
            ((TouchButtonCircle)crouch).ShowHighlight = WishCrouch;
        if (Dpad != null) Dpad.CrouchLit = WishCrouch;

        // Safety net for a lost TouchPhase.Ended or a fire button that got disabled while held:
        // if the fire button no longer owns a live finger, the PrimaryFire input must not stay 1.
        if (!IsFiring) return;

        if (UseMultiTouch)
        {
            // D-pad mode: fire is owned by the Shooter's secondary finger (tap-to-fire), NOT the
            // disabled fire button. Checking the button here released PrimaryFire one frame after
            // every tap -> the weapon never shot.
            if (Shooter == null || !Shooter.IsFireFingerLive)
                ReleasePrimaryFire("shooter fire finger no longer live");
        }
        else
        {
            TouchButton fire;
            if (Buttons == null ||
                !Buttons.TryGetValue((int)TouchKeyType.PrimaryFire, out fire) ||
                fire == null || !fire.Enabled || !fire.IsActive)
            {
                ReleasePrimaryFire("fire button no longer active");
            }
        }
    }

    private bool IsJumpHeld
    {
        get
        {
            TouchButton jump;
            return (Buttons != null && Buttons.TryGetValue((int)TouchKeyType.Jump, out jump) && jump != null && jump.IsActive) ||
                (Dpad != null && Dpad.JumpButton != null && Dpad.JumpButton.IsActive);
        }
    }

    private void ReleasePrimaryFire(string reason)
    {
        if (!IsFiring) return;

        IsFiring = false;
        if (LogFireEvents) Debug.Log("[TouchFireLog] RELEASE PrimaryFire (" + reason + ")");
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrimaryFire, 0));
    }

    #region Event Responses

    void OnModeChangePushed()
    {
        ApplicationDataManager.ApplicationOptions.UseMultiTouch = !ApplicationDataManager.ApplicationOptions.UseMultiTouch;

        if (!ApplicationDataManager.ApplicationOptions.UseMultiTouch)
        {
            ShootHelpText.Alpha = 0;
            AimHelpText.Alpha = 0;
        }

        TouchInput.Instance.CheckIdleTime = !HasDisplayedFireHelp && ApplicationDataManager.ApplicationOptions.UseMultiTouch;
        TouchInput.Instance.LastFireTime = Time.time;
    }

    void OnLoadoutPushed()
    {
        if (!GUITools.SaveClickIn(0.6f)) return;
        GUITools.Clicked();

        if (GamePageManager.IsCurrentPage(PageType.None))
        {
            GamePageManager.Instance.LoadPage(PageType.Shop);
        }
        else
        {
            if (!SceneGuiController.ClosePanel(null))
            {
                GamePageManager.Instance.UnloadCurrentPage();
            }
        }
    }

    void OnScopeDown()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrevWeapon, 1));
    }

    void OnScopeUp()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.NextWeapon, 1));
    }

    void OnFireTouchBegan(Vector2 obj)
    {
        if (LogFireEvents) Debug.Log("[TouchFireLog] FIRE BUTTON pressed at " + obj);
        if (!IsFiring)
        {
            IsFiring = true;
            CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrimaryFire, 1));
        }
    }

    void OnFireTouchEnded(Vector2 obj)
    {
        if (LogFireEvents) Debug.Log("[TouchFireLog] FIRE BUTTON released at " + obj);
        IsFiring = false;
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrimaryFire, 0));
    }

    void OnSecondaryFireTouchBegan(Vector2 obj)
    {
        // Ask the weapon instead of the last tap: dying, pausing or switching weapons closes the scope as well.
        _toggleSecondaryFire = !WeaponController.Instance.IsSecondaryAction;
        if (LogFireEvents) Debug.Log("[TouchFireLog] SECONDARY-FIRE button at " + obj + " toggle=" + _toggleSecondaryFire + " state=" + _stateMachine.CurrentStateId);

        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.SecondaryFire, _toggleSecondaryFire ? 1 : 0));

        WeaponSlot weapon = WeaponController.Instance.GetCurrentWeapon();
        if (weapon == null) return;

        // Not when the weapon ignored the tap (it was just being switched): the scope controls would stay on without a scope.
        if (WeaponController.Instance.IsSecondaryAction && weapon.Item.Configuration.SecondaryAction == WeaponSecondaryAction.Zoom)
            _stateMachine.SetState((int)TouchState.Sniping);
        else
            _stateMachine.SetState((int)TouchState.Playing);
    }

    void OnFireEnd()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrimaryFire, 0));
        IsFiring = false;
    }

    private void UpdateHelpTexts(bool dpadMode)
    {
        if (AimHelpText == null || ShootHelpText == null) return;

        if (dpadMode)
        {
            AimHelpText.Text = "Touch anywhere to aim";
            ShootHelpText.Text = "Tap a second finger to shoot";
        }
        else
        {
            AimHelpText.Text = "Drag finger to aim";
            ShootHelpText.Text = "Tap the fire button to shoot";
        }
    }

    private void UpdateFireMode(bool tapAnywhereFire)
    {
        Shooter.OnFireStart -= OnFireStart;
        Shooter.OnFireEnd -= OnFireEnd;

        if (tapAnywhereFire)
        {
            Shooter.OnFireStart += OnFireStart;
            Shooter.OnFireEnd += OnFireEnd;
        }

        Debug.Log("[ShooterDiag] UpdateFireMode tapAnywhere=" + tapAnywhereFire);
    }

    void OnFireStart()
    {
        Debug.Log("[ShooterDiag] OnFireStart -> PrimaryFire pressed");
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrimaryFire, 1));
        IsFiring = true;
        if (!HasDisplayedFireHelp)
        {
            CheckIdleTime = false;
            HasDisplayedFireHelp = true;
            AimHelpText.FadeAlphaTo(0.0f, 0.3f);
            ShootHelpText.FadeAlphaTo(0.0f, 0.3f);
        }
    }


    void OnJumpTouchEnded(Vector2 obj)
    {
        WishJump = false;
    }

    void OnCrouchPushed(Vector2 obj)
    {
        if ((GameState.LocalCharacter.PlayerState & (PlayerStates.DIVING | PlayerStates.SWIMMING)) == 0)
            WishCrouch = !WishCrouch;
    }

    void OnJump(Vector2 pos)
    {
        if ((GameState.LocalCharacter.PlayerState & (PlayerStates.DIVING | PlayerStates.SWIMMING)) != 0)
        {
            WishJump = true;
            return;
        }

        if (WishCrouch)
            WishCrouch = false;
        else
            WishJump = true;
    }

    void OnMenu()
    {
        if (!GamePageManager.IsCurrentPage(PageType.None))
        {
            if (!SceneGuiController.ClosePanel(() =>
            {
                if (GameState.LocalPlayer.IsGamePaused) GameState.LocalPlayer.UnPausePlayer();
            }))
            {
                GamePageManager.Instance.UnloadCurrentPage();
                GameState.LocalPlayer.UnPausePlayer();
            }
            return;
        }

        if (GameState.HasCurrentGame && GameState.LocalPlayer.IsGamePaused)
        {
            GameState.LocalPlayer.UnPausePlayer();
            return;
        }

        _stateMachine.PushState((int)TouchState.Paused);

        if (GameState.HasCurrentGame && !GameState.LocalPlayer.IsGamePaused) GameState.LocalPlayer.Pause();

        if (GlobalUIRibbon.Exists) GlobalUIRibbon.Instance.Show();

        CmuneEventHandler.Route(new OnMobileBackPressed());
    }

    void OnNextWeapon()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.NextWeapon, 1));
    }

    void OnPrevWeapon()
    {
        CmuneEventHandler.Route(new InputChangeEvent(GameInputKey.PrevWeapon, 1));
    }

    void OnChatBegan()
    {
        if (_stateMachine.CurrentStateId == (int)TouchState.Chatting)
            return;

#if UNITY_WEBGL && !UNITY_EDITOR
        if (UberGetDeviceType() != 0)
        {
            try
            {
                InGameChatHud.Instance.OpenChat(false);
            }
            catch (Exception e)
            {
                Debug.LogWarning("TouchInput: OpenChat threw: " + e);
            }

            // need to force push because it doesn't automatically call OnEnter
            _previousState = _stateMachine.CurrentStateId;
            _webGLKeyboardOpen = true;
            _chatKeyboardOpenedAt = Time.time;
            _stateMachine.SetState((int)TouchState.Chatting);
            UberOpenTextKeyboard(string.Empty, gameObject.name, "OnWebGLChatSend", false, -1);
            return;
        }
#endif

        _keyboard = TouchScreenKeyboard.isSupported
            ? TouchScreenKeyboard.Open("", TouchScreenKeyboardType.Default, false, false, false, false)
            : null;
        InGameChatHud.Instance.OpenChat(_keyboard == null);

        // need to force push because it doesn't automatically call OnEnter
        _previousState = _stateMachine.CurrentStateId;
        _chatKeyboardOpenedAt = Time.time;
        _stateMachine.SetState((int)TouchState.Chatting);
    }

    public void OnWebGLChatSend(string text)
    {
        if (!_webGLKeyboardOpen) return;

        _webGLKeyboardOpen = false;

        try
        {
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0)
                InGameChatHud.Instance.CancelChat();
            else
                InGameChatHud.Instance.PushMessage(text);
        }
        catch (Exception e)
        {
            Debug.LogWarning("TouchInput: WebGL chat send threw: " + e);
        }

        _stateMachine.SetState(_previousState);
    }

    private void CloseWebGLKeyboard()
    {
        _webGLKeyboardOpen = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        UberCloseKeyboard();
#endif
    }

    #endregion

    #region States

    class TouchStateNone : IState
    {
        public void OnEnter()
        {
            TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Chat].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Loadout].Enabled = false;
            TouchInput.Instance.WeaponChanger.Enabled = false;
            TouchInput.Instance.Dpad.Enabled = false;
            TouchInput.Instance.Shooter.Enabled = false;
            TouchInput.Instance.ScopeSwipe.Enabled = false;
            TouchInput.Instance.ConsumableChanger.Enabled = false;
            TouchInput.Instance.AimHelpText.IsEnabled = false;
            TouchInput.Instance.ShootHelpText.IsEnabled = false;

            TouchInput.WishLook = Vector2.zero;
            TouchInput.WishDirection = Vector2.zero;

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnExit()
        {

        }

        public void OnUpdate()
        {

        }

        public void OnGUI()
        {

        }
    }

    class TouchStatePlaying : IState
    {
        public void OnEnter()
        {
            if (UseMultiTouch && !TouchInput.Instance.HasDisplayedFireHelp)
            {
                TouchInput.Instance.CheckIdleTime = true;
                TouchInput.Instance.LastFireTime = Time.time;
            }

            TouchInput.Instance.AimHelpText.IsEnabled = true;
            TouchInput.Instance.ShootHelpText.IsEnabled = true;


            if (GameStateController.Instance.StateMachine.CurrentStateId == (int)GameStateId.TryWeapon)
            {
                TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = true;
                TouchInput.Instance.WeaponChanger.Enabled = true;
                TouchInput.Instance.ConsumableChanger.UpdateConsumablesHeld();
                TouchInput.Instance.ConsumableChanger.Enabled = true;
            }
            else if (GameStateController.Instance.StateMachine.CurrentStateId != (int)GameStateId.Tutorial)
            {
                TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = true;
                TouchInput.Instance.Buttons[(int)TouchKeyType.Chat].Enabled = true;
                TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Enabled = GameStateController.Instance.StateMachine.CurrentStateId != (int)GameStateId.Training;
                TouchInput.Instance.WeaponChanger.Enabled = true;
                TouchInput.Instance.ConsumableChanger.UpdateConsumablesHeld();
                TouchInput.Instance.ConsumableChanger.Enabled = true;
            }
            else
            {
                TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = false;
                TouchInput.Instance.WeaponChanger.Enabled = false;
                TouchInput.Instance.ConsumableChanger.Enabled = false;
            }

            UpdateWalkingEnabled();

            TouchInput.Instance.Buttons[(int)TouchKeyType.Loadout].Enabled = false;

            TouchInput.Instance.ScopeSwipe.Enabled = false;
            TouchInput.Instance.Shooter.Enabled = true;

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnExit()
        {
        }

        private void UpdateWalkingEnabled()
        {
            LocalPlayer player;
            if (!TouchInput.TryGetLocalPlayer(out player))
                return;

            _walkingEnabled = player.IsWalkingEnabled;
            _inputEnabled = InputManager.Instance.IsInputEnabled;
            if (_walkingEnabled && _inputEnabled)
            {
                // Movement scheme is the only mode difference: D-pad cluster (left) in multi-touch,
                // floating joystick otherwise. The D-pad's integrated Jump/Crouch zones are used in
                // D-pad mode and the right-side Jump/Crouch circles only in joystick mode, so they
                // never duplicate. In D-pad mode there is no Fire button (tap anywhere with a second
                // finger to shoot).
                bool dpadMode = UseMultiTouch;
                TouchInput.Instance.Dpad.Enabled = dpadMode;
                TouchInput.Instance.Joystick.Enabled = !dpadMode;
                if (dpadMode)
                {
                    TouchInput.Instance.Dpad.JumpButton.Enabled = true;
                    TouchInput.Instance.Dpad.CrouchButton.Enabled = true;
                }

                TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = !dpadMode;
                TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = !dpadMode;
                TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = !dpadMode;
                TouchInput.Instance.UpdateFireMode(dpadMode);

                WeaponSlot slot = WeaponController.Instance.GetCurrentWeapon();
                if (slot != null)
                {
                    // The scope button is per-mode: single input uses its own, multi input its own.
                    bool hasScope = slot.Item.Configuration.SecondaryAction != WeaponSecondaryAction.None;
                    TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = hasScope && !dpadMode;
                    TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = hasScope && dpadMode;
                }
            }
            else
            {
                TouchInput.Instance.Dpad.Enabled = false;
                TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = false;
                TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = false;
                TouchInput.Instance.Joystick.Enabled = false;
                TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = false;
                TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = false;
                TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = false;
                TouchInput.Instance.UpdateFireMode(false);
            }

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnUpdate()
        {
            LocalPlayer player;
            if (TouchInput.TryGetLocalPlayer(out player) && _walkingEnabled != player.IsWalkingEnabled)
                UpdateWalkingEnabled();
            if (_inputEnabled != InputManager.Instance.IsInputEnabled)
                UpdateWalkingEnabled();

            float sensitivityRatio = 1.0f;
            if (TouchInput.IsFiring) sensitivityRatio = 0.75f;

            if (ApplicationDataManager.ApplicationOptions.UseMultiTouch)
                TouchInput.WishDirection = TouchInput.Instance.Dpad.Direction;

            Vector2 lookDelta = TouchInput.Instance.Shooter.Aim * ApplicationDataManager.ApplicationOptions.TouchLookSensitivity * sensitivityRatio;

            TouchInput.WishLook.x = Mathf.Lerp(WishLook.x, lookDelta.x, Time.deltaTime * TouchInput.Instance.lookInteriaRolloff.x);
            TouchInput.WishLook.y = Mathf.Lerp(WishLook.y, lookDelta.y, Time.deltaTime * TouchInput.Instance.lookInteriaRolloff.y);
        }

        public void OnGUI()
        {

        }

        private bool _walkingEnabled;
        private bool _inputEnabled;
    }

    class TouchStateChatting : IState
    {
        public void OnEnter()
        {
            TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Chat].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Loadout].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = false;
            TouchInput.Instance.AimHelpText.IsEnabled = false;
            TouchInput.Instance.ShootHelpText.IsEnabled = false;

            TouchInput.Instance.WeaponChanger.Enabled = false;
            TouchInput.Instance.Dpad.Enabled = false;
            TouchInput.Instance.Shooter.Enabled = false;
            TouchInput.Instance.Joystick.Enabled = false;
            TouchInput.Instance.ScopeSwipe.Enabled = false;
            TouchInput.Instance.ConsumableChanger.Enabled = false;

            TouchInput.WishLook = Vector2.zero;
            TouchInput.WishDirection = Vector2.zero;

            // Same HUD hiding as the scoreboard: the transparent in-game keyboard
            // must not have the weapon HUD or the movement controls behind it.
            TouchInput.SetWeaponsHudVisible(false);

            if (UseMultiTouch)
            {
                TouchInput.Instance.Dpad.Visible = false;
                if (TouchInput.Instance.Dpad.JumpButton != null) TouchInput.Instance.Dpad.JumpButton.Visible = false;
                if (TouchInput.Instance.Dpad.CrouchButton != null) TouchInput.Instance.Dpad.CrouchButton.Visible = false;
            }
            else
            {
                TouchInput.Instance.Joystick.Visible = false;
            }

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnExit()
        {
            TouchInput.Instance.CloseWebGLKeyboard();

            TouchInput.SetWeaponsHudVisible(true);

            TouchInput.Instance.Dpad.Visible = true;
            if (TouchInput.Instance.Dpad.JumpButton != null) TouchInput.Instance.Dpad.JumpButton.Visible = true;
            if (TouchInput.Instance.Dpad.CrouchButton != null) TouchInput.Instance.Dpad.CrouchButton.Visible = true;
            TouchInput.Instance.Joystick.Visible = true;
        }

        public void OnUpdate()
        {
            TouchInput ti = TouchInput.Instance;
            ti.CheckKeyboardDone();

#if UNITY_WEBGL && !UNITY_EDITOR
            if (ti._webGLKeyboardOpen && ti._chatKeyboardOpenedAt > 0f &&
                Time.time - ti._chatKeyboardOpenedAt > 2.0f && UberIsKeyboardVisible() == 0)
            {
                ti.CancelChatAndRestoreState();
                return;
            }
#endif

            if (ti._keyboard == null && !ti._webGLKeyboardOpen && !InGameChatHud.Instance.CanInput &&
                ti._stateMachine.CurrentStateId == (int)TouchState.Chatting)
            {
                ti._stateMachine.SetState(ti._previousState);
            }
        }

        public void OnGUI()
        {

        }
    }

    class TouchStateSniping : IState
    {
        public void OnEnter()
        {

            TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Chat].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Enabled = false;
            TouchInput.Instance.Shooter.Enabled = true;
            TouchInput.Instance.WeaponChanger.Enabled = false;
            TouchInput.Instance.ConsumableChanger.Enabled = false;
            // Movement scheme is the only mode difference; the shared Secondary button stays visible
            // in both modes. In D-pad mode there is no Fire button (tap anywhere to shoot). Jump/Crouch
            // live on the D-pad in D-pad mode and on the right-side circles in joystick mode.
            bool dpadMode = UseMultiTouch;
            TouchInput.Instance.Dpad.Enabled = dpadMode;
            TouchInput.Instance.Joystick.Enabled = !dpadMode;
            if (dpadMode)
            {
                TouchInput.Instance.Dpad.JumpButton.Enabled = true;
                TouchInput.Instance.Dpad.CrouchButton.Enabled = true;
            }
            TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = !dpadMode;
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = !dpadMode;
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = dpadMode;

            // A sniper still needs to jump and crouch while scoped.
            TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = !dpadMode;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = !dpadMode;
            TouchInput.Instance.UpdateFireMode(dpadMode);
            TouchInput.Instance.Buttons[(int)TouchKeyType.Loadout].Enabled = false;
            TouchInput.Instance.AimHelpText.IsEnabled = false;
            TouchInput.Instance.ShootHelpText.IsEnabled = false;

            WeaponSlot slot = WeaponController.Instance.GetCurrentWeapon();
            ZoomInfo zoomInfo = slot != null && slot.Item != null && slot.Item.Configuration != null
                ? slot.Item.Configuration.ZoomInformation
                : null;
            if (zoomInfo != null && zoomInfo.DefaultMultiplier != 1 && zoomInfo.MaxMultiplier != zoomInfo.MinMultiplier)
                TouchInput.Instance.ScopeSwipe.Enabled = true;
            else
                TouchInput.Instance.ScopeSwipe.Enabled = false;

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnExit()
        {

        }

        public void OnUpdate()
        {
            if (ApplicationDataManager.ApplicationOptions.UseMultiTouch)
                TouchInput.WishDirection = TouchInput.Instance.Dpad.Direction;

            float sensitivityRatio = 0.5f;

            Vector2 lookDelta = TouchInput.Instance.Shooter.Aim * ApplicationDataManager.ApplicationOptions.TouchLookSensitivity * sensitivityRatio;
            TouchInput.WishLook.x = Mathf.Lerp(WishLook.x, lookDelta.x, Time.deltaTime * TouchInput.Instance.lookInteriaRolloff.x);
            TouchInput.WishLook.y = Mathf.Lerp(WishLook.y, lookDelta.y, Time.deltaTime * TouchInput.Instance.lookInteriaRolloff.y);
        }

        public void OnGUI()
        {

        }
    }

    class TouchStatePaused : IState
    {
        public void OnEnter()
        {
            TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = true;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Chat].Enabled = true;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Enabled = GameStateController.Instance.StateMachine.CurrentStateId != (int)GameStateId.Training;
            TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Loadout].Enabled = TouchInput.Instance.ShowLoadoutButton();
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = false;
            TouchInput.Instance.WeaponChanger.Enabled = false;
            TouchInput.Instance.ConsumableChanger.Enabled = false;
            TouchInput.Instance.Dpad.Enabled = false;
            TouchInput.Instance.Shooter.Enabled = false;
            TouchInput.Instance.Joystick.Enabled = false;
            TouchInput.Instance.ScopeSwipe.Enabled = false;
            TouchInput.Instance.AimHelpText.IsEnabled = false;
            TouchInput.Instance.ShootHelpText.IsEnabled = false;

            TouchInput.WishDirection = Vector2.zero;
            TouchInput.WishLook = Vector2.zero;

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnExit()
        {
        }

        public void OnUpdate()
        {
        }

        public void OnGUI()
        {

        }
    }

    class TouchStateDead : IState
    {
        public void OnEnter()
        {
            TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = !GlobalUIRibbon.Instance.enabled;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Chat].Enabled = true;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Enabled = GameStateController.Instance.StateMachine.CurrentStateId != (int)GameStateId.Training;
            TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Loadout].Enabled = true;
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = false;
            TouchInput.Instance.WeaponChanger.Enabled = false;
            TouchInput.Instance.ConsumableChanger.Enabled = false;
            TouchInput.Instance.Dpad.Enabled = false;
            TouchInput.Instance.Shooter.Enabled = false;
            TouchInput.Instance.Joystick.Enabled = false;
            TouchInput.Instance.ScopeSwipe.Enabled = false;
            TouchInput.Instance.AimHelpText.IsEnabled = false;
            TouchInput.Instance.ShootHelpText.IsEnabled = false;

            TouchInput.WishDirection = Vector2.zero;
            TouchInput.WishLook = Vector2.zero;

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnExit()
        {
        }

        public void OnUpdate()
        {
        }

        public void OnGUI()
        {

        }
    }

    class TouchStateScoreboard : IState
    {
        public void OnEnter()
        {
            TouchInput.Instance.Buttons[(int)TouchKeyType.Menu].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Chat].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Enabled = true;
            // Hidden while held: the finger covers it, and the scoreboard never has to make room for it wherever
            // it was placed. A hidden button still takes touches, so lifting the finger closes the scoreboard.
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Visible = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.PrimaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.SecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Loadout].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Jump].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.MultiSecondaryFire].Enabled = false;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Crouch].Enabled = false;
            TouchInput.Instance.WeaponChanger.Enabled = false;
            TouchInput.Instance.ConsumableChanger.Enabled = false;
            TouchInput.Instance.Shooter.Enabled = false;
            TouchInput.Instance.ScopeSwipe.Enabled = false;
            TouchInput.Instance.AimHelpText.IsEnabled = false;
            TouchInput.Instance.ShootHelpText.IsEnabled = false;

            // Hide the weapons HUD while the scoreboard is held, and remember the flags left behind so OnExit
            // only undoes this change. Kept set if already set: a second enter must not forget the first.
            HudDrawFlags baseFlag = HudDrawFlagGroup.Instance.BaseDrawFlag;
            if ((baseFlag & HudDrawFlags.Weapons) != 0)
            {
                _hidWeapons = true;
                HudDrawFlagGroup.Instance.BaseDrawFlag = baseFlag & ~HudDrawFlags.Weapons;
            }
            _baseWhileHeld = HudDrawFlagGroup.Instance.BaseDrawFlag;

            LocalPlayer player;
            bool playerBlocked = !TouchInput.TryGetLocalPlayer(out player) || player.IsDead || player.IsGamePaused;

            if (UseMultiTouch)
            {
                TouchInput.Instance.Dpad.Enabled = !playerBlocked;
                TouchInput.Instance.Dpad.Visible = false;
                if (TouchInput.Instance.Dpad.JumpButton != null) TouchInput.Instance.Dpad.JumpButton.Visible = false;
                if (TouchInput.Instance.Dpad.CrouchButton != null) TouchInput.Instance.Dpad.CrouchButton.Visible = false;

                TouchInput.Instance.Joystick.Enabled = false;
            }
            else
            {
                TouchInput.Instance.Joystick.Enabled = !playerBlocked;
                TouchInput.Instance.Joystick.Visible = false;

                TouchInput.Instance.Dpad.Enabled = false;
            }

            TouchInput.Instance.RefreshShooterIgnores();
        }

        public void OnExit()
        {
            // Bring the weapons back only if this state hid them and nothing set new HUD flags meanwhile. The
            // end-of-match screen sets its own (chat and XP only), and so does spectating; the weapons must
            // not come back over them.
            if (_hidWeapons && HudDrawFlagGroup.Instance.BaseDrawFlag == _baseWhileHeld)
                HudDrawFlagGroup.Instance.BaseDrawFlag = HudDrawFlagGroup.Instance.BaseDrawFlag | HudDrawFlags.Weapons;
            _hidWeapons = false;

            TouchInput.Instance.Dpad.Visible = true;
            if (TouchInput.Instance.Dpad.JumpButton != null) TouchInput.Instance.Dpad.JumpButton.Visible = true;
            if (TouchInput.Instance.Dpad.CrouchButton != null) TouchInput.Instance.Dpad.CrouchButton.Visible = true;
            TouchInput.Instance.Joystick.Visible = true;
            TouchInput.Instance.Buttons[(int)TouchKeyType.Score].Visible = true;
        }

        public void OnUpdate()
        {
            if (ApplicationDataManager.ApplicationOptions.UseMultiTouch)
                TouchInput.WishDirection = TouchInput.Instance.Dpad.Direction;
        }

        public void OnGUI()
        {

        }

        private bool _hidWeapons;           // OnEnter took the weapons flag away
        private HudDrawFlags _baseWhileHeld; // the base flags OnEnter left behind
    }

    #endregion

    #region Life Cycle
    private void OnApplicationFocus(bool isFocused)
    {
        if (!isFocused)
        {
            ReleasePrimaryFire("application lost focus");
#if !UNITY_EDITOR
            // Only ever pause a running match. This used to call OnMenu(), the menu button's toggle: on Recents it
            // closed the pregame, Loadout/Chat or end-of-match panel, or unpaused a paused player.
            // Try Weapon quits to the shop on pause, so it keeps running.
            if (_keyboard == null && !_webGLKeyboardOpen && GameState.HasCurrentGame && GamePageManager.IsCurrentPage(PageType.None) &&
                !GameState.LocalPlayer.IsGamePaused &&
                GameStateController.Instance.StateMachine.CurrentStateId != (int)GameStateId.TryWeapon)
            {
                GameState.LocalPlayer.Pause();
                if (GlobalUIRibbon.Exists) GlobalUIRibbon.Instance.Show();
            }
#endif
        }
    }

#if !UNITY_EDITOR
    private Coroutine _pauseRoutine;

    private IEnumerator BeginPause()
    {
        // Grace period before a backgrounded app abandons the match. This was 5s, which — together with the
        // broken cancel below — kicked players back to the lobby whenever iOS briefly backgrounded the app
        // (Control Center / screen-recording swipe / a notification). Long enough now that a quick
        // interruption never drops the match, while a genuinely abandoned app still returns to the menu.
        yield return new WaitForSeconds(60.0f);

        _pauseRoutine = null;
        if (GameState.HasCurrentGame)
            GameStateController.Instance.UnloadGameMode();
        if (!MenuPageManager.IsCurrentPage(PageType.Login))
            MenuPageManager.Instance.LoadPage(PageType.Home);
    }
#endif

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused) ReleasePrimaryFire("application paused");
#if !UNITY_EDITOR
        if (isPaused)
        {
            // Only arm while actually in a match, and keep the handle so we can truly cancel it on resume.
            if (_pauseRoutine == null && GameState.HasCurrentGame)
                _pauseRoutine = StartCoroutine(BeginPause());
        }
        else
        {
            // BUG FIX: the old code called StopCoroutine("BeginPause") (by string) on a coroutine started by
            // reference — that does NOT stop it, so resuming never cancelled the pending kick. Stop by the
            // stored handle so returning from a brief background reliably keeps you in the match.
            if (_pauseRoutine != null)
            {
                StopCoroutine(_pauseRoutine);
                _pauseRoutine = null;
            }
        }
#endif
    }
    #endregion

    #region Events

    private void OnEnable()
    {
        CmuneEventHandler.AddListener<OnPlayerDeadEvent>(OnPlayerDead);
        CmuneEventHandler.AddListener<OnPlayerRespawnEvent>(OnPlayerRespawned);
        CmuneEventHandler.AddListener<OnPlayerPauseEvent>(OnPlayerPaused);
        CmuneEventHandler.AddListener<OnPlayerUnpauseEvent>(OnPlayerUnpaused);
        CmuneEventHandler.AddListener<OnModeInitializedEvent>(OnModeInitialized);
        CmuneEventHandler.AddListener<OnMatchEndEvent>(OnMatchEndEvent);
    }

    private void OnDisable()
    {
        ReleasePrimaryFire("TouchInput disabled");
        CmuneEventHandler.RemoveListener<OnPlayerDeadEvent>(OnPlayerDead);
        CmuneEventHandler.RemoveListener<OnPlayerRespawnEvent>(OnPlayerRespawned);
        CmuneEventHandler.RemoveListener<OnPlayerPauseEvent>(OnPlayerPaused);
        CmuneEventHandler.RemoveListener<OnPlayerUnpauseEvent>(OnPlayerUnpaused);
        CmuneEventHandler.RemoveListener<OnModeInitializedEvent>(OnModeInitialized);
        CmuneEventHandler.RemoveListener<OnMatchEndEvent>(OnMatchEndEvent);
    }

    private void OnMatchEndEvent(OnMatchEndEvent ev)
    {
#if UNITY_IPHONE
        EtceteraBinding.askForReview(2, 24, "Review!", "Enjoying UberStrike? Please give us a good review!", "https://userpub.itunes.apple.com/WebObjects/MZUserPublishing.woa/wa/addUserReview?id=541843276&type=Purple+Software");
#endif

        // Show pause menu
        if (GameState.HasCurrentGame && !GameState.LocalPlayer.IsGamePaused) GameState.LocalPlayer.Pause();

        if (GlobalUIRibbon.Exists) GlobalUIRibbon.Instance.Show();

    }

    private void OnPlayerDead(OnPlayerDeadEvent ev)
    {
        _stateMachine.SetState((int)TouchState.Death);
    }

    private void OnPlayerRespawned(OnPlayerRespawnEvent ev)
    {
        // Crouch is a toggle on touch, so it has to end with the life it was used in.
        WishCrouch = false;
        _stateMachine.SetState((int)TouchState.Playing);
    }

    private void OnPlayerPaused(OnPlayerPauseEvent ev)
    {
        _stateMachine.SetState((int)TouchState.Paused);
    }

    private void OnPlayerUnpaused(OnPlayerUnpauseEvent ev)
    {
        bool stillDead = GameState.LocalCharacter != null && !GameState.LocalCharacter.IsAlive;
        _stateMachine.SetState(stillDead ? (int)TouchState.Death : (int)TouchState.Playing);
    }

    private void OnModeInitialized(OnModeInitializedEvent ev)
    {
        HasDisplayedFireHelp = false;
    }

    #endregion

    #region Fields

    // screen segments
    private Rect _screenLeftRect;

    // Last layout environment, used to re-apply the safe-area-relative control layout after a
    // resolution, orientation or safe-area change (a landscape flip can keep the same screen size).
    private Rect _lastLayoutSafeArea;
    private float _lastLayoutInsetLeft;
    private float _lastLayoutInsetRight;
    private bool _layoutEnvironmentInitialized;

    // single touch only
    private Vector2 _firePos;
    private Vector2 _secondFirePos;
    private Vector2 _jumpPos;
    private Vector2 _crouchPos;
    private Rect _joystickRect;

    // both
    private Vector2 _nextWeaponPos;
    private Rect _scopeSwipeRect;
    private Vector2 _secondFireMultiPos;
    private Vector2 _scoreButtonPos;
    private Vector2 _backButtonPos;
    private Vector2 _chatPos;

    private bool _toggleSecondaryFire = false;
    private bool _playerMoving = false;

    public float LastFireTime = 0;
    public bool HasDisplayedFireHelp = false;
    public bool CheckIdleTime = false;

    private UberstrikeItemClass _currWeapon;

    private TouchScreenKeyboard _keyboard;
    private bool _webGLKeyboardOpen;
    private float _chatKeyboardOpenedAt = -1f;

    private float _loadoutDebugTimer;

    private StateMachine _stateMachine;

    private int _previousState;

    // Reused buffer for RefreshShooterIgnores() to avoid re-allocating on every refresh.
    private readonly List<Rect> _shooterIgnoreBuffer = new List<Rect>();

    #endregion
}

