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

        if (MobileMenuScale.Active)
        {
            // Follows the top bar, which slides in over this spot while paused.
            _entireGroup.Position = MobilePosition();

            // The weapon icon is back after the scope or a pause: drop the oldest lines that would run over it.
            int max = MobileMaxEventNum();
            if (_textGroup.Group.Count > max)
            {
                while (_textGroup.Group.Count > max) DequeueEvent();
                ResetTransform();
            }
        }
    }

    public void AddEventText(string subjective, TeamID subTeamId, string verb, string objective = "", TeamID objTeamId = TeamID.NONE)
    {
        if (_textGroup.Group.Count == 0)
        {
            UpdateNextRemoveEventTime();
        }
        while (ReachMaxEventNum())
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
        _textScale = 0.20f;
        _vertGapBetweenText = 5.0f;
        _horzGapBetweenText = 5.0f;
        _glowBlur = new MeshGUIQuad(HudTextures.WhiteBlur128);
        _glowBlur.Color = HudStyleUtility.GLOW_BLUR_BLUE_COLOR;
        _glowBlur.Name = "EventStreamHudGlow";
        _glowBlur.Depth = 1.0f;
        _textGroup = new Animatable2DGroup();
        _entireGroup = new Animatable2DGroup();
        _entireGroup.Group.Add(_textGroup);
        _entireGroup.Group.Add(_glowBlur);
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
        int max = MobileMenuScale.Active ? MobileMaxEventNum() : _maxEventNum;
        return _textGroup.Group.Count >= max && max > 0;
    }

    // ---------------------------------------------------------------------------------------------
    // Mobile: every line centred between the scoreboard and the ammo. (It used to grow down from 85% of
    // the height, so from the seventh line on it ran off the screen.)
    // ---------------------------------------------------------------------------------------------

    // The scoreboard is centred and its boxes end 16.5% of the height beside the middle, see MatchStatusHud.
    private static float MobileLeft { get { return Screen.width * 0.5f + Screen.height * 0.18f; } }

    // Left of three ammo digits, see AmmoHud.
    private static float MobileRight
    {
        get
        {
            float inset = Mathf.Max(MobileMenuScale.InsetLeftPixels, MobileMenuScale.InsetRightPixels);
            return Screen.width * 0.98f - inset - Screen.height * 0.165f;
        }
    }

    private static Vector2 MobilePosition()
    {
        float y = Screen.height * 0.035f;
        if (GlobalUIRibbon.Exists)
            y = Mathf.Max(y, (GlobalUIRibbon.Instance.GetHeight() + 8f) * MobileMenuScale.Scale);
        return new Vector2((MobileLeft + MobileRight) * 0.5f, y);
    }

    // As many lines as fit above the weapon icon, unless the widest possible line passes beside it.
    private int MobileMaxEventNum()
    {
        if (!TouchInput.Exists || TouchInput.Instance.WeaponChanger == null || !TouchInput.Instance.WeaponChanger.Enabled)
            return _maxEventNum;

        Rect weapon = TouchInput.Instance.WeaponChanger.Boundary;
        Vector2 position = MobilePosition();
        float halfWidth = Mathf.Min((MobileRight - MobileLeft) * 0.5f, Screen.height * 0.2f);
        if (weapon.yMax < position.y || weapon.xMin > position.x + halfWidth || weapon.xMax < position.x - halfWidth)
            return _maxEventNum;

        float lineHeight = Screen.height * 0.02f + _vertGapBetweenText;
        return Mathf.Clamp(Mathf.FloorToInt((weapon.yMin - position.y) / lineHeight), 3, _maxEventNum);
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

        SetTextStyleByTeamId(subjectiveText, subTeamId);
        SetTextStyleByTeamId(verbText, TeamID.NONE);
        SetTextStyleByTeamId(objectiveText, objTeamId);

        float xOffset = 0.0f;
        objectiveText.Position = Vector2.zero;
        objectiveText.Scale = Vector2.one * _textScale;
        xOffset -= (objectiveText.Rect.width + _horzGapBetweenText);
        verbText.Position = new Vector2(xOffset, 0.0f);
        verbText.Scale = Vector2.one * _textScale;
        xOffset -= (verbText.Rect.width + _horzGapBetweenText);
        subjectiveText.Position = new Vector2(xOffset, 0.0f);
        subjectiveText.Scale = Vector2.one * _textScale;

        Animatable2DGroup eventTextGroup = new Animatable2DGroup();
        eventTextGroup.Group.Add(subjectiveText);
        eventTextGroup.Group.Add(verbText);
        eventTextGroup.Group.Add(objectiveText);

        return eventTextGroup;
    }

    private void SetTextStyleByTeamId(MeshGUIText text, TeamID teamId)
    {
        HudStyleUtility.Instance.SetNoShadowStyle(text);
        switch (teamId)
        {
            case TeamID.RED:
                text.BitmapMeshText.ShadowColor = HudStyleUtility.DEFAULT_RED_COLOR;
                break;
            case TeamID.BLUE:
                text.BitmapMeshText.ShadowColor = HudStyleUtility.DEFAULT_BLUE_COLOR;
                break;
        }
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
        _entireGroup.Position = MobilePosition();
#elif UNITY_WEBGL
        _entireGroup.Position = (ApplicationDataManager.IsMobile)
            ? MobilePosition()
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
            ResetEventTextTransform(eventTextGroup, _textScale);
            float lineHeight = eventTextGroup.Rect.height;
            float x = 0.0f;
            if (MobileMenuScale.Active)
            {
                // Two long names shrink to fit; the line starts at its right end, so centring moves it right.
                float room = MobileRight - MobileLeft;
                if (eventTextGroup.Rect.width > room)
                    ResetEventTextTransform(eventTextGroup, _textScale * room / eventTextGroup.Rect.width);
                x = eventTextGroup.Rect.width * 0.5f;
            }
            eventTextGroup.Position = new Vector2(x,
                i * (lineHeight + _vertGapBetweenText));
            eventTextGroup.UpdateMeshGUIPosition();
        }
    }

    private void ResetEventTextTransform(Animatable2DGroup eventTextGroup, float textScale)
    {
        MeshGUIText subjectiveText = eventTextGroup.Group[0] as MeshGUIText;
        MeshGUIText verbText = eventTextGroup.Group[1] as MeshGUIText;
        MeshGUIText objectiveText = eventTextGroup.Group[2] as MeshGUIText;

        float xOffset = 0.0f;
        objectiveText.Position = Vector2.zero;
        objectiveText.Scale = Vector2.one * textScale;
        xOffset -= (objectiveText.Rect.width + _horzGapBetweenText);
        verbText.Position = new Vector2(xOffset, 0.0f);
        verbText.Scale = Vector2.one * textScale;
        verbText.BitmapMeshText.ShadowColor = new Color(1.0f, 1.0f, 1.0f, 0.0f);
        xOffset -= (verbText.Rect.width + _horzGapBetweenText);
        subjectiveText.Position = new Vector2(xOffset, 0.0f);
        subjectiveText.Scale = Vector2.one * textScale;
    }

    private void ResetBlurTransform()
    {
        float blurWidth = _textGroup.Rect.width * HudStyleUtility.BLUR_WIDTH_SCALE_FACTOR * 0.8f;
        float blurHeight = _textGroup.Rect.height * HudStyleUtility.BLUR_HEIGHT_SCALE_FACTOR;
        _glowBlur.Scale = new Vector2(blurWidth / HudTextures.WhiteBlur128.width,
            blurHeight / HudTextures.WhiteBlur128.height);
        float middle = MobileMenuScale.Active ? 0.0f : -_textGroup.Rect.width / 2;
        _glowBlur.Position = new Vector2(middle - blurWidth / 2,
            (_textGroup.Rect.height - blurHeight) / 2);
    }

    private Animatable2DGroup _textGroup;
    private Animatable2DGroup _entireGroup;
    private MeshGUIQuad _glowBlur;
    private float _textScale;
    private float _vertGapBetweenText;
    private float _horzGapBetweenText;
    private float _maxDisplayTime;
    private int _maxEventNum;
    private float _nextRemoveEventTime;
    #endregion
}