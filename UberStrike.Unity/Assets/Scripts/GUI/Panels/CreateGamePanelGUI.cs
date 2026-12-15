using System.Collections.Generic;
using UberStrike.Core.Types;
using UberStrike.Helper;
using UberStrike.Realtime.Common;
using UnityEngine;
using Cmune.Util;

public class CreateGamePanelGUI : MonoBehaviour, IPanelGui
{
    private void Awake()
    {
        _gameName = string.Empty;
    }

    private void Start()
    {
        _dmDescMsg = LocalizedStrings.DMModeDescriptionMsg;
        _tdmDescMsg = LocalizedStrings.TDMModeDescriptionMsg;
        _elmDescMsg = LocalizedStrings.ELMModeDescriptionMsg;
        _instakillDescMsg = "One hit kills. Grab your Lance and prove you're the legendary aimking, just like the OG Quake days.";

        _modeSelection.Add(GameModeType.TeamDeathMatch, new GUIContent(LocalizedStrings.TeamDeathMatch));
        _modeSelection.Add(GameModeType.EliminationMode, new GUIContent(LocalizedStrings.TeamElimination));
        _modeSelection.Add(GameModeType.DeathMatch, new GUIContent(LocalizedStrings.DeathMatch));
        _modeSelection.OnSelectionChange += (mode) => { };
    }

    private void Update()
    {
        if ((_windowRect.width != MAX_WIDTH && Screen.width >= ApplicationDataManager.MinimalWidth) ||
            (_windowRect.width != MIN_WIDTH && Screen.width < ApplicationDataManager.MinimalWidth))
            _animatingWidth = true;

        if (_animatingWidth)
        {
            if (Screen.width < ApplicationDataManager.MinimalWidth)
            {
                _sliderWidth = Mathf.Lerp(_sliderWidth, 160, Time.deltaTime * 8);
                _textFieldWidth = Mathf.Lerp(_textFieldWidth, MAX_NAME_FIELD_WIDTH, Time.deltaTime * 8);
                _windowRect.width = Mathf.Lerp(_windowRect.width, MIN_WIDTH, Time.deltaTime * 8);

                if (Mathf.Approximately(_windowRect.width, MIN_WIDTH))
                {
                    _animatingWidth = false;

                    _sliderWidth = 160;
                    _textFieldWidth = MAX_NAME_FIELD_WIDTH;
                    _windowRect.width = MIN_WIDTH;
                }
            }
            else
            {
                _sliderWidth = Mathf.Lerp(_sliderWidth, 130, Time.deltaTime * 8);
                _textFieldWidth = Mathf.Lerp(_textFieldWidth, MIN_NAME_FIELD_WIDTH, Time.deltaTime * 8);
                _windowRect.width = Mathf.Lerp(_windowRect.width, MAX_WIDTH, Time.deltaTime * 8);

                if (Mathf.Approximately(_windowRect.width, MAX_WIDTH))
                {
                    _animatingWidth = false;

                    _sliderWidth = 130;
                    _textFieldWidth = MIN_NAME_FIELD_WIDTH;
                    _windowRect.width = MAX_WIDTH;
                }
            }
        }

        if (_animatingIndex)
        {
            if (_viewingLeft)
            {
                _xOffset = Mathf.Lerp(_xOffset, LEFT_X, Time.deltaTime * 8);
                if (Mathf.Abs(_xOffset - LEFT_X) < 2)
                {
                    _xOffset = LEFT_X;
                    _animatingIndex = false;
                }
            }
            else
            {
                _xOffset = Mathf.Lerp(_xOffset, RIGHT_X, Time.deltaTime * 8);
                if (Mathf.Abs(RIGHT_X - _xOffset) < 2)
                {
                    _xOffset = RIGHT_X;
                    _animatingIndex = false;
                }
            }
        }
    }

    private void OnGUI()
    {
        // Both-sides safe area, so the panel is centred on the screen.
        Matrix4x4 scaleMatrix = MobileMenuScale.BeginBothSides();
        // Options look (OptionsTheme), its text rendered sharp at the menu scale.
        OptionsTheme.SetScale(MobileMenuScale.Active ? 1f : GUI.matrix.m00);

        // Centred here, inside the scale block, so it uses the same scale and inset as the drawing.
        _windowRect.x = (MobileMenuScale.VirtualWidth - _windowRect.width) * 0.5f;
        _windowRect.y = (MobileMenuScale.VirtualHeight - _windowRect.height) * 0.5f + 25;

        GUI.BeginGroup(_windowRect, GUIContent.none, Legacy ? BlueStonez.window : OptionsTheme.Window);
        DrawCreateGamePanel();
        GUI.EndGroup();

        MobileMenuScale.EndBothSides(scaleMatrix);

        GuiManager.DrawTooltip();
    }

    private void OnEnable()
    {
        _windowRect.width = (Screen.width < ApplicationDataManager.MinimalWidth) ? MIN_WIDTH : MAX_WIDTH;
        _windowRect.height = 420;

        _password = string.Empty;

        if (Screen.width < ApplicationDataManager.MinimalWidth)
        {
            _sliderWidth = 160;
            _windowRect.width = MIN_WIDTH;
            _textFieldWidth = MAX_NAME_FIELD_WIDTH;
        }
        else
        {
            _sliderWidth = 130;
            _windowRect.width = MAX_WIDTH;
            _textFieldWidth = MIN_NAME_FIELD_WIDTH;
        }
    }

    public void Show()
    {
        enabled = true;
        _arrowSlider = -1;

        //always start at the left
        _viewingLeft = true;

        //can't use localized game name because not sure if the regex is passed
        _gameName = PlayerDataManager.Name;
        if (_gameName.Length > 18)
        {
            _gameName = _gameName.Remove(18);
        }
    }

    public void Hide()
    {
        enabled = false;
    }

    #region Private Methods

    private void DrawCreateGamePanel()
    {
        GUI.skin = OptionsTheme.Skin;
        GUI.depth = (int)GuiDepth.Panel;
        if (Legacy)
            GUI.Label(new Rect(0, 0, _windowRect.width, 56), LocalizedStrings.CreateGameCaps, OptionsTheme.Sharp(BlueStonez.tab_strip));
        else
        {
            GUI.Label(new Rect(OptionsTheme.Margin, 0, _windowRect.width - 2 * OptionsTheme.Margin, 52), LocalizedStrings.CreateGameCaps, OptionsTheme.Header);
            OptionsTheme.Divider(new Rect(OptionsTheme.Margin, 52, _windowRect.width - 2 * OptionsTheme.Margin, 1));
        }

        Rect rect = new Rect(0, 60, _windowRect.width, _windowRect.height - 60);

        if (Screen.width < ApplicationDataManager.MinimalWidth)
            DrawRestrictedPanel(rect);
        else
            DrawFullPanel(rect);
    }

    private void SelectMap(UberstrikeMap map)
    {
        _mapSelected = map;

        // Instakill stays selected when the new map has its room mode (Spaceport Alpha: always Deathmatch).
        if (_instakill && _mapSelected.IsGameModeSupported(InstakillRoomMode))
        {
            _modeSelection.Select(InstakillRoomMode);
            return;
        }
        _instakill = false;

        // update GameMode restriction per map
        foreach (GameModeType mode in _modeSelection.Items)
        {
            if (_mapSelected.IsGameModeSupported(mode))
            {
                _modeSelection.Select(mode);
                break;
            }
        }
    }

    private void DrawMapSelection(Rect rect)
    {
        float buttonWidth = (LevelManager.Instance.Count > 8) ? (rect.width - 18) : rect.width;

        _scroll = GUITools.BeginScrollView(rect, _scroll, new Rect(0, 0, rect.width - 18, 10 + LevelManager.Instance.Count * 35));
        {
            int i = 0;
            foreach (var map in LevelManager.Instance.AllMaps)
            {
                if (!map.IsEnabled) continue;

                /* Select first space if null */
                if (_mapSelected == null)
                {
                    SelectMap(map);
                }

                GUIContent content = new GUIContent(map.Name, map.IsBluebox ? LocalizedStrings.BlueLevelTooltip : map.Name);
                if (GUI.Toggle(new Rect(0, i * 35, buttonWidth, Legacy ? 35 : 33), (map == _mapSelected), content, MapButton))
                {
                    if (_mapSelected != map)
                    {
                        SfxManager.Play2dAudioClip(SoundEffectType.UICreateGame);

                        SelectMap(map);
                    }
                }
                if (map.IsBluebox)
                    GUI.Label(new Rect(6, i * 35 + 5, 32, 32), UberstrikeIcons.BlueBox);

                i++;
            }
        }
        GUITools.EndScrollView();
    }

    private void DrawGameModeSelection(Rect rect)
    {
        GUI.BeginGroup(rect);
        for (int i = 0; i < _modeSelection.Items.Length; i++)
        {
            GUITools.PushGUIState();

            if (_mapSelected != null && !_mapSelected.IsGameModeSupported(_modeSelection.Items[i]))
            {
                GUI.enabled = false;
            }

            if (GUI.Toggle(new Rect(0, i * 20, rect.width, 20), (i == _modeSelection.Index && !_instakill), _modeSelection.GuiContent[i], OptionsTheme.Choice))
            {
                if (_modeSelection.Index != i || _instakill)
                {
                    _instakill = false;
                    _modeSelection.SetIndex(i);

                    if (GUI.changed)
                    {
                        GUI.changed = false;
                        SfxManager.Play2dAudioClip(SoundEffectType.UICreateGame);
                    }
                }
            }
            GUI.enabled = true;
            GUITools.PopGUIState();
        }

        // Instakill: its own mode tab; the room is a Deathmatch (or Team Deathmatch) with the Instakill flag.
        GUITools.PushGUIState();
        if (_mapSelected != null && !_mapSelected.IsGameModeSupported(InstakillRoomMode))
            GUI.enabled = false;

        if (GUI.Toggle(new Rect(0, _modeSelection.Items.Length * 20, rect.width, 20), _instakill, new GUIContent(GameModes.InstakillName), OptionsTheme.Choice))
        {
            if (!_instakill)
            {
                _instakill = true;
                _modeSelection.Select(InstakillRoomMode);

                if (GUI.changed)
                {
                    GUI.changed = false;
                    SfxManager.Play2dAudioClip(SoundEffectType.UICreateGame);
                }
            }
        }
        GUI.enabled = true;
        GUITools.PopGUIState();

        GUI.EndGroup();
    }

    // The room mode of an Instakill game: Deathmatch, or Team Deathmatch with the "Team Deathmatch" option
    // (not on the Deathmatch-only Instakill maps).
    private GameModeType InstakillRoomMode
    {
        get { return _instakillTeams && !IsInstakillDeathmatchOnly(_mapSelected) ? GameModeType.TeamDeathMatch : GameModeType.DeathMatch; }
    }

    // Instakill on Spaceport Alpha is a plain Deathmatch: no Team Deathmatch and no Full House option.
    private static bool IsInstakillDeathmatchOnly(UberstrikeMap map)
    {
        return map != null && !string.IsNullOrEmpty(map.SceneName) && map.SceneName.Contains("SpaceportAlpha");
    }

    private void DrawGameDescription(Rect rect)
    {
        string modeDesc = string.Empty;

        switch (_modeSelection.Current)
        {
            case GameModeType.DeathMatch:
                modeDesc = _dmDescMsg;
                break;
            case GameModeType.TeamDeathMatch:
                modeDesc = _tdmDescMsg;
                break;
            case GameModeType.EliminationMode:
                modeDesc = _elmDescMsg;
                break;
        }

        if (_instakill)
            modeDesc = _instakillDescMsg;

        GUI.BeginGroup(rect);

        if (_mapSelected != null)
        {
            int y = 0;

            _mapSelected.Icon.Draw(new Rect(0, OFFSET, rect.width, rect.width * _mapSelected.Icon.Aspect));
            y += OFFSET + Mathf.RoundToInt(rect.width * _mapSelected.Icon.Aspect);

            GUI.Label(new Rect(OFFSET, y, rect.width - 2 * OFFSET, 20), "Mission", Bright(BlueStonez.label_interparkbold_11pt_left));

            y += 20;

            GUI.Label(new Rect(OFFSET, y, rect.width - 2 * OFFSET, 60), modeDesc, Dim(BlueStonez.label_itemdescription));

            y += 36;

            GUI.Label(new Rect(OFFSET, y, rect.width - 2 * OFFSET, 20), "Location", Bright(BlueStonez.label_interparkbold_11pt_left));

            y += 20;

            GUI.Label(new Rect(OFFSET, y, rect.width - 2 * OFFSET, 100), _mapSelected.Description, Dim(BlueStonez.label_itemdescription));
        }
        else
        {
            GUI.Label(new Rect(OFFSET, 100, rect.width - 2 * OFFSET, 100), "Please select a map", Bright(BlueStonez.label_interparkbold_16pt));
        }

        GUI.EndGroup();
    }

    // The number box left of a slider (max players, time limit, max kills): shows the value and can be clicked to
    // type one. Digits only; the typed number is used right away (kept within min..max), and the box shows the
    // final value again when it loses focus or Enter is pressed.
    private int NumberField(int index, Rect rect, int value, int min, int max)
    {
        string name = "CreateGameNumber" + index;
        bool focused = GUI.GetNameOfFocusedControl() == name;

        // not being typed in, or the slider moved: show the current value
        if (!focused || _numberText[index] == null || value != _numberValue[index])
            _numberText[index] = value.ToString();

        if (focused && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
        {
            GUIUtility.keyboardControl = 0;
            _numberText[index] = value.ToString();
        }

        // no more digits than the slider's maximum has
        GUI.SetNextControlName(name);
        string text = Keyboard.TextField(rect, _numberText[index], Legacy ? OptionsTheme.Sharp(BlueStonez.label_dropdown) : OptionsTheme.Field, 192 + index, false, max.ToString().Length);

        string digits = string.Empty;
        foreach (char c in text)
        {
            if (c >= '0' && c <= '9')
                digits += c;
        }

        int typed;
        if (digits.Length > 0 && int.TryParse(digits, out typed))
        {
            // above the slider's maximum: the box shows the maximum at once
            if (typed > max)
                digits = max.ToString();
            value = Mathf.Clamp(typed, min, max);
        }
        _numberText[index] = digits;

        _numberValue[index] = value;
        return value;
    }

    private readonly string[] _numberText = new string[3];
    private readonly int[] _numberValue = new int[3];

    private void DrawGameConfiguration(Rect rect)
    {
        if (IsModeSupported)
        {
            var settings = _mapSelected.View.Settings[_modeSelection.Current];

            GUI.BeginGroup(rect);
            {
                /* Game Name */
                GUI.Label(new Rect(OFFSET, 3, 100, 30), LocalizedStrings.GameName, Bright(BlueStonez.label_interparkbold_18pt_left));
                GUI.SetNextControlName("GameName");
                _gameName = Keyboard.TextField(new Rect(120, 8, _textFieldWidth, 24), _gameName, Legacy ? OptionsTheme.Sharp(BlueStonez.textField) : OptionsTheme.Field, 190, false, 18);

                if (string.IsNullOrEmpty(_gameName) && !GUI.GetNameOfFocusedControl().Equals("GameName"))
                {
                    GUI.color = new Color(1, 1, 1, 0.3f);
                    GUI.Label(new Rect(128, 15, 200, 24), LocalizedStrings.EnterGameName, Dim(BlueStonez.label_interparkmed_11pt_left));
                    GUI.color = Color.white;
                }
                if (_gameName.Length > 18)
                {
                    _gameName = _gameName.Remove(18);
                }

                GUI.Label(new Rect(120 + _textFieldWidth + 16, 8, 100, 24), "(" + _gameName.Length + "/18)", Dim(BlueStonez.label_interparkbold_11pt_left));

                /* Game Passwd */
                GUI.Label(new Rect(OFFSET, 36, 100, 30), LocalizedStrings.Password, Bright(BlueStonez.label_interparkbold_18pt_left));
                GUI.SetNextControlName("GamePasswd");
                _password = Keyboard.TextField(new Rect(120, 38, _textFieldWidth, 24), _password, Legacy ? OptionsTheme.Sharp(BlueStonez.Skin.textField) : OptionsTheme.Field, 191, true, 8);
                _password = _password.Trim(new char[] { '\n' });

                if (string.IsNullOrEmpty(_password) && !GUI.GetNameOfFocusedControl().Equals("GamePasswd"))
                {
                    GUI.color = new Color(1, 1, 1, 0.3f);
                    GUI.Label(new Rect(128, 45, 200, 24), "No password", Dim(BlueStonez.label_interparkmed_11pt_left));
                    GUI.color = Color.white;
                }
                if (_password.Length > 8)
                    _password = _password.Remove(8);

                GUI.Label(new Rect(120 + _textFieldWidth + 16, 38, 100, 24), "(" + _password.Length + "/8)", Dim(BlueStonez.label_interparkbold_11pt_left));

                /* Players Limit */
                GUI.Label(new Rect(OFFSET, 70, 100, 30), LocalizedStrings.MaxPlayers, Bright(BlueStonez.label_interparkbold_18pt_left));
                settings.PlayersCurrent = NumberField(0, new Rect(120, 73, 33, 20), settings.PlayersCurrent, settings.PlayersMin, settings.PlayersMax);
                settings.PlayersCurrent = (int)GameSlider(0, 1, new Rect(160, 77, _sliderWidth, 20), settings.PlayersCurrent, settings.PlayersMin, settings.PlayersMax);

                /* Time Limit */
                GUI.Label(new Rect(OFFSET, 70 + 30, 100, 30), LocalizedStrings.TimeLimit, Bright(BlueStonez.label_interparkbold_18pt_left));
                int minutes = Mathf.RoundToInt(settings.TimeCurrent / 60);
                int typedMinutes = NumberField(1, new Rect(120, 103, 33, 20), minutes, Mathf.CeilToInt(settings.TimeMin / 60f), settings.TimeMax / 60);
                if (typedMinutes != minutes)
                    settings.TimeCurrent = Mathf.Clamp(typedMinutes * 60, settings.TimeMin, settings.TimeMax);
                settings.TimeCurrent = (int)GameSlider(1, 60, new Rect(160, 77 + 30, _sliderWidth, 20), settings.TimeCurrent, settings.TimeMin, settings.TimeMax);
                // whole minutes only: a dragged slider gave times like 10:24 in the game list
                settings.TimeCurrent = Mathf.Clamp(Mathf.RoundToInt(settings.TimeCurrent / 60f) * 60, settings.TimeMin, settings.TimeMax);

                /* Splat Limit */
                GUI.Label(new Rect(OFFSET, 70 + 62, 100, 30), (_modeSelection.Current == GameModeType.EliminationMode) ? LocalizedStrings.MaxRounds : LocalizedStrings.MaxKills, Bright(BlueStonez.label_interparkbold_18pt_left)); //LOCALE
                settings.KillsCurrent = NumberField(2, new Rect(120, 135, 33, 20), settings.KillsCurrent, settings.KillsMin, settings.KillsMax);
                settings.KillsCurrent = (int)GameSlider(2, 1, new Rect(160, 77 + 62, _sliderWidth, 20), settings.KillsCurrent, settings.KillsMin, settings.KillsMax);

                /* Competitive: suicides score for the enemy team (Team Deathmatch only) */
                int optionY = 172;

                /* Instakill: Deathmatch, or Team Deathmatch when ticked (not on Spaceport Alpha) */
                if (_instakill && !IsInstakillDeathmatchOnly(_mapSelected))
                {
                    bool teams = OptionToggle(new Rect(OFFSET, optionY, 260, 20),
                        _instakillTeams,
                        new GUIContent(" Team Deathmatch", "Play Instakill in two teams instead of everyone against everyone."));
                    if (teams != _instakillTeams && _mapSelected.IsGameModeSupported(teams ? GameModeType.TeamDeathMatch : GameModeType.DeathMatch))
                    {
                        _instakillTeams = teams;
                        _modeSelection.Select(InstakillRoomMode);
                    }
                    optionY += 22;
                }

                if (CanBeCompetitive)
                {
                    _competitive = OptionToggle(new Rect(OFFSET, optionY, 260, 20),
                        _competitive,
                        new GUIContent(" Competitive", "A suicide or a fall off the map gives the enemy team a point."));
                    optionY += 22;
                }

                /* Full House: the match waits until the room is full, then counts down 5..1 */
                if (CanBeFullHouse)
                {
                    _fullHouse = OptionToggle(new Rect(OFFSET, optionY, 260, 20),
                        _fullHouse,
                        new GUIContent(" Full House", "Nobody can move or shoot until every player has joined."));
                    optionY += 22;
                }

                /* Head Hunt: only headshots do damage, snipers only */
                if (CanBeHeadOnly)
                {
                    _headOnly = OptionToggle(new Rect(OFFSET, optionY, 260, 20),
                        _headOnly,
                        new GUIContent(" " + HeadOnly.Name, "Need some fun in your games? Sure. Headshot only it is!"));

                    /* Enable SG: spring grenades in Head Hunt; grey and locked until Head Hunt is ticked */
                    GUITools.PushGUIState();
                    Color oldColor = GUI.color;
                    if (!_headOnly)
                    {
                        _headOnlyGrenades = false;
                        GUI.enabled = false;
                        GUI.color = new Color(1f, 1f, 1f, 0.75f);
                    }
                    bool grenades = OptionToggle(new Rect(OFFSET + 130, optionY, 130, 20),
                        _headOnlyGrenades,
                        new GUIContent(" Enable SG", "Need some more chaos? Enable spring grenades!"));
                    if (_headOnly)
                        _headOnlyGrenades = grenades;
                    GUI.color = oldColor;
                    GUITools.PopGUIState();
                }

                //ToggleGameFlag(GameFlags.GAME_FLAGS.LowGravity, 206, LocalizedStrings.LowGravity);
                //ToggleGameFlag(GameFlags.GAME_FLAGS.Instakill, 226, LocalizedStrings.Instakill);
                //ToggleGameFlag(GameFlags.GAME_FLAGS.NinjaArena, 246, LocalizedStrings.NinjaArena);
                //ToggleGameFlag(GameFlags.GAME_FLAGS.SniperArena, 266, LocalizedStrings.SniperArena);
                //ToggleGameFlag(GameFlags.GAME_FLAGS.CannonArena, 286, LocalizedStrings.CannonArena);
            }
            GUI.EndGroup();
        }
        else
        {
            GUI.Label(rect, "Unsupported Game Mode!", Bright(BlueStonez.label_interparkbold_18pt));
        }
    }

    // Competitive is a team-score rule, so only Team Deathmatch (Elimination counts rounds).
    private bool CanBeCompetitive
    {
        get { return _modeSelection.Current == GameModeType.TeamDeathMatch && !_instakill; }
    }

    // Full House: the team modes (Team Deathmatch and Team Elimination) and Instakill (not on Spaceport Alpha).
    private bool CanBeFullHouse
    {
        get
        {
            if (_instakill)
                return !IsInstakillDeathmatchOnly(_mapSelected);
            return _modeSelection.Current == GameModeType.TeamDeathMatch || _modeSelection.Current == GameModeType.EliminationMode;
        }
    }

    // Head Hunt: Deathmatch, Team Deathmatch and Team Elimination (not Instakill).
    private bool CanBeHeadOnly
    {
        get
        {
            return !_instakill && (_modeSelection.Current == GameModeType.DeathMatch ||
                _modeSelection.Current == GameModeType.TeamDeathMatch || _modeSelection.Current == GameModeType.EliminationMode);
        }
    }

    // The flags sent with a new game: the arena flag plus Instakill, Competitive (TDM), Full House (TDM, Elimination,
    // Instakill) and Head Hunt (DM, TDM, Elimination).
    private GameFlags.GAME_FLAGS SelectedFlags
    {
        get
        {
            GameFlags.GAME_FLAGS flags = _gameFlags;
            if (_instakill)
                flags |= GameFlags.GAME_FLAGS.Instakill;
            if (_competitive && CanBeCompetitive)
                flags |= FpsGameMode.CompetitiveFlag;
            if (_fullHouse && CanBeFullHouse)
                flags |= FpsGameMode.FullHouseFlag;
            if (_headOnly && CanBeHeadOnly)
                flags |= FpsGameMode.HeadOnlyFlag;
            if (_headOnly && _headOnlyGrenades && CanBeHeadOnly)
                flags |= FpsGameMode.HeadOnlyGrenadesFlag;
            return flags;
        }
    }

    // A game option checkbox in the Options look: the box, with the text as a plain label next to it. Clicking the
    // text toggles too.
    private static bool OptionToggle(Rect rect, bool value, GUIContent content)
    {
        if (Legacy)
        {
            value = GUI.Toggle(new Rect(rect.x, rect.y, 17, 17), value, new GUIContent(string.Empty, content.tooltip), BlueStonez.toggle);
            GUIContent legacyText = new GUIContent(content.text.Trim(), content.tooltip);
            GUIStyle legacyStyle = OptionsTheme.Sharp(BlueStonez.label_interparkbold_11pt_left);
            Rect legacyLabel = new Rect(rect.x + 23, rect.y, Mathf.Min(rect.width - 23, legacyStyle.CalcSize(legacyText).x + 4), 17);
            GUI.Label(legacyLabel, legacyText, legacyStyle);
            if (GUI.Button(legacyLabel, GUIContent.none, GUIStyle.none)) value = !value;
            return value;
        }
        value = OptionsTheme.Toggle(new Rect(rect.x, rect.y, 18, 18), value, null);
        GUIContent text = new GUIContent(content.text.Trim(), content.tooltip);
        GUIStyle style = Bright(BlueStonez.label_interparkbold_11pt_left);
        Rect label = new Rect(rect.x + 24, rect.y, Mathf.Min(rect.width - 24, style.CalcSize(text).x + 4), 18);
        GUI.Label(label, text, style);
        if (GUI.Button(label, GUIContent.none, GUIStyle.none)) value = !value;
        return value;
    }

    // The panel's own text styles in the Options colors: made once from the BlueStonez style (same font and size).
    // The font is taken again on every call: the sharp menu fonts (CrispMenuFonts) swap it when the glyph atlas is
    // rebuilt, and an old copy would show scrambled text.
    private static readonly Dictionary<GUIStyle, GUIStyle> _bright = new Dictionary<GUIStyle, GUIStyle>();
    private static readonly Dictionary<GUIStyle, GUIStyle> _dim = new Dictionary<GUIStyle, GUIStyle>();
    private static GUIStyle _mapButton;

    // Enable Legacy HUD (Options, General): the original grey 4.3 look of this panel.
    private static bool Legacy { get { return OptionsTheme.Legacy; } }

    // Max players, time limit and kill sliders: the Options slider, or the old one in the legacy look. A click on a
    // slider selects it: then the left and right arrow keys move it one step (one player, one minute, one kill) for exact
    // settings. Holding a key keeps moving it. A click anywhere else lets go of it.
    private static int _arrowSlider = -1;

    private static float GameSlider(int id, float step, Rect rect, float value, float min, float max)
    {
        Event e = Event.current;
        if (e.type == EventType.MouseDown)
        {
            if (new Rect(rect.x - 4, rect.y - 4, rect.width + 8, rect.height + 6).Contains(e.mousePosition))
            {
                _arrowSlider = id;
                GUIUtility.keyboardControl = 0;
            }
            else if (_arrowSlider == id)
            {
                _arrowSlider = -1;
            }
        }
        else if (e.type == EventType.KeyDown && _arrowSlider == id && (e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.RightArrow))
        {
            float stepped = Mathf.Round(value / step) * step + (e.keyCode == KeyCode.RightArrow ? step : -step);
            value = Mathf.Clamp(stepped, min, max);
            GUI.changed = true;
            e.Use();
        }

        if (Legacy) return GUI.HorizontalSlider(rect, value, min, max);
        return OptionsTheme.Slider(new Rect(rect.x, rect.y - 2, rect.width, rect.height), value, min, max);
    }

    private static GUIStyle Bright(GUIStyle source) { return Legacy ? OptionsTheme.Sharp(source) : Recolor(_bright, source, OptionsTheme.TextColor); }
    private static GUIStyle Dim(GUIStyle source) { return Legacy ? OptionsTheme.Sharp(source) : Recolor(_dim, source, OptionsTheme.TextDimColor); }

    private static GUIStyle Recolor(Dictionary<GUIStyle, GUIStyle> cache, GUIStyle source, Color color)
    {
        GUIStyle style;
        if (!cache.TryGetValue(source, out style))
        {
            style = new GUIStyle(source);
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            cache[source] = style;
        }
        style.font = source.font;
        return style;
    }

    // Map buttons: the Options choice button with the big map-list font.
    private static GUIStyle MapButton
    {
        get
        {
            if (Legacy) return OptionsTheme.Sharp(BlueStonez.tab_large);
            if (_mapButton == null)
            {
                _mapButton = new GUIStyle(OptionsTheme.Choice);
                _mapButton.fontSize = BlueStonez.tab_large.fontSize;
                _mapButton.fontStyle = BlueStonez.tab_large.fontStyle;
            }
            _mapButton.font = BlueStonez.tab_large.font;
            return _mapButton;
        }
    }

    private void ToggleGameFlag(GameFlags.GAME_FLAGS flag, int y, string content)
    {
        bool result = GUI.Toggle(new Rect(OFFSET, y, 160, 16), _gameFlags == flag, content, BlueStonez.toggle);

        if (result)
            _gameFlags = flag;
        else if (_gameFlags == flag)
            _gameFlags = GameFlags.GAME_FLAGS.None;
    }

    private bool IsModeSupported
    {
        get
        {
            return _mapSelected != null && _mapSelected.IsGameModeSupported(_modeSelection.Current);
        }
    }

    private void DrawFullPanel(Rect rect)
    {
        int x = OFFSET;
        int height = (int)rect.height - BUTTON_HEIGHT;

        GUI.BeginGroup(rect);
        {
            GUI.Box(new Rect(OFFSET, 0, rect.width - OFFSET * 2, height), GUIContent.none, Legacy ? BlueStonez.window_standard_grey38 : OptionsTheme.Group);

            DrawMapSelection(new Rect(x, 0, MAP_WIDTH, height));

            x += MAP_WIDTH + OFFSET;

            DrawVerticalLine(x - 3, 2, 300);
            DrawGameModeSelection(new Rect(x, 0, MODE_WIDTH, height));

            x += MODE_WIDTH + OFFSET;

            DrawVerticalLine(x - 3, 2, 300);
            DrawGameDescription(new Rect(x, 0, DESC_WIDTH, height));

            x += DESC_WIDTH + OFFSET;

            DrawVerticalLine(x - 3, 2, 300);
            DrawGameConfiguration(new Rect(x, 0, MODS_WIDTH, height));

            if (GUITools.Button(new Rect(rect.width - 138, rect.height - 40, 120, 32), new GUIContent(LocalizedStrings.CancelCaps), Legacy ? OptionsTheme.Sharp(BlueStonez.button) : OptionsTheme.Button))
            {
                PanelManager.Instance.ClosePanel(PanelType.CreateGame);
            }

            GUITools.PushGUIState();
            GUI.enabled = IsModeSupported && CmuneNetworkManager.CurrentGameServer.IsValid && LocalizationHelper.ValidateMemberName(_gameName, ApplicationDataManager.CurrentLocale) && (string.IsNullOrEmpty(_password) || ValidateGamePassword(_password));
            if (GUITools.Button(new Rect(rect.width - 138 - 125, rect.height - 40, 120, 32), new GUIContent(LocalizedStrings.CreateCaps), Legacy ? OptionsTheme.Sharp(BlueStonez.button_green) : OptionsTheme.Button, SoundEffectType.UIJoinGame))
            {
                PanelManager.Instance.ClosePanel(PanelType.CreateGame);

                var settings = _mapSelected.View.Settings[_modeSelection.Current];
                _gameName = TextUtilities.Trim(_gameName);
                GameLoader.Instance.CreateGame(_mapSelected, _gameName, _password, settings.TimeCurrent, settings.KillsCurrent, settings.PlayersCurrent, _modeSelection.Current, SelectedFlags);
            }
            GUITools.PopGUIState();
        }
        GUI.EndGroup();
    }

    private void DrawRestrictedPanel(Rect rect)
    {
        float x = OFFSET - _xOffset;
        int height = (int)rect.height - BUTTON_HEIGHT;

        GUI.BeginGroup(rect);
        {
            GUI.Box(new Rect(OFFSET, 0, rect.width - OFFSET * 2, height), GUIContent.none, Legacy ? BlueStonez.window_standard_grey38 : OptionsTheme.Group);

            if (_animatingIndex || _viewingLeft)
            {
                DrawMapSelection(new Rect(x, 0, MAP_WIDTH, height));
            }

            x += MAP_WIDTH + OFFSET;

            if (_animatingIndex || _viewingLeft)
            {
                DrawVerticalLine(x - 3, 2, 300);
                DrawGameModeSelection(new Rect(x, 0, MODE_WIDTH, height));
            }

            x += MODE_WIDTH + OFFSET;

            if (_animatingIndex || _viewingLeft)
                DrawVerticalLine(x - 3, 2, 300);

            DrawGameDescription(new Rect(x, 0, DESC_WIDTH, height));

            x += DESC_WIDTH + OFFSET;

            if (_animatingIndex || !_viewingLeft)
                DrawVerticalLine(x - 3, 2, 300);

            DrawGameConfiguration(new Rect(x, 0, MODS_WIDTH, height));

            if (GUITools.Button(new Rect(rect.width - 138, rect.height - 40, 120, 32), new GUIContent(LocalizedStrings.CancelCaps), Legacy ? OptionsTheme.Sharp(BlueStonez.button) : OptionsTheme.Button))
            {
                PanelManager.Instance.ClosePanel(PanelType.CreateGame);
            }

            GUITools.PushGUIState();
            GUI.enabled = !_animatingIndex && !_animatingWidth;
            string button = _viewingLeft ? "Customize" : "Back";
            if (GUITools.Button(new Rect(rect.width - 138 - 125, rect.height - 40, 120, 32), new GUIContent(button), Legacy ? OptionsTheme.Sharp(BlueStonez.button) : OptionsTheme.Button))
            {
                _animatingIndex = true;
                _viewingLeft = !_viewingLeft;
            }
            GUITools.PopGUIState();

            GUITools.PushGUIState();
            GUI.enabled = IsModeSupported && CmuneNetworkManager.CurrentGameServer.IsValid && LocalizationHelper.ValidateMemberName(_gameName, ApplicationDataManager.CurrentLocale) && (string.IsNullOrEmpty(_password) || ValidateGamePassword(_password));
            if (GUITools.Button(new Rect(rect.width - 138 - 250, rect.height - 40, 120, 32), new GUIContent(LocalizedStrings.CreateCaps), Legacy ? OptionsTheme.Sharp(BlueStonez.button_green) : OptionsTheme.Button))
            {
                PanelManager.Instance.ClosePanel(PanelType.CreateGame);

                var settings = _mapSelected.View.Settings[_modeSelection.Current];
                GameLoader.Instance.CreateGame(_mapSelected, _gameName, _password, settings.TimeCurrent, settings.KillsCurrent, settings.PlayersCurrent, _modeSelection.Current, SelectedFlags);
            }
            GUITools.PopGUIState();
        }
        GUI.EndGroup();
    }

    private void DrawVerticalLine(float x, float y, float height)
    {
        if (Legacy) GUI.Label(new Rect(x, y, 1, height), GUIContent.none, BlueStonez.vertical_line_grey95);
        else OptionsTheme.TreeLine(new Rect(x, y, 1, height));
    }

    private bool ValidateGamePassword(string psv)
    {
        bool result = false;

        if (!string.IsNullOrEmpty(psv) && psv.Length <= 8)
            result = true;

        return result;
    }

    public bool IsEnabled
    {
        get { return enabled; }
    }
    #endregion

    #region Fields

    private const int OFFSET = 6;
    private const int BUTTON_HEIGHT = 50;
    private const int MAP_WIDTH = 200;
    private const int MODE_WIDTH = 160;
    private const int DESC_WIDTH = 255;
    private const int MODS_WIDTH = 360;

    private const int MIN_WIDTH = 640;
    private const int MAX_WIDTH = 960;

    private const int MIN_NAME_FIELD_WIDTH = 115;
    private const int MAX_NAME_FIELD_WIDTH = 150;

    private bool _animatingWidth = false;
    private bool _animatingIndex = false;

    private const int LEFT_X = 0;
    private const int RIGHT_X = 370;

    private float _xOffset;
    private bool _viewingLeft = true;

    //private bool _lowGravity = false;
    //private bool _instakill = false;
    //private bool _ninjaArena = false;
    //private bool _sniperArena = false;
    //private bool _cannonArena = false;

    private GameFlags.GAME_FLAGS _gameFlags = GameFlags.GAME_FLAGS.None;
    private bool _competitive;
    private bool _fullHouse;
    private bool _headOnly;
    private bool _headOnlyGrenades;
    private bool _instakill;
    private bool _instakillTeams;

    /* Map */
    private UberstrikeMap _mapSelected = null;
    SelectionGroup<GameModeType> _modeSelection = new SelectionGroup<GameModeType>();

    private Rect _windowRect;
    private Vector2 _scroll = Vector2.zero;

    private string _gameName = string.Empty;
    private string _password = string.Empty;

    private float _textFieldWidth = 170;
    private float _sliderWidth = 130;

    /* Mode descriptions */
    private string _dmDescMsg = string.Empty;
    private string _tdmDescMsg = string.Empty;
    private string _elmDescMsg = string.Empty;
    private string _instakillDescMsg = string.Empty;
    #endregion
}