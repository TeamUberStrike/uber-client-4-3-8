using Cmune.Util;
using UberStrike.Realtime.Common;
using UnityEngine;

public class EventStreamHud : Singleton<EventStreamHud>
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

    public void Draw()
    {
        _entireGroup.Draw();
    }

    public void Update()
    {
        if (_textGroup.Group.Count > 0 && Time.time > _nextRemoveEventTime)
        {
            DequeueEvent();
            ResetTransform();
        }
    }

    public void AddEventText(string subjective, TeamID subTeamId, string verb, string objective = "", TeamID objTeamId = TeamID.NONE)
    {
        if (_textGroup.Group.Count == 0)
        {
            UpdateNextRemoveEventTime();
        }
        if (ReachMaxEventNum())
        {
            DequeueEvent();
        }

        Animatable2DGroup eventTextGroup = GenerateEventText(subjective, subTeamId, verb, objective, objTeamId);
        _textGroup.Group.Add(eventTextGroup);
        ResetTransform();
    }

    public void ClearAllEvents()
    {
        _textGroup.ClearAndFree();
        ResetTransform();
    }

    #region Private
    private EventStreamHud()
    {
        _maxEventNum = 8;
        _maxDisplayTime = 5.0f;
        // sizes: see TextScale, WordGap and LineGap (gaps at 1080p, scaled with the screen height)
        _glowBlur = new MeshGUIQuad(HudTextures.WhiteBlur128);
        _glowBlur.Color = HudStyleUtility.GLOW_BLUR_BLUE_COLOR;
        _glowBlur.Name = "EventStreamHudGlow";
        _glowBlur.Depth = 1.0f;
        _textGroup = new Animatable2DGroup();
        _entireGroup = new Animatable2DGroup();
        _entireGroup.Group.Add(_textGroup);
        // no glow box behind the lines (the Steam kill feed has none); _glowBlur is kept but not drawn
        Enabled = false;

        CmuneEventHandler.AddListener<OnSetPlayerTeamEvent>(OnTeamChange);
        CmuneEventHandler.AddListener<ScreenResolutionEvent>(OnScreenResolutionChange);
    }

    private void DequeueEvent()
    {
        _textGroup.RemoveAndFree(0);
        UpdateNextRemoveEventTime();
    }

    private bool ReachMaxEventNum()
    {
        return _textGroup.Group.Count == _maxEventNum && _maxEventNum > 0;
    }

    private void UpdateNextRemoveEventTime()
    {
        _nextRemoveEventTime = Time.time + _maxDisplayTime;
    }

    private Animatable2DGroup GenerateEventText(string subjective, TeamID subTeamId, string verb, string objective = "", TeamID objTeamId = TeamID.NONE)
    {
        MeshGUIText subjectiveText = new MeshGUIText(subjective, HudAssets.Instance.InterparkBitmapFont, TextAnchor.UpperRight);
        subjectiveText.NamePrefix = "EventStreamHud";
        MeshGUIText verbText = new MeshGUIText(verb, HudAssets.Instance.InterparkBitmapFont, TextAnchor.UpperRight);
        verbText.NamePrefix = "EventStreamHud";
        MeshGUIText objectiveText = new MeshGUIText(objective, HudAssets.Instance.InterparkBitmapFont, TextAnchor.UpperRight);
        objectiveText.NamePrefix = "EventStreamHud";

        SetTextStyle(verbText, VerbColor);
        if (verb.Length > 0)
        {
            SetNameStyle(subjectiveText, subjective, subTeamId);
            SetNameStyle(objectiveText, objective, objTeamId);
        }
        else
        {
            // a message line ("Aries joined the game"): only your own name in colour
            SetTextStyle(subjectiveText, IsLocalPlayer(subjective) ? LocalPlayerColor : VerbColor);
            SetTextStyle(objectiveText, VerbColor);
        }

        LayoutLine(subjectiveText, verbText, objectiveText);

        Animatable2DGroup eventTextGroup = new Animatable2DGroup();
        eventTextGroup.Group.Add(subjectiveText);
        eventTextGroup.Group.Add(verbText);
        eventTextGroup.Group.Add(objectiveText);

        return eventTextGroup;
    }

    // Steam (4.7.1) kill feed colours: you in green, the others in their team colour (red or blue);
    // in modes without teams everyone else is an enemy, so red. "killed" and messages in white.
    private static readonly Color LocalPlayerColor = new Color(140 / 255f, 228 / 255f, 120 / 255f);
    private static readonly Color BlueTeamColor = new Color(120 / 255f, 205 / 255f, 245 / 255f);
    private static readonly Color RedTeamColor = new Color(245 / 255f, 110 / 255f, 95 / 255f);
    private static readonly Color VerbColor = new Color(240 / 255f, 240 / 255f, 240 / 255f);
    private static readonly Color ShadowColor = new Color(0, 0, 0, 0.8f);

    private static void SetNameStyle(MeshGUIText text, string name, TeamID teamId)
    {
        Color color;
        if (IsLocalPlayer(name)) color = LocalPlayerColor;
        else if (teamId == TeamID.BLUE) color = BlueTeamColor;
        else color = RedTeamColor;
        SetTextStyle(text, color);
    }

    private static bool IsLocalPlayer(string name)
    {
        return GameState.HasCurrentPlayer && name == GameState.LocalCharacter.PlayerName;
    }

    // solid letters with a dark drop shadow down and to the right
    private static void SetTextStyle(MeshGUIText text, Color color)
    {
        HudStyleUtility.Instance.SetNoShadowStyle(text);
        text.Color = color;
        text.BitmapMeshText.ShadowColor = ShadowColor;
        text.BitmapMeshText.AlphaMin = 0.42f;
        text.BitmapMeshText.AlphaMax = 0.55f;
        text.BitmapMeshText.ShadowAlphaMin = 0.30f;
        text.BitmapMeshText.ShadowAlphaMax = 0.55f;
        text.BitmapMeshText.ShadowOffsetU = ShadowOffset.x;
        text.BitmapMeshText.ShadowOffsetV = ShadowOffset.y;
    }

    private static readonly Vector2 ShadowOffset = new Vector2(-0.006f, 0.006f);

    // HUD text already grows with the screen height (fixed world size under the HUD camera); the gaps are
    // screen pixels, so they are scaled here: 1 at 1080p, 2 at 4K. Phones keep the old sizes.
    private static float GapScale
    {
        get { return MobileMenuScale.Active ? 1f : Screen.height / 1080f; }
    }

    // 1.4x the old size, like the Steam feed next to ours on the same 4K screen
    private static float TextScale { get { return MobileMenuScale.Active ? 0.20f : 0.28f; } }

    // name, verb and name right-aligned with Steam's spacing between them
    private void LayoutLine(MeshGUIText subjectiveText, MeshGUIText verbText, MeshGUIText objectiveText)
    {
        float gap = (MobileMenuScale.Active ? 5f : WordGap) * GapScale;
        float xOffset = 0.0f;
        objectiveText.Position = Vector2.zero;
        objectiveText.Scale = Vector2.one * TextScale;
        if (objectiveText.Text.Length > 0) xOffset -= (objectiveText.Rect.width + gap);
        verbText.Position = new Vector2(xOffset, 0.0f);
        verbText.Scale = Vector2.one * TextScale;
        if (verbText.Text.Length > 0) xOffset -= (verbText.Rect.width + gap);
        subjectiveText.Position = new Vector2(xOffset, 0.0f);
        subjectiveText.Scale = Vector2.one * TextScale;
    }

    private void OnTeamChange(OnSetPlayerTeamEvent ev)
    {
        if (ev.TeamId == TeamID.RED)
        {
            _glowBlur.Color = HudStyleUtility.GLOW_BLUR_RED_COLOR;
        }
        else
        {
            _glowBlur.Color = HudStyleUtility.GLOW_BLUR_BLUE_COLOR;
        }
    }

    private void OnScreenResolutionChange(ScreenResolutionEvent ev)
    {
        ResetTransform();
    }

    private void ResetTransform()
    {
        ResetTextGroupTransform();
        ResetBlurTransform();
#if UNITY_ANDROID || UNITY_IPHONE
        _entireGroup.Position = new Vector2(Screen.width * 0.5f, Screen.height * 0.85f);
#elif UNITY_WEBGL
        _entireGroup.Position = (ApplicationDataManager.IsMobile)
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.85f)
            : new Vector2(Screen.width * 0.95f, Screen.height * 0.02f);
#else
        _entireGroup.Position = new Vector2(Screen.width * 0.95f, Screen.height * 0.02f);
#endif
    }

    private void ResetTextGroupTransform()
    {
        for (int i = 0; i < _textGroup.Group.Count; i++)
        {
            Animatable2DGroup eventTextGroup = _textGroup.Group[i] as Animatable2DGroup;
            ResetEventTextTransform(eventTextGroup);
            eventTextGroup.Position = new Vector2(0.0f,
                i * (eventTextGroup.Rect.height + LineGap * GapScale));
            eventTextGroup.UpdateMeshGUIPosition();
        }
    }

    private void ResetEventTextTransform(Animatable2DGroup eventTextGroup)
    {
        MeshGUIText subjectiveText = eventTextGroup.Group[0] as MeshGUIText;
        MeshGUIText verbText = eventTextGroup.Group[1] as MeshGUIText;
        MeshGUIText objectiveText = eventTextGroup.Group[2] as MeshGUIText;

        LayoutLine(subjectiveText, verbText, objectiveText);
    }

    private void ResetBlurTransform()
    {
        float blurWidth = _textGroup.Rect.width * HudStyleUtility.BLUR_WIDTH_SCALE_FACTOR * 0.8f;
        float blurHeight = _textGroup.Rect.height * HudStyleUtility.BLUR_HEIGHT_SCALE_FACTOR;
        _glowBlur.Scale = new Vector2(blurWidth / HudTextures.WhiteBlur128.width,
            blurHeight / HudTextures.WhiteBlur128.height);
        _glowBlur.Position = new Vector2((-blurWidth - _textGroup.Rect.width) / 2,
            (_textGroup.Rect.height - blurHeight) / 2);
    }

    private Animatable2DGroup _textGroup;
    private Animatable2DGroup _entireGroup;
    private MeshGUIQuad _glowBlur;
    private const float WordGap = 16.0f;
    private const float LineGap = 5.0f;
    private float _maxDisplayTime;
    private int _maxEventNum;
    private float _nextRemoveEventTime;
    #endregion
}