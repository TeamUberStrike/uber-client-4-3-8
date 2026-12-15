using System.Collections.Generic;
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
        if (UseGuiFeed)
        {
            if (Enabled) DrawGuiFeed();
        }
        else _entireGroup.Draw();
    }

    public void Update()
    {
        if (EventCount > 0 && Time.time > _nextRemoveEventTime)
        {
            DequeueEvent();
            ResetTransform();
        }
    }

    public void AddEventText(string subjective, TeamID subTeamId, string verb, string objective = "", TeamID objTeamId = TeamID.NONE)
    {
        if (EventCount == 0)
        {
            UpdateNextRemoveEventTime();
        }
        if (ReachMaxEventNum())
        {
            DequeueEvent();
        }

        if (UseGuiFeed)
        {
            _lines.Add(MakeLine(subjective, subTeamId, verb, objective, objTeamId));
            return;
        }

        Animatable2DGroup eventTextGroup
 = GenerateEventText(subjective, subTeamId, verb, objective, objTeamId);
        _textGroup.Group.Add(eventTextGroup);
        ResetTransform();
    }

    public void ClearAllEvents()
    {
        _lines.Clear();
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
        if (UseGuiFeed) _lines.RemoveAt(0);
        else _textGroup.RemoveAndFree(0);
        UpdateNextRemoveEventTime();
    }

    private bool ReachMaxEventNum()
    {
        return EventCount == _maxEventNum && _maxEventNum > 0;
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

        SetVerbStyle(verbText);
        if (verb.Length > 0)
        {
            SetNameStyle(subjectiveText, subjective, subTeamId);
            SetNameStyle(objectiveText, objective, objTeamId);
        }
        else
        {
            // a message line ("Aries joined the game"): only your own name in neon
            if (IsLocalPlayer(subjective)) SetNameStyle(subjectiveText, subjective, TeamID.NONE);
            else SetVerbStyle(subjectiveText);
            SetVerbStyle(objectiveText);
        }

        LayoutLine(subjectiveText, verbText, objectiveText);

        Animatable2DGroup eventTextGroup = new Animatable2DGroup();
        eventTextGroup.Group.Add(subjectiveText);
        eventTextGroup.Group.Add(verbText);
        eventTextGroup.Group.Add(objectiveText);

        return eventTextGroup;
    }

    // ---------------------------------------------------------------------------------------------
    // PC: the 4.7.1 (Steam) kill feed, drawn with the TrueType Interpark font so it stays sharp at every
    // resolution. Names in neon (a pale core with an outline in the team colour), the verb in white with a
    // dark drop shadow. Sizes are at 1080p and scale with the screen height. Phones keep the mesh text.
    // Not readonly: tuned with the local probe.
    // ---------------------------------------------------------------------------------------------
    private static float KilledWidth1080 = 70f;  // the font size is chosen so "killed" is this wide (Steam feed)
    private static float WordGap1080 = 16f;
    private static float LineGap1080 = 3f;
    private static float Glow1080 = 1.5f;        // soft outer glow of the names
    private static float GlowAlpha = 0.22f;
    private static float Rim1080 = 0.7f;         // solid inner outline of the names
    private static float Shadow1080 = 1.6f;
    private static string FontName = "Fonts/KillFeedMedium";
    private static Color GuiLocalCore = new Color(0.93f, 1f, 0.92f), GuiLocalRim = new Color(0.15f, 0.88f, 0.15f);
    private static Color GuiBlueCore = new Color(0.93f, 0.98f, 1f), GuiBlueRim = new Color(0.12f, 0.62f, 0.92f);
    private static Color GuiRedCore = new Color(1f, 0.93f, 0.92f), GuiRedRim = new Color(0.90f, 0.16f, 0.12f);
    private static Color GuiWhiteCore = Color.white, GuiWhiteRim = Color.white;
    private static float WhiteRim1080 = 0.15f;
    private static float WhiteGlow1080 = 1.3f;
    private static float WhiteGlowAlpha = 0.02f;
    private static Color GuiVerbCore = new Color(0.94f, 0.94f, 0.94f), GuiVerbShadow = new Color(0.10f, 0.10f, 0.10f, 0.85f);

    private struct FeedWord
    {
        public string Text;
        public bool Neon;
        public TeamID Team;
        public bool Local;
    }

    private readonly List<FeedWord[]> _lines = new List<FeedWord[]>();
    private GUIStyle _feedStyle;
    private string _feedFontName;
    private int _feedSizeFor;
    private float _feedSizeTarget;

    private static bool UseGuiFeed { get { return !MobileMenuScale.Active; } }

    private int EventCount { get { return UseGuiFeed ? _lines.Count : _textGroup.Group.Count; } }

    private static FeedWord[] MakeLine(string subjective, TeamID subTeamId, string verb, string objective, TeamID objTeamId)
    {
        bool kill = verb.Length > 0;
        return new[]
        {
            // a message line ("Aries joined the game"): only your own name in neon
            new FeedWord { Text = subjective, Neon = kill || IsLocalPlayer(subjective), Team = subTeamId, Local = IsLocalPlayer(subjective) },
            new FeedWord { Text = verb },
            new FeedWord { Text = objective, Neon = kill, Team = objTeamId, Local = IsLocalPlayer(objective) },
        };
    }

    private void DrawGuiFeed()
    {
        if (_feedStyle == null || _feedFontName != FontName)
        {
            _feedFontName = FontName;
            _feedStyle = new GUIStyle();
            _feedStyle.font = Resources.Load<Font>(FontName);
            _feedStyle.normal.textColor = Color.white;
            _feedStyle.alignment = TextAnchor.UpperLeft;
            _feedStyle.wordWrap = false;
            _feedStyle.clipping = TextClipping.Overflow;
            _feedStyle.richText = false;
        }
        float s = Screen.height / 1080f;
        if (_feedSizeFor != Screen.height || _feedSizeTarget != KilledWidth1080)
        {
            // font size from the width of "killed", so the feed has the Steam size whatever the font metrics
            _feedSizeFor = Screen.height;
            _feedSizeTarget = KilledWidth1080;
            _feedStyle.fontSize = 40;
            float w40 = _feedStyle.CalcSize(new GUIContent("killed")).x;
            _feedStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(40 * KilledWidth1080 * s / Mathf.Max(1f, w40)));
        }
        float gap = WordGap1080 * s;
        float shadow = Shadow1080 * s;
        float lineHeight = _feedStyle.CalcSize(new GUIContent("Ag")).y;
        float right = Screen.width * 0.95f - Screen.width * (1 - CameraRectController.Instance.Width) / 2;
        float y = Screen.height * 0.02f;
        Color previous = GUI.color;

        foreach (FeedWord[] line in _lines)
        {
            float total = 0;
            var widths = new float[line.Length];
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i].Text.Length == 0) continue;
                widths[i] = _feedStyle.CalcSize(new GUIContent(line[i].Text)).x;
                total += widths[i] + (total > 0 ? gap : 0);
            }
            float x = right - total;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i].Text.Length == 0) continue;
                var rect = new Rect(Mathf.Round(x), Mathf.Round(y), widths[i] + 4, lineHeight);
                DrawWord(line[i], rect, s, shadow);
                x += widths[i] + gap;
            }
            y += lineHeight + LineGap1080 * s;
        }
        GUI.color = previous;
    }

    private void DrawWord(FeedWord word, Rect rect, float s, float shadow)
    {
        if (word.Neon)
        {
            // neon: a soft glow, a solid rim, then the pale core. Without teams (deathmatch) every name is
            // white neon, a little bolder and brighter than the verb.
            bool white = word.Team == TeamID.NONE;
            Color rim = white ? GuiWhiteRim : word.Local ? GuiLocalRim : word.Team == TeamID.BLUE ? GuiBlueRim : GuiRedRim;
            float glow = (white ? WhiteGlow1080 : Glow1080) * s;
            float glowAlpha = white ? WhiteGlowAlpha : GlowAlpha;
            if (white) // white on a bright sky: the same dark drop shadow as the verb keeps it readable
            {
                GUI.color = GuiVerbShadow;
                GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), word.Text, _feedStyle);
            }
            DrawRing(word.Text, rect, new Color(rim.r, rim.g, rim.b, glowAlpha), glow, 16);
            DrawRing(word.Text, rect, new Color(rim.r, rim.g, rim.b, glowAlpha * 1.6f), glow * 0.6f, 12);
            DrawRing(word.Text, rect, rim, (white ? WhiteRim1080 : Rim1080) * s, 8);
            GUI.color = white ? GuiWhiteCore : word.Local ? GuiLocalCore : word.Team == TeamID.BLUE ? GuiBlueCore : GuiRedCore;
        }
        else
        {
            GUI.color = GuiVerbShadow;
            GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), word.Text, _feedStyle);
            GUI.color = GuiVerbCore;
        }
        GUI.Label(rect, word.Text, _feedStyle);
    }

    private void DrawRing(string text, Rect rect, Color color, float radius, int copies)
    {
        if (radius <= 0 || color.a <= 0) return;
        GUI.color = color;
        for (int i = 0; i < copies; i++)
        {
            float a = i * Mathf.PI * 2f / copies;
            GUI.Label(new Rect(rect.x + Mathf.Cos(a) * radius, rect.y + Mathf.Sin(a) * radius, rect.width, rect.height), text, _feedStyle);
        }
    }

    // Steam (4.7.1) kill feed: names in neon, a pale core with a crisp outline in the team colour (you green,
    // blue team blue, red team red; deathmatch: all white); the verb in white with a dark grey drop shadow.
    // Not readonly: tuned with the local probe.
    private static Color LocalCore = new Color(0.86f, 1f, 0.84f), LocalRim = new Color(0.25f, 0.85f, 0.25f);
    private static Color BlueCore = new Color(0.88f, 0.97f, 1f), BlueRim = new Color(0.2f, 0.68f, 0.95f);
    private static Color RedCore = new Color(1f, 0.88f, 0.86f), RedRim = new Color(0.92f, 0.22f, 0.18f);
    private static Color VerbCore = new Color(0.95f, 0.95f, 0.95f), VerbShadow = new Color(0.12f, 0.12f, 0.12f, 0.85f);
    private static Vector4 NameAlpha = new Vector4(0.52f, 0.58f, 0.36f, 0.44f); // core min/max, outline min/max
    private static Vector4 VerbAlpha = new Vector4(0.45f, 0.53f, 0.40f, 0.52f); // letters min/max, shadow min/max
    private static Vector2 VerbShadowOffset = new Vector2(-0.006f, 0.006f);

    private static void SetNameStyle(MeshGUIText text, string name, TeamID teamId)
    {
        if (IsLocalPlayer(name)) SetStyle(text, LocalCore, LocalRim, NameAlpha, Vector2.zero);
        else if (teamId == TeamID.BLUE) SetStyle(text, BlueCore, BlueRim, NameAlpha, Vector2.zero);
        else SetStyle(text, RedCore, RedRim, NameAlpha, Vector2.zero);
    }

    private static void SetVerbStyle(MeshGUIText text)
    {
        SetStyle(text, VerbCore, VerbShadow, VerbAlpha, VerbShadowOffset);
    }

    private static bool IsLocalPlayer(string name)
    {
        return GameState.HasCurrentPlayer && name == GameState.LocalCharacter.PlayerName;
    }

    // letters in "core"; "outer" is the outline (no offset) or the drop shadow (offset)
    private static void SetStyle(MeshGUIText text, Color core, Color outer, Vector4 alpha, Vector2 offset)
    {
        HudStyleUtility.Instance.SetNoShadowStyle(text);
        text.Color = core;
        text.BitmapMeshText.ShadowColor = outer;
        text.BitmapMeshText.AlphaMin = alpha.x;
        text.BitmapMeshText.AlphaMax = alpha.y;
        text.BitmapMeshText.ShadowAlphaMin = alpha.z;
        text.BitmapMeshText.ShadowAlphaMax = alpha.w;
        text.BitmapMeshText.ShadowOffsetU = offset.x;
        text.BitmapMeshText.ShadowOffsetV = offset.y;
    }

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