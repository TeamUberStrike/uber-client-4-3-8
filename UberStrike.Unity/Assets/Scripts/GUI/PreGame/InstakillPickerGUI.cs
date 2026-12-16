using Cmune.DataCenter.Common.Entities;
using UberStrike.Core.Types;
using UnityEngine;

// Instakill join screen: "CHOOSE ONE SNIPER" (in place of the loadout panel). One row per lance with an HD
// picture (InstakillWeaponRenders), its name and a radio mark; the picked lance has a gold, glowing frame and
// a check mark. The Particle Lance (picked by default) and the Fusion Lance are free; the Dragon is locked
// unless the player owns it, and clicking it opens the shop's buy dialog. Hovering a row shows the shop stats.
// Top right under the menu bar, laid out for 1080p and scaled by the screen height (same look everywhere).
public class InstakillPickerGUI
{
    private const float ReferenceHeight = 1080f;
    private const float SizeFactor = 0.88f; // of the 1080p layout
    private const float Margin = 14;
    private const float Width = 640;
    private const float TitleHeight = 78;
    private const float RowHeight = 124;
    private const float RowSpacing = 26;
    private const float Padding = 22;
    private const float MarkSize = 38;
    private const string TitleText = "C H O O S E   O N E   S N I P E R";

    private static readonly Color BoxFill = new Color(0.07f, 0.075f, 0.08f, 0.9f);
    private static readonly Color BoxBorder = new Color(0.32f, 0.33f, 0.35f, 1f);
    private static readonly Color LineColor = new Color(0.45f, 0.46f, 0.48f, 1f);
    private static readonly Color RowBorder = new Color(0.27f, 0.28f, 0.3f, 1f);
    private static readonly Color HoverBorder = new Color(0.55f, 0.56f, 0.58f, 1f);
    private static readonly Color Gold = new Color(1f, 0.69f, 0.12f, 1f);
    private static readonly Color MarkGrey = new Color(0.4f, 0.41f, 0.43f, 1f);
    private static readonly Color TextColor = new Color(0.92f, 0.93f, 0.94f, 1f);
    private static readonly Color LockedText = new Color(0.5f, 0.51f, 0.53f, 1f);
    private const float LockedShade = 0.42f;

    private readonly ItemToolTip _tooltip = new ItemToolTip();
    private float _scale = 1f;
    private int _boughtId;
    private static Texture2D _ring;
    private static Texture2D _check;
    private static Texture2D _lock;

    private static float Height
    {
        get { return TitleHeight + Instakill.WeaponIds.Length * (RowHeight + RowSpacing) - RowSpacing + Padding + 6; }
    }

    // Draws the picker in screen space (call outside any group or scale matrix).
    public void Draw()
    {
        PickBought();

        _scale = Screen.height / ReferenceHeight * SizeFactor;
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));

        // right edge, centered vertically in the space under the menu bar
        float ribbonPixels = GlobalUIRibbon.Instance.GetHeight() * (MobileMenuScale.Active ? MobileMenuScale.Scale : 1f);
        float top = ribbonPixels / _scale;
        float x = Screen.width / _scale - Width - Margin;
        float y = Mathf.Max(top + Margin, top + (Screen.height / _scale - top - Height) * 0.5f);
        DrawBox(new Rect(Mathf.Round(x), Mathf.Round(y), Width, Height));

        _tooltip.OnGui();
        GUI.matrix = old;
    }

    /// <summary>Height of the picker when it is drawn rect.width wide (see DrawFitted).</summary>
    public static float FittedHeight(float width)
    {
        return Height * width / Width;
    }

    // Draws the picker scaled to fill rect.width, in the current GUI space (call outside any group). The end of
    // match panel draws it under the scoreboard, as wide as the scoreboard.
    public void DrawFitted(Rect rect)
    {
        PickBought();

        float k = rect.width / Width;
        Matrix4x4 old = GUI.matrix;
        _scale = old.m00 * k;   // screen pixels per layout unit (decides the sharp text size)
        GUI.matrix = old * Matrix4x4.Scale(new Vector3(k, k, 1f));
        DrawBox(new Rect(rect.x / k, rect.y / k, Width, Height));

        _tooltip.OnGui();
        GUI.matrix = old;
    }

    // after a purchase from the buy dialog the lance is picked as soon as the inventory has it
    private void PickBought()
    {
        if (_boughtId != 0 && Instakill.IsUnlocked(_boughtId))
        {
            Instakill.Pick(_boughtId);
            _boughtId = 0;
        }
    }

    private void DrawBox(Rect rect)
    {
        Fill(rect, BoxFill);
        Border(rect, BoxBorder, 1);

        // title with a line on each side
        float titleWidth = 380;
        float titleX = rect.x + (rect.width - titleWidth) * 0.5f;
        Rect title = new Rect(titleX, rect.y + 22, titleWidth, 30);
        DrawText(title, TitleText, 18, TextAnchor.MiddleCenter, new Color(0.86f, 0.87f, 0.88f, 1f), false);
        float lineY = Mathf.Round(title.center.y);
        Fill(new Rect(rect.x + Padding, lineY, titleX - 10 - rect.x - Padding, 1), LineColor);
        Fill(new Rect(title.xMax + 10, lineY, rect.xMax - Padding - title.xMax - 10, 1), LineColor);

        // unlocked lances on top, locked ones below (a bought lance moves up)
        float y = rect.y + TitleHeight;
        for (int pass = 0; pass < 2; pass++)
        {
            bool unlockedPass = pass == 0;
            foreach (int id in Instakill.WeaponIds)
            {
                if (Instakill.IsUnlocked(id) != unlockedPass) continue;
                DrawRow(new Rect(rect.x + Padding, y, rect.width - 2 * Padding, RowHeight), id);
                y += RowHeight + RowSpacing;
            }
        }
    }

    private void DrawRow(Rect row, int itemId)
    {
        WeaponItem weapon = Instakill.GetWeapon(itemId);
        bool unlocked = Instakill.IsUnlocked(itemId);
        bool selected = Instakill.SelectedWeaponId == itemId;
        bool hover = row.Contains(Event.current.mousePosition);

        // gold glow around the picked lance
        if (selected)
        {
            for (int i = 1; i <= 9; i++)
            {
                Color glow = Gold;
                glow.a = 0.24f * (1f - i / 10f);
                Border(new Rect(row.x - i, row.y - i, row.width + 2 * i, row.height + 2 * i), glow, 1);
            }
        }

        // locked rows are darker (the picture is opaque on the row colour, so both get the same shade)
        Color shade = unlocked ? Color.white : new Color(LockedShade, LockedShade, LockedShade, 1f);
        Fill(row, InstakillWeaponRenders.Background * shade);
        Border(row, selected ? Gold : (hover ? HoverBorder : RowBorder), selected ? 2 : 1);

        // the picture
        float picHeight = row.height - 10;
        Rect pic = new Rect(row.x + 8, row.y + 5, picHeight * InstakillWeaponRenders.Width / InstakillWeaponRenders.Height, picHeight);
        Texture render = InstakillWeaponRenders.Get(itemId);
        GUI.color = shade;
        if (render != null)
            GUI.DrawTexture(pic, render, ScaleMode.ScaleToFit, false);
        else if (weapon != null && weapon.Icon != null)
            GUI.DrawTexture(new Rect(pic.x + (pic.width - picHeight) * 0.5f, pic.y, picHeight, picHeight), weapon.Icon, ScaleMode.ScaleToFit);
        GUI.color = Color.white;

        Rect mark = new Rect(row.xMax - MarkSize - 22, row.y + (row.height - MarkSize) * 0.5f, MarkSize, MarkSize);
        float nameX = pic.xMax + 16;
        float nameWidth = mark.x - 12 - nameX;
        string name = weapon != null ? weapon.Name : "Not available";

        if (unlocked)
        {
            DrawText(new Rect(nameX, row.y, nameWidth, row.height), name, 18, TextAnchor.MiddleLeft, TextColor, true);

            GUI.color = selected ? Gold : MarkGrey;
            GUI.DrawTexture(mark, Ring);
            if (selected)
                GUI.DrawTexture(mark, Check);
            GUI.color = Color.white;
        }
        else
        {
            // big lock over the picture, small lock instead of the radio mark
            float lockSize = 54;
            GUI.color = new Color(0.88f, 0.89f, 0.92f, 0.95f);
            GUI.DrawTexture(new Rect(pic.center.x - lockSize * 0.5f, pic.center.y - lockSize * 0.5f, lockSize, lockSize), Lock);
            GUI.color = MarkGrey;
            GUI.DrawTexture(mark, Lock);
            GUI.color = Color.white;

            DrawText(new Rect(nameX, row.y + 14, nameWidth, row.height * 0.5f), name, 18, TextAnchor.LowerLeft, LockedText, true);

            // "Buy it to unlock": opens the shop's buy dialog (the whole locked row is the button)
            Rect buy = new Rect(nameX, row.y + row.height * 0.5f + 16, nameWidth, 24);
            Color buyColor = hover ? new Color(1f, 0.82f, 0.35f, 1f) : Gold * new Color(1f, 1f, 1f, 0.85f);
            DrawText(buy, "Buy it to unlock", 13, TextAnchor.UpperLeft, buyColor, false);
            if (hover)
                Fill(new Rect(buy.x, buy.y + 17, 112, 1), buyColor);

            if (weapon != null && GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
                BuyPanelGUI panel = PanelManager.Instance.OpenPanel(PanelType.BuyItem) as BuyPanelGUI;
                if (panel)
                {
                    panel.SetItem(weapon, BuyingLocationType.PreGame, BuyingRecommendationType.None);
                    _boughtId = itemId;
                }
            }
        }

        if (weapon != null)
        {
            if (hover)
                _tooltip.SetItem(weapon, row, PopupViewSide.Left);

            if (unlocked && !selected && GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
                Instakill.Pick(itemId);
            }
        }
    }

    // Text at a 1080p point size. At higher resolutions the 32pt font is drawn smaller instead of scaling a
    // small font up, so the text stays sharp.
    private void DrawText(Rect rect, string text, float points, TextAnchor anchor, Color color, bool wrap)
    {
        bool large = _scale * points > points * 1.3f;
        GUIStyle style = new GUIStyle(large ? BlueStonez.label_interparkbold_32pt : (points >= 18 ? BlueStonez.label_interparkbold_18pt : BlueStonez.label_interparkbold_13pt));
        style.alignment = anchor;
        style.wordWrap = wrap;
        style.normal.textColor = color;

        if (!large)
        {
            GUI.Label(rect, text, style);
            return;
        }

        float k = points / 32f;
        Matrix4x4 m = GUI.matrix;
        GUI.matrix = m * Matrix4x4.Scale(new Vector3(k, k, 1f));
        GUI.Label(new Rect(rect.x / k, rect.y / k, rect.width / k, rect.height / k), text, style);
        GUI.matrix = m;
    }

    private static void Fill(Rect rect, Color color)
    {
        if (rect.width <= 0 || rect.height <= 0) return;
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static void Border(Rect rect, Color color, float width)
    {
        Fill(new Rect(rect.x, rect.y, rect.width, width), color);
        Fill(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
        Fill(new Rect(rect.x, rect.y + width, width, rect.height - 2 * width), color);
        Fill(new Rect(rect.xMax - width, rect.y + width, width, rect.height - 2 * width), color);
    }

    // white anti-aliased shapes, tinted with GUI.color (texture y goes up)
    private static Texture2D Ring
    {
        get
        {
            if (_ring == null)
            {
                _ring = MakeTexture((x, y) =>
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f));
                    return Mathf.Clamp01(4.5f - Mathf.Abs(d - 57f));
                });
            }
            return _ring;
        }
    }

    private static Texture2D Check
    {
        get
        {
            if (_check == null)
            {
                Vector2 a = new Vector2(36, 66), b = new Vector2(56, 44), c = new Vector2(92, 84);
                _check = MakeTexture((x, y) =>
                {
                    Vector2 p = new Vector2(x, y);
                    float d = Mathf.Min(SegmentDistance(p, a, b), SegmentDistance(p, b, c));
                    return Mathf.Clamp01(6.5f - d);
                });
            }
            return _check;
        }
    }

    private static Texture2D Lock
    {
        get
        {
            if (_lock == null)
            {
                _lock = MakeTexture((x, y) =>
                {
                    Vector2 p = new Vector2(x, y);
                    // body: rounded box
                    float body = Mathf.Clamp01(0.5f - RoundedBox(p, new Vector2(64, 40), new Vector2(42, 32), 9));
                    // shackle: upper half of a ring
                    float shackle = 0;
                    if (y >= 62)
                        shackle = Mathf.Clamp01(6f - Mathf.Abs(Vector2.Distance(p, new Vector2(64, 74)) - 26));
                    float a = Mathf.Max(body, shackle);
                    // keyhole cut out of the body
                    float hole = Mathf.Min(Vector2.Distance(p, new Vector2(64, 46)) - 8, RoundedBox(p, new Vector2(64, 31), new Vector2(3.5f, 12), 2));
                    return a * Mathf.Clamp01(hole + 0.5f);
                });
            }
            return _lock;
        }
    }

    private static float RoundedBox(Vector2 p, Vector2 center, Vector2 half, float radius)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half + new Vector2(radius, radius);
        return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - radius;
    }

    private static Texture2D MakeTexture(System.Func<int, int, float> alpha)
    {
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha(x, y));
        tex.SetPixels(pixels);
        tex.Apply(true);
        return tex;
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
