using System.Collections;
using Cmune.Util;
using UnityEngine;

class SceneGuiController : MonoBehaviour
{
    private void Awake()
    {
        // chat tab on every in-game panel (pregame, death/esc, end of match)
        _includeInGameChat = GetComponent<ShopPageGUI>();
        _hideTitleWhenAlive = GetComponent<ShopPageScene>();
        if (_hideTitleWhenAlive)
        {
            _deathShop = this;
            // esc/death panel like steam: Loadout & Shop | Chat
            var keep = new System.Collections.Generic.List<PageGUI>();
            foreach (PageGUI p in _guiPages)
            {
                if (p is PregameLoadoutPageGUI) p.enabled = false;
                else keep.Add(p);
            }
            _guiPages = keep.ToArray();
        }
        else
        {
            // Join screen on mobile: only the join page (+ chat); no Loadout & Shop tab.
            // On desktop the tab stays, so the loadout can be changed before joining a team.
            bool isJoinScreen = false;
            for (int i = 0; i < _guiPages.Length; i++)
            {
                if (_guiPages[i] is PregameLoadoutPageGUI)
                {
                    isJoinScreen = true;
                    break;
                }
            }
            if (isJoinScreen && ApplicationDataManager.IsMobile)
            {
                var keep = new System.Collections.Generic.List<PageGUI>();
                foreach (PageGUI p in _guiPages)
                {
                    if (p is ShopPageGUI) p.enabled = false;
                    else keep.Add(p);
                }
                _guiPages = keep.ToArray();
            }
        }
        if (_includeInGameChat)
        {
            GameObject chatObject = new GameObject("InGameChat");
            chatObject.SetActive(false);
            chatObject.transform.parent = transform;
            InGameChatPageGUI chat = chatObject.AddComponent<InGameChatPageGUI>();
            chat.enabled = false;
            chatObject.SetActive(true);
            PageGUI[] pages = new PageGUI[_guiPages.Length + 1];
            _guiPages.CopyTo(pages, 0);
            pages[_guiPages.Length] = chat;
            _guiPages = pages;
        }
        _guiPageAnim = new FloatAnim((float oldValue, float newValue) =>
        {
            _offset = newValue;
            CameraRectController.Instance.Width = GetCameraWidth();
        });

        for (int i = 0; i < _guiPages.Length; i++)
        {
            _guiPages[i].IsOnGUIEnabled = false;
        }

        _guiPageTabs = new GUIContent[_guiPages.Length];
        for (int i = 0; i < _guiPages.Length; i++)
        {
            _guiPageTabs[i] = new GUIContent(_guiPages[i].Title);
        }

        // Instakill end of match: the classic tabs without Loadout & Shop (Game Lobby with the lance picker,
        // Personal Stats, Chat)
        var endPages = new System.Collections.Generic.List<int>();
        for (int i = 0; i < _guiPages.Length; i++)
        {
            if (_guiPages[i] is EndOfRoundPageGUI) _isEndOfMatchPanel = true;
            if (!(_guiPages[i] is ShopPageGUI)) endPages.Add(i);
        }
        _instakillEndPages = endPages.ToArray();
        _instakillEndTabs = new GUIContent[_instakillEndPages.Length];
        for (int i = 0; i < _instakillEndPages.Length; i++)
        {
            _instakillEndTabs[i] = _guiPageTabs[_instakillEndPages[i]];
        }
    }

    private void OnEnable()
    {
        if (_guiPages.Length > 0)
        {
            SetCurrentPage(0);
            _closing = false;
            _returnIndex = 0;
            if (_includeInGameChat) _open = this;
            _guiPageAnim.Value = _rect.width;
            _guiPageAnim.AnimTo(0.0f, 0.5f, EaseType.In);
        }
        GameState.IsReadyForNextGame = false;
        CmuneEventHandler.AddListener<ScreenResolutionEvent>(OnScreenResolutionChange);
    }

    private void OnDisable()
    {
        if (_currentGuiPageIndex >= 0 && _currentGuiPageIndex < _guiPages.Length && _guiPages[_currentGuiPageIndex] != null)
        {
            _guiPages[_currentGuiPageIndex].enabled = false;
        }
        MonoRoutine.Start(resetGuiPage());
        _currentGuiPageIndex = -1;
        if (_open == this) _open = null;
        CmuneEventHandler.RemoveListener<ScreenResolutionEvent>(OnScreenResolutionChange);
    }

    private IEnumerator resetGuiPage()
    {
        // there is a bug with Unity's Screen.width, when called in OnDisable, it's not correct.
        yield return new WaitForEndOfFrame();
        _guiPageAnim.Value = _rect.width;
    }

    // Instakill: the "Choose one sniper" box replaces the in-game panels (join screen, Esc/death panel) with their
    // title, tabs and background, so the lance can be picked again there; only the chat stays. The end of match
    // panel stays, with the scoreboard and the picker under it (EndOfRoundPageGUI).
    private bool IsInstakillPicker
    {
        get
        {
            return Instakill.IsActive && _currentGuiPageIndex >= 0 && _currentGuiPageIndex < _guiPages.Length &&
                !(_guiPages[_currentGuiPageIndex] is InGameChatPageGUI) && !_isEndOfMatchPanel;
        }
    }

    private bool IsInstakillEndPanel
    {
        get { return Instakill.IsActive && _isEndOfMatchPanel; }
    }

    // Instakill end of match: no Loadout & Shop tab (if it was showing, the first tab is shown instead).
    private void DrawInstakillEndTabs()
    {
        int selected = System.Array.IndexOf(_instakillEndPages, _currentGuiPageIndex);
        if (selected < 0)
        {
            SetCurrentPage(_instakillEndPages[0]);
            selected = 0;
        }

        GUI.changed = false;
        selected = GUI.SelectionGrid(new Rect(0, 34, 140 * _instakillEndTabs.Length, 22), selected,
            _instakillEndTabs, _instakillEndTabs.Length, BlueStonez.tab_medium);
        if (GUI.changed)
        {
            SetCurrentPage(_instakillEndPages[selected]);
        }
    }

    private bool _isEndOfMatchPanel;
    private int[] _instakillEndPages;
    private GUIContent[] _instakillEndTabs;

    /// <summary>An in-game side panel (join screen, Esc/death panel, end of match) is open.</summary>
    public static bool IsPanelOpen
    {
        get { return _open != null; }
    }

    public void Update()
    {
        if (IsInstakillPicker || IsInstakillEndPanel)
            InstakillWeaponRenders.EnsureRendered();

        if (_guiPageAnim.IsAnimating)
        {
            _guiPageAnim.Update();
        }
        else if (_closing)
        {
            _closing = false;
            GamePageManager.Instance.UnloadCurrentPage();

            if (GameState.HasCurrentGame &&
                GameStateController.Instance.StateMachine.CurrentStateId == (int)GameStateId.PregameLoadout)
            {
                GamePageManager.Instance.LoadPage(PageType.PreGame);
            }

            System.Action onClosed = _onClosed;
            _onClosed = null;
            if (onClosed != null)
            {
                onClosed();
            }
        }
    }

    private void OnGUI()
    {
        Matrix4x4 scaleMatrix = MobileMenuScale.Begin();

        GUI.depth = (int)GuiDepth.Page;

        _rect.y = GlobalUIRibbon.Instance.GetHeight();
        //anchor against the virtual (scaled) screen
        _rect.height = MobileMenuScale.VirtualHeight - _rect.y;
        _rect.x = PanelX;

        GUI.skin = BlueStonez.Skin;

        for (int i = 0; i < _guiPages.Length; i++)
        {
            _guiPages[i].IsOnGUIEnabled = false;
        }

        if (IsInstakillPicker)
        {
            // floats over the game view (the camera covers the whole screen, see GetCameraWidth)
            // in screen space, scaled to the screen height (same look at every resolution)
            MobileMenuScale.End(scaleMatrix);
            if (_instakillPicker == null) _instakillPicker = new InstakillPickerGUI();
            _instakillPicker.Draw();
            GuiManager.DrawTooltip();
            return;
        }

        // The background (and the title strip drawn below) run on to the real right screen edge, so no
        // strip of the game shows beside the panel. Content stays inside the safe menu area.
        MobileMenuScale.DrawBackground(_rect, BlueStonez.window_standard_grey38);
        MobileMenuScale.DrawBleed(new Rect(_rect.x, _rect.y, _rect.width, 56), BlueStonez.tab_strip);
        GUI.BeginGroup(_rect);
        {
            string title = _hideTitleWhenAlive && GameState.HasCurrentPlayer && GameState.LocalCharacter.IsAlive ? string.Empty : _title;
            GUI.Label(new Rect(0, 0, _rect.width, 56), title, BlueStonez.tab_strip);

            if (IsInstakillEndPanel)
            {
                DrawInstakillEndTabs();
            }
            else if (Instakill.IsActive)
            {
                // Instakill in a match: no Loadout & Shop tab (the lance picker replaces the loadout), only Chat.
                int chat = _guiPages.Length - 1;
                GUI.SelectionGrid(new Rect(0, 34, 140, 22), 0, new GUIContent[] { _guiPageTabs[chat] }, 1, BlueStonez.tab_medium);
            }
            else
            {
                GUI.changed = false;
                int selected = GUI.SelectionGrid(new Rect(0, 34, 140 * _guiPageTabs.Length, 22), _currentGuiPageIndex,
                    _guiPageTabs, _guiPageTabs.Length, BlueStonez.tab_medium);

                if (GUI.changed)
                {
                    SetCurrentPage(selected);
                }
            }
        }
        GUI.EndGroup();
        // sliding out after Continue / Esc: the game already runs, so the chat field must not catch the movement keys
        if (_closing) GUIUtility.keyboardControl = 0;
        _guiPages[_currentGuiPageIndex].DrawGUI(new Rect(_rect.x, _rect.y + 57, _rect.width, _rect.height - 56));

        MobileMenuScale.End(scaleMatrix);

        GuiManager.DrawTooltip();
    }

    // chat button = toggle. panel open -> its chat tab; chat already shown -> esc/death slide out, pregame back to last tab
    public static void OpenChat()
    {
        if (!GameState.HasCurrentGame) return;
        if (_open)
        {
            int chat = _open._guiPages.Length - 1;
            if (_open._currentGuiPageIndex != chat)
            {
                _open._returnIndex = _open._currentGuiPageIndex;
                _open.SetCurrentPage(chat);
                _open.FocusChatInput();
            }
            else if (_open._hideTitleWhenAlive)
            {
                _open.SlideOut();
                Keyboard.Close();
            }
            else
            {
                _open.SetCurrentPage(_open._returnIndex);
                Keyboard.Close();
            }
            return;
        }
        GameState.LocalPlayer.Pause();
        GamePageManager.Instance.LoadPage(PageType.Shop);
        SceneGuiController target = _open ? _open : _deathShop;
        if (target)
        {
            target.SetCurrentPage(target._guiPages.Length - 1);
            target.FocusChatInput();
        }
    }

    public void FocusChatInput()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!Keyboard.IsMobile) return;

        int chat = _guiPages.Length - 1;
        if (chat < 0 || !(_guiPages[chat] is ChatPageGUI)) return;

        ((ChatPageGUI)_guiPages[chat]).OpenChatKeyboard();
#endif
    }

    private void SlideOut()
    {
        if (_closing) return;
        _closing = true;
        _guiPageAnim.AnimTo(_rect.width, 0.3f, EaseType.Out);
    }

    public static bool ClosePanel(System.Action onClosed)
    {
        SceneGuiController panel = _open ? _open : _deathShop;
        if (panel != null && panel.isActiveAndEnabled && !GamePageManager.IsCurrentPage(PageType.None))
        {
            panel._onClosed = onClosed;
            panel.SlideOut();
            return true;
        }
        return false;
    }

    private void SetCurrentPage(int index)
    {
        if (_currentGuiPageIndex == index) return;
        for (int i = 0; i < _guiPages.Length; i++)
        {
            _guiPages[i].IsOnGUIEnabled = false;
            if (i != index)
            {
                _guiPages[i].enabled = false;
            }
        }
        if (index >= 0 && index < _guiPages.Length)
        {
            _currentGuiPageIndex = index;
            _guiPages[_currentGuiPageIndex].enabled = true;
        }
    }

    private void OnScreenResolutionChange(ScreenResolutionEvent ev)
    {
        CameraRectController.Instance.Width = GetCameraWidth();
    }

    /// <summary>
    /// Panel x in menu space. Open (offset 0) the panel sits at VirtualWidth - width; closed (offset =
    /// width) it is fully off screen. On mobile its background extends BleedRight past the panel to the
    /// screen edge, so the slide distance includes that. PC: VirtualWidth - width + offset, as before.
    /// </summary>
    private float PanelX
    {
        get
        {
            float slide = _rect.width > 0f ? _offset * (_rect.width + MobileMenuScale.BleedRight) / _rect.width : _offset;
            return MobileMenuScale.VirtualWidth - _rect.width + slide;
        }
    }

    /// <summary>
    /// Camera viewport width (fraction of the screen): the screen area left of the panel. The panel is
    /// laid out in menu units, so its left edge is converted to screen pixels (menu scale + safe-area
    /// inset). PC: (Screen.width - width + offset) / Screen.width, as before.
    /// </summary>
    private float GetCameraWidth()
    {
        // Instakill: no panel, the picker floats over the full game view
        if (IsInstakillPicker)
            return 1f;

        return Mathf.Clamp01(MobileMenuScale.MenuToScreenX(PanelX) / Screen.width);
    }

    private InstakillPickerGUI _instakillPicker;

    [SerializeField]
    private string _title;
    [SerializeField]
    private PageGUI[] _guiPages;
    [SerializeField]
    private Rect _rect;

    private static SceneGuiController _open;
    private static SceneGuiController _deathShop;
    private bool _includeInGameChat;
    private bool _hideTitleWhenAlive;
    private bool _closing;
    private int _returnIndex;
    private GUIContent[] _guiPageTabs;
    private float _offset;
    private int _currentGuiPageIndex = -1;
    private System.Action _onClosed;
    private FloatAnim _guiPageAnim;
}