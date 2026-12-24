using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using Cmune.Util;
using UberStrike.Realtime.Common;
using UnityEngine;
using UberStrike.Helper;

public class InGameChatHud : Singleton<InGameChatHud>
{
    private int _maxMessageLength = 140;

    private bool _isEnabled;
    public bool Enabled { get { return _isEnabled; } set { _isEnabled = value; } }

    public bool CanInput
    {
        get { return _canInput; }
    }

    public void OpenChat(bool showHudInput)
    {
        _canInput = showHudInput;
        BeginChat(showHudInput);
    }

    public void CancelChat()
    {
        _canInput = false;
        _inputContent = string.Empty;
        GUIUtility.keyboardControl = 0;
        EndChat();
    }

    public void PushMessage(string input)
    {
        _inputContent = input;

        EndChat();
    }

    public void Update()
    {
        // click away: close on release, else click hits gun
        if (_closeOnMouseUp && !Input.GetMouseButton(0) && !Input.GetMouseButton(1))
            CloseInput();

        if (!InGameChatPageGUI.IsOpen && !PopupSystem.IsAnyPopupOpen &&
            _spamTimer <= 0 && (_chatTimer <= 0 || _canInput) &&
            Input.GetKeyDown(KeyCode.Return))
        {
            if (ClientCommCenter.IsPlayerMuted)
            {
                _muteTimer = 2;
            }
            else
            {
                _canInput = !_canInput;
                Input.ResetInputAxes();

                if (_canInput)
                {
                    BeginChat(true);
                }
                else
                {
                    EndChat();
                }
            }
        }

        if (_canInput && Input.GetKeyDown(KeyCode.Return))
        {
        }

        bool expired = false;
        for (int i = _chatMsgs.Count - 1; i >= 0; i--)
        {
            _chatMsgs[i].Timer -= Time.deltaTime * MsgFadeSpeed;
            if (_chatMsgs[i].Timer < 0)
            {
                _chatMsgs.RemoveAt(i);
                expired = true;
            }
        }

        // mid left like steam: input line 30% above bottom
        float screenHeight = Screen.height / Scale;
        Rect box = new Rect(10, screenHeight * 0.3f, 300, screenHeight * 0.4f);
        bool topLeft = UsesTopLeftBox;
        if (topLeft) box = TopLeftBox();

        bool resized = box.width != MsgPosition.width;
        if (box != MsgPosition || topLeft != _topLeft || (expired && topLeft))
        {
            MsgPosition = box;
            _topLeft = topLeft;
            if (resized) MeasureMessages();
            UpdateMessagePosition();
        }

        if (_chatTimer > 0) _chatTimer -= Time.deltaTime;
        if (_spamTimer > 0) _spamTimer -= Time.deltaTime;
    }

    public void Draw()
    {
        GUI.depth = (int)GuiDepth.Chat;

        if (TabScreenPanelGUI.Enabled) return;
        // Mobile: the Chat tab of the side panel shows the same messages.
        if (_topLeft && InGameChatPageGUI.IsOpen) return;

        EnsureStyles();

        GUI.BeginGroup(ScreenGroup());
        {
            if (!MessagesOverButtons) DoChatMessages();

            if (ClientCommCenter.IsPlayerMuted)
                DoMuteMessage();
            else if (_spamTimer > 0)
                DoSpamMessage();
            else if (_canInput)
                DoChatInput();
        }
        GUI.EndGroup();

        if (_doFocusOnChat)
        {
            GUI.FocusControl("input");
            _doFocusOnChat = false;
        }
    }

    // Mobile: drawn right after the touch buttons, so the messages stay readable over a button moved onto them.
    public void DrawOverTouchButtons()
    {
        if (!Enabled || !MessagesOverButtons || TabScreenPanelGUI.Enabled || InGameChatPageGUI.IsOpen) return;

        EnsureStyles();
        GUI.BeginGroup(ScreenGroup());
        DoChatMessages();
        GUI.EndGroup();
        GUI.color = Color.white;
    }

    // Not while a popup or panel is open: the touch buttons are drawn above those.
    private bool MessagesOverButtons
    {
        get
        {
#if UNITY_EDITOR || UNITY_IOS || UNITY_IPHONE || UNITY_ANDROID || UNITY_WEBGL
            return _topLeft && !MobileControlLayout.EditMode && !PopupSystem.IsAnyPopupOpen && !PanelManager.IsAnyPanelOpen;
#else
            return false;
#endif
        }
    }

    // Drawn in screen pixels (see Px); on mobile shift right by the safe-area inset, like the menus.
    private Rect ScreenGroup()
    {
        Rect group = Px(MsgPosition);
        if (MobileMenuScale.Active) group.x += Mathf.Round(MobileMenuScale.InsetLeftPixels);
        if (_topLeft) group.height += Mathf.Round(InputHeight * Scale);
        return group;
    }

    private InGameChatHud()
    {
        _chatMsgs = new List<ChatMessage>(10);
        ClearAll();
        CmuneEventHandler.AddListener<OnSetPlayerTeamEvent>(OnTeamChange);
        CmuneEventHandler.AddListener<OnPlayerRespawnEvent>(OnPlayerRespawn);
    }

    private void OnPlayerRespawn(OnPlayerRespawnEvent ev)
    {
        CloseIfAbandoned();
    }

    // respawn: focused input stays, abandoned one closes, draft kept
    public void CloseIfAbandoned()
    {
        if (!_canInput) return;

        if (_closeOnMouseUp || !_inputFocused)
        {
            CloseInput();
            return;
        }

        if (!GameState.LocalPlayer.IsGamePaused) _paused = false;
        InputManager.Instance.IsInputEnabled = false;
    }

    private void OnTeamChange(OnSetPlayerTeamEvent ev)
    {
        switch (ev.TeamId)
        {
            case TeamID.BLUE:
            case TeamID.NONE:
                _textFieldStyle = StormFront.InGameChatBlue;
                break;
            case TeamID.RED:
                _textFieldStyle = StormFront.InGameChatRed;
                break;
        }
    }

    private void DoChatMessages()
    {
        MsgStyle.wordWrap = true;

        int count = _topLeft ? Mathf.Min(_fittingMsgs, _chatMsgs.Count) : _chatMsgs.Count;
        for (int i = 0; i < count; i++)
        {
            ChatMessage msg = _chatMsgs[i];
            string senderStr = msg.Sender + ": ";
            Rect p = Px(msg.Position);
            int nameHeight = Mathf.CeilToInt(MsgStyle.CalcHeight(new GUIContent(senderStr), p.width));
            string contentStr = senderStr + msg.Content;

            float alpha = Mathf.Clamp01(msg.Timer);
            GUI.color = msg.Color.SetAlpha(alpha);
            GUI.Label(new Rect(p.x + ShadowOffset, p.y + ShadowOffset, p.width, p.height), contentStr, MsgStyle);
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.Label(p, contentStr, MsgStyle);
            GUI.color = new Color(0, 0, 0, alpha * 0.4f);
            GUI.Label(new Rect(p.x, p.y, p.width, nameHeight), senderStr, MsgStyle);
        }

        MsgStyle.wordWrap = false;
    }

    private void DoChatInput()
    {
        Rect pos = Px(new Rect(44, InputRowY, MsgPosition.width - 44, InputHeight));

        if (Event.current.rawType == EventType.MouseDown &&
            !Px(new Rect(0, InputRowY, MsgPosition.width, InputHeight)).Contains(Event.current.mousePosition))
        {
            _closeOnMouseUp = true;
        }

        GUI.color = Color.white;
        GUI.SetNextControlName("input");
        _inputContent = GUI.TextField(pos, _inputContent, _maxMessageLength, TextFieldStyle);
        if (Event.current.type == EventType.Repaint)
            _inputFocused = GUI.GetNameOfFocusedControl() == "input";
        _inputContent = _inputContent.Trim(new char[] { '\n', '\t' });

        DrawInputLineLabel(LocalizedStrings.Chat + ":", Color.black, Color.white);

        if (Event.current.isKey && Event.current.keyCode == KeyCode.Return &&
            Event.current.type == EventType.KeyUp)
        {
            if (!_skipEnterUp)
            {
                _canInput = false;
                GUIUtility.keyboardControl = 0;
                Event.current.Use();
                EndChat();
            }
            else
            {
                _skipEnterUp = false;
                Event.current.Use();
            }
        }

        if (Event.current.keyCode == KeyCode.Escape)
        {
            _inputContent = string.Empty;
            _canInput = false;
            GUIUtility.keyboardControl = 0;
            Event.current.Use();

            EndChat();
        }
    }

    private void DoMuteMessage()
    {
        if (_muteTimer <= 0) return;

        DrawInputLineLabel(_muteMessage, Color.red, Color.white);

        _muteTimer -= Time.deltaTime;
    }

    private void DoSpamMessage()
    {
        DrawInputLineLabel(_spamMessage, Color.red, Color.white);
    }

    private void DrawInputLineLabel(string text, Color shadow, Color color)
    {
        Rect r = Px(new Rect(0, InputRowY, MsgPosition.width, InputHeight));
        GUI.color = shadow;
        GUI.Label(new Rect(r.x + ShadowOffset, r.y + ShadowOffset, r.width, r.height), text, MsgStyle);
        GUI.color = color;
        GUI.Label(r, text, MsgStyle);
    }

    public void AddChatMessage(string sender, string message, MemberAccessLevel accessLevel)
    {
        string senderStr = sender + ": ";
        string contentStr = senderStr + message;
        int height = MessageHeight(contentStr);

        ChatMessage msg = new ChatMessage()
        {
            Sender = sender,
            Content = message,
            Timer = MsgLifespan,
            Height = height,
            Position = new Rect(0, 0, MsgPosition.width, height),
            Color = accessLevel == MemberAccessLevel.Admin ? ColorScheme.ChatNameAdminUser : (accessLevel == MemberAccessLevel.Default ? Color.black : ColorScheme.ChatNameModeratorUser),
        };

        _chatMsgs.Insert(0, msg);

        UpdateMessagePosition();
    }

    public void ClearHistory()
    {
        _chatMsgs.Clear();
        _messagesHeight = 0;
    }

    public void SendChatMessage()
    {
        string msg = TextUtilities.Trim(_inputContent);

        if (msg.Length == 0) return;

        if (!ClientCommCenter.IsPlayerMuted)
        {
            if (!CommConnectionManager.CommCenter.SendInGameChatMessage(msg, ChatContext.Player))
                _spamTimer = 5;
        }

        _inputContent = string.Empty;
    }

    public void ClearAll()
    {
        _canInput = false;
        _skipEnterUp = false;
        _inputContent = string.Empty;
        _chatMsgs.Clear();
        _messagesHeight = 0;
    }

    private void CloseInput()
    {
        _paused = false;
        _skipEnterUp = false;
        _closeOnMouseUp = false;

        if (!_canInput) return;

        _canInput = false;
        GUIUtility.keyboardControl = 0;

        if (GameState.HasCurrentGame && GameState.CurrentGame.IsMatchRunning && !GameState.LocalPlayer.IsGamePaused)
            InputManager.Instance.IsInputEnabled = true;
    }

    public void CloseForPanel()
    {
        CloseInput();
        _doFocusOnChat = false;
        _inputFocused = false;
    }

    public void Pause()
    {
        if (_canInput) _paused = true;
    }

    public void OnFullScreen()
    {
        UpdateMessagePosition();
    }

    #region Private
    private void BeginChat(bool focusHud)
    {
        _doFocusOnChat = focusHud;
        _skipEnterUp = true;
        _closeOnMouseUp = false;
        _inputFocused = true;
        //_enableTime = Time.time;

        InputManager.Instance.IsInputEnabled = false;
    }

    private void EndChat()
    {
        SendChatMessage();

        _chatTimer = 0.1f;

        if (_paused)
        {
            _paused = false;

            // dead: the death screen unlocked the cursor, keep it so the Respawn button stays
            if (GameState.HasCurrentGame && GameState.CurrentGame.IsMatchRunning &&
                GameState.HasCurrentPlayer && GameState.LocalCharacter.IsAlive)
                GameState.LocalPlayer.UnPausePlayer();
        }

        if (GameState.HasCurrentGame && GameState.CurrentGame.IsMatchRunning && !GameState.LocalPlayer.IsGamePaused)
            InputManager.Instance.IsInputEnabled = true;
    }

    // Mobile, in a match: top left, beside the default place of the round buttons (moving them does not move the
    // chat) and below whatever is up there right now (HP and AP, the top bar, the objective text, or the death
    // messages and Respawn while Loadout is open). PC, the join screen and the end of match keep the mid left box.
    private static bool UsesTopLeftBox
    {
        get
        {
            return MobileMenuScale.Active && TouchInput.Exists &&
                !GamePageManager.IsCurrentPage(PageType.PreGame) && !GamePageManager.IsCurrentPage(PageType.EndOfMatch);
        }
    }

    private static Rect TopLeftBox()
    {
        float scale = MobileMenuScale.Scale;
        float gap = 8f * scale;

        float top = Screen.height * 0.092f;    // below HP and AP
        float bottom = Screen.height * 0.295f; // above the kill message
        if (GlobalUIRibbon.Exists) top = Mathf.Max(top, GlobalUIRibbon.Instance.GetHeight() * scale);

        float objectiveBottom = GameModeObjectiveHud.Instance.ShownBottom;
        if (objectiveBottom > top)
        {
            top = objectiveBottom;
            bottom = Mathf.Max(bottom, Screen.height * 0.41f);
        }
        top += gap;

        float panelOpen = PlayerStateMsgHud.TouchPanelOpen;
        if (panelOpen > 0f)
        {
            top = Mathf.Lerp(top, PlayerStateMsgHud.StackBottom + gap, panelOpen);
            bottom = Mathf.Lerp(bottom, PlayerStateMsgHud.TouchStackTop * scale - gap, panelOpen);
        }

        float viewWidth = Screen.width * CameraRectController.Instance.Width;
        float left = TouchInput.RoundButtonColumnRight + gap;
        float width = Mathf.Min(300f * scale, viewWidth - gap - left);

        // Layout units; Draw adds the left inset.
        return new Rect((left - MobileMenuScale.InsetLeftPixels) / scale, top / scale, width / scale, (bottom - top) / scale);
    }

    // The newest messages that fit, the oldest of them on the first line. The newest always shows. The others are
    // only hidden: the room changes, so they can come back until their time is up.
    private void UpdateTopLeftPosition()
    {
        _fittingMsgs = 0;
        _messagesHeight = 0;
        while (_fittingMsgs < _chatMsgs.Count && (_fittingMsgs == 0 || _messagesHeight + _chatMsgs[_fittingMsgs].Height <= MsgPosition.height))
        {
            _messagesHeight += _chatMsgs[_fittingMsgs].Height;
            _fittingMsgs++;
        }

        int y = 0;
        for (int i = _fittingMsgs - 1; i >= 0; i--)
        {
            _chatMsgs[i].Position.y = y;
            y += _chatMsgs[i].Height;
        }
    }

    // Row of the input line and the mute and spam notes: the bottom of the box, top left right below the messages.
    private float InputRowY
    {
        get { return _topLeft ? _messagesHeight : MsgPosition.height - InputHeight; }
    }

    private void UpdateMessagePosition()
    {
        if (_topLeft)
        {
            UpdateTopLeftPosition();
            return;
        }

        int length = 0;
        int index = 0;
        bool remove = false;

        for (int i = 0; i < _chatMsgs.Count; i++)
        {
            ChatMessage msg = _chatMsgs[i];

            msg.Position.y = MsgPosition.height - InputHeight - msg.Height - length;
            length += msg.Height;

            if (msg.Position.y < 0)
            {
                index = i;
                remove = true;
                break;
            }
        }

        if (remove) _chatMsgs.RemoveRange(index, _chatMsgs.Count - index);
    }

    private float Scale
    {
        get { return MobileMenuScale.Active ? MobileMenuScale.Scale : Mathf.Max(1f, Screen.height / 1080f) * 1.2f; }
    }

    // Shadow offset in whole pixels: a fractional offset smears the shadow and makes the text look soft.
    private float ShadowOffset
    {
        get { return Mathf.Max(1f, Mathf.Round(Scale)); }
    }

    // Chat is drawn at screen resolution with a dynamic font sized by Scale, instead of a 17 px bitmap font stretched by GUI.matrix.
    // Rects are snapped to whole pixels so the glyphs land on the pixel grid.
    private Rect Px(Rect r)
    {
        float s = Scale;
        float x = Mathf.Round(r.x * s);
        float y = Mathf.Round(r.y * s);
        return new Rect(x, y, Mathf.Round((r.x + r.width) * s) - x, Mathf.Round((r.y + r.height) * s) - y);
    }

    private GUIStyle MsgStyle
    {
        get
        {
            EnsureStyles();
            return _msgStyleCache;
        }
    }

    private GUIStyle TextFieldStyle
    {
        get
        {
            EnsureStyles();
            if (_textFieldStyleCache == null || _textFieldStyleSource != _textFieldStyle)
            {
                _textFieldStyleSource = _textFieldStyle;
                _textFieldStyleCache = ScaledStyle(_textFieldStyle, _styleScale);
            }
            return _textFieldStyleCache;
        }
    }

    private void EnsureStyles()
    {
        float scale = Scale;
        if (_msgStyleCache != null && scale == _styleScale) return;

        _styleScale = scale;
        _msgStyleCache = ScaledStyle(BlueStonez.label_ingamechat, scale);
        _textFieldStyleCache = null;

        MeasureMessages();
        UpdateMessagePosition();
    }

    private void MeasureMessages()
    {
        foreach (var msg in _chatMsgs)
        {
            msg.Height = MessageHeight(msg.Sender + ": " + msg.Content);
            msg.Position.height = msg.Height;
            msg.Position.width = MsgPosition.width;
        }
    }

    private GUIStyle ScaledStyle(GUIStyle source, float scale)
    {
        if (_chatFont == null) _chatFont = Resources.Load<Font>("InterparkGothicBold_Dynamic");

        var style = new GUIStyle(source);
        int baseSize = source.fontSize > 0 ? source.fontSize : (source.font != null ? source.font.fontSize : 17);
        if (_chatFont != null && source.font != null && source.font.name.StartsWith("InterparkGothicBold")) style.font = _chatFont;
        style.fontSize = Mathf.RoundToInt(baseSize * scale);
        style.padding = ScaledOffset(source.padding, scale);
        style.margin = ScaledOffset(source.margin, scale);
        style.overflow = ScaledOffset(source.overflow, scale);
        style.contentOffset = source.contentOffset * scale;
        style.fixedWidth = source.fixedWidth * scale;
        style.fixedHeight = source.fixedHeight * scale;
        return style;
    }

    private static RectOffset ScaledOffset(RectOffset o, float scale)
    {
        return new RectOffset(Mathf.RoundToInt(o.left * scale), Mathf.RoundToInt(o.right * scale), Mathf.RoundToInt(o.top * scale), Mathf.RoundToInt(o.bottom * scale));
    }

    // Height in layout units (before Scale), as the message list is laid out unscaled.
    private int MessageHeight(string content)
    {
        MsgStyle.wordWrap = true;
        float pixels = MsgStyle.CalcHeight(new GUIContent(content), MsgPosition.width * _styleScale);
        MsgStyle.wordWrap = false;
        return Mathf.CeilToInt(pixels / _styleScale);
    }

    private bool _canInput = false;

    private Rect MsgPosition = new Rect(10, 160, 300, 360);
    private bool _topLeft;
    private int _messagesHeight;
    private int _fittingMsgs;
    private float MsgLifespan = 10;
    private float MsgFadeSpeed = 1;

    private const int InputHeight = 30;

    private string _inputContent = string.Empty;
    private string _muteMessage = "You are not allowed to chat!";
    private string _spamMessage = "Don't spam!";
    private GUIStyle _msgStyleCache;
    private GUIStyle _textFieldStyleCache;
    private GUIStyle _textFieldStyleSource;
    private float _styleScale;
    private Font _chatFont;
    private bool _paused;
    private bool _doFocusOnChat;
    private bool _skipEnterUp;
    private bool _closeOnMouseUp;
    private bool _inputFocused;
    private List<ChatMessage> _chatMsgs;
    private float _chatTimer;
    private float _muteTimer;
    private float _spamTimer;
    private GUIStyle _textFieldStyle = StormFront.InGameChatBlue;

    private class ChatMessage
    {
        public string Sender;
        public string Content;
        public float Timer;
        public int Height;
        public Rect Position;
        public Color Color;
    }

    private enum State
    {
        Normal,
        Ghost,
        Mute
    }
    #endregion
}