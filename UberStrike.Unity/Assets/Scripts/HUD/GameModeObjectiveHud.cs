using Cmune.Util;
using UnityEngine;

public class GameModeObjectiveHud : Singleton<GameModeObjectiveHud>
{
    public bool Enabled
    {
        get { return _entireGroup.IsVisible; }
        set
        {
            if (value) _entireGroup.Show();
            else _entireGroup.Hide();
        }
    }

    public void Update()
    {
        if (_isDisplaying && Time.time > _textHideTime)
        {
            _entireGroup.Flicker(_fadeInOutAnimTime);
            _entireGroup.FadeAlphaTo(0.0f, _fadeInOutAnimTime, EaseType.In);
            _isDisplaying = false;
        }
    }

    public void Draw()
    {
        if (TouchInput.IsSupported && TouchInput.Exists && TouchInput.IsChatKeyboardOpen)
            return;

        _entireGroup.Draw();
    }

    public void Clear()
    {
        _gameModeText.Text = string.Empty;
        _objectiveText.FormatText = string.Empty;
    }

    /// <summary>Lower end of the text in screen pixels while it shows, otherwise 0.</summary>
    public float ShownBottom
    {
        get
        {
            bool shows = _isDisplaying && Enabled && !string.IsNullOrEmpty(_gameModeText.Text);
            return shows ? _entireGroup.Position.y + _objectiveText.Rect.yMax : 0f;
        }
    }

    public void DisplayGameMode(GameMode gameMode)
    {
        SetGameModeText(gameMode);
        // Mobile: placed again for every match, as the weapon icon it stops at can be moved.
        if (MobileMenuScale.Active) ResetTransform();
        FadeInGameModeText();
    }

    #region Private
    private GameModeObjectiveHud()
    {
        _entireGroup = new Animatable2DGroup();
        _gameModeText = new MeshGUIText("GameModeTitle", HudAssets.Instance.InterparkBitmapFont);
        _objectiveText = new MeshGUITextFormat("", HudAssets.Instance.InterparkBitmapFont, TextAlignment.Left);
        _objectiveText.SetStyleFunc = SetMeshTextStyle;
        _entireGroup.Group.Add(_gameModeText);
        _entireGroup.Group.Add(_objectiveText);
        _textDisplayTime = 10.0f;
        _fadeInOutAnimTime = 0.5f;

        ResetHud();
        Enabled = true;

        CmuneEventHandler.AddListener<OnSetPlayerTeamEvent>(OnTeamChange);
        CmuneEventHandler.AddListener<ScreenResolutionEvent>(OnScreenResolutionChange);
    }

    private void SetGameModeText(GameMode gameMode)
    {
        switch (gameMode)
        {
            case GameMode.DeathMatch:
                _gameModeText.Text = "Deathmatch" + GAME_MODE_TITLE_SURFIX;
                _objectiveText.FormatText = OBJECTIVE_PREFIX +
                    "Get as many kills as you can before the time runs out.";
                break;
            case GameMode.TeamDeathMatch:
                _gameModeText.Text = "Team Deathmatch" + GAME_MODE_TITLE_SURFIX;
                _objectiveText.FormatText = OBJECTIVE_PREFIX +
                    "Your team must get more kills than the opposing team \n before the time runs out.";
                break;
            case GameMode.TeamElimination:
                _gameModeText.Text = "Elimination" + GAME_MODE_TITLE_SURFIX;
                _objectiveText.FormatText = OBJECTIVE_PREFIX +
                    "Kill all members of the opposing team to win the round.";
                break;
            default:
                break;
        }

        ResetStyle();
    }

    private void FadeInGameModeText()
    {
        _entireGroup.Flicker(_fadeInOutAnimTime);
        _entireGroup.FadeAlphaTo(1.0f, _fadeInOutAnimTime, EaseType.In);
        _isDisplaying = true;
        _textHideTime = Time.time + _textDisplayTime;
    }

    private void ResetHud()
    {
        ResetStyle();
        ResetTransform();
    }

    private void ResetStyle()
    {
        SetMeshTextStyle(_gameModeText);
    }

    private void OnTeamChange(OnSetPlayerTeamEvent ev)
    {
        SetMeshTextStyle(_gameModeText);
        _objectiveText.UpdateStyle();
    }

    private void OnScreenResolutionChange(ScreenResolutionEvent ev)
    {
        ResetTransform();
    }

    private void SetMeshTextStyle(MeshGUIText meshText)
    {
        HudStyleUtility.Instance.SetTeamStyle(meshText);
        meshText.Alpha = 0.0f;
    }

    private void ResetTransform()
    {
        _textScale = 0.65f * 0.7f;
        _gameModeText.Scale = new Vector2(_textScale, _textScale);
        _gameModeText.Position = Vector2.zero;
        _objectiveText.Scale = new Vector2(_textScale, _textScale);
        _objectiveText.Position = new Vector2(50.0f, Screen.height * 0.08f);

#if UNITY_ANDROID || UNITY_IPHONE
        PlaceBesideRoundButtons();
#elif UNITY_WEBGL
        if (ApplicationDataManager.IsMobile)
            PlaceBesideRoundButtons();
        else
            _entireGroup.Position = new Vector2(Screen.width * 0.05f, Screen.height * 0.02f);
#else
        _entireGroup.Position = new Vector2(Screen.width * 0.05f, Screen.height * 0.02f);
#endif
    }

    // Mobile: right of the pause, chat and score buttons, which the text used to run over.
    private void PlaceBesideRoundButtons()
    {
        float gap = 8f * MobileMenuScale.Scale;
        float left = TouchInput.RoundButtonColumnRight + gap;
        _entireGroup.Position = new Vector2(left, Screen.height * 0.1f);

        // Up to the screen edge, or to the weapon icon where that is beside the text.
        float right = Screen.width - MobileMenuScale.InsetRightPixels;
        if (TouchInput.Exists && TouchInput.Instance.WeaponChanger != null)
        {
            Rect weapon = TouchInput.Instance.WeaponChanger.Boundary;
            if (weapon.xMin > Screen.width * 0.5f && weapon.yMin < Screen.height * 0.28f && weapon.yMax > Screen.height * 0.18f)
                right = Mathf.Min(right, weapon.xMin);
        }

        float room = right - gap - left - _objectiveText.Position.x;
        float width = _objectiveText.Rect.width;
        if (width > room)
            _objectiveText.Scale = new Vector2(_textScale, _textScale) * (room / width);
    }

    private MeshGUIText _gameModeText;
    private MeshGUITextFormat _objectiveText;
    private Animatable2DGroup _entireGroup;
    private float _textScale;
    private float _textHideTime;
    private float _textDisplayTime;
    private float _fadeInOutAnimTime;
    private bool _isDisplaying;

    private static string GAME_MODE_TITLE_SURFIX = "_";
    private static string OBJECTIVE_PREFIX = "> ";
    #endregion
}