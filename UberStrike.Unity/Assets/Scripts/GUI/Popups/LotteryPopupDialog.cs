using System;
using UberStrike.Core.Models.Views;
using UnityEngine;

public abstract class LotteryPopupDialog : IPopupDialog
{
    protected enum State
    {
        Normal,
        Rolled,
    }

    private const float BerpSpeed = 2.5f;

    protected int Width = 650;
    protected int Height = 330;
    protected bool ClickAnywhereToExit = true;

    protected State _state = State.Normal;
    protected Action _onLotteryRolled;
    protected Action _onLotteryReturned;
    protected bool _showExitButton = true;
    private readonly PopupEscapeKey _escapeKey = new PopupEscapeKey();

    public string Text { get; set; }

    public string Title { get; set; }

    public bool IsLotteryReturned { get; protected set; }

    /// <summary>
    /// The roll did not give a prize (server error). Cleared when the player tries again.
    /// </summary>
    public bool IsLotteryFailed { get; private set; }

    public bool IsClosed { get; private set; }

    public bool IsVisible { get; set; }

    public bool IsUIDisabled { get; set; }

    public bool IsWaiting { get; set; }

    public GuiDepth Depth
    {
        get { return GuiDepth.Event; }
    }

    public void OnGUI()
    {
        // Like a click next to the window
        if (_escapeKey.IsPressed() && ClickAnywhereToExit && !IsUIDisabled)
        {
            ClosePopup();
            return;
        }

        // Both-sides safe area, so the popup is centred on the screen.
        Matrix4x4 scaleMatrix = MobileMenuScale.BeginBothSides();

        Rect rect = GetPosition();

        GUI.Box(rect, GUIContent.none, BlueStonez.window);

        GUITools.PushGUIState();
        GUI.enabled = !IsUIDisabled;

        GUI.BeginGroup(rect);
        {
#if UNITY_ANDROID || UNITY_IPHONE
            const bool mobileExitButton = true;
#elif UNITY_WEBGL
            bool mobileExitButton = ApplicationDataManager.IsMobile;
#else
            const bool mobileExitButton = false;
#endif
            float exitButtonSize = mobileExitButton ? 45 : 20;
            if (_showExitButton && GUI.Button(new Rect(rect.width - exitButtonSize, 0, exitButtonSize, exitButtonSize), "X", BlueStonez.friends_hidden_button))
            {
                ClosePopup();
            }

            DrawPlayGUI(rect);
        }
        GUI.EndGroup();
        GUITools.PopGUIState();

        if (IsWaiting)
        {
            WaitingTexture.Draw(rect.center);
        }

        //if clicked anything that is not a button, we exit
        if (ClickAnywhereToExit && !IsUIDisabled && Event.current.type == EventType.MouseDown && !IsInside(rect, Event.current.mousePosition))//GUI.Button(new Rect(0, 0, Screen.width, Screen.height), GUIContent.none, GUIStyle.none))
        {
            ClosePopup();
            Event.current.Use();
        }

        OnAfterGUI();

        MobileMenuScale.EndBothSides(scaleMatrix);
    }

    public virtual void OnAfterGUI()
    { }

    public virtual void OnHide()
    {
        IsClosed = true;
    }

    public void SetRollCallback(Action onLotteryRolled)
    {
        _onLotteryRolled = onLotteryRolled;
    }

    public void SetLotteryReturnedCallback(Action onLotteryReturned)
    {
        _onLotteryReturned = onLotteryReturned;
    }

    public abstract LotteryWinningPopup ShowReward();

    protected abstract void DrawPlayGUI(Rect rect);

    protected void StartRoll()
    {
        IsLotteryFailed = false;

        if (_onLotteryRolled != null)
        {
            _onLotteryRolled();
        }
    }

    protected void FailRoll(string reason)
    {
        Debug.LogError("[Lottery] Roll failed: " + reason);
        IsLotteryFailed = true;
    }

    protected static bool DrawPlayButton(Rect rect, ItemPrice price, string freeText = "FREE SPIN")
    {
        Rect buttonRect = new Rect(rect.width * 0.5f - 70, rect.height - 47, 140, 30);

        return price.Price > 0 ?
            GUITools.PriceButton(buttonRect, price.PriceTag(), BlueStonez.buttongold_large_price) :
            GUI.Button(buttonRect, freeText, BlueStonez.buttongold_large);
    }

    protected void DrawNaviArrows(Rect rect, LotteryShopItem item)
    {
        if (GUI.Button(new Rect(rect.width * 0.5f - 95, rect.height - 42, 20, 20), GUIContent.none, BlueStonez.button_left))
        {
            PopupSystem.HideMessage(this);
            LotteryManager.Instance.ShowPreviousItem(item);
            SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
        }
        if (GUI.Button(new Rect(rect.width * 0.5f + 75, rect.height - 42, 20, 20), GUIContent.none, BlueStonez.button_right))
        {
            PopupSystem.HideMessage(this);
            LotteryManager.Instance.ShowNextItem(item);
            SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
        }
    }

    protected void ClosePopup()
    {
        PopupSystem.HideMessage(this);
        LotteryAudioPlayer.Instance.Stop();
        BackgroundMusicPlayer.Instance.Play();
    }

    /// <summary>
    /// A click outside closes the window
    /// </summary>
    protected virtual bool IsInside(Rect window, Vector2 position)
    {
        return window.Contains(position);
    }

    protected virtual Rect GetPosition()
    {
        //center against the virtual (scaled) screen
        float offsetX = (MobileMenuScale.VirtualWidth - Width) * 0.5f;
        float offsetY = GlobalUIRibbon.HEIGHT + (MobileMenuScale.VirtualHeight - GlobalUIRibbon.HEIGHT - Height) * 0.5f;

        return new Rect(offsetX, offsetY, Width, Height);
    }
}