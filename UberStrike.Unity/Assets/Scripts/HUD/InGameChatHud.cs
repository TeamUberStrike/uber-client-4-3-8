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

        for (int i = _chatMsgs.Count - 1; i >= 0; i--)
        {
            _chatMsgs[i].Timer -= Time.deltaTime * MsgFadeSpeed;
            if (_chatMsgs[i].Timer < 0) _chatMsgs.RemoveAt(i);
        }

        // mid left like steam: input line 30% above bottom
        float screenHeight = Screen.height / Scale;
        float top = screenHeight * 0.3f;
        float height = screenHeight * 0.4f;
        if (top != MsgPosition.y || height != MsgPosition.height)
        {
            MsgPosition.y = top;
            MsgPosition.height = height;
            UpdateMessagePosition();
        }

        if (_chatTimer > 0) _chatTimer -= Time.deltaTime;
        if (_spamTimer > 0) _spamTimer -= Time.deltaTime;
    }

    public void Draw()
    {
        GUI.depth = (int)GuiDepth.Chat;

        if (TabScreenPanelGUI.Enabled) return;

        // Mobile: the menus' scale and safe-area shift. PC: its own scale as before.
        Matrix4x4 matrix = GUI.matrix;
        if (MobileMenuScale.Active)
            MobileMenuScale.Begin();
        else
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1)) * matrix;

        // the chat lines get a few pixels of room on the sides, so outline and glow are not cut off
        GUI.BeginGroup(new Rect(MsgPosition.x - LineMargin, MsgPosition.y, MsgPosition.width + 2 * LineMargin, MsgPosition.height));
        DoChatMessages();
        GUI.EndGroup();

        GUI.BeginGroup(MsgPosition);
        {
            if (ClientCommCenter.IsPlayerMuted)
                DoMuteMessage();
            else if (_spamTimer > 0)
                DoSpamMessage();
            else if (_canInput)
                DoChatInput();
        }
        GUI.EndGroup();

        GUI.matrix = matrix;

        if (_doFocusOnChat)
        {
            GUI.FocusControl("input");
            _doFocusOnChat = false;
        }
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

    // Each line "Name: message" in the sender's role color (white for players), with a soft glow in that color,
    // a thin dark outline and a drop shadow. Same chat font as before.
    private void DoChatMessages()
    {
        MsgStyle.wordWrap = true;
        for (int i = 0; i < _chatMsgs.Count; i++)
        {
            ChatMessage msg = _chatMsgs[i];
            Rect rect = new Rect(msg.Position.x + LineMargin, msg.Position.y, msg.Position.width, msg.Position.height);
            DrawChatText(rect, msg.Sender + ": " + msg.Content, msg.Color, Mathf.Clamp01(msg.Timer));
        }
        MsgStyle.wordWrap = false;
        GUI.color = Color.white;
    }

    private void DrawChatText(Rect r, string text, Color color, float alpha)
    {
        GUIStyle style = ChatLineStyle;

        // drop shadow, down right
        GUI.color = new Color(0, 0, 0, alpha * 0.38f);
        GUI.Label(Offset(r, 3f, 3f), text, style);
        GUI.color = new Color(0, 0, 0, alpha * 0.75f);
        GUI.Label(Offset(r, 2f, 2f), text, style);

        // wide neon glow in the role color
        GUI.color = color.SetAlpha(alpha * 0.14f);
        GUI.Label(Offset(r, -2f, 0f), text, style);
        GUI.Label(Offset(r, 2f, 0f), text, style);
        GUI.Label(Offset(r, 0f, -2f), text, style);
        GUI.Label(Offset(r, 0f, 2f), text, style);

        // thin outline
        GUI.color = new Color(0, 0, 0, alpha * 0.5f);
        GUI.Label(Offset(r, -1f, -1f), text, style);
        GUI.Label(Offset(r, 1f, -1f), text, style);
        GUI.Label(Offset(r, -1f, 1f), text, style);
        GUI.Label(Offset(r, 1f, 1f), text, style);

        // close glow in the role color
        GUI.color = color.SetAlpha(alpha * 0.3f);
        GUI.Label(Offset(r, -1f, 0f), text, style);
        GUI.Label(Offset(r, 1f, 0f), text, style);
        GUI.Label(Offset(r, 0f, -1f), text, style);
        GUI.Label(Offset(r, 0f, 1f), text, style);

        GUI.color = color.SetAlpha(alpha);
        GUI.Label(r, text, style);
    }

    // The chat style a bit brighter than the old one, so the role colors glow more.
    private GUIStyle ChatLineStyle
    {
        get
        {
            if (_chatLineStyle == null)
            {
                _chatLineStyle = new GUIStyle(MsgStyle);
                _chatLineStyle.normal.textColor = Color.Lerp(MsgStyle.normal.textColor, Color.white, 0.5f);
            }
            _chatLineStyle.wordWrap = true;
            return _chatLineStyle;
        }
    }

    private static Rect Offset(Rect r, float x, float y)
    {
        return new Rect(r.x + x, r.y + y, r.width, r.height);
    }

    // In-game chat colors by staff role; players are white.
    public static Color GetRoleColor(MemberAccessLevel accessLevel)
    {
        switch (accessLevel)
        {
            case MemberAccessLevel.QA: return new Color(0.72f, 0.47f, 1f);                // QA: purple
            case MemberAccessLevel.ChatModerator: return new Color(1f, 0.47f, 0.80f);     // Senior QA: pink
            case MemberAccessLevel.JuniorModerator: return new Color(1f, 0.58f, 0.12f);   // Mod: orange
            case MemberAccessLevel.SeniorModerator: return new Color(0.95f, 0.94f, 0.02f); // Global Mod: yellow
            case MemberAccessLevel.Admin: return new Color(1f, 0.24f, 0.22f);             // Admin: red
            default: return Color.white;
        }
    }

    private void DoChatInput()
    {
        Rect pos = new Rect(44, MsgPosition.height - InputHeight, MsgPosition.width - 44, InputHeight);

        if (Event.current.rawType == EventType.MouseDown &&
            !new Rect(0, pos.y, MsgPosition.width, InputHeight).Contains(Event.current.mousePosition))
        {
            _closeOnMouseUp = true;
        }

        GUI.color = Color.white;
        GUI.SetNextControlName("input");
        _inputContent = GUI.TextField(pos, _inputContent, _maxMessageLength, _textFieldStyle);
        if (Event.current.type == EventType.Repaint)
            _inputFocused = GUI.GetNameOfFocusedControl() == "input";
        _inputContent = _inputContent.Trim(new char[] { '\n', '\t' });

        GUI.color = Color.black;
        GUI.Label(new Rect(1, MsgPosition.height - InputHeight + 1, MsgPosition.width, InputHeight), LocalizedStrings.Chat + ":", MsgStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, MsgPosition.height - InputHeight, MsgPosition.width, InputHeight), LocalizedStrings.Chat + ":", MsgStyle);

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

        GUI.color = Color.red;
        GUI.Label(new Rect(1, MsgPosition.height - InputHeight + 1, MsgPosition.width, InputHeight), _muteMessage, MsgStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, MsgPosition.height - InputHeight, MsgPosition.width, InputHeight), _muteMessage, MsgStyle);

        _muteTimer -= Time.deltaTime;
    }

    private void DoSpamMessage()
    {
        GUI.color = Color.red;
        GUI.Label(new Rect(1, MsgPosition.height - InputHeight + 1, MsgPosition.width, InputHeight), _spamMessage, MsgStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, MsgPosition.height - InputHeight, MsgPosition.width, InputHeight), _spamMessage, MsgStyle);
    }

    public void AddChatMessage(string sender, string message, MemberAccessLevel accessLevel)
    {
        MsgStyle.wordWrap = true;
        string senderStr = sender + ": ";
        string contentStr = senderStr + message;
        int height = Mathf.CeilToInt(MsgStyle.CalcHeight(new GUIContent(contentStr), MsgPosition.width));

        ChatMessage msg = new ChatMessage()
        {
            Sender = sender,
            Content = message,
            Timer = MsgLifespan,
            Height = height,
            Position = new Rect(0, 0, MsgPosition.width, height),
            Color = GetRoleColor(accessLevel),
        };

        _chatMsgs.Insert(0, msg);

        UpdateMessagePosition();
    }

    public void ClearHistory()
    {
        _chatMsgs.Clear();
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

            if (GameState.HasCurrentGame && GameState.CurrentGame.IsMatchRunning)
                GameState.LocalPlayer.UnPausePlayer();
        }

        if (GameState.HasCurrentGame && GameState.CurrentGame.IsMatchRunning && !GameState.LocalPlayer.IsGamePaused)
            InputManager.Instance.IsInputEnabled = true;
    }

    private void UpdateMessagePosition()
    {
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

    private GUIStyle MsgStyle
    {
        get
        {
            if (_msgStyleCache == null)
                _msgStyleCache = BlueStonez.label_ingamechat;
            return _msgStyleCache;
        }
    }

    private bool _canInput = false;

    private Rect MsgPosition = new Rect(10, 160, 300, 360);
    private float MsgLifespan = 10;
    private float MsgFadeSpeed = 1;

    private const int InputHeight = 30;

    private string _inputContent = string.Empty;
    private string _muteMessage = "You are not allowed to chat!";
    private string _spamMessage = "Don't spam!";
    private GUIStyle _msgStyleCache;
    private GUIStyle _chatLineStyle;
    private const float LineMargin = 4f;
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