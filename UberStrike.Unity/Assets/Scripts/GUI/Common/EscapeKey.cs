using UnityEngine;

// Esc works like the Back / Cancel button of whatever is in front (desktop only: on Android, Esc is the system
// Back button and keeps its own handling). One step per press, top first:
// 1. a popup with a Cancel button (Leaving Game, Quit, ...): Cancel
// 2. an open panel (Options, Create Game, Help, Buy, ...): closed; Options like its OK button (settings saved).
//    Login, sign-up and name change panels stay.
// 3. in a match: Esc while playing pauses with the top bar (LocalPlayer); Esc again asks "Leaving Game?" (Leave / Cancel,
//    Cancel or Esc goes straight back into the game); paused with a side panel (chat, Loadout): Continue at once
// 4. menus: Play goes from the game list back to the region list, every other page back to Home.
// A key being bound in Options, an open Options drop-down or a focused text field takes the Esc itself.
public class EscapeKey : MonoBehaviour
{
    private static EscapeKey _instance;
    private static int _lastFrame = -1;
    private static float _ribbonHideAt = -1f;
    private const float RibbonKeepSeconds = 0.6f;

    // Boots itself (like FpsOverlayHud): one DontDestroyOnLoad host for the session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("EscapeKey");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<EscapeKey>();
    }

    // Esc keys: menus (no match) only. In a match LocalPlayer calls Back() itself, so the Esc that pauses the game is not
    // also the Esc that continues it.
    private void Update()
    {
        HideRibbonWhenDue();
        if (GameState.HasCurrentGame || !Input.GetKeyDown(KeyCode.Escape)) return;
        Back();
    }

    // A focused text field (the chat in the side panel, an Options field) eats the key, so Input never sees that Esc.
    // Here it comes as a GUI event instead: in a paused match it does the same as the key (close the chat, continue).
    // An Esc the key already handled this frame is skipped by Back's frame check.
    private void OnGUI()
    {
        GUI.depth = -1000;   // before the panels, so no one uses the event first
        HandleEscapeEvent(Event.current);
    }

    public static bool HandleEscapeEvent(Event e)
    {
        if (e == null || e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return false;
        if (!GameState.HasCurrentGame || GameState.LocalPlayer == null || !GameState.LocalPlayer.IsGamePaused) return false;
        if (_lastFrame == Time.frameCount) return false;

        Back();
        e.Use();
        return true;
    }

    public static void Back()
    {
        if (ApplicationDataManager.IsMobile || _lastFrame == Time.frameCount) return;
        _lastFrame = Time.frameCount;

        if (InputManager.Instance.IsSettingKeymap || OptionsTheme.IsDropDownOpen) return;

        if (PopupSystem.IsAnyPopupOpen)
        {
            BasePopupDialog popup = PopupSystem.CurrentPopup as BasePopupDialog;
            if (popup != null) popup.CancelByEscape();
            return;
        }

        if (PanelManager.IsAnyPanelOpen)
        {
            ClosePanel();
            return;
        }

        if (GameState.HasCurrentGame)
        {
            // end of match screen: the top bar and "Leaving Game?" (the round is over, nothing is lost);
            // Cancel or Esc again stays on the end screen
            if (GamePageManager.IsCurrentPage(PageType.EndOfMatch))
            {
                if (GlobalUIRibbon.Exists) GlobalUIRibbon.Instance.Show();
                PopupSystem.ShowMessage(LocalizedStrings.LeavingGame, LocalizedStrings.AreYouSureYouWantToLeaveTheGame + "?",
                    PopupSystem.AlertType.OKCancel, () => GameStateController.Instance.UnloadLevelAndLoadPage(PageType.Home),
                    LocalizedStrings.LeaveCaps, null, LocalizedStrings.CancelCaps, PopupSystem.ActionType.Negative);
                return;
            }

            // paused by Esc (no side panel, alive): the second Esc asks "Leaving Game?"
            if (GameState.LocalPlayer != null && GameState.LocalPlayer.IsGamePaused && GameState.HasCurrentPlayer &&
                GameState.LocalCharacter.IsAlive && GamePageManager.IsCurrentPage(PageType.None))
            {
                AskLeaveGame();
                return;
            }

            PlayerStateMsgHud hud = PlayerStateMsgHud.Instance;
            if (GameState.LocalPlayer != null && GameState.LocalPlayer.IsGamePaused && hud.ButtonEnabled &&
                hud.ButtonCaption == LocalizedStrings.Continue)
            {
                ContinueNow();
            }
            return;
        }

        // a focused text field (chat, search): the first Esc only leaves the field
        if (GUIUtility.keyboardControl != 0)
        {
            GUIUtility.keyboardControl = 0;
            return;
        }

        switch (MenuPageManager.GetCurrentPage())
        {
            case PageType.Play:
                PlayPageGUI.Instance.BackByEscape();
                break;
            case PageType.Stats:
            case PageType.Shop:
            case PageType.Inbox:
            case PageType.Clans:
            case PageType.Training:
            case PageType.Chat:
                MenuPageManager.Instance.LoadPage(PageType.Home);
                break;
        }
    }

    // This frame's Esc has been handled (by the key in LocalPlayer); its GUI event does nothing more.
    public static void MarkUsed()
    {
        _lastFrame = Time.frameCount;
    }

    // Esc while playing: the "Leaving Game" question (desktop). Leave goes to Home; Cancel, or Esc again, continues at once.
    public static void AskLeaveGame()
    {
        if (ApplicationDataManager.IsMobile) return;
        _lastFrame = Time.frameCount;   // this Esc is used up
        PopupSystem.ShowMessage(LocalizedStrings.LeavingGame, LocalizedStrings.LeaveGameWarningMsg, PopupSystem.AlertType.OKCancel,
            () => GameStateController.Instance.UnloadLevelAndLoadPage(PageType.Home), LocalizedStrings.LeaveCaps,
            ContinueNow, LocalizedStrings.CancelCaps, PopupSystem.ActionType.Negative);
    }

    // Back in the game by Esc (this frame): the top bar stays down a moment instead of going away at once. Mashing Esc
    // (Leaving Game, back, Leaving Game, ...) then finds it still there, so it slides in only on the first press.
    public static bool KeepRibbonForEsc()
    {
        if (_lastFrame != Time.frameCount || !GlobalUIRibbon.Exists || !GlobalUIRibbon.Instance.enabled) return false;
        _ribbonHideAt = Time.realtimeSinceStartup + RibbonKeepSeconds;
        return true;
    }

    private static void HideRibbonWhenDue()
    {
        if (_ribbonHideAt < 0f || Time.realtimeSinceStartup < _ribbonHideAt) return;
        _ribbonHideAt = -1f;
        // still playing (not paused again by the next Esc, not left)
        if (GameState.HasCurrentGame && GameState.LocalPlayer != null && !GameState.LocalPlayer.IsGamePaused && GlobalUIRibbon.Exists)
            GlobalUIRibbon.Instance.Hide();
    }

    // Continue at once: the player can move and aim in the same frame (mouse locked, input on) while the side panel
    // slides out. The on-screen Continue button waits for the slide (0.3 s), so its own click cannot fire a shot.
    private static void ContinueNow()
    {
        GUIUtility.keyboardControl = 0;   // the chat field lets go of the keyboard
        if (!SceneGuiController.ClosePanel(null))
            GamePageManager.Instance.UnloadCurrentPage();
        GameState.LocalPlayer.UnPausePlayer();
    }

    private static void ClosePanel()
    {
        PanelManager panels = PanelManager.Instance;
        if (panels.IsPanelOpen(PanelType.Options))
        {
            OptionsPanelGUI options = FindObjectOfType<OptionsPanelGUI>();
            if (options != null) options.CloseByEscape();
            return;
        }

        PanelType[] closable =
        {
            PanelType.CreateGame, PanelType.Help, PanelType.ReportPlayer, PanelType.Moderation, PanelType.BuyItem,
            PanelType.ClanRequest, PanelType.FriendRequest, PanelType.SendMessage
        };
        foreach (PanelType panel in closable)
        {
            if (panels.IsPanelOpen(panel))
                panels.ClosePanel(panel);
        }
    }
}
