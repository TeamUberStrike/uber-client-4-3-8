using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>Settings of one set of crosshair lines (inner or outer), sizes in crosshair pixels (1080p).</summary>
public class CrosshairLines
{
    public bool Show;
    public float Opacity;
    public int Length;
    // "Unbound": the up/down lines have their own length.
    public bool VerticalScaling;
    public int VerticalLength;
    public int Thickness;
    public int Offset;
    public bool MovementError;
    public float MovementErrorMultiplier;
    public bool FiringError;
    public float FiringErrorMultiplier;

    public int VerticalLengthOrLength { get { return VerticalScaling ? VerticalLength : Length; } }
}

/// <summary>
/// One crosshair profile: a custom crosshair built from a center dot, inner and outer lines. The player keeps a list
/// of profiles (CrosshairProfiles) and plays with the selected one, unless the legacy UberStrike reticles are on.
/// </summary>
public class CrosshairSettings
{
    public const int MaxLength = 20;
    public const int MaxThickness = 10;
    public const int MaxInnerOffset = 20;
    public const int MaxOuterOffset = 40;
    public const int MaxOutlineThickness = 6;
    public const int MaxCenterDotThickness = 6;
    public const float MaxErrorMultiplier = 3f;
    public const int MaxNameLength = 40;

    public static readonly string[] ColorNames = { "White", "Green", "Yellow Green", "Green Yellow", "Yellow", "Cyan", "Pink", "Red", "Custom" };
    public static readonly Color[] ColorValues =
    {
        new Color32(0xff, 0xff, 0xff, 0xff),
        new Color32(0x00, 0xff, 0x00, 0xff),
        new Color32(0x7f, 0xff, 0x00, 0xff),
        new Color32(0xdf, 0xff, 0x00, 0xff),
        new Color32(0xff, 0xff, 0x00, 0xff),
        new Color32(0x00, 0xff, 0xff, 0xff),
        new Color32(0xff, 0x00, 0xff, 0xff),
        new Color32(0xff, 0x00, 0x00, 0xff),
    };

    public string Name = "Primary";
    public bool HitColors;
    public Color Color;
    // The color was typed as hex ("Custom" in the list) instead of picked from the list.
    public bool CustomColor;
    public bool Outlines;
    public float OutlineOpacity;
    public int OutlineThickness;
    public bool CenterDot;
    public float CenterDotOpacity;
    public int CenterDotThickness;
    // Off: a shot pushes the lines out to the spread distance from the center (lines further out than that don't move).
    // On: the spread is added on top of the line offset, so every line with firing error moves.
    public bool OverrideFiringErrorOffset;
    // Off: shotguns keep their UberStrike reticle (it shows the pellet spread). On: every weapon uses this crosshair.
    public bool OverrideAllPrimary;
    public CrosshairLines Inner = new CrosshairLines();
    public CrosshairLines Outer = new CrosshairLines();

    /// <summary>The selected profile of the player.</summary>
    public static CrosshairSettings Current { get { return CrosshairProfiles.Current; } }

    /// <summary>The legacy UberStrike reticles instead of the custom crosshair (for all profiles).</summary>
    public bool Legacy
    {
        get { return CrosshairProfiles.Legacy; }
        set { CrosshairProfiles.Legacy = value; }
    }

    public CrosshairSettings()
    {
        ResetDefaults();
    }

    /// <summary>Default look; keeps the name.</summary>
    public void ResetDefaults()
    {
        HitColors = true;
        Color = Color.white;
        CustomColor = false;
        Outlines = true;
        OutlineOpacity = 0.5f;
        OutlineThickness = 1;
        CenterDot = false;
        CenterDotOpacity = 1f;
        CenterDotThickness = 2;
        OverrideFiringErrorOffset = true;
        OverrideAllPrimary = false;
        // Same defaults as Valorant, so its crosshair codes (which leave defaults out) come out right here.
        SetLines(Inner, true, 0.8f, 6, 2, 3, false, 1f, true, 1f);
        SetLines(Outer, true, 0.35f, 2, 2, 10, true, 1f, true, 1f);
    }

    private static void SetLines(CrosshairLines l, bool show, float opacity, int length, int thickness, int offset,
        bool movementError, float movementMultiplier, bool firingError, float firingMultiplier)
    {
        l.Show = show;
        l.Opacity = opacity;
        l.Length = length;
        l.VerticalScaling = false;
        l.VerticalLength = length;
        l.Thickness = thickness;
        l.Offset = offset;
        l.MovementError = movementError;
        l.MovementErrorMultiplier = movementMultiplier;
        l.FiringError = firingError;
        l.FiringErrorMultiplier = firingMultiplier;
    }

    /// <summary>Writes all profiles to the prefs if anything changed since the last save.</summary>
    public void Save()
    {
        CrosshairProfiles.Save();
    }

    /// <summary>Index in ColorNames: a preset, or the last entry ("Custom").</summary>
    public int ColorIndex
    {
        get
        {
            if (!CustomColor)
            {
                string hex = ToHex(Color);
                for (int i = 0; i < ColorValues.Length; i++)
                    if (ToHex(ColorValues[i]) == hex) return i;
            }
            return ColorNames.Length - 1;
        }
    }

    // ---- Share codes, in Valorant's format: "0;P;" then key;value pairs of the primary crosshair, defaults left out.

    /// <summary>The share code of this crosshair, e.g. "0;P;h;0;0t;3;0l;2;0o;0;0a;1;0f;0;1b;0".</summary>
    public string ToCode()
    {
        CrosshairSettings d = new CrosshairSettings();
        List<string> t = new List<string>();
        t.Add("0");
        t.Add("P");
        int color = ColorIndex;
        if (color != d.ColorIndex) Code(t, "c", color.ToString(CultureInfo.InvariantCulture));
        if (color == ColorNames.Length - 1) Code(t, "u", ToHex(Color) + "FF");
        Code(t, "h", Outlines, d.Outlines);
        Code(t, "t", OutlineThickness, d.OutlineThickness);
        Code(t, "o", OutlineOpacity, d.OutlineOpacity);
        Code(t, "d", CenterDot, d.CenterDot);
        Code(t, "z", CenterDotThickness, d.CenterDotThickness);
        Code(t, "a", CenterDotOpacity, d.CenterDotOpacity);
        Code(t, "f", OverrideFiringErrorOffset, d.OverrideFiringErrorOffset);
        Code(t, "m", OverrideAllPrimary, d.OverrideAllPrimary);
        // UberStrike only (Valorant has no hit colors).
        Code(t, "k", HitColors, d.HitColors);
        CodeLines(t, "0", Inner, d.Inner);
        CodeLines(t, "1", Outer, d.Outer);
        return string.Join(";", t.ToArray());
    }

    private static void CodeLines(List<string> t, string p, CrosshairLines l, CrosshairLines d)
    {
        Code(t, p + "b", l.Show, d.Show);
        Code(t, p + "t", l.Thickness, d.Thickness);
        Code(t, p + "l", l.Length, d.Length);
        Code(t, p + "v", l.VerticalLength, d.VerticalLength);
        Code(t, p + "g", l.VerticalScaling, d.VerticalScaling);
        Code(t, p + "o", l.Offset, d.Offset);
        Code(t, p + "a", l.Opacity, d.Opacity);
        Code(t, p + "m", l.MovementError, d.MovementError);
        Code(t, p + "s", l.MovementErrorMultiplier, d.MovementErrorMultiplier);
        Code(t, p + "f", l.FiringError, d.FiringError);
        Code(t, p + "e", l.FiringErrorMultiplier, d.FiringErrorMultiplier);
    }

    private static void Code(List<string> t, string key, string value) { t.Add(key); t.Add(value); }
    private static void Code(List<string> t, string key, bool value, bool d) { if (value != d) Code(t, key, value ? "1" : "0"); }
    private static void Code(List<string> t, string key, int value, int d) { if (value != d) Code(t, key, value.ToString(CultureInfo.InvariantCulture)); }
    private static void Code(List<string> t, string key, float value, float d) { if (Mathf.Abs(value - d) > 0.0005f) Code(t, key, value.ToString("0.###", CultureInfo.InvariantCulture)); }

    /// <summary>
    /// Reads a share code (ours or Valorant's). Only the primary crosshair ("P") is used; ADS/sniper sections and
    /// unknown keys are skipped. Returns null if the text isn't a crosshair code.
    /// </summary>
    public static CrosshairSettings FromCode(string code)
    {
        if (string.IsNullOrEmpty(code)) return null;
        string[] t = code.Trim().Split(';');
        if (t[0].Trim() != "0") return null;

        CrosshairSettings s = new CrosshairSettings();
        int color = 0;
        Color custom = Color.white;
        bool hasCustom = false;
        string section = string.Empty;
        int i = 1;
        while (i < t.Length)
        {
            string key = t[i].Trim();
            if (key.Length == 1 && char.IsUpper(key[0]))
            {
                section = key;
                i++;
                continue;
            }
            if (i + 1 >= t.Length) return null;
            string value = t[i + 1].Trim();
            i += 2;
            if (section != "P") continue;
            if (key == "c") color = CodeInt(value, 0, 0, ColorNames.Length - 1);
            else if (key == "u") hasCustom = value.Length >= 6 && TryParseHex(value.Substring(0, 6), out custom);
            else if (key.Length == 2 && (key[0] == '0' || key[0] == '1')) s.CodeLineKey(key[0] == '0' ? s.Inner : s.Outer, key[1], value, key[0] == '0' ? MaxInnerOffset : MaxOuterOffset);
            else s.CodeKey(key, value);
        }

        if (color < ColorValues.Length)
        {
            s.Color = ColorValues[color];
            s.CustomColor = false;
        }
        else
        {
            s.Color = hasCustom ? custom : Color.white;
            s.CustomColor = true;
        }
        return s;
    }

    private void CodeKey(string key, string value)
    {
        switch (key)
        {
            case "h": Outlines = value == "1"; break;
            case "t": OutlineThickness = CodeInt(value, OutlineThickness, 1, MaxOutlineThickness); break;
            case "o": OutlineOpacity = CodeFloat(value, OutlineOpacity, 0f, 1f); break;
            case "d": CenterDot = value == "1"; break;
            case "z": CenterDotThickness = CodeInt(value, CenterDotThickness, 1, MaxCenterDotThickness); break;
            case "a": CenterDotOpacity = CodeFloat(value, CenterDotOpacity, 0f, 1f); break;
            case "f": OverrideFiringErrorOffset = value == "1"; break;
            case "m": OverrideAllPrimary = value == "1"; break;
            case "k": HitColors = value == "1"; break;
        }
    }

    private void CodeLineKey(CrosshairLines l, char key, string value, int maxOffset)
    {
        switch (key)
        {
            case 'b': l.Show = value == "1"; break;
            case 't': l.Thickness = CodeInt(value, l.Thickness, 0, MaxThickness); break;
            case 'l': l.Length = CodeInt(value, l.Length, 0, MaxLength); break;
            case 'v': l.VerticalLength = CodeInt(value, l.VerticalLength, 0, MaxLength); break;
            case 'g': l.VerticalScaling = value == "1"; break;
            case 'o': l.Offset = CodeInt(value, l.Offset, 0, maxOffset); break;
            case 'a': l.Opacity = CodeFloat(value, l.Opacity, 0f, 1f); break;
            case 'm': l.MovementError = value == "1"; break;
            case 's': l.MovementErrorMultiplier = CodeFloat(value, l.MovementErrorMultiplier, 0f, MaxErrorMultiplier); break;
            case 'f': l.FiringError = value == "1"; break;
            case 'e': l.FiringErrorMultiplier = CodeFloat(value, l.FiringErrorMultiplier, 0f, MaxErrorMultiplier); break;
        }
    }

    // Whole numbers; a decimal value (Valorant allows some) is rounded.
    private static int CodeInt(string value, int fallback, int min, int max)
    {
        float f;
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return fallback;
        return Mathf.Clamp(Mathf.RoundToInt(f), min, max);
    }

    private static float CodeFloat(string value, float fallback, float min, float max)
    {
        float f;
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return fallback;
        return Mathf.Clamp(f, min, max);
    }

    public CrosshairSettings Clone()
    {
        CrosshairSettings copy = new CrosshairSettings();
        copy.Load(Serialize());
        return copy;
    }

    public static string ToHex(Color c)
    {
        Color32 c32 = c;
        return c32.r.ToString("X2") + c32.g.ToString("X2") + c32.b.ToString("X2");
    }

    /// <summary>Parses "RRGGBB" (with or without #). Returns false for anything else.</summary>
    public static bool TryParseHex(string text, out Color color)
    {
        color = Color.white;
        if (text == null) return false;
        text = text.Trim().TrimStart('#');
        int value;
        if (text.Length != 6 || !int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
            return false;
        color = new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
        return true;
    }

    /// <summary>Names can't hold the separators of the saved text.</summary>
    public static string CleanName(string name)
    {
        if (name == null) return string.Empty;
        StringBuilder sb = new StringBuilder();
        foreach (char c in name)
            if (c != ';' && c != '=' && c != '\n' && c != '\r' && c != '|') sb.Append(c);
        string clean = sb.ToString().Trim();
        return clean.Length > MaxNameLength ? clean.Substring(0, MaxNameLength) : clean;
    }

    /// <summary>The profile as saved in the prefs: key=value pairs.</summary>
    public string Serialize()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("name=").Append(CleanName(Name)).Append(';');
        Put(sb, "hit", HitColors);
        sb.Append("color=").Append(ToHex(Color)).Append(';');
        Put(sb, "colorCustom", CustomColor);
        Put(sb, "outline", Outlines);
        Put(sb, "outlineOpacity", OutlineOpacity);
        Put(sb, "outlineThickness", OutlineThickness);
        Put(sb, "dot", CenterDot);
        Put(sb, "dotOpacity", CenterDotOpacity);
        Put(sb, "dotThickness", CenterDotThickness);
        Put(sb, "fireOffset", OverrideFiringErrorOffset);
        Put(sb, "allPrimary", OverrideAllPrimary);
        PutLines(sb, "inner", Inner);
        PutLines(sb, "outer", Outer);
        return sb.ToString();
    }

    private static void PutLines(StringBuilder sb, string p, CrosshairLines l)
    {
        Put(sb, p + "Show", l.Show);
        Put(sb, p + "Opacity", l.Opacity);
        Put(sb, p + "Length", l.Length);
        Put(sb, p + "VScale", l.VerticalScaling);
        Put(sb, p + "VLength", l.VerticalLength);
        Put(sb, p + "Thickness", l.Thickness);
        Put(sb, p + "Offset", l.Offset);
        Put(sb, p + "Move", l.MovementError);
        Put(sb, p + "MoveMul", l.MovementErrorMultiplier);
        Put(sb, p + "Fire", l.FiringError);
        Put(sb, p + "FireMul", l.FiringErrorMultiplier);
    }

    private static void Put(StringBuilder sb, string key, bool value) { sb.Append(key).Append('=').Append(value ? '1' : '0').Append(';'); }
    private static void Put(StringBuilder sb, string key, int value) { sb.Append(key).Append('=').Append(value.ToString(CultureInfo.InvariantCulture)).Append(';'); }
    private static void Put(StringBuilder sb, string key, float value) { sb.Append(key).Append('=').Append(value.ToString("0.###", CultureInfo.InvariantCulture)).Append(';'); }

    public static Dictionary<string, string> Parse(string text)
    {
        Dictionary<string, string> v = new Dictionary<string, string>();
        if (string.IsNullOrEmpty(text)) return v;
        foreach (string part in text.Split(';'))
        {
            int eq = part.IndexOf('=');
            if (eq > 0) v[part.Substring(0, eq).Trim()] = part.Substring(eq + 1).Trim();
        }
        return v;
    }

    /// <summary>Reads a profile; values that are missing or broken keep their current value.</summary>
    public void Load(string text)
    {
        Dictionary<string, string> v = Parse(text);
        string name;
        if (v.TryGetValue("name", out name) && CleanName(name).Length > 0) Name = CleanName(name);
        HitColors = Get(v, "hit", HitColors);
        string hex;
        Color color;
        if (v.TryGetValue("color", out hex) && TryParseHex(hex, out color)) Color = color;
        CustomColor = Get(v, "colorCustom", false);
        if (!CustomColor && ColorIndex == ColorNames.Length - 1) CustomColor = true;
        Outlines = Get(v, "outline", Outlines);
        OutlineOpacity = Get(v, "outlineOpacity", OutlineOpacity, 0f, 1f);
        OutlineThickness = Get(v, "outlineThickness", OutlineThickness, 1, MaxOutlineThickness);
        CenterDot = Get(v, "dot", CenterDot);
        CenterDotOpacity = Get(v, "dotOpacity", CenterDotOpacity, 0f, 1f);
        CenterDotThickness = Get(v, "dotThickness", CenterDotThickness, 1, MaxCenterDotThickness);
        OverrideFiringErrorOffset = Get(v, "fireOffset", OverrideFiringErrorOffset);
        OverrideAllPrimary = Get(v, "allPrimary", OverrideAllPrimary);
        GetLines(v, "inner", Inner, MaxInnerOffset);
        GetLines(v, "outer", Outer, MaxOuterOffset);
    }

    private static void GetLines(Dictionary<string, string> v, string p, CrosshairLines l, int maxOffset)
    {
        l.Show = Get(v, p + "Show", l.Show);
        l.Opacity = Get(v, p + "Opacity", l.Opacity, 0f, 1f);
        l.Length = Get(v, p + "Length", l.Length, 0, MaxLength);
        l.VerticalScaling = Get(v, p + "VScale", l.VerticalScaling);
        l.VerticalLength = Get(v, p + "VLength", l.VerticalLength, 0, MaxLength);
        l.Thickness = Get(v, p + "Thickness", l.Thickness, 0, MaxThickness);
        l.Offset = Get(v, p + "Offset", l.Offset, 0, maxOffset);
        l.MovementError = Get(v, p + "Move", l.MovementError);
        l.MovementErrorMultiplier = Get(v, p + "MoveMul", l.MovementErrorMultiplier, 0f, MaxErrorMultiplier);
        l.FiringError = Get(v, p + "Fire", l.FiringError);
        l.FiringErrorMultiplier = Get(v, p + "FireMul", l.FiringErrorMultiplier, 0f, MaxErrorMultiplier);
    }

    public static bool Get(Dictionary<string, string> v, string key, bool fallback)
    {
        string s;
        return v.TryGetValue(key, out s) ? s == "1" : fallback;
    }

    public static int Get(Dictionary<string, string> v, string key, int fallback, int min, int max)
    {
        string s;
        int value;
        return v.TryGetValue(key, out s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? Mathf.Clamp(value, min, max) : fallback;
    }

    private static float Get(Dictionary<string, string> v, string key, float fallback, float min, float max)
    {
        string s;
        float value;
        return v.TryGetValue(key, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? Mathf.Clamp(value, min, max) : fallback;
    }
}

/// <summary>
/// The player's crosshair profiles, the selected one and the legacy switch. Saved in CmunePrefs.Key.Options_Crosshair:
/// a first line "selected=N;legacy=0|1;", then one profile per line.
/// </summary>
public static class CrosshairProfiles
{
    public const int MaxProfiles = 15;

    private static List<CrosshairSettings> _profiles;
    private static int _selected;
    private static bool _legacy;
    private static string _saved;

    public static List<CrosshairSettings> All { get { Ensure(); return _profiles; } }

    public static int SelectedIndex
    {
        get { Ensure(); return _selected; }
        set { Ensure(); _selected = Mathf.Clamp(value, 0, _profiles.Count - 1); }
    }

    public static CrosshairSettings Current { get { Ensure(); return _profiles[_selected]; } }

    public static bool Legacy
    {
        get { Ensure(); return _legacy; }
        set { Ensure(); _legacy = value; }
    }

    public static string[] Names
    {
        get
        {
            Ensure();
            string[] names = new string[_profiles.Count];
            for (int i = 0; i < names.Length; i++) names[i] = _profiles[i].Name;
            return names;
        }
    }

    public static bool CanAdd { get { return All.Count < MaxProfiles; } }
    public static bool CanDelete { get { return All.Count > 1; } }

    /// <summary>A copy of the selected profile, selected.</summary>
    public static void Duplicate()
    {
        if (!CanAdd) return;
        CrosshairSettings copy = Current.Clone();
        copy.Name = UniqueName(Current.Name);
        _profiles.Insert(_selected + 1, copy);
        _selected++;
    }

    public static void DeleteCurrent()
    {
        if (!CanDelete) return;
        _profiles.RemoveAt(_selected);
        _selected = Mathf.Clamp(_selected, 0, _profiles.Count - 1);
    }

    public static void RenameCurrent(string name)
    {
        name = CrosshairSettings.CleanName(name);
        if (name.Length > 0) Current.Name = name;
    }

    /// <summary>Share code of the selected profile.</summary>
    public static string ExportCurrent()
    {
        return Current.ToCode();
    }

    /// <summary>A new profile with the default crosshair, selected. False when all slots are used.</summary>
    public static bool CreateNew()
    {
        if (!CanAdd) return false;
        CrosshairSettings p = new CrosshairSettings();
        p.Name = UniqueName("New Crosshair");
        _profiles.Add(p);
        _selected = _profiles.Count - 1;
        return true;
    }

    /// <summary>Adds the crosshair in a share code and selects it. False if the text isn't a crosshair code (or no slot is free).</summary>
    public static bool Import(string code)
    {
        Ensure();
        if (!CanAdd) return false;
        CrosshairSettings imported = CrosshairSettings.FromCode(code);
        if (imported == null) return false;
        imported.Name = UniqueName("Imported Crosshair " + DateTime.Now.ToString("MM-dd-yyyy HH:mm:ss", CultureInfo.InvariantCulture));
        _profiles.Add(imported);
        _selected = _profiles.Count - 1;
        return true;
    }

    private static string UniqueName(string name)
    {
        string baseName = CrosshairSettings.CleanName(name);
        if (baseName.Length == 0) baseName = "Crosshair";
        bool taken = false;
        foreach (CrosshairSettings p in _profiles)
            if (p.Name == baseName) taken = true;
        if (!taken) return baseName;
        for (int n = 2; ; n++)
        {
            string candidate = baseName + " " + n;
            if (candidate.Length > CrosshairSettings.MaxNameLength)
                candidate = baseName.Substring(0, CrosshairSettings.MaxNameLength - (" " + n).Length) + " " + n;
            bool used = false;
            foreach (CrosshairSettings p in _profiles)
                if (p.Name == candidate) used = true;
            if (!used) return candidate;
        }
    }

    public static void Save()
    {
        Ensure();
        string text = Serialize();
        if (text == _saved) return;
        _saved = text;
        CmunePrefs.WriteKey(CmunePrefs.Key.Options_Crosshair, text);
    }

    private static string Serialize()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("selected=").Append(_selected.ToString(CultureInfo.InvariantCulture)).Append(";legacy=").Append(_legacy ? '1' : '0').Append(';');
        foreach (CrosshairSettings p in _profiles)
            sb.Append('\n').Append(p.Serialize());
        return sb.ToString();
    }

    private static void Ensure()
    {
        if (_profiles != null) return;
        _profiles = new List<CrosshairSettings>();
        string text = CmunePrefs.ReadKey(CmunePrefs.Key.Options_Crosshair, string.Empty);
        string[] lines = text.Split('\n');
        Dictionary<string, string> header = CrosshairSettings.Parse(lines[0]);
        if (header.ContainsKey("selected"))
        {
            _legacy = CrosshairSettings.Get(header, "legacy", false);
            for (int i = 1; i < lines.Length && _profiles.Count < MaxProfiles; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                CrosshairSettings p = new CrosshairSettings();
                p.Load(lines[i]);
                _profiles.Add(p);
            }
            if (_profiles.Count == 0) _profiles.Add(new CrosshairSettings());
            _selected = CrosshairSettings.Get(header, "selected", 0, 0, _profiles.Count - 1);
        }
        else
        {
            // First start, or the single-crosshair format of the first test build.
            CrosshairSettings p = new CrosshairSettings();
            if (text.Length > 0)
            {
                p.Load(text);
                _legacy = CrosshairSettings.Get(CrosshairSettings.Parse(text), "legacy", false);
            }
            _profiles.Add(p);
            _selected = 0;
        }
        _saved = Serialize();
    }
}
