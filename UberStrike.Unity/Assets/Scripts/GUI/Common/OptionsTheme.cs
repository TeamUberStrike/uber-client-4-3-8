using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Look of the Options panel: dark rounded controls with one accent color (#509dc7). The fonts stay the
/// ones of the BlueStonez styles; only backgrounds, borders and text colors change. All textures are made
/// in code (rounded rects with anti-aliased edges, drawn as 9-slices), so no new art assets are needed.
/// </summary>
public static class OptionsTheme
{
    public static readonly Color Accent = new Color32(0x50, 0x9d, 0xc7, 0xff);

    private static readonly Color WindowBg = new Color32(0x17, 0x19, 0x1c, 0xff);
    private static readonly Color WindowBorder = new Color32(0x2e, 0x33, 0x38, 0xff);
    private static readonly Color FieldBg = new Color32(0x0e, 0x10, 0x12, 0xff);
    private static readonly Color FieldBorder = new Color32(0x30, 0x35, 0x3a, 0xff);
    private static readonly Color PillBg = new Color32(0x2a, 0x2e, 0x32, 0xff);
    private static readonly Color PillBorder = new Color32(0x3c, 0x42, 0x48, 0xff);
    private static readonly Color GroupLine = new Color32(0x4b, 0x52, 0x59, 0xff);
    private static readonly Color Tick = new Color32(0x3a, 0x40, 0x46, 0xff);
    private static readonly Color Text = new Color32(0xe4, 0xe8, 0xec, 0xff);
    private static readonly Color TextDim = new Color32(0xa9, 0xb1, 0xb9, 0xff);

    private static Color AccentTint { get { return Color.Lerp(FieldBg, Accent, 0.30f); } }
    private static Color AccentHover { get { return Color.Lerp(Accent, Color.white, 0.18f); } }
    private static Color AccentDark { get { return Color.Lerp(FieldBg, Accent, 0.55f); } }

    private static bool _built;
    private static Texture2D _white, _track, _thumb, _thumbHover, _box, _boxOn, _check, _pill, _pillOn, _pillHover;
    private static Texture2D _radio, _radioOn;
    private static Texture2D _arrow;
    private static GUIStyle _window, _header, _tab, _content, _group, _groupTitle, _label, _labelSmall, _labelLarge, _button, _choice;
    private static GUIStyle _warning, _countdown, _sliderHit, _thumbStyle, _toggleText;
    private static GUIStyle _trackSliced, _boxSliced, _boxOnSliced, _pillSliced, _pillOnSliced, _pillHoverSliced;
    private static GUIStyle _fieldMultiline;
    private static GUIStyle _field, _valueText, _rowLabel, _fieldSliced, _previewLightSliced, _previewDarkSliced;
    private static GUISkin _skin;

    // Text styles and the original (1x) font of each, for SetScale.
    private static GUIStyle[] _textStyles;
    private static Font[] _baseFonts;
    private static float _fontScale = -1f;
    private static int _fontGeneration = -1;

    /// <summary>
    /// Desktop scale for a panel of the given size (menu units): the same share of the screen at every resolution
    /// (1.5x at 1080p, 2x at 1440p, 3x at 4K), never wider than the screen. Rounded so only a few font sizes are made.
    /// </summary>
    public static float DesktopScale(float width, float height)
    {
        float s = Mathf.Min(Screen.height / 720f, Screen.width * 0.94f / width, Screen.height * 0.94f / height);
        return Mathf.Max(1f, Mathf.Round(s * 20f) / 20f);
    }

    /// <summary>
    /// Call once per frame before drawing, with the scale the panel is drawn at: the text styles get fonts whose
    /// glyphs are rendered at that size (CrispMenuFonts), so the text is sharp instead of a stretched 1x bitmap.
    /// </summary>
    public static void SetScale(float scale)
    {
        Build();
        if (scale == _fontScale && CrispMenuFonts.Generation == _fontGeneration) return;
        // Making a copy can rebuild the shared glyph atlas, which outdates the copies made before it: repeat until stable.
        for (int tries = 0; tries < 3; tries++)
        {
            int generation = CrispMenuFonts.Generation;
            for (int i = 0; i < _textStyles.Length; i++)
                _textStyles[i].font = CrispMenuFonts.For(_baseFonts[i], scale);
            if (generation == CrispMenuFonts.Generation) break;
        }
        _fontScale = scale;
        _fontGeneration = CrispMenuFonts.Generation;
    }

    /// <summary>Space between the window edge and its contents, the same on every side.</summary>
    public const float Margin = 16f;
    /// <summary>Height of a tab, and of the buttons at the bottom of the window.</summary>
    public const float TabHeight = 22f;

    /// <summary>Thin line across the window, under the tabs.</summary>
    public static void Divider(Rect rect)
    {
        Build();
        if (Event.current.type != EventType.Repaint) return;
        Color prev = GUI.color;
        GUI.color = WindowBorder * new Color(1, 1, 1, prev.a);
        GUI.DrawTexture(rect, _white);
        GUI.color = prev;
    }

    /// <summary>
    /// Enable Legacy HUD (General tab): the panels get the original grey 4.3 styles (BlueStonez) instead of the
    /// blue/black ones. Same layout, only the look changes.
    /// </summary>
    public static bool Legacy { get { return ApplicationDataManager.ApplicationOptions.LegacyHud; } }

    public static GUIStyle Window { get { Build(); return Legacy ? Sharp(BlueStonez.window_standard_grey38) : _window; } }
    public static GUIStyle Header { get { Build(); return Legacy ? Sharp(BlueStonez.tab_strip) : _header; } }
    public static GUIStyle Tab { get { Build(); return Legacy ? Sharp(BlueStonez.tab_medium) : _tab; } }
    public static GUIStyle Content { get { Build(); return _content; } }
    public static GUIStyle Group { get { Build(); return Legacy ? Sharp(BlueStonez.group_grey81) : _group; } }
    public static GUIStyle GroupTitle { get { Build(); return Legacy ? Sharp(BlueStonez.label_group_interparkbold_18pt) : _groupTitle; } }
    public static GUIStyle Label { get { Build(); return Legacy ? Sharp(BlueStonez.label_interparkbold_11pt_left) : _label; } }
    public static GUIStyle LabelSmall { get { Build(); return Legacy ? Sharp(BlueStonez.label_interparkmed_10pt_left) : _labelSmall; } }
    public static GUIStyle LabelLarge { get { Build(); return Legacy ? Sharp(BlueStonez.label_interparkbold_16pt_left) : _labelLarge; } }
    public static GUIStyle Button { get { Build(); return Legacy ? LegacyButton : _button; } }
    public static GUIStyle Choice { get { Build(); return Legacy ? Sharp(BlueStonez.tab_medium) : _choice; } }
    // The old grey button with the tab text size, so "Reset Defaults" fits the bottom buttons. The font is taken again
    // on every call (CrispMenuFonts swaps it when the glyph atlas is rebuilt).
    private static GUIStyle _legacyButton;
    private static GUIStyle LegacyButton
    {
        get
        {
            if (_legacyButton == null)
            {
                _legacyButton = new GUIStyle(BlueStonez.button);
                _legacyButton.fontSize = BlueStonez.tab_medium.fontSize;
                _legacyButton.fontStyle = BlueStonez.tab_medium.fontStyle;
                _legacyButton.fixedWidth = 0;
                _legacyButton.fixedHeight = 0;
                _legacyButton.padding = new RectOffset(2, 2, 0, 0);
            }
            _legacyButton.font = SharpFont(BlueStonez.tab_medium.font);
            return _legacyButton;
        }
    }
    // Sharp copies of the old styles for the legacy look: the skin styles only get fonts for the menu scale, but the
    // panels are drawn bigger (their own scale, see SetScale), which would stretch the letters. Each copy gets a font
    // rendered at the panel scale, taken again on every call (it is replaced when the glyph atlas is rebuilt).
    private static readonly Dictionary<GUIStyle, GUIStyle> _sharp = new Dictionary<GUIStyle, GUIStyle>();

    public static GUIStyle Sharp(GUIStyle source)
    {
        if (source == null) return null;
        GUIStyle copy;
        if (!_sharp.TryGetValue(source, out copy))
        {
            copy = new GUIStyle(source);
            _sharp[source] = copy;
        }
        copy.font = SharpFont(source.font != null ? source.font : BlueStonez.Skin.font);
        return copy;
    }

    private static Font SharpFont(Font font)
    {
        return CrispMenuFonts.For(font, _fontScale > 0f ? _fontScale : 1f);
    }

    public static GUIStyle Warning { get { Build(); return _warning; } }
    public static GUIStyle Countdown { get { Build(); return _countdown; } }
    /// <summary>Text field (and value box) look: dark field, accent border while typing.</summary>
    public static GUIStyle Field { get { Build(); return Legacy ? Sharp(BlueStonez.textField) : _field; } }
    /// <summary>Label for a settings row: vertically centered in its rect.</summary>
    public static GUIStyle RowLabel { get { Build(); return _rowLabel; } }
    /// <summary>Main text color and the dimmer one (descriptions, values), for panels that recolor their own styles.</summary>
    public static Color TextColor { get { return Text; } }
    public static Color TextDimColor { get { return TextDim; } }

    /// <summary>Two buttons side by side; the one matching the value is lit. Returns the new value.</summary>
    public static bool OnOff(Rect rect, bool value, string onText, string offText)
    {
        Build();
        float w = Mathf.Floor((rect.width - 4) * 0.5f);
        bool on = GUI.Toggle(new Rect(rect.x, rect.y, w, rect.height), value, onText, Choice);
        bool off = GUI.Toggle(new Rect(rect.xMax - w, rect.y, w, rect.height), !value, offText, Choice);
        if (!value && on) return true;
        if (value && off) return false;
        return value;
    }

    /// <summary>A square of color to pick; the picked one has an accent frame. Returns true when clicked.</summary>
    public static bool Swatch(Rect rect, Color color, bool selected)
    {
        Build();
        if (Event.current.type == EventType.Repaint)
        {
            Color prev = GUI.color;
            float a = (GUI.enabled ? 1f : 0.45f) * prev.a;
            float frame = selected ? 2f : 1f;
            Color frameColor = selected ? Accent : PillBorder;
            GUI.color = new Color(frameColor.r, frameColor.g, frameColor.b, a);
            GUI.DrawTexture(new Rect(rect.x - frame, rect.y - frame, rect.width + 2 * frame, rect.height + 2 * frame), _white);
            GUI.color = new Color(color.r, color.g, color.b, a);
            GUI.DrawTexture(rect, _white);
            GUI.color = prev;
        }
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    /// <summary>A number shown in a dark box, like a field.</summary>
    public static void ValueBox(Rect rect, string text)
    {
        Build();
        Color prev = GUI.color;
        GUI.color = new Color(1, 1, 1, (GUI.enabled ? 1f : 0.45f) * prev.a);
        DrawSliced(rect, _fieldSliced);
        GUI.color = prev;
        GUI.Label(rect, text, _valueText);
    }

    /// <summary>Background of the crosshair preview: a light wall or a dark one.</summary>
    public static void PreviewBackground(Rect rect, bool light)
    {
        Build();
        DrawSliced(rect, light ? _previewLightSliced : _previewDarkSliced);
    }

    /// <summary>Thin line of the settings tree (sub-settings hang off their parent).</summary>
    public static void TreeLine(Rect rect)
    {
        Build();
        if (Event.current.type != EventType.Repaint) return;
        Color prev = GUI.color;
        GUI.color = new Color(GroupLine.r, GroupLine.g, GroupLine.b, (GUI.enabled ? 1f : 0.5f) * prev.a);
        GUI.DrawTexture(rect, _white);
        GUI.color = prev;
    }

    /// <summary>Light 1-unit line (dividers next to titles and between buttons).</summary>
    public static void Rule(Rect rect)
    {
        Build();
        if (Event.current.type != EventType.Repaint) return;
        Color prev = GUI.color;
        GUI.color = new Color(Text.r, Text.g, Text.b, (GUI.enabled ? 0.85f : 0.4f) * prev.a);
        GUI.DrawTexture(rect, _white);
        GUI.color = prev;
    }

    /// <summary>Multi-line text box (paste a code), text from the top left.</summary>
    public static GUIStyle FieldMultiline { get { Build(); return Legacy ? Sharp(BlueStonez.textArea) : _fieldMultiline; } }

    private static readonly Color TrashRed = new Color32(0xf0, 0x6b, 0x7c, 0xff);
    private static readonly Dictionary<int, Texture2D> _trash = new Dictionary<int, Texture2D>();

    /// <summary>Square button with a red trash can (delete). Returns true when clicked.</summary>
    public static bool TrashButton(Rect rect)
    {
        Build();
        bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
        Color prev = GUI.color;
        GUI.color = new Color(1, 1, 1, (GUI.enabled ? 1f : 0.4f) * prev.a);
        DrawSliced(rect, hover ? _pillHoverSliced : _pillSliced);
        if (Event.current.type == EventType.Repaint)
        {
            // Made at the screen size of the button, so the icon is sharp at every scale.
            float scale = Mathf.Max(1f, GUI.matrix.m00);
            int px = Mathf.RoundToInt(16 * scale);
            float size = px / scale;
            GUI.DrawTexture(new Rect(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, size), Trash(px));
        }
        GUI.color = prev;
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private static Texture2D Trash(int px)
    {
        Texture2D tex;
        if (_trash.TryGetValue(px, out tex) && tex != null) return tex;
        tex = new Texture2D(px, px, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        float k = 24f / px;
        for (int y = 0; y < px; y++)
        {
            for (int x = 0; x < px; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                        if (InTrash((x + (sx + 0.5f) / 4f) * k, (px - 1 - y + (sy + 0.5f) / 4f) * k)) hits++;
                tex.SetPixel(x, y, new Color(TrashRed.r, TrashRed.g, TrashRed.b, hits / 16f));
            }
        }
        tex.Apply();
        _trash[px] = tex;
        return tex;
    }

    // Trash can outline on a 24 x 24 grid, y going down: handle, lid, open body with round bottom corners, two bars.
    private static bool InTrash(float x, float y)
    {
        if (x >= 9f && x <= 15f && y >= 2.5f && y <= 4.5f) return true;
        if (x >= 4f && x <= 20f && y >= 4.5f && y <= 6.3f) return true;
        if (InBottomRounded(x, y, 5.8f, 6f, 18.2f, 21f, 2.2f) && !InBottomRounded(x, y, 7.6f, 6f, 16.4f, 19.2f, 0.6f)) return true;
        if (y >= 9f && y <= 16.8f && ((x >= 9.3f && x <= 10.7f) || (x >= 13.3f && x <= 14.7f))) return true;
        return false;
    }

    private static bool InBottomRounded(float x, float y, float x0, float y0, float x1, float y1, float r)
    {
        if (x < x0 || x > x1 || y < y0 || y > y1) return false;
        if (y <= y1 - r) return true;
        float cx = Mathf.Clamp(x, x0 + r, x1 - r);
        float dx = x - cx, dy = y - (y1 - r);
        return dx * dx + dy * dy <= r * r;
    }

    private const float DropdownRow = 20f;
    private static string _ddId, _ddPickedId;

    // A drop-down list is open (Esc closes it, not the panel).
    public static bool IsDropDownOpen
    {
        get { return _ddId != null; }
    }
    private static Rect _ddList;
    private static string[] _ddItems;
    private static int _ddSelected, _ddPicked = -1;

    /// <summary>
    /// A button showing the picked item; a click opens the list, which DropdownOverlay draws over everything.
    /// <paramref name="toPanel"/>: where this rect's coordinate space starts in the panel (the space DropdownInput and
    /// DropdownOverlay run in). Returns the picked index.
    /// </summary>
    public static int Dropdown(string id, Rect rect, Vector2 toPanel, float panelHeight, string[] items, int selected)
    {
        Build();
        if (_ddPickedId == id)
        {
            if (_ddPicked >= 0 && _ddPicked < items.Length && _ddPicked != selected)
            {
                selected = _ddPicked;
                GUI.changed = true;
            }
            _ddPickedId = null;
            _ddPicked = -1;
        }
        bool open = _ddId == id;
        bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
        Color prev = GUI.color;
        GUI.color = new Color(1, 1, 1, (GUI.enabled ? 1f : 0.45f) * prev.a);
        DrawSliced(rect, open ? _pillOnSliced : hover ? _pillHoverSliced : _pillSliced);
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTexture(new Rect(rect.xMax - 18, Mathf.Round(rect.center.y - 3), 10, 6), _arrow);
        GUI.color = prev;
        GUI.Label(new Rect(rect.x + 8, rect.y, rect.width - 30, rect.height), selected >= 0 && selected < items.Length ? items[selected] : string.Empty, _rowLabel);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            if (open)
            {
                _ddId = null;
            }
            else
            {
                _ddId = id;
                _ddItems = items;
                _ddSelected = selected;
                float h = items.Length * DropdownRow + 4;
                Rect list = new Rect(rect.x + toPanel.x, rect.yMax + toPanel.y + 2, rect.width, h);
                if (list.yMax > panelHeight - 4) list.y = rect.y + toPanel.y - 2 - h;
                _ddList = list;
            }
        }
        return selected;
    }

    public static void CloseDropdown()
    {
        _ddId = null;
    }

    /// <summary>Call first in the panel: while a list is open, a click picks an item or just closes it.</summary>
    public static void DropdownInput()
    {
        if (_ddId == null) return;
        Event e = Event.current;
        if (e.type == EventType.MouseDown)
        {
            if (_ddList.Contains(e.mousePosition))
            {
                int i = Mathf.FloorToInt((e.mousePosition.y - _ddList.y - 2) / DropdownRow);
                if (i >= 0 && i < _ddItems.Length)
                {
                    _ddPicked = i;
                    _ddPickedId = _ddId;
                }
            }
            _ddId = null;
            e.Use();
        }
        else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            _ddId = null;
            e.Use();
        }
    }

    /// <summary>Call last in the panel: the open list, over everything else.</summary>
    public static void DropdownOverlay()
    {
        if (_ddId == null || Event.current.type != EventType.Repaint) return;
        Build();
        DrawSliced(_ddList, _fieldSliced);
        for (int i = 0; i < _ddItems.Length; i++)
        {
            Rect row = new Rect(_ddList.x + 2, _ddList.y + 2 + i * DropdownRow, _ddList.width - 4, DropdownRow);
            if (i == _ddSelected)
                DrawSliced(row, _pillOnSliced);
            else if (row.Contains(Event.current.mousePosition))
                DrawSliced(row, _pillHoverSliced);
            GUI.Label(new Rect(row.x + 6, row.y, row.width - 8, row.height), _ddItems[i], _rowLabel);
        }
    }

    // Small triangle pointing down, anti-aliased.
    private static Texture2D Arrow(int w, int h, Color c)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        for (int y = 0; y < h; y++)
        {
            float half = (y + 0.5f) / h * w * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float d = half - Mathf.Abs(x + 0.5f - w * 0.5f);
                tex.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(d + 0.5f)));
            }
        }
        tex.Apply();
        return tex;
    }

    /// <summary>Round button: a dark circle, accent ring and dot when on. Returns the new value (toggles on click).</summary>
    public static bool RadioButton(Rect rect, bool value)
    {
        Build();
        Rect circle = new Rect(Mathf.Round(rect.center.x - 7f), Mathf.Round(rect.center.y - 7f), 14f, 14f);
        Color prev = GUI.color;
        GUI.color = new Color(1, 1, 1, (GUI.enabled ? 1f : 0.45f) * prev.a);
        GUI.DrawTexture(circle, value ? _radioOn : _radio);
        GUI.color = prev;
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            return !value;
        return value;
    }

    /// <summary>A list to pick one item from: a round mark and the text per row, the picked row highlighted.</summary>
    public static int RadioList(Rect rect, int selected, string[] items, float rowHeight)
    {
        Build();
        if (Legacy)
            return GUI.SelectionGrid(new Rect(rect.x, rect.y, rect.width, items.Length * rowHeight), selected, items, 1, Sharp(BlueStonez.radiobutton));
        int result = selected;
        Color prev = GUI.color;
        float a = (GUI.enabled ? 1f : 0.45f) * prev.a;
        for (int i = 0; i < items.Length; i++)
        {
            Rect row = new Rect(rect.x, rect.y + i * rowHeight, rect.width, rowHeight);
            bool on = i == selected;
            bool hover = GUI.enabled && row.Contains(Event.current.mousePosition);
            GUI.color = new Color(1, 1, 1, a);
            if (on || hover)
                DrawSliced(new Rect(row.x, row.y + 1f, row.width, row.height - 2f), on ? _pillOnSliced : _pillHoverSliced);
            GUI.DrawTexture(new Rect(row.x + 5f, Mathf.Round(row.center.y - 6f), 12f, 12f), on ? _radioOn : _radio);
            _toggleText.normal.textColor = on || hover ? Text : TextDim;
            GUI.Label(new Rect(row.x + 24f, row.y, row.width - 28f, row.height), items[i], _toggleText);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                result = i;
        }
        GUI.color = prev;
        return result;
    }

    /// <summary>BlueStonez skin with themed scrollbars, for the panel's scroll views.</summary>
    public static GUISkin Skin { get { Build(); return Legacy ? BlueStonez.Skin : _skin; } }

    /// <summary>Slider: dark rounded track with ticks, accent fill up to the value, accent thumb.</summary>
    public static float Slider(Rect rect, float value, float min, float max)
    {
        Build();
        if (Legacy)
            return GUI.HorizontalSlider(new Rect(rect.x, rect.y + 2f, rect.width, 30f), value, min, max, BlueStonez.horizontalSlider, BlueStonez.horizontalSliderThumb);
        Color prev = GUI.color;
        float a = GUI.enabled ? 1f : 0.45f;
        float cy = rect.y + 8f;
        Rect track = new Rect(rect.x, cy - 5f, rect.width, 10f);
        float t = max > min ? Mathf.Clamp01((value - min) / (max - min)) : 0f;
        float thumbX = track.x + 5f + t * (track.width - 10f);

        GUI.color = new Color(1, 1, 1, a * prev.a);
        DrawSliced(track, _trackSliced);
        GUI.color = new Color(Tick.r, Tick.g, Tick.b, a * prev.a);
        int ticks = Mathf.Clamp(Mathf.RoundToInt(track.width / 11f), 2, 40);
        for (int i = 1; i < ticks; i++)
        {
            float x = Mathf.Round(track.x + 5f + (track.width - 10f) * i / ticks);
            GUI.DrawTexture(new Rect(x, cy + 2f, 1f, 2f), _white);
        }
        GUI.color = new Color(1, 1, 1, a * prev.a);
        if (thumbX - track.x > 3f)
        {
            GUI.color = new Color(Accent.r, Accent.g, Accent.b, a * prev.a);
            GUI.DrawTexture(new Rect(track.x + 2f, cy - 1.5f, thumbX - track.x - 2f, 3f), _white);
            GUI.color = new Color(1, 1, 1, a * prev.a);
        }

        float result = GUI.HorizontalSlider(new Rect(rect.x, cy - 8f, rect.width, 16f), value, min, max, _sliderHit, _thumbStyle);
        GUI.color = prev;
        return result;
    }

    /// <summary>Checkbox: a dark rounded box (accent border and check mark when on) with the text in a pill.</summary>
    public static bool Toggle(Rect rect, bool value, string text)
    {
        Build();
        if (Legacy)
        {
            // The old checkbox: with text, the box and the grey bar behind the text; without, only the box.
            if (string.IsNullOrEmpty(text))
                return GUI.Toggle(new Rect(rect.x, rect.y, 17f, 17f), value, GUIContent.none, BlueStonez.toggle);
            return GUI.Toggle(new Rect(rect.x, rect.y, Mathf.Max(rect.width, BlueStonez.toggle.CalcSize(new GUIContent(text)).x + 4f), Mathf.Min(rect.height, 20f)), value, text, Sharp(BlueStonez.toggle));
        }
        Color prev = GUI.color;
        float a = GUI.enabled ? 1f : 0.45f;
        float rowH = Mathf.Min(rect.height, 24f);
        float cy = rect.y + rowH * 0.5f;
        Rect box = new Rect(rect.x, Mathf.Round(cy - 9f), 18f, 18f);
        bool hasText = !string.IsNullOrEmpty(text);
        float pillW = hasText ? Mathf.Max(60f, _toggleText.CalcSize(new GUIContent(text)).x + 18f) : 0f;
        Rect pill = new Rect(box.xMax + 3f, box.y, pillW, 18f);
        Rect hit = new Rect(rect.x, box.y, hasText ? pill.xMax - rect.x : 18f, 18f);
        bool hover = GUI.enabled && hit.Contains(Event.current.mousePosition);

        GUI.color = new Color(1, 1, 1, a * prev.a);
        DrawSliced(box, value ? _boxOnSliced : _boxSliced);
        if (value) GUI.DrawTexture(box, _check);
        if (hasText)
        {
            DrawSliced(pill, value ? _pillOnSliced : (hover ? _pillHoverSliced : _pillSliced));
            _toggleText.normal.textColor = value || hover ? Text : TextDim;
            GUI.Label(new Rect(pill.x + 9f, pill.y, pill.width - 12f, pill.height), text, _toggleText);
        }
        GUI.color = prev;

        if (GUI.Button(hit, GUIContent.none, GUIStyle.none))
            return !value;
        return value;
    }

    private static void Build()
    {
        if (_built) return;
        _built = true;

        _white = Solid(Color.white);
        _track = Rounded(12, 12, 1f, FieldBg, FieldBorder, 1f);
        _thumb = Rounded(12, 16, 3f, Accent, AccentHover, 1f);
        _thumbHover = Rounded(12, 16, 3f, AccentHover, Color.white, 1f);
        _box = Rounded(18, 18, 3f, FieldBg, PillBorder, 1f);
        _boxOn = Rounded(18, 18, 3f, AccentTint, Accent, 1.5f);
        _check = Check(18, Accent);
        _pill = Rounded(16, 16, 3f, PillBg, PillBorder, 1f);
        _pillHover = Rounded(16, 16, 3f, Color.Lerp(PillBg, Accent, 0.12f), Color.Lerp(PillBorder, Accent, 0.5f), 1f);
        _pillOn = Rounded(16, 16, 3f, AccentTint, Accent, 1.5f);
        _radio = Circle(18, FieldBg, PillBorder, Color.clear);
        _radioOn = Circle(18, AccentTint, Accent, Accent);

        _window = Restyle(BlueStonez.window_standard_grey38, Rounded(16, 16, 5f, WindowBg, WindowBorder, 1f), 6);
        // The window is the only box: title, tabs and content sit directly on it.
        _content = new GUIStyle();

        _header = new GUIStyle(BlueStonez.tab_strip);
        SetBackground(_header, null, 0);
        _header.padding = new RectOffset(0, 0, 0, 0);
        _header.margin = new RectOffset(0, 0, 0, 0);
        _header.alignment = TextAnchor.MiddleLeft;
        _header.contentOffset = Vector2.zero;
        _header.fixedWidth = 0;
        _header.fixedHeight = 0;
        _header.overflow = new RectOffset(0, 0, 0, 0);
        _header.wordWrap = false;
        SetTextColor(_header, Text);

        _tab = new GUIStyle(BlueStonez.tab_medium);
        SetBackground(_tab, null, 3);
        _tab.hover.background = Bar(Color.Lerp(WindowBg, Accent, 0.12f), WindowBg, 0);
        _tab.active.background = Bar(Color.Lerp(WindowBg, Accent, 0.22f), WindowBg, 0);
        _tab.onNormal.background = _tab.onHover.background = _tab.onActive.background = Bar(Color.Lerp(WindowBg, Accent, 0.28f), Accent, 2);
        // Cells side by side without gaps, so a cell is exactly width / count (TabWidth).
        _tab.margin = new RectOffset(0, 0, 0, 0);
        _tab.normal.textColor = TextDim;
        _tab.hover.textColor = _tab.active.textColor = Text;
        _tab.onNormal.textColor = _tab.onHover.textColor = _tab.onActive.textColor = Color.white;

        _group = Restyle(BlueStonez.group_grey81, Rounded(16, 16, 4f, Color.clear, GroupLine, 1f), 5);

        _groupTitle = new GUIStyle(BlueStonez.label_group_interparkbold_18pt);
        SetTextColor(_groupTitle, Text);
        // Background in the window color, so the title cuts the frame line.
        SetBackground(_groupTitle, Solid(WindowBg), 0);
        _groupTitle.padding = new RectOffset(5, 5, _groupTitle.padding.top, _groupTitle.padding.bottom);

        _label = new GUIStyle(BlueStonez.label_interparkbold_11pt_left);
        SetTextColor(_label, Text);
        _labelSmall = new GUIStyle(BlueStonez.label_interparkmed_10pt_left);
        SetTextColor(_labelSmall, Color.Lerp(TextDim, Text, 0.5f));
        _labelLarge = new GUIStyle(BlueStonez.label_interparkbold_16pt_left);
        SetTextColor(_labelLarge, Text);

        _button = new GUIStyle(BlueStonez.button);
        SetBackground(_button, Rounded(16, 16, 4f, AccentDark, Accent, 1f), 5);
        _button.hover.background = Rounded(16, 16, 4f, Color.Lerp(AccentDark, Accent, 0.45f), AccentHover, 1f);
        _button.active.background = Rounded(16, 16, 4f, Color.Lerp(FieldBg, Accent, 0.4f), Accent, 1f);
        SetTextColor(_button, Color.white);
        // Same text and size as a tab.
        _button.font = _tab.font;
        _button.fontSize = _tab.fontSize;
        _button.fontStyle = _tab.fontStyle;
        _button.alignment = TextAnchor.MiddleCenter;
        _button.padding = new RectOffset(2, 2, 0, 0);
        _button.margin = new RectOffset(0, 0, 0, 0);
        _button.overflow = new RectOffset(0, 0, 0, 0);
        _button.fixedWidth = 0;
        _button.fixedHeight = 0;

        _choice = new GUIStyle(BlueStonez.tab_medium);
        SetBackground(_choice, Rounded(16, 16, 3f, PillBg, PillBorder, 1f), 4);
        _choice.hover.background = _pillHover;
        _choice.onNormal.background = _choice.onHover.background = _choice.onActive.background = _pillOn;
        _choice.normal.textColor = TextDim;
        _choice.hover.textColor = _choice.active.textColor = Text;
        _choice.onNormal.textColor = _choice.onHover.textColor = _choice.onActive.textColor = Color.white;
        _choice.margin = new RectOffset(2, 2, 0, 0);

        _warning = new GUIStyle(BlueStonez.label_interparkmed_11pt);
        _countdown = new GUIStyle(BlueStonez.label_interparkbold_48pt);
        SetTextColor(_countdown, Text);

        _trackSliced = Sliced(_track, 3);
        _boxSliced = Sliced(_box, 5);
        _boxOnSliced = Sliced(_boxOn, 5);
        _pillSliced = Sliced(_pill, 5);
        _pillOnSliced = Sliced(_pillOn, 5);
        _pillHoverSliced = Sliced(_pillHover, 5);

        _sliderHit = new GUIStyle();
        _sliderHit.fixedHeight = 16;
        _thumbStyle = new GUIStyle();
        _thumbStyle.normal.background = _thumb;
        _thumbStyle.hover.background = _thumbStyle.active.background = _thumbHover;
        _thumbStyle.fixedWidth = 12;
        _thumbStyle.fixedHeight = 16;
        _thumbStyle.border = new RectOffset(4, 4, 4, 4);

        _toggleText = new GUIStyle(BlueStonez.label_interparkbold_11pt_left);
        _toggleText.alignment = TextAnchor.MiddleLeft;
        _toggleText.padding = new RectOffset(0, 0, 0, 0);
        _toggleText.margin = new RectOffset(0, 0, 0, 0);
        _toggleText.clipping = TextClipping.Clip;

        _rowLabel = new GUIStyle(_toggleText);
        SetTextColor(_rowLabel, Text);

        Texture2D field = Rounded(16, 16, 3f, FieldBg, FieldBorder, 1f);
        _fieldSliced = Sliced(field, 4);
        _valueText = new GUIStyle(_toggleText);
        _valueText.alignment = TextAnchor.MiddleCenter;
        SetTextColor(_valueText, Text);
        _field = new GUIStyle(_valueText);
        SetBackground(_field, field, 4);
        _field.focused.background = _field.onFocused.background = Rounded(16, 16, 3f, FieldBg, Accent, 1f);
        _field.padding = new RectOffset(4, 4, 0, 0);
        _fieldMultiline = new GUIStyle(_field);
        _fieldMultiline.alignment = TextAnchor.UpperLeft;
        _fieldMultiline.wordWrap = true;
        _fieldMultiline.padding = new RectOffset(8, 8, 6, 6);
        _previewLightSliced = Sliced(Rounded(16, 16, 4f, new Color32(0x8c, 0x88, 0x80, 0xff), WindowBorder, 1f), 5);
        _previewDarkSliced = Sliced(Rounded(16, 16, 4f, new Color32(0x0b, 0x0c, 0x0e, 0xff), WindowBorder, 1f), 5);
        _arrow = Arrow(10, 6, Text);

        _textStyles = new GUIStyle[] { _header, _tab, _groupTitle, _label, _labelSmall, _labelLarge, _button, _choice, _warning, _countdown, _toggleText, _rowLabel, _valueText, _field, _fieldMultiline };
        _baseFonts = new Font[_textStyles.Length];
        for (int i = 0; i < _textStyles.Length; i++)
            _baseFonts[i] = CrispMenuFonts.OriginalOf(_textStyles[i].font != null ? _textStyles[i].font : BlueStonez.Skin.font);

        _skin = Object.Instantiate(BlueStonez.Skin);
        _skin.name = "OptionsTheme";
        _skin.verticalScrollbar = Scrollbar(_skin.verticalScrollbar, true);
        _skin.verticalScrollbarThumb = ScrollThumb(_skin.verticalScrollbarThumb, true);
        _skin.horizontalScrollbar = Scrollbar(_skin.horizontalScrollbar, false);
        _skin.horizontalScrollbarThumb = ScrollThumb(_skin.horizontalScrollbarThumb, false);
        // No arrow buttons, just the thin bar.
        _skin.verticalScrollbarUpButton = NoButton(_skin.verticalScrollbarUpButton);
        _skin.verticalScrollbarDownButton = NoButton(_skin.verticalScrollbarDownButton);
        _skin.horizontalScrollbarLeftButton = NoButton(_skin.horizontalScrollbarLeftButton);
        _skin.horizontalScrollbarRightButton = NoButton(_skin.horizontalScrollbarRightButton);
    }

    // A style that only draws a texture as a 9-slice (corners kept, middle stretched).
    private static GUIStyle Sliced(Texture2D tex, int border)
    {
        GUIStyle s = new GUIStyle();
        s.normal.background = tex;
        s.border = new RectOffset(border, border, border, border);
        return s;
    }

    private static void DrawSliced(Rect rect, GUIStyle style)
    {
        if (Event.current.type == EventType.Repaint)
            style.Draw(rect, GUIContent.none, false, false, false, false);
    }

    private static GUIStyle Scrollbar(GUIStyle source, bool vertical)
    {
        GUIStyle s = new GUIStyle(source);
        SetBackground(s, Rounded(10, 10, 4.5f, FieldBg, FieldBorder, 1f), 5);
        if (vertical) s.fixedWidth = 10; else s.fixedHeight = 10;
        s.padding = new RectOffset(1, 1, 1, 1);
        return s;
    }

    private static GUIStyle NoButton(GUIStyle source)
    {
        GUIStyle s = new GUIStyle(source);
        SetBackground(s, null, 0);
        s.fixedWidth = 0;
        s.fixedHeight = 0;
        s.padding = new RectOffset(0, 0, 0, 0);
        s.margin = new RectOffset(0, 0, 0, 0);
        s.overflow = new RectOffset(0, 0, 0, 0);
        return s;
    }

    private static GUIStyle ScrollThumb(GUIStyle source, bool vertical)
    {
        GUIStyle s = new GUIStyle(source);
        // Same colors as the buttons: blue fill, light blue edge, lighter while hovered or dragged.
        SetBackground(s, Rounded(8, 8, 3.5f, AccentDark, Accent, 1f), 4);
        s.hover.background = s.active.background = Rounded(8, 8, 3.5f, Color.Lerp(AccentDark, Accent, 0.45f), AccentHover, 1f);
        if (vertical) s.fixedWidth = 8; else s.fixedHeight = 8;
        return s;
    }

    private static GUIStyle Restyle(GUIStyle source, Texture2D background, int border)
    {
        GUIStyle s = new GUIStyle(source);
        SetBackground(s, background, border);
        return s;
    }

    private static void SetBackground(GUIStyle s, Texture2D tex, int border)
    {
        s.normal.background = s.hover.background = s.active.background = s.focused.background = tex;
        s.onNormal.background = s.onHover.background = s.onActive.background = s.onFocused.background = tex;
        s.border = new RectOffset(border, border, border, border);
    }

    private static void SetTextColor(GUIStyle s, Color c)
    {
        s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = c;
        s.onNormal.textColor = s.onHover.textColor = s.onActive.textColor = s.onFocused.textColor = c;
    }

    private static Texture2D NewTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    private static Texture2D Solid(Color c)
    {
        Texture2D tex = NewTexture(1, 1);
        tex.SetPixel(0, 0, c);
        tex.Apply();
        return tex;
    }

    // Distance from p to a rounded rect (0,0)-(w,h) with corner radius r; negative inside.
    private static float RoundedDistance(float px, float py, float w, float h, float r)
    {
        float qx = Mathf.Abs(px - w * 0.5f) - (w * 0.5f - r);
        float qy = Mathf.Abs(py - h * 0.5f) - (h * 0.5f - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    // Rounded rect with a border, anti-aliased edges.
    private static Texture2D Rounded(int w, int h, float r, Color fill, Color border, float borderWidth)
    {
        Texture2D tex = NewTexture(w, h);
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = RoundedDistance(x + 0.5f, y + 0.5f, w, h, r);
                float outer = Mathf.Clamp01(0.5f - d);
                float inner = Mathf.Clamp01(0.5f - (d + borderWidth));
                Color c = Color.Lerp(border, fill, borderWidth > 0f ? inner : 1f);
                c.a *= outer;
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Tab background: a solid color with an accent bar at the bottom (height in pixels, 0 = none).
    private static Texture2D Bar(Color fill, Color bar, int barHeight)
    {
        Texture2D tex = NewTexture(4, 8);
        Color[] px = new Color[4 * 8];
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 4; x++)
                px[y * 4 + x] = y < barHeight ? bar : fill;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Check mark drawn as two thick anti-aliased line segments.
    private static Texture2D Check(int size, Color color)
    {
        Texture2D tex = NewTexture(size, size);
        Color[] px = new Color[size * size];
        Vector2 a = new Vector2(size * 0.26f, size * 0.52f);
        Vector2 b = new Vector2(size * 0.43f, size * 0.30f);
        Vector2 c = new Vector2(size * 0.76f, size * 0.72f);
        float half = size * 0.085f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Min(SegmentDistance(p, a, b), SegmentDistance(p, b, c)) - half;
                Color col = color;
                col.a = Mathf.Clamp01(0.5f - d);
                px[y * size + x] = col;
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    // Radio button: a circle with a border and an optional dot.
    private static Texture2D Circle(int size, Color fill, Color border, Color dot)
    {
        Texture2D tex = NewTexture(size, size);
        Color[] px = new Color[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float outer = Mathf.Clamp01(r - d + 0.5f);
                float inner = Mathf.Clamp01(r - 1.5f - d + 0.5f);
                float dotA = Mathf.Clamp01(r * 0.45f - d + 0.5f) * dot.a;
                Color c = Color.Lerp(border, fill, inner);
                c = Color.Lerp(c, new Color(dot.r, dot.g, dot.b, 1f), dotA);
                c.a = outer;
                px[y * size + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
