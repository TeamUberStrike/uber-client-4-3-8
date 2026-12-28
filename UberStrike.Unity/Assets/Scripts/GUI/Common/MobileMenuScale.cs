using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// Mobile-only uniform scale for the menu / lobby IMGUI (physical-size based, see "Scale model").
///
/// The menu (ribbon, pages, panels, popups) was authored at fixed desktop pixel sizes, so on a
/// high-DPI phone it renders physically tiny. The in-game HUD does NOT have this problem because it
/// sizes everything as a fraction of <c>Screen.height</c>; this helper brings the same idea to the
/// menu by applying a <see cref="GUI.matrix"/> scale at the top of each menu <c>OnGUI</c> so the menu
/// keeps a consistent physical on-screen size across phones and tablets.
///
/// Because each <c>OnGUI</c> resets <see cref="GUI.matrix"/>, every top-level menu draw wraps its body
/// in <see cref="Begin"/>/<see cref="End"/>, and anchors against <see cref="VirtualWidth"/>/
/// <see cref="VirtualHeight"/> (the screen size in the scaled coordinate space) instead of
/// <c>Screen.width</c>/<c>Screen.height</c>, so right/centre-anchored elements stay put under the scale.
///
/// The menu is also laid out inside the display's safe area (see "Safe-area layout"): Begin shifts it clear
/// of the cutout-side inset and <see cref="VirtualWidth"/> excludes that inset, so every menu that uses
/// Begin/VirtualWidth is covered without per-element offsets.
///
/// Desktop is never affected — gated on <see cref="ApplicationDataManager.IsMobile"/> and
/// <c>UnityEngine.Device.Application.isMobilePlatform</c>. In the Editor it can also be force-previewed
/// (Tools ▸ Mobile ▸ Preview Menu Scale) on a desktop channel.
/// </summary>
public static class MobileMenuScale
{
#if UNITY_WEBGL && !UNITY_EDITOR
    // 0 = left, 1 = right, 2 = top, 3 = bottom; returns canvas pixels.
    [DllImport("__Internal")]
    private static extern int UberGetSafeAreaInset(int side);

    [DllImport("__Internal")]
    private static extern int UberGetLandscapeNotchOnLeft();

    [DllImport("__Internal")]
    private static extern int UberGetDeviceType();

    [DllImport("__Internal")]
    private static extern int UberGetTopDeadZonePixels();

    private static int _deviceType = -1;

    private static int DeviceType
    {
        get
        {
            if (_deviceType < 0)
                _deviceType = UberGetDeviceType();
            return _deviceType;
        }
    }

    private static float _deadZonePixels = -1f;
#endif

    public static float TopDeadZonePixels
    {
        get
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_deadZonePixels < 0f)
                _deadZonePixels = DeviceType == 1 ? UberGetTopDeadZonePixels() : 0f;
            return _deadZonePixels;
#else
            return 0f;
#endif
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Scale model (mobile)
    //
    // The menu is sized by PHYSICAL size, so it looks the same on every device: one virtual unit is
    // calibrated to the reference tablet (Lenovo Tab TB311, 10.1" 1920x1200 @ ~224 ppi, where 720
    // virtual units span ~136 mm).
    //
    // Small screens cannot show the authored layout at that physical size, so the scale is capped so
    // that at least MinVirtualHeight x MinVirtualWidth virtual units always remain visible. In
    // practice: every tablet (8"-14") matches the reference tablet; every phone hits the height cap
    // and shows the same 540-unit-tall layout (~60-70% of the tablet's physical size).
    //
    // MinVirtualHeight is therefore the "phone size" knob: lower = bigger UI on phones, but the
    // layout must still fit in that many units.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Virtual units per millimetre on the reference tablet (720 units / ~136 mm).</summary>
    public const float ReferenceUnitsPerMm = 720f / 136f;

    /// <summary>Smallest virtual height the menu layout must always get.</summary>
    public const float MinVirtualHeight = 540f;

    /// <summary>Smallest virtual width the menu layout must always get (4:3 and foldable screens).</summary>
    public const float MinVirtualWidth = 960f;

    /// <summary>Fallback design height, used only when the device reports no usable DPI.</summary>
    public const float ReferenceHeight = 720f;

    /// <summary>Safety upper bound against bogus platform values.</summary>
    public const float MaxScale = 4f;

    // Screen.dpi outside this range is treated as unreported/bogus.
    private const float MinPlausibleDpi = 100f;
    private const float MaxPlausibleDpi = 700f;

#if UNITY_EDITOR
    public const string PreviewPrefKey = "MobileMenuScale.ForcePreviewInEditor";
    public static bool ForcePreviewInEditor
    {
        get { return UnityEditor.EditorPrefs.GetBool(PreviewPrefKey, false); }
        set { UnityEditor.EditorPrefs.SetBool(PreviewPrefKey, value); }
    }
    // Fixed, representative scale for the Editor preview so the effect is visible WITHOUT resizing the
    // Game view (the real device uses the physical-size auto-scale below). Tweak to taste.
    public const float EditorPreviewScale = 1.6f;
#endif

    public static bool Active
    {
        get
        {
            if (ApplicationDataManager.IsMobile) return true;
#if UNITY_EDITOR
            if (ForcePreviewInEditor) return true;
#endif
            return false;
        }
    }

    // Per-screen extra multiplier on top of the base device scale. A screen that wants to render bigger
    // than the default menu (e.g. the login panel) calls Begin(extra) and the whole block — including
    // the VirtualWidth/Height anchors — scales by base * extra. Reset on End().
    private static float _activeExtra = 1f;

    /// <summary>Base device scale, WITHOUT the per-screen extra multiplier.</summary>
    private static float BaseScale
    {
        get
        {
            if (ApplicationDataManager.IsMobile)
                return DeviceScale;
#if UNITY_EDITOR
            // Editor force-preview on a desktop channel: use a fixed scale so it's visible regardless
            // of the Game view resolution (which can't always be changed).
            if (ForcePreviewInEditor)
                return EditorPreviewScale;
#endif
            return 1f;
        }
    }

    /// <summary>
    /// Physical-size based scale, capped so the layout always fits (see "Scale model" above).
    /// Falls back to the old height-based scale when the device reports no usable DPI.
    /// </summary>
    private static float DeviceScale
    {
        get
        {
            float ppmm = RenderPixelsPerMm;
            float wanted = ppmm > 0f ? ppmm / ReferenceUnitsPerMm : Screen.height / ReferenceHeight;
            float fit = Mathf.Min((Screen.height - TopDeadZonePixels) / MinVirtualHeight, SafeWidthPixels / MinVirtualWidth);
            return Mathf.Clamp(Mathf.Min(wanted, fit), 1f, MaxScale);
        }
    }

    /// <summary>
    /// Screen.dpi, corrected in the browser. Browsers hide the real DPI, so Unity reports 96 per CSS pixel
    /// there. That is too low: Android has 160 and an iPad 132 (iPhones have more, but hit the size cap).
    /// </summary>
    private static float PanelDpi
    {
        get
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (DeviceType == 2) return Mathf.Min(Screen.dpi * 160f / 96f, MaxPlausibleDpi);
            if (DeviceType == 1) return Mathf.Min(Screen.dpi * 132f / 96f, MaxPlausibleDpi);
#endif
            return Screen.dpi;
        }
    }

    /// <summary>
    /// Rendered pixels per millimetre, or 0 when the device reports no plausible DPI.
    /// Screen.dpi describes the physical panel; when the game renders below native resolution
    /// (resolution scaling / Screen.SetResolution) the rendered pixels are larger, so the density is
    /// reduced by render/native. Orientation-independent (compares the longer sides).
    /// </summary>
    private static float RenderPixelsPerMm
    {
        get
        {
            float dpi = PanelDpi;
            if (dpi < MinPlausibleDpi || dpi > MaxPlausibleDpi)
                return 0f;

            float renderRatio = 1f;
#if !UNITY_EDITOR
            // In the Editor (Device Simulator) Display.main reports the host monitor, not the device.
            float native = Mathf.Max(Display.main.systemWidth, Display.main.systemHeight);
            float render = Mathf.Max(Screen.width, Screen.height);
            if (native > 0f && render > 0f)
                renderRatio = Mathf.Min(render / native, 1f);
#endif
            return dpi / 25.4f * renderRatio;
        }
    }

    public static float Scale { get { return BaseScale * _activeExtra; } }

    /// <summary>
    /// Width of the menu area (the screen minus the cutout-side safe-area inset) in the scaled coordinate
    /// space — anchor menu rects against this. Equals Screen.width on PC.
    /// </summary>
    public static float VirtualWidth { get { return SafeWidthPixels / Scale; } }

    public static float BothSidesVirtualWidth
    {
        get
        {
            float left, right;
            CalculateInsetsPixels(true, out left, out right);
            return (Screen.width - left - right) / Scale;
        }
    }

    /// <summary>Screen height in the scaled coordinate space — anchor menu rects against this.</summary>
    public static float VirtualHeight { get { return Screen.height / Scale; } }

    // ---------------------------------------------------------------------------------------------
    // Safe-area layout (camera cutouts / notch / curved edges)
    //
    // The menu is laid out in the screen area between the left and right insets:
    //   - Begin() shifts the menu right by the left inset, and VirtualWidth excludes the side inset(s),
    //     so menu x = 0 .. VirtualWidth is always clear of cutouts. No per-element offsets are needed.
    //   - Backgrounds that touch a side of the menu area are extended to the real screen edge
    //     (DrawBackground / DrawBleed), so pages and panels still look edge to edge and no strip of
    //     the 3D scene shows beside them.
    //   - Code that needs screen pixels (camera viewports, touch areas) converts with MenuToScreenX /
    //     ScreenToMenu instead of multiplying by Scale itself.
    //
    // Insets come from the device safe area at full size (Screen.safeArea on iOS/Android, the CSS
    // env(safe-area-inset-*) values forwarded by UberDeviceBridge on WebGL). In Auto, only the side with the notch/cutout is
    // inset; the other side keeps the full screen width. The Symmetric safe area option mirrors the
    // larger inset to both sides. The global ribbon and fixed HUDs always use the symmetric inset.
    // Android usually reports the cutout side only. iOS reports equal insets on both sides in
    // landscape (notch plus rounded corners), so the notch side is taken from the current
    // orientation: LandscapeLeft has the home button on the right, which puts the notch on the left.
    // Devices that report no cutout get no inset and keep the stock layout. The bottom inset
    // (iPhone home indicator) is intentionally not applied.
    //
    // The player can override the inset in Options > General > Screen Edge Margin
    // (ApplicationOptions.MobileScreenEdgeMargin): Auto, or an exact margin in millimetres. It applies
    // to the same side(s) as the safe-area inset: the notch side, or both sides with Symmetric safe
    // area on (and always for the ribbon and fixed HUDs). The manual margin replaces the reported
    // inset in both directions: larger for rounded corners/curved edges, or smaller when the device
    // reports more than its notch really covers.
    //
    // NOTE (Android): Player Settings > Resolution and Presentation > "Render outside safe area" must be
    // ON, otherwise Unity letterboxes the cutout and safeArea always equals the full screen.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Upper bound for one side's inset as a fraction of the screen width (bogus platform values).</summary>
    private const float MaxInsetFraction = 0.15f;

    /// <summary>Screen edge margin option value meaning "use the cutout the device reports".</summary>
    public const float EdgeMarginAuto = -1f;

    /// <summary>Largest manual screen edge margin, in millimetres.</summary>
    public const float MaxEdgeMarginMm = 10f;

    // Last known notch side. Kept so a flat/unknown orientation does not flip the inset while the
    // phone is laid down or the orientation is briefly unavailable.
    private static bool _notchOnLeft;

    /// <summary>
    /// True when the current landscape orientation puts the notch on the left. iOS reports the same
    /// safe-area inset on both sides in landscape, so orientation is the only way to tell them apart.
    /// </summary>
    private static bool NotchIsOnLeft()
    {
        // LandscapeLeft: home button on the right, so the notch is on the left.
        if (Screen.orientation == ScreenOrientation.LandscapeLeft) { _notchOnLeft = true; return true; }
        if (Screen.orientation == ScreenOrientation.LandscapeRight) { _notchOnLeft = false; return false; }

        // Screen.orientation can be AutoRotation/Unknown; the physical orientation is still available.
        if (Input.deviceOrientation == DeviceOrientation.LandscapeLeft) { _notchOnLeft = true; return true; }
        if (Input.deviceOrientation == DeviceOrientation.LandscapeRight) { _notchOnLeft = false; return false; }

#if UNITY_WEBGL && !UNITY_EDITOR
        // Unity does not populate Screen.orientation/Input.deviceOrientation on WebGL;
        // ask the browser which landscape side the notch is on instead.
        int webNotchOnLeft = UberGetLandscapeNotchOnLeft();
        if (webNotchOnLeft >= 0) { _notchOnLeft = webNotchOnLeft == 1; return _notchOnLeft; }
#endif

        return _notchOnLeft;
    }

    // Rects this close (menu units) to a side of the menu area count as touching it.
    private const float EdgeTolerance = 2f;

    /// <summary>
    /// Rendered pixels per millimetre. Falls back to an estimate (landscape phone ~65 mm tall) when the
    /// platform does not report a plausible DPI.
    /// </summary>
    public static float PixelsPerMm
    {
        get
        {
            float ppmm = RenderPixelsPerMm;
            return ppmm > 0f ? ppmm : Screen.height / 65f;
        }
    }

    // Cached once per frame: OnGUI asks for the safe area many times and the WebGL version
    // crosses the JS boundary for every side.
    private static int _safeAreaFrame = -1;
    private static int _safeAreaScreenWidth;
    private static int _safeAreaScreenHeight;
    private static Rect _safeAreaPixels;

    /// <summary>
    /// Safe area in screen pixels with a bottom-left origin, matching <see cref="Screen.safeArea"/>.
    /// On WebGL the browser does not populate Screen.safeArea, so the CSS safe-area insets exposed
    /// by the full-bleed viewport (viewport-fit=cover) are used instead. This lets the WebGL build
    /// inset the UI for the notch/rounded corners exactly like the native iOS/Android builds.
    /// </summary>
    public static Rect SafeAreaPixels
    {
        get
        {
            if (_safeAreaFrame == Time.frameCount &&
                _safeAreaScreenWidth == Screen.width &&
                _safeAreaScreenHeight == Screen.height)
            {
                return _safeAreaPixels;
            }

            _safeAreaFrame = Time.frameCount;
            _safeAreaScreenWidth = Screen.width;
            _safeAreaScreenHeight = Screen.height;
            _safeAreaPixels = CalculateSafeAreaPixels();
            return _safeAreaPixels;
        }
    }

    private static Rect CalculateSafeAreaPixels()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (ApplicationDataManager.IsMobile)
        {
            float left = UberGetSafeAreaInset(0);
            float right = UberGetSafeAreaInset(1);
            float top = UberGetSafeAreaInset(2);
            float bottom = UberGetSafeAreaInset(3);

            if (left > 0f || right > 0f || top > 0f || bottom > 0f)
            {
                return new Rect(
                    left,
                    bottom,
                    Mathf.Max(0f, Screen.width - left - right),
                    Mathf.Max(0f, Screen.height - top - bottom));
            }
        }
#endif
        return Screen.safeArea;
    }

    // The insets are read many times per OnGUI (every VirtualWidth), so they are computed once per frame.
    private static int _insetsFrame = -1;
    private static int _insetsScreenWidth;
    private static bool _insetsCachedBothSides;
    private static float _insetLeftPixels;
    private static float _insetRightPixels;
    private static bool _activeBothSides;

    private static void CalculateInsetsPixels(bool bothSides, out float left, out float right)
    {
        left = 0f;
        right = 0f;

        if (!Active)
            return;

        float maximum = Screen.width * MaxInsetFraction;
        ApplicationOptions options = ApplicationDataManager.ApplicationOptions;
        float manualMm = options != null ? options.MobileScreenEdgeMargin : EdgeMarginAuto;

        Rect safe = SafeAreaPixels;
        float cutoutLeft = Mathf.Max(safe.xMin, 0f);
        float cutoutRight = Mathf.Max(Screen.width - safe.xMax, 0f);

        bool symmetric = bothSides || (options != null && options.MobileScreenEdgeSymmetric);

        // Not symmetric: only the notch side is inset. That is the side with the larger reported
        // cutout; when both sides report the same inset (iOS landscape, or no cutout at all), the
        // orientation picks the notch side.
        bool notchLeft = false;
        if (!symmetric)
        {
            bool equalInsets = Mathf.Abs(cutoutLeft - cutoutRight) <= 1f;
            notchLeft = cutoutLeft > cutoutRight + 1f || (equalInsets && NotchIsOnLeft());
        }

        if (symmetric)
        {
            left = Mathf.Min(Mathf.Max(cutoutLeft, cutoutRight), maximum);
            right = left;
        }
        else if (notchLeft)
        {
            left = Mathf.Min(cutoutLeft, maximum);
        }
        else
        {
            right = Mathf.Min(cutoutRight, maximum);
        }

        if (manualMm >= 0f)
        {
            // Manual: the exact margin replaces the safe-area inset, on the same side(s) (both sides
            // when symmetric, otherwise the notch side only). Values below the reported cutout are
            // allowed: the reported safe area is often larger than the visible notch.
            float manual = Mathf.Min(Mathf.Min(manualMm, MaxEdgeMarginMm) * PixelsPerMm, maximum);
            left = symmetric || notchLeft ? manual : 0f;
            right = symmetric || !notchLeft ? manual : 0f;
        }
    }

    private static void GetInsetsPixels(out float left, out float right)
    {
        if (_insetsFrame != Time.frameCount || _insetsScreenWidth != Screen.width ||
            _insetsCachedBothSides != _activeBothSides)
        {
            _insetsFrame = Time.frameCount;
            _insetsScreenWidth = Screen.width;
            _insetsCachedBothSides = _activeBothSides;
            CalculateInsetsPixels(_activeBothSides, out _insetLeftPixels, out _insetRightPixels);
        }

        left = _insetLeftPixels;
        right = _insetRightPixels;
    }

    /// <summary>Left safe-area inset in screen pixels. 0 on PC and on devices without a cutout.</summary>
    public static float InsetLeftPixels
    {
        get { float left, right; GetInsetsPixels(out left, out right); return left; }
    }

    /// <summary>Right safe-area inset in screen pixels. 0 on PC and on devices without a cutout.</summary>
    public static float InsetRightPixels
    {
        get { float left, right; GetInsetsPixels(out left, out right); return right; }
    }

    /// <summary>Left edge of the safe area (inside the cutout inset) in screen pixels.</summary>
    public static float SafeLeftPixels
    {
        get { return InsetLeftPixels; }
    }

    /// <summary>Right edge of the safe area (inside the cutout inset) in screen pixels.</summary>
    public static float SafeRightPixels
    {
        get { return Screen.width - InsetRightPixels; }
    }

    /// <summary>Width of the menu/safe area (screen minus any side insets) in screen pixels.</summary>
    public static float SafeWidthPixels
    {
        get { float left, right; GetInsetsPixels(out left, out right); return Screen.width - left - right; }
    }

    /// <summary>
    /// Distance in menu units from the left side of the menu area (x = 0) to the real screen edge.
    /// Only for extending backgrounds; content must NOT add it (Begin already applies the inset).
    /// </summary>
    public static float BleedLeft { get { return InsetLeftPixels / Scale; } }

    /// <summary>Distance in menu units from the right side of the menu area (x = VirtualWidth) to the real screen edge.</summary>
    public static float BleedRight { get { return InsetRightPixels / Scale; } }

    /// <summary>Menu-space x (inside Begin/End) to screen pixels. Identity on PC.</summary>
    public static float MenuToScreenX(float x)
    {
        return InsetLeftPixels + x * Scale;
    }

    /// <summary>
    /// Screen pixels with a top-left origin (e.g. GUIUtility.GUIToScreenPoint) to top-level menu space.
    /// Identity on PC.
    /// </summary>
    public static Vector2 ScreenToMenu(Vector2 screenPoint)
    {
        float s = Scale;
        return new Vector2((screenPoint.x - InsetLeftPixels) / s, screenPoint.y / s);
    }

    /// <summary>
    /// Extends a top-level menu rect to the real screen edge on every side where it touches the menu
    /// area's side (x = 0 / x = VirtualWidth). Returns the rect unchanged on PC (no insets).
    /// </summary>
    public static Rect ExpandToScreenEdges(Rect rect)
    {
        float bleedLeft = BleedLeft;
        float bleedRight = BleedRight;
        float xMin = rect.xMin;
        float xMax = rect.xMax;
        if (bleedLeft > 0f && xMin <= EdgeTolerance)
            xMin = Mathf.Min(xMin, -bleedLeft);
        if (bleedRight > 0f && xMax >= VirtualWidth - EdgeTolerance)
            xMax = Mathf.Max(xMax, VirtualWidth + bleedRight);
        return Rect.MinMaxRect(xMin, rect.yMin, xMax, rect.yMax);
    }

    /// <summary>
    /// Draws a page/panel background, extended to the real screen edge where the rect touches a side of
    /// the menu area. Use it for the background itself (instead of GUI.Box / a BeginGroup style); call at
    /// the top level of a Begin/End block. Same as drawing the style at <paramref name="rect"/> on PC.
    /// </summary>
    public static void DrawBackground(Rect rect, GUIStyle style)
    {
        if (style == null || Event.current.type != EventType.Repaint)
            return;
        style.Draw(ExpandToScreenEdges(rect), GUIContent.none, false, false, false, false);
    }

    /// <summary>
    /// Continues a band that the page draws itself (e.g. a title strip inside a clipping group) onto the
    /// safe-area strips beside it: draws <paramref name="style"/> only on the part of the extended rect
    /// that lies outside <paramref name="rect"/>. <paramref name="rect"/> is in top-level menu space;
    /// call at the top level of a Begin/End block. Draws nothing on PC.
    /// </summary>
    public static void DrawBleed(Rect rect, GUIStyle style)
    {
        if (style == null || Event.current.type != EventType.Repaint)
            return;

        Rect full = ExpandToScreenEdges(rect);
        if (full.xMin < rect.xMin)
            DrawClipped(Rect.MinMaxRect(full.xMin, rect.yMin, rect.xMin, rect.yMax), full, style);
        if (full.xMax > rect.xMax)
            DrawClipped(Rect.MinMaxRect(rect.xMax, rect.yMin, full.xMax, rect.yMax), full, style);
    }

    private static void DrawClipped(Rect clip, Rect full, GUIStyle style)
    {
        GUI.BeginClip(clip);
        style.Draw(new Rect(full.x - clip.x, full.y - clip.y, full.width, full.height), GUIContent.none, false, false, false, false);
        GUI.EndClip();
    }

    /// <summary>
    /// Extra multiplier (on top of <see cref="Scale"/>) that makes an element of <paramref name="virtualSize"/>
    /// at least <paramref name="minMm"/> tall on the physical screen. Returns 1 when mobile scaling is
    /// inactive, so desktop keeps its authored size.
    /// </summary>
    public static float TouchBoost(float virtualSize, float minMm, float maxBoost)
    {
        if (!Active || virtualSize <= 0f)
            return 1f;

        float currentPx = virtualSize * Scale;
        return Mathf.Clamp(minMm * PixelsPerMm / currentPx, 1f, maxBoost);
    }

    /// <summary>
    /// Scales subsequent GUI drawing around <paramref name="pivot"/>, where the pivot is given in the
    /// CURRENT GUI coordinate space (e.g. virtual menu coordinates inside Begin/End).
    /// Unlike GUIUtility.ScaleAroundPivot (which pre-multiplies, i.e. treats the pivot as being in
    /// screen space), this stays correct when GUI.matrix already carries the mobile menu scale.
    /// Save GUI.matrix before calling and restore it afterwards.
    /// </summary>
    public static void ScaleAroundLocalPivot(Vector2 scale, Vector2 pivot)
    {
        GUI.matrix = GUI.matrix
            * Matrix4x4.TRS(new Vector3(pivot.x, pivot.y, 0f), Quaternion.identity, Vector3.one)
            * Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale.x, scale.y, 1f))
            * Matrix4x4.TRS(new Vector3(-pivot.x, -pivot.y, 0f), Quaternion.identity, Vector3.one);
    }

    /// <summary>
    /// Begin a scaled menu OnGUI block. Returns the previous matrix to restore with <see cref="End"/>.
    /// Scales about the top-left origin and shifts right by the left safe-area inset, composing with any
    /// existing matrix. Do not nest Begin blocks.
    /// </summary>
    public static Matrix4x4 Begin()
    {
        return Begin(1f);
    }

    public static Matrix4x4 BeginBothSides()
    {
        return BeginBothSides(1f);
    }

    public static Matrix4x4 BeginBothSides(float extra)
    {
        _activeBothSides = true;
        return Begin(extra);
    }

    /// <summary>
    /// Begin a scaled menu OnGUI block at base*extra scale. <paramref name="extra"/> &gt; 1 makes this one
    /// screen render bigger than the default menu (login panel). VirtualWidth/Height honour the extra for
    /// the duration, so rects anchored against them stay correct. Must be paired with End().
    /// </summary>
    public static Matrix4x4 Begin(float extra)
    {
        // The extra multiplier is a mobile-only enlargement; desktop keeps its authored size.
        _activeExtra = Active ? Mathf.Max(0.1f, extra) : 1f;
        Matrix4x4 prev = GUI.matrix;
        float s = Scale;
        float inset = InsetLeftPixels;
        // Menu point p lands at screen pixel (inset + s * p.x, s * p.y).
        if (s != 1f || inset != 0f)
            GUI.matrix = Matrix4x4.TRS(new Vector3(inset, 0f, 0f), Quaternion.identity, new Vector3(s, s, 1f)) * prev;
        return prev;
    }

    public static void End(Matrix4x4 prev)
    {
        GUI.matrix = prev;
        _activeExtra = 1f;
    }

    public static void EndBothSides(Matrix4x4 prev)
    {
        End(prev);
        _activeBothSides = false;
    }
}
