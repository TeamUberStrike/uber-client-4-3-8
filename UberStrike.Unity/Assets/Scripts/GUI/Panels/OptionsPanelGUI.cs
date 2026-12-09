using System.Collections.Generic;
using Cmune.DataCenter.Common.Entities;
using UnityEngine;
using UberStrike.Core.Types;
using Cmune.Util;

public class OptionsPanelGUI : PanelGuiBase
{
    #region Fields

    bool showResolutions = false;
    bool graphicsChanged = false;

    string[] qualitySet;
    string[] vsyncSet = new string[] { "Off", "Low", "High" };
    string[] antiAliasingSet = new string[] { "Off", "2x", "4x", "8x" };
    string[] waterSet = new string[] { "Low", "Medium", "High" };

    const int MasterTextureLimit = 5;

    int _currentQuality = 0;
    float _targetFrameRate = -1;
    bool _limitFrameRate = false;
    float _textureQuality = 0;
    float _queuedFrames = 0;
    int _vsync = 0;
    int _antiAliasing = 0;
    int _waterQuality = 0;

    private Rect _rect;

    private Vector2 _scrollVideo;
    private Vector2 _scrollControls;

    private int _desiredWidth = 0;
    private int _selectedOptionsTab = TAB_VIDEO;
    private GUIContent[] _optionsTabs;

    private UserInputMap _targetMap = null;

    private const int TAB_GENERAL = 0;
    private const int TAB_CONTROL = 1;
    private const int TAB_AUDIO = 2;
    private const int TAB_VIDEO = 3;    
    private const int TAB_CROSSHAIR = 4;
    private const int TAB_SYSINFO = 5;

    private bool _showWaterModeMenu = false;

    private int _keyCount;

    private string[] _screenResText;

    private bool INSTANT_SCREEN_RES_CHANGE = true;
    private bool _isFullscreenBefore = false;
    private float _screenResChangeDelay = 0;
    private int _newScreenResIndex = 0;

    #endregion

    private void Awake()
    {
        List<string> resText = new List<string>();

        int i = 0;
        string suffix = string.Empty;

        foreach (var r in ScreenResolutionManager.Resolutions)
        {
            if (++i == ScreenResolutionManager.Resolutions.Count)
                suffix = string.Format("({0})", "fullscreen only");

            resText.Add(string.Format("{0} X {1} {2}", r.width, r.height, suffix));
        }

        qualitySet = new string[QualitySettings.names.Length + 1];
        for (int j = 0; j < qualitySet.Length; j++)
        {
            if (j < QualitySettings.names.Length)
                qualitySet[j] = QualitySettings.names[j];
            else
                qualitySet[j] = "Custom";
        }

        _screenResText = resText.ToArray();
    }

    private void OnEnable()
    {
        SyncGraphicsSettings();
    }

    private void Start()
    {
        if (ApplicationDataManager.IsMobile)
        {
            _optionsTabs = new GUIContent[] { 
                new GUIContent(LocalizedStrings.GeneralCaps), 
                new GUIContent(LocalizedStrings.ControlsCaps),
                new GUIContent(LocalizedStrings.AudioCaps) 
            };

            _selectedOptionsTab = TAB_CONTROL;
        }
        else
        {
            _optionsTabs = new GUIContent[] { 
                new GUIContent(LocalizedStrings.GeneralCaps), 
                new GUIContent(LocalizedStrings.ControlsCaps), 
                new GUIContent(LocalizedStrings.AudioCaps), 
                new GUIContent(LocalizedStrings.VideoCaps), 
                new GUIContent("CROSSHAIR"),
                new GUIContent(LocalizedStrings.SysInfoCaps) 
            };
            _keyCount = InputManager.Instance.KeyMapping.Values.Count;
        }
    }

    private void OnGUI()
    {
        GUI.depth = (int)GuiDepth.Panel - 100;
        // Mobile: the options dialog renders 1.4x larger than the default menu scale (matches the
        // enlarged login/training screens).
        // Both safe-area sides, like the ribbon: the panel stays centred on the screen instead of moving
        // with the notch-side inset while the Screen Edge Margin slider is dragged.
        // Desktop: the panel has its own scale, the same share of the screen at every resolution, with the
        // text rendered at that size (OptionsTheme.SetScale), so it stays sharp.
        bool mobile = MobileMenuScale.Active;
        Matrix4x4 scaleMatrix = GUI.matrix;
        float virtualWidth, virtualHeight;
        if (mobile)
        {
            scaleMatrix = MobileMenuScale.BeginBothSides(1.4f);
            virtualWidth = MobileMenuScale.VirtualWidth;
            virtualHeight = MobileMenuScale.VirtualHeight;
            OptionsTheme.SetScale(1f);
        }
        else
        {
            float s = OptionsTheme.DesktopScale(DesktopWidth, DesktopHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            virtualWidth = Screen.width / s;
            virtualHeight = Screen.height / s;
            OptionsTheme.SetScale(s);
        }

        // Centre against the virtual (scaled) screen size; everything else is drawn relative to _rect and scales with it.
        float panelWidth = mobile ? 528 : DesktopWidth;
        float panelHeight = mobile ? 300 : DesktopHeight;
        _rect = new Rect(Mathf.Round((virtualWidth - panelWidth) / 2), Mathf.Round((virtualHeight - panelHeight) / 2), panelWidth, panelHeight);

        GUI.BeginGroup(_rect, GUIContent.none, OptionsTheme.Window);
        {
            if (_screenResChangeDelay > 0)
                DrawScreenResChangePanel();
            else
                DrawOptionsPanel();
        }
        GUI.EndGroup();

        if (mobile)
            MobileMenuScale.EndBothSides(scaleMatrix);
        else
            GUI.matrix = scaleMatrix;
        GuiManager.DrawTooltip();
    }

    // Layout of the window (menu units): title, tab row with a line under it, content, bottom row of buttons.
    private const float TabsY = 31f;
    private float InnerWidth { get { return _rect.width - 2 * OptionsTheme.Margin; } }
    // From under the tabs to 8 above the bottom buttons.
    private float ContentHeight { get { return _rect.height - 55 - OptionsTheme.Margin - OptionsTheme.TabHeight - 8; } }

    private void DrawTitle(string title)
    {
        GUI.Label(new Rect(OptionsTheme.Margin, 2, InnerWidth, TabsY - 2), title, OptionsTheme.Header);
    }

    private void DrawOptionsPanel()
    {
        // An open dropdown list takes the click before anything under it.
        if (_selectedOptionsTab != TAB_CROSSHAIR)
        {
            OptionsTheme.CloseDropdown();
            _crosshairRenaming = false;
            _crosshairImportOpen = false;
        }
        OptionsTheme.DropdownInput();

        GUI.SetNextControlName("OptionPanelHeading");
        DrawTitle(LocalizedStrings.OptionsCaps);

        // Keep keyboard focus off the controls, except while typing a crosshair color.
        string focused = GUI.GetNameOfFocusedControl();
        if (focused != "OptionPanelHeading" && focused != CrosshairHexControl && focused != CrosshairRenameControl && focused != CrosshairImportControl)
        {
            GUI.FocusControl("OptionPanelHeading");
        }

        //Draw Stats Tabs
        int tabCount = _optionsTabs.Length;
        _selectedOptionsTab = GUI.SelectionGrid(new Rect(OptionsTheme.Margin, TabsY, InnerWidth, OptionsTheme.TabHeight), _selectedOptionsTab, _optionsTabs, tabCount, OptionsTheme.Tab);
        OptionsTheme.Divider(new Rect(OptionsTheme.Margin, TabsY + OptionsTheme.TabHeight, InnerWidth, 1));
        if (GUI.changed)
        {
            GUI.changed = false;
            SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
        }

        // The bottom buttons are exactly one tab big; the window has the same margin on every side.
        float buttonWidth = InnerWidth / tabCount;
        float buttonY = _rect.height - OptionsTheme.Margin - OptionsTheme.TabHeight;

        // Do Tabs
        GUI.BeginGroup(new Rect(OptionsTheme.Margin, 55, InnerWidth, ContentHeight), string.Empty, OptionsTheme.Content);
        // Every tab draws its scroll view with the theme skin (blue scrollbar), not only the ones that set it themselves.
        GUI.skin = OptionsTheme.Skin;
        switch (_selectedOptionsTab)
        {
            case TAB_GENERAL:
                DoGeneralGroup();
                break;

            case TAB_CONTROL:
                DoControlsGroup();
                break;

            case TAB_VIDEO:
                DoVideoGroup();
                break;

            case TAB_AUDIO:
                DoAudioGroup();
                break;

            case TAB_CROSSHAIR:
                DoCrosshairGroup();
                break;

            case TAB_SYSINFO:
                DoSysInfoGroup();
                break;
        }

        GUI.EndGroup();

        GUI.enabled = !_showWaterModeMenu;

        if (GUI.Button(new Rect(_rect.width - OptionsTheme.Margin - buttonWidth, buttonY, buttonWidth, OptionsTheme.TabHeight), new GUIContent(LocalizedStrings.OkCaps), OptionsTheme.Button))
        {
            ApplicationDataManager.ApplicationOptions.SaveApplicationOptions();
            PanelManager.Instance.ClosePanel(PanelType.Options);
        }

        if (InputManager.Instance.HasUnassignedKeyMappings)
        {
            GUI.contentColor = Color.red;
            GUI.Label(new Rect(OptionsTheme.Margin + buttonWidth + 8, buttonY, InnerWidth - 2 * buttonWidth - 16, OptionsTheme.TabHeight), LocalizedStrings.UnassignedKeyMappingsWarningMsg, OptionsTheme.Warning);
            GUI.contentColor = Color.white;
        }

        if (_selectedOptionsTab == TAB_CONTROL && !ApplicationDataManager.IsMobile && GUITools.Button(new Rect(OptionsTheme.Margin, buttonY, buttonWidth, OptionsTheme.TabHeight), new GUIContent(LocalizedStrings.ResetDefaults), OptionsTheme.Button))
        {
            InputManager.Instance.Reset();
        }
        else if (_selectedOptionsTab == TAB_CROSSHAIR && GUITools.Button(new Rect(OptionsTheme.Margin, buttonY, buttonWidth, OptionsTheme.TabHeight), new GUIContent(LocalizedStrings.ResetDefaults), OptionsTheme.Button))
        {
            CrosshairSettings.Current.ResetDefaults();
            CrosshairSettings.Current.Save();
            GUIUtility.keyboardControl = 0;
        }
        else if (_selectedOptionsTab == TAB_VIDEO)
        {
            GUI.Label(new Rect(OptionsTheme.Margin, buttonY, 150, OptionsTheme.TabHeight), "FPS: " + (1 / Time.smoothDeltaTime).ToString("F1"), OptionsTheme.Label);
        }
        GUI.enabled = true;
        OptionsTheme.DropdownOverlay();
    }

    private void DrawScreenResChangePanel()
    {
        GUI.depth = (int)GuiDepth.Popup;
        DrawTitle("Changing Screen Resolution...");
        OptionsTheme.Divider(new Rect(OptionsTheme.Margin, TabsY + OptionsTheme.TabHeight, InnerWidth, 1));

        GUI.BeginGroup(new Rect(OptionsTheme.Margin, 55, InnerWidth, ContentHeight), string.Empty, OptionsTheme.Content);
        {
            GUI.Label(new Rect(8, 18, InnerWidth - 16, 20), "Do you want to choose new resolution: " + _screenResText[_newScreenResIndex] + " ?", OptionsTheme.LabelLarge);
            GUI.Label(new Rect(0, 0, InnerWidth, ContentHeight), ((int)_screenResChangeDelay).ToString(), OptionsTheme.Countdown);
        }
        GUI.EndGroup();

        float buttonWidth = InnerWidth / 5;
        float buttonY = _rect.height - OptionsTheme.Margin - OptionsTheme.TabHeight;
        if (GUITools.Button(new Rect(_rect.width - OptionsTheme.Margin - 2 * buttonWidth - 8, buttonY, buttonWidth, OptionsTheme.TabHeight), new GUIContent(LocalizedStrings.OkCaps), OptionsTheme.Button))
        {
            ScreenResolutionManager.SetResolution(_newScreenResIndex, true);

            _screenResChangeDelay = 0;
            GuiLockController.ReleaseLock(GuiDepth.Popup);
        }

        if (GUITools.Button(new Rect(_rect.width - OptionsTheme.Margin - buttonWidth, buttonY, buttonWidth, OptionsTheme.TabHeight), new GUIContent(LocalizedStrings.CancelCaps), OptionsTheme.Button))
        {
            _screenResChangeDelay = 0;
            GuiLockController.ReleaseLock(GuiDepth.Popup);

            if (_isFullscreenBefore)
                ScreenResolutionManager.IsFullScreen = true;
        }
    }

    private void DoGeneralGroup()
    {
        // Mobile only: a Display group with the screen edge margin below Misc.
        bool showDisplay = MobileMenuScale.Active;
        float height = showDisplay ? 245 : 120;
        float width = (_rect.height - 55 - 46) < height ? _rect.width - 65 : _rect.width - 50;
        _scrollControls = GUITools.BeginScrollView(new Rect(1, 1, _rect.width - 33, ContentHeight - 2), _scrollControls, new Rect(0, 0, _rect.width - 50, height));
        {
            DrawGroupControl(new Rect(GroupMarginX, 20, width, 105), LocalizedStrings.Misc, OptionsTheme.GroupTitle);
            GUI.BeginGroup(new Rect(GroupMarginX, 20, width, 105));
            {
                ApplicationDataManager.ApplicationOptions.GameplayAutoPickupEnabled = OptionsTheme.Toggle(new Rect(12, 15, 200, 20), ApplicationDataManager.ApplicationOptions.GameplayAutoPickupEnabled, LocalizedStrings.AutoPickupWeapons);
                ApplicationDataManager.ApplicationOptions.GameplayAutoEquipEnabled = OptionsTheme.Toggle(new Rect(12, 35, 200, 20), ApplicationDataManager.ApplicationOptions.GameplayAutoEquipEnabled, LocalizedStrings.AutoEquipWeapons);
                // The old grey 4.3 look for Options and Create Game, for players who prefer it.
                ApplicationDataManager.ApplicationOptions.LegacyHud = OptionsTheme.Toggle(new Rect(12, 55, 200, 20), ApplicationDataManager.ApplicationOptions.LegacyHud, "Enable Legacy HUD");
            }
            GUI.EndGroup();

            if (showDisplay)
            {
                DrawGroupControl(new Rect(GroupMarginX, 145, width, 90), "Display", OptionsTheme.GroupTitle);
                GUI.BeginGroup(new Rect(GroupMarginX, 145, width, 90));
                {
                    // Distance from the left/right screen edges (camera cutout, rounded corners, curved
                    // edges). Far left = Auto: use the cutout the device reports. Otherwise an exact
                    // margin in millimetres in place of the reported inset (smaller or larger).
                    float margin = ApplicationDataManager.ApplicationOptions.MobileScreenEdgeMargin;
                    GUI.Label(new Rect(15, 17, 135, 30), "Screen Edge Margin", OptionsTheme.Label);
                    float s = Mathf.Round(OptionsTheme.Slider(new Rect(155, 25, 200, 30), margin, MobileMenuScale.EdgeMarginAuto, MobileMenuScale.MaxEdgeMarginMm));
                    GUI.Label(new Rect(370, 17, 100, 30), s < 0 ? "Auto" : s.ToString("N0") + " mm", OptionsTheme.Label);
                    if (s != margin)
                    {
                        ApplicationDataManager.ApplicationOptions.MobileScreenEdgeMargin = s;
                    }

                    ApplicationDataManager.ApplicationOptions.MobileScreenEdgeSymmetric = OptionsTheme.Toggle(new Rect(15, 55, 220, 30),
                        ApplicationDataManager.ApplicationOptions.MobileScreenEdgeSymmetric, "Symmetric safe area");
                }
                GUI.EndGroup();
            }
        }
        GUITools.EndScrollView();
    }

    private const int GroupMarginX = 8;

    private void Update()
    {
        if (_screenResChangeDelay > 0)
        {
            _screenResChangeDelay -= Time.deltaTime;

            if (_screenResChangeDelay <= 0)
                GuiLockController.ReleaseLock(GuiDepth.Popup);
        }

        if (Input.GetMouseButtonUp(0) && graphicsChanged)
        {
            UpdateApplicationFrameRate();
            UpdateMaxQueuedFrames();
            UpdateTextureQuality();
            UpdateVSyncCount();
            UpdateAntiAliasing();

            graphicsChanged = false;
        }
    }

    private void SyncGraphicsSettings()
    {
        _currentQuality = QualitySettings.GetQualityLevel();

        _limitFrameRate = ApplicationDataManager.ApplicationOptions.GeneralLimitFrameRate;
        _targetFrameRate = ApplicationDataManager.ApplicationOptions.GeneralTargetFrameRate;
        _textureQuality = MasterTextureLimit - QualitySettings.globalTextureMipmapLimit;
        _queuedFrames = QualitySettings.maxQueuedFrames;

        // Only read the active AA here. This runs every time the panel opens, and
        // forcing AA by quality level reset a saved custom value to Off. Choosing
        // a preset still applies its AA via QualitySettings.SetQualityLevel.
        switch (QualitySettings.antiAliasing)
        {
            case 2: _antiAliasing = 1; break;
            case 4: _antiAliasing = 2; break;
            case 8: _antiAliasing = 3; break;
            default: _antiAliasing = 0; break;
        }

        _waterQuality = ApplicationDataManager.ApplicationOptions.VideoWaterMode;
        _vsync = QualitySettings.vSyncCount;
    }

    public static bool HorizontalScrollbar(Rect rect, string title, ref float value, float min, float max)
    {
        var v = value;
        GUI.BeginGroup(rect);
        {
            GUI.Label(new Rect(0, 4, rect.width, rect.height), title, OptionsTheme.Label);
            value = OptionsTheme.Slider(new Rect(150, 10, rect.width - 200, 30), value, min, max);
            GUI.Label(new Rect(rect.width - 40, 4, 50, rect.height), value < 0 ? "Auto" : Mathf.RoundToInt(value).ToString(), OptionsTheme.Label);
        }
        GUI.EndGroup();
        return value != v;
    }

    public static bool HorizontalGridbar(Rect rect, string title, ref int value, string[] set)
    {
        var v = value;
        GUI.BeginGroup(rect);
        {
            GUI.Label(new Rect(0, 5, rect.width, rect.height), title, OptionsTheme.Label);
            value = GUI.SelectionGrid(new Rect(150, 5, rect.width - 200, 30), value, set, set.Length, OptionsTheme.Choice);
        }
        GUI.EndGroup();
        return value != v;
    }

    public static bool DrawCustomToggle(Rect rect, bool value, string label)
    {
        return OptionsTheme.Toggle(rect, value, label);
    }

    private void DoVideoGroup()
    {
        GUI.skin = OptionsTheme.Skin;

        Rect videoRect = new Rect(1, 1, _rect.width - 33, ContentHeight - 2);
        Rect contentRect = new Rect(0, 0, _desiredWidth, _rect.height + 200 - 55 - 46 - 20);

        int spacing = 10;
        int boxWidth = 150;
        int resHeight = _screenResText.Length * 16 + 16;

        float width = videoRect.width - GroupMarginX - GroupMarginX - 20;

        if (Application.platform != RuntimePlatform.WebGLPlayer || showResolutions)
        {
            contentRect.height += _screenResText.Length * 16;
        }

        _scrollVideo = GUITools.BeginScrollView(videoRect, _scrollVideo, contentRect);
        {
            GUI.enabled = true;

            int qindex = GUI.SelectionGrid(new Rect(0, 5, videoRect.width - 10, 22), _currentQuality, qualitySet, qualitySet.Length, OptionsTheme.Choice);
            if (qindex != _currentQuality)
            {
                SetCurrentQuality(qindex);
                SfxManager.Play2dAudioClip(SoundEffectType.UIButtonClick);
            }

            if (DrawCustomToggle(new Rect(GroupMarginX + 4, 33, 140, 24), _limitFrameRate, LocalizedStrings.LimitFramerate) != _limitFrameRate)
            {
                _limitFrameRate = !_limitFrameRate;
                UpdateApplicationFrameRate();
            }
            GUI.enabled = _limitFrameRate;
            if (HorizontalScrollbar(new Rect(GroupMarginX, 30, width, 30), string.Empty, ref _targetFrameRate, 30, 500))
            {
                // 5 fps steps, 144 sticky
                _targetFrameRate = Mathf.Abs(_targetFrameRate - 144) < 3 ? 144 : Mathf.Round(_targetFrameRate / 5) * 5;
                _vsync = 0;
                graphicsChanged = true;
            }
            GUI.enabled = true;
            if (HorizontalScrollbar(new Rect(GroupMarginX, 60, width, 30), "Max Queued Frames:", ref _queuedFrames, 0, 10))
            {
                graphicsChanged = true;
            }

            if (HorizontalScrollbar(new Rect(GroupMarginX, 90, width, 30), "Texture Quality:", ref _textureQuality, 0, MasterTextureLimit))
            {
                graphicsChanged = true;
                SetCurrentQuality(qualitySet.Length - 1);
            }
            if (HorizontalGridbar(new Rect(GroupMarginX, 120, width, 30), "VSync:", ref _vsync, vsyncSet))
            {
                _limitFrameRate = false;
                graphicsChanged = true;
                SetCurrentQuality(qualitySet.Length - 1);
            }
            if (HorizontalGridbar(new Rect(GroupMarginX, 150, width, 30), "Anti Aliasing:", ref _antiAliasing, antiAliasingSet))
            {
                graphicsChanged = true;
                SetCurrentQuality(qualitySet.Length - 1);
            }
            if (HorizontalGridbar(new Rect(GroupMarginX, 180, width, 30), "Water Quality:", ref _waterQuality, waterSet))
            {
                ApplicationDataManager.ApplicationOptions.VideoWaterMode = _waterQuality;
                SetCurrentQuality(qualitySet.Length - 1);
            }
            bool fovWide = ApplicationDataManager.ApplicationOptions.VideoFOV >= ApplicationOptions.VideoFOVWide;
            if (DrawCustomToggle(new Rect(GroupMarginX + 4, 213, 200, 24), fovWide, "FOV Mode") != fovWide)
            {
                ApplicationDataManager.ApplicationOptions.VideoFOV = fovWide ? ApplicationOptions.VideoFOVNormal : ApplicationOptions.VideoFOVWide;
                if (LevelCamera.Exists && !LevelCamera.Instance.IsZoomedIn)
                    LevelCamera.Instance.ResetZoom();
            }

            // Post-Processing is a 0-100 strength slider (instead of a plain toggle).
            // Different maps need different intensities: 0 disables entirely, 100
            // is full vibrance/bloom/vignette. Uses the same HorizontalScrollbar
            // helper as FOV/Target Framerate/Texture Quality so the style matches
            // the rest of the Video tab exactly.
            int prevStrength = ApplicationDataManager.ApplicationOptions.VideoPostProcessingStrength;
            float strength = prevStrength;
            if (HorizontalScrollbar(new Rect(GroupMarginX, 240, width, 30), "Post Processing:", ref strength, 0f, 100f))
            {
                ApplicationDataManager.ApplicationOptions.VideoPostProcessingStrength = Mathf.RoundToInt(strength);
                if (RenderSettingsController.Instance != null)
                    RenderSettingsController.Instance.EnableImageEffects();
                ApplicationDataManager.ApplicationOptions.SaveApplicationOptions();
            }

            // Show FPS stays as a checkbox — it's binary, no reason to slider it.
            bool prevShowFps = ApplicationDataManager.ApplicationOptions.VideoShowFps;
            ApplicationDataManager.ApplicationOptions.VideoShowFps = DrawCustomToggle(
                new Rect(GroupMarginX + 4, 272, 200, 24),
                ApplicationDataManager.ApplicationOptions.VideoShowFps,
                "Show FPS");

            if (prevShowFps != ApplicationDataManager.ApplicationOptions.VideoShowFps)
            {
                ApplicationDataManager.ApplicationOptions.SaveApplicationOptions();
            }

            //// EFFECTS
            //DrawGroupControl(new Rect(GroupMarginX, 230, width, 45), LocalizedStrings.Effects, OptionsTheme.GroupTitle);
            //GUI.BeginGroup(new Rect(GroupMarginX, 230, width, 45));
            //{
            //    GUI.changed = false;
            //    ApplicationDataManager.ApplicationOptions.VideoBloomAndFlares = OptionsTheme.Toggle(new Rect(10, 15, 100, 20), ApplicationDataManager.ApplicationOptions.VideoBloomAndFlares, "Bloom effect");
            //    if (!Application.isWebPlayer)
            //    {
            //        ApplicationDataManager.ApplicationOptions.VideoVignetting = OptionsTheme.Toggle(new Rect(120, 15, 100, 20), ApplicationDataManager.ApplicationOptions.VideoVignetting, "Vignetting");
            //    }
            //    ApplicationDataManager.ApplicationOptions.VideoMotionBlur = OptionsTheme.Toggle(new Rect(230, 15, 100, 20), ApplicationDataManager.ApplicationOptions.VideoMotionBlur, "Motion Blur");
            //    if (GUI.changed)
            //    {
            //        CmuneEventHandler.Route(new ImageEffectsUpdate());
            //    }
            //}
            //GUI.EndGroup();
            int resolutionY = 318;  // below Show FPS (y 272..296), with room for the group title above the frame

            //RESOLUTIONS (standalone)
            if (Application.platform != RuntimePlatform.WebGLPlayer || showResolutions)
            {
                DrawGroupControl(new Rect(GroupMarginX, resolutionY, width, resHeight), LocalizedStrings.ScreenResolution, OptionsTheme.GroupTitle);
                GUI.BeginGroup(new Rect(GroupMarginX, resolutionY, width, resHeight));
                {
                    GUI.changed = false;
                    Rect grid = new Rect(10, 10, spacing + boxWidth * 2, resHeight);
                    int index = OptionsTheme.RadioList(grid, ScreenResolutionManager.CurrentResolutionIndex, _screenResText, 16f);
                    if (index != ScreenResolutionManager.CurrentResolutionIndex)
                    {
                        if (INSTANT_SCREEN_RES_CHANGE)
                        {
                            ScreenResolutionManager.SetResolution(index, Screen.fullScreen);
                        }
                        else
                        {
                            ShowScreenResChangeConfirmation(ScreenResolutionManager.CurrentResolutionIndex, index);
                        }
                    }
                }
                GUI.EndGroup();
            }
        }
        GUITools.EndScrollView();
    }

    private void DoAudioGroup()
    {
        // Two more rows than 4.3.8: the world volume (map sounds + weapon spin) and the menu music choice.
        float groupHeight = 190;
        float height = groupHeight + 20;
        float width = (_rect.height - 55 - 46) < height ? _rect.width - 65 : _rect.width - 50;
        _scrollControls = GUITools.BeginScrollView(new Rect(1, 1, _rect.width - 33, ContentHeight - 2), _scrollControls, new Rect(0, 0, _rect.width - 50, height));
        {
            DrawGroupControl(new Rect(GroupMarginX, 20, width, groupHeight), LocalizedStrings.Volume, OptionsTheme.GroupTitle);
            GUI.BeginGroup(new Rect(GroupMarginX, 20, width, groupHeight));
            {
                ApplicationDataManager.ApplicationOptions.AudioEnabled = !OptionsTheme.Toggle(new Rect(15, 165, 100, 30), !ApplicationDataManager.ApplicationOptions.AudioEnabled, LocalizedStrings.Mute);
                if (GUI.changed)
                {
                    GUI.changed = false;
                    SfxManager.EnableAudio(ApplicationDataManager.ApplicationOptions.AudioEnabled);
                }

                GUITools.PushGUIState();
                GUI.enabled = ApplicationDataManager.ApplicationOptions.AudioEnabled;

                GUI.Label(new Rect(15, 10, 100, 30), LocalizedStrings.MasterVolume, OptionsTheme.Label);
                ApplicationDataManager.ApplicationOptions.AudioMasterVolume = OptionsTheme.Slider(new Rect(115, 17, 200, 30), Mathf.Clamp01(ApplicationDataManager.ApplicationOptions.AudioMasterVolume), 0, 1);
                if (GUI.changed)
                {
                    GUI.changed = false;
                    SfxManager.UpdateMasterVolume();
                    //PlayAudioVolumnChangeSound(ApplicationDataManager.Settings.AudioMasterVolume);
                }
                GUI.Label(new Rect(320, 10, 100, 30), (ApplicationDataManager.ApplicationOptions.AudioMasterVolume * 100).ToString("f0") + " %", OptionsTheme.Label);

                GUI.Label(new Rect(15, 40, 100, 30), LocalizedStrings.MusicVolume, OptionsTheme.Label);
                ApplicationDataManager.ApplicationOptions.AudioMusicVolume = OptionsTheme.Slider(new Rect(115, 47, 200, 30), Mathf.Clamp01(ApplicationDataManager.ApplicationOptions.AudioMusicVolume), 0, 1);
                if (GUI.changed)
                {
                    GUI.changed = false;
                    SfxManager.UpdateMusicVolume();
                    //PlayAudioVolumnChangeSound(ApplicationDataManager.Settings.AudioMusicVolume);
                }
                GUI.Label(new Rect(320, 40, 100, 30), (ApplicationDataManager.ApplicationOptions.AudioMusicVolume * 100).ToString("f0") + " %", OptionsTheme.Label);

                GUI.Label(new Rect(15, 70, 100, 30), LocalizedStrings.EffectsVolume, OptionsTheme.Label);
                ApplicationDataManager.ApplicationOptions.AudioEffectsVolume = OptionsTheme.Slider(new Rect(115, 77, 200, 30), Mathf.Clamp01(ApplicationDataManager.ApplicationOptions.AudioEffectsVolume), 0, 1);
                if (GUI.changed)
                {
                    GUI.changed = false;
                    SfxManager.UpdateEffectsVolume();
                    //PlayAudioVolumnChangeSound(ApplicationDataManager.Settings.AudioEffectsVolume);
                }
                GUI.Label(new Rect(320, 70, 100, 30), (ApplicationDataManager.ApplicationOptions.AudioEffectsVolume * 100).ToString("f0") + " %", OptionsTheme.Label);

                    // Map sounds (ambience, jump pads, doors) and the spin-up / run-down of spinning guns
                // (Battlesnake right click, UMG after shooting). Weapons read it when the sound starts.
                GUI.Label(new Rect(15, 100, 100, 30), LocalizedStrings.WorldVolume, OptionsTheme.Label);
                ApplicationDataManager.ApplicationOptions.AudioWorldVolume = OptionsTheme.Slider(new Rect(115, 107, 200, 30), Mathf.Clamp01(ApplicationDataManager.ApplicationOptions.AudioWorldVolume), 0, 1);
                if (GUI.changed)
                {
                    GUI.changed = false;
                    SfxManager.UpdateMapVolume();
                }
                GUI.Label(new Rect(320, 100, 100, 30), (ApplicationDataManager.ApplicationOptions.AudioWorldVolume * 100).ToString("f0") + " %", OptionsTheme.Label);

            DoMenuMusicChoice(130);

                GUITools.PopGUIState();
            }
            GUI.EndGroup();
        }
        GUITools.EndScrollView();
    }

    // Menu music: UberStrike 4.3 or Steam. Saved right away, so it is kept after a restart.
    private void DoMenuMusicChoice(float y)
    {
        ApplicationOptions options = ApplicationDataManager.ApplicationOptions;
        GUI.Label(new Rect(15, y, 100, 30), "Menu Music:", OptionsTheme.Label);
        bool steam = options.AudioSteamMenuMusic;
        if (OptionsTheme.Toggle(new Rect(115, y + 3, 120, 30), !steam, "UberStrike 4.3") && steam) steam = false;
        if (OptionsTheme.Toggle(new Rect(245, y + 3, 120, 30), steam, "Steam") && !steam) steam = true;
        GUI.changed = false;
        if (steam == options.AudioSteamMenuMusic) return;

        options.AudioSteamMenuMusic = steam;
        CmunePrefs.WriteKey(CmunePrefs.Key.Options_AudioSteamMenuMusic, steam);
        PlayerPrefs.Save();
        BackgroundMusicPlayer.Instance.UpdateTrack();
    }

    private void DoControlsGroup()
    {
        GUITools.PushGUIState();
        GUI.enabled = _targetMap == null;

        GUI.skin = OptionsTheme.Skin;
        if (!TouchInput.IsSupported)
        {
        _scrollControls = GUITools.BeginScrollView(new Rect(1, 3, _rect.width - 33, ContentHeight - 4), _scrollControls, new Rect(0, 0, _rect.width - 50, 210 + _keyCount * 21)); //720 + 15));
        {
            DrawGroupControl(new Rect(GroupMarginX, 20, _rect.width - 65, 65), LocalizedStrings.Mouse, OptionsTheme.GroupTitle);
            GUI.BeginGroup(new Rect(GroupMarginX, 20, _rect.width - 65, 65));
            {
                GUI.Label(new Rect(15, 10, 130, 30), LocalizedStrings.MouseSensitivity, OptionsTheme.Label);
                float s = OptionsTheme.Slider(new Rect(155, 17, 200, 30), ApplicationDataManager.ApplicationOptions.InputXMouseSensitivity, 0.1f, 10);
                GUI.Label(new Rect(370, 10, 100, 30), ApplicationDataManager.ApplicationOptions.InputXMouseSensitivity.ToString("N1"), OptionsTheme.Label);
                if (s != ApplicationDataManager.ApplicationOptions.InputXMouseSensitivity)
                {
                    ApplicationDataManager.ApplicationOptions.InputXMouseSensitivity = Mathf.Round(s * 10f) / 10f;
                }

                bool invert = OptionsTheme.Toggle(new Rect(15, 38, 200, 30), ApplicationDataManager.ApplicationOptions.InputInvertMouse, LocalizedStrings.InvertMouseButtons);
                if (invert != ApplicationDataManager.ApplicationOptions.InputInvertMouse)
                {
                    ApplicationDataManager.ApplicationOptions.InputInvertMouse = invert;
                }

            }
            GUI.EndGroup();

            int yOffset = 105;
            if (Input.GetJoystickNames().Length > 0)
            {
                DrawGroupControl(new Rect(GroupMarginX, 105, _rect.width - 65, 50), LocalizedStrings.Gamepad, OptionsTheme.GroupTitle);
                GUI.BeginGroup(new Rect(GroupMarginX, 105, _rect.width - 65, 50));
                {
                    bool b = OptionsTheme.Toggle(new Rect(15, 15, 400, 30), InputManager.Instance.IsGamepadEnabled, Input.GetJoystickNames()[0]);
                    if (b != InputManager.Instance.IsGamepadEnabled)
                    {
                        InputManager.Instance.IsGamepadEnabled = b;
                    }
                }
                GUI.EndGroup();
                yOffset += 70;
            }
            else if (InputManager.Instance.IsGamepadEnabled)
            {
                //turn off IsGamepadEnabled dynamically if joystick is removed during session
                InputManager.Instance.IsGamepadEnabled = false;
            }

            DrawGroupControl(new Rect(GroupMarginX, yOffset, _rect.width - 65, _keyCount * 21 + 20), LocalizedStrings.Keyboard, OptionsTheme.GroupTitle);
            GUI.BeginGroup(new Rect(8, yOffset, _rect.width - 65, _keyCount * 21 + 20));
            {
                DoInputControlMapping(new Rect(5, 5, _rect.width - 60, _keyCount * 21 + 20));
            }
            GUI.EndGroup();
        }
        GUITools.EndScrollView();
        }
        else
        {
        _scrollControls = GUITools.BeginScrollView(new Rect(1, 3, _rect.width - 33, ContentHeight - 4), _scrollControls, new Rect(0, 0, _rect.width - 50, 100));
        {
            GUI.BeginGroup(new Rect(8, 20, _rect.width - 65, 95), string.Empty, OptionsTheme.Group);
            {
                bool multiTouch = OptionsTheme.Toggle(new Rect(15, 17, 200, 30), ApplicationDataManager.ApplicationOptions.UseMultiTouch, LocalizedStrings.UseMultiTouchInput);
                if (multiTouch != ApplicationDataManager.ApplicationOptions.UseMultiTouch)
                {
                    if (multiTouch)
                    {
                        PanelManager.Instance.ClosePanel(PanelType.Options);
                        PopupSystem.ShowMessage("Multi-touch hints", "To use the multi-touch interface:\n* Touch anywhere to aim\n* While aiming, tap a second finger to shoot\n* In iPad Settings under General, disable 'Multitasking Gestures' as they can interrupt the game", PopupSystem.AlertType.OK, UseMultiTouch);
                    }
                    else
                    {
                        ApplicationDataManager.ApplicationOptions.UseMultiTouch = multiTouch;
                    }
                }

                GUI.Label(new Rect(15, 30, 130, 30), LocalizedStrings.LookSensitivity, OptionsTheme.Label);
                float s = OptionsTheme.Slider(new Rect(155, 38, 200, 30), ApplicationDataManager.ApplicationOptions.TouchLookSensitivity, 0.5f, 3.0f);
                GUI.Label(new Rect(370, 30, 100, 30), ApplicationDataManager.ApplicationOptions.TouchLookSensitivity.ToString("N1"), OptionsTheme.Label);
                if (s != ApplicationDataManager.ApplicationOptions.TouchLookSensitivity)
                {
                    ApplicationDataManager.ApplicationOptions.TouchLookSensitivity = s;
                }

                if (!multiTouch)
                {
                    GUI.Label(new Rect(15, 60, 130, 30), LocalizedStrings.JoystickSensitivity, OptionsTheme.Label);
                    s = OptionsTheme.Slider(new Rect(155, 69, 200, 30), ApplicationDataManager.ApplicationOptions.TouchMoveSensitivity, 0.5f, 3.0f);
                    GUI.Label(new Rect(370, 60, 100, 30), ApplicationDataManager.ApplicationOptions.TouchMoveSensitivity.ToString("N1"), OptionsTheme.Label);
                    if (s != ApplicationDataManager.ApplicationOptions.TouchMoveSensitivity)
                    {
                        ApplicationDataManager.ApplicationOptions.TouchMoveSensitivity = s;
                    }

                }
            }
            GUI.EndGroup();
            GUI.Label(new Rect(8 + 18, 20 - 8, GetWidth(LocalizedStrings.TouchInput), 16), LocalizedStrings.TouchInput, OptionsTheme.GroupTitle);
        }
        GUITools.EndScrollView();
        }
        GUITools.PopGUIState();
    }

    private void UseMultiTouch()
    {
        ApplicationDataManager.ApplicationOptions.UseMultiTouch = true;
        PanelManager.Instance.OpenPanel(PanelType.Options);
    }

    private void DoSysInfoGroup()
    {
        GUI.skin = OptionsTheme.Skin;
        float height = 1450 + ((GameServerManager.Instance.PhotonServerCount > 0) ? (GameServerManager.Instance.PhotonServerCount * 20) + 60 : 80);
        float width = Mathf.Max(_rect.width, OptionsTheme.Label.CalcSize(new GUIContent("Absolute URL : " + ApplicationDataManager.Instance.LocalSystemInfo.AbsoluteURL)).x) + 100;

        _scrollControls = GUITools.BeginScrollView(new Rect(1, 1, _rect.width - 33, ContentHeight - 2), _scrollControls, new Rect(0, 0, width + 15, height));//new Rect(0, 0, _rect.width - 50, height));
        {
            //System
            Rect systemGroupRect = new Rect(8, 20, width, 340);
            DrawGroupControl(systemGroupRect, "System", OptionsTheme.GroupTitle);
            GUI.BeginGroup(systemGroupRect);
            {
                DrawContent(new Rect(16, 20, 400, 20), "Operating System", ApplicationDataManager.Instance.LocalSystemInfo.OperatingSystem);
                DrawContent(new Rect(16, 40, 400, 20), "Processor Type", ApplicationDataManager.Instance.LocalSystemInfo.ProcessorType);
                DrawContent(new Rect(16, 60, 400, 20), "Processor Count", ApplicationDataManager.Instance.LocalSystemInfo.ProcessorCount);
                DrawContent(new Rect(16, 80, 400, 20), "System Memory Size", ApplicationDataManager.Instance.LocalSystemInfo.SystemMemorySize);
                DrawContent(new Rect(16, 120, 400, 20), "Graphics Device Name", ApplicationDataManager.Instance.LocalSystemInfo.GraphicsDeviceName);
                DrawContent(new Rect(16, 140, 400, 20), "Graphics Device Vendor", ApplicationDataManager.Instance.LocalSystemInfo.GraphicsDeviceVendor);
                DrawContent(new Rect(16, 160, 400, 20), "Graphics Device Version", ApplicationDataManager.Instance.LocalSystemInfo.GraphicsDeviceVersion);
                DrawContent(new Rect(16, 180, 400, 20), "Graphics Memory Size", ApplicationDataManager.Instance.LocalSystemInfo.GraphicsMemorySize);
                DrawContent(new Rect(16, 200, 400, 20), "Graphics Shader Level", ApplicationDataManager.Instance.LocalSystemInfo.GraphicsShaderLevel);
                DrawContent(new Rect(16, 220, 400, 20), "Graphics Pixel Fill Rate", ApplicationDataManager.Instance.LocalSystemInfo.GraphicsPixelFillRate + " Megapixels/Sec");
                DrawContent(new Rect(16, 240, 400, 20), "Supports Image Effects", ApplicationDataManager.Instance.LocalSystemInfo.SupportsImageEffects);
                DrawContent(new Rect(16, 260, 400, 20), "Supports Render Textures", ApplicationDataManager.Instance.LocalSystemInfo.SupportsRenderTextures);
                DrawContent(new Rect(16, 280, 400, 20), "Supports Shadows", ApplicationDataManager.Instance.LocalSystemInfo.SupportsShadows);
                DrawContent(new Rect(16, 300, 400, 20), "Supports Vertex Programs", ApplicationDataManager.Instance.LocalSystemInfo.SupportsVertexPrograms);
            }
            GUI.EndGroup();

            //Application
            Rect applicationGroupRect = new Rect(8, 376, width, 220);
            DrawGroupControl(applicationGroupRect, "Application", OptionsTheme.GroupTitle);
            GUI.BeginGroup(applicationGroupRect);
            {
                //DrawGroupLabel(new Rect(16, 20, 400, 20), "Platform", string.Format("{0}, Build ({1}), Channel ({2})", ApplicationDataManager.Instance.LocalSystemInfo.Platform, ApplicationDataManager.BuildType.ToString(), ApplicationDataManager.Channel.ToString()));
                DrawContent(new Rect(16, 20, 400, 20), "Platform", string.Format("{0}, Build ({1}), Channel ({2})", ApplicationDataManager.Instance.LocalSystemInfo.Platform, ApplicationDataManager.BuildType, ApplicationDataManager.Channel));
                DrawContent(new Rect(16, 40, 400, 20), "Run In Background", ApplicationDataManager.Instance.LocalSystemInfo.RunInBackground);
                DrawContent(new Rect(16, 60, width, 20), "Absolute URL", ApplicationDataManager.Instance.LocalSystemInfo.AbsoluteURL);
                DrawContent(new Rect(16, 80, width, 20), "Data Path", ApplicationDataManager.Instance.LocalSystemInfo.DataPath);
                DrawContent(new Rect(16, 100, 400, 20), "Background Loading Priority", ApplicationDataManager.Instance.LocalSystemInfo.BackgroundLoadingPriority);
                DrawContent(new Rect(16, 120, width, 20), "Src Value", ApplicationDataManager.Instance.LocalSystemInfo.SrcValue);
                DrawContent(new Rect(16, 140, 400, 20), "System Language", ApplicationDataManager.Instance.LocalSystemInfo.SystemLanguage);
                DrawContent(new Rect(16, 160, 400, 20), "Target Frame Rate", ApplicationDataManager.Instance.LocalSystemInfo.TargetFrameRate);
                DrawContent(new Rect(16, 180, 400, 20), "Unity Version", ApplicationDataManager.Instance.LocalSystemInfo.UnityVersion);
            }
            GUI.EndGroup();

            //Physics
            Rect phsyicsGroupRect = new Rect(8, 616, width, 200);
            DrawGroupControl(phsyicsGroupRect, "Physics", OptionsTheme.GroupTitle);
            GUI.BeginGroup(phsyicsGroupRect);
            {
                DrawContent(new Rect(16, 20, 400, 20), "Gravity", ApplicationDataManager.Instance.LocalSystemInfo.Gravity);
                DrawContent(new Rect(16, 40, 400, 20), "Bounce Threshold", ApplicationDataManager.Instance.LocalSystemInfo.BounceThreshold);
                DrawContent(new Rect(16, 60, 400, 20), "Max Angular Velocity", ApplicationDataManager.Instance.LocalSystemInfo.MaxAngularVelocity);
                DrawContent(new Rect(16, 80, 400, 20), "Min Penetration For Penalty", ApplicationDataManager.Instance.LocalSystemInfo.MinPenetrationForPenalty);
                DrawContent(new Rect(16, 100, 400, 20), "Penetration Penalty Force", ApplicationDataManager.Instance.LocalSystemInfo.PenetrationPenaltyForce);
                DrawContent(new Rect(16, 120, 400, 20), "Sleep Angular Velocity", ApplicationDataManager.Instance.LocalSystemInfo.SleepAngularVelocity);
                DrawContent(new Rect(16, 140, 400, 20), "Sleep Velocity", ApplicationDataManager.Instance.LocalSystemInfo.SleepVelocity);
                DrawContent(new Rect(16, 160, 400, 20), "Solver Iteration Count", ApplicationDataManager.Instance.LocalSystemInfo.SolverIterationCount);
            }
            GUI.EndGroup();

            //Render Settings
            Rect rendersettingsGroupRect = new Rect(8, 836, width, 180);
            DrawGroupControl(rendersettingsGroupRect, "Render Settings", OptionsTheme.GroupTitle);
            GUI.BeginGroup(rendersettingsGroupRect);
            {
                DrawContent(new Rect(16, 20, 400, 20), "Current Resolution", ApplicationDataManager.Instance.LocalSystemInfo.CurrentResolution);
                DrawContent(new Rect(16, 40, 400, 20), "Ambient Light", ApplicationDataManager.Instance.LocalSystemInfo.AmbientLight);
                DrawContent(new Rect(16, 60, 400, 20), "Flare Strength", ApplicationDataManager.Instance.LocalSystemInfo.FlareStrength);
                DrawContent(new Rect(16, 80, 400, 20), "Fog Enabled", ApplicationDataManager.Instance.LocalSystemInfo.FogEnabled);
                DrawContent(new Rect(16, 100, 400, 20), "Fog Color", ApplicationDataManager.Instance.LocalSystemInfo.FogColor);
                DrawContent(new Rect(16, 120, 400, 20), "Fog Density", ApplicationDataManager.Instance.LocalSystemInfo.FogDensity);
                DrawContent(new Rect(16, 140, 400, 20), "Halo Strength", ApplicationDataManager.Instance.LocalSystemInfo.HaloStrength);
            }
            GUI.EndGroup();

            //Quality Settings
            Rect qualitysettingsGroupRect = new Rect(8, 1036, width, 200);
            DrawGroupControl(qualitysettingsGroupRect, "Quality Settings", OptionsTheme.GroupTitle);
            GUI.BeginGroup(qualitysettingsGroupRect);
            {
                DrawContent(new Rect(16, 20, 400, 20), "Current Quality Level", ApplicationDataManager.Instance.LocalSystemInfo.CurrentQualityLevel);
                DrawContent(new Rect(16, 40, 400, 20), "Anisotropic Filtering", ApplicationDataManager.Instance.LocalSystemInfo.AnisotropicFiltering);
                DrawContent(new Rect(16, 60, 400, 20), "Master Texture Limit", ApplicationDataManager.Instance.LocalSystemInfo.MasterTextureLimit);
                DrawContent(new Rect(16, 80, 400, 20), "Max Queued Frames", ApplicationDataManager.Instance.LocalSystemInfo.MaxQueuedFrames);
                DrawContent(new Rect(16, 100, 400, 20), "Pixel Light Count", ApplicationDataManager.Instance.LocalSystemInfo.PixelLightCount);
                DrawContent(new Rect(16, 120, 400, 20), "Shadow Cascades", ApplicationDataManager.Instance.LocalSystemInfo.ShadowCascades);
                DrawContent(new Rect(16, 140, 400, 20), "Shadow Distance", ApplicationDataManager.Instance.LocalSystemInfo.ShadowDistance);
                DrawContent(new Rect(16, 160, 400, 20), "Soft Vegetation Enabled", ApplicationDataManager.Instance.LocalSystemInfo.SoftVegetationEnabled);
            }
            GUI.EndGroup();

            //Browser Info
            Rect browserInfoGroupRect = new Rect(8, 1256, width, 180);
            DrawGroupControl(browserInfoGroupRect, "Browser Information", OptionsTheme.GroupTitle);
            GUI.BeginGroup(browserInfoGroupRect);
            {
                DrawContent(new Rect(16, 20, 400, 20), "Browser Identifier", ApplicationDataManager.Instance.LocalSystemInfo.BrowserIdentifier);
                DrawContent(new Rect(16, 40, 400, 20), "Browser Version", ApplicationDataManager.Instance.LocalSystemInfo.BrowserVersion);
                DrawContent(new Rect(16, 60, 400, 20), "Browser Major Version", ApplicationDataManager.Instance.LocalSystemInfo.BrowserMajorVersion);
                DrawContent(new Rect(16, 80, 400, 20), "Browser Minor Version", ApplicationDataManager.Instance.LocalSystemInfo.BrowserMinorVersion);
                DrawContent(new Rect(16, 100, 400, 20), "Browser Engine", ApplicationDataManager.Instance.LocalSystemInfo.BrowserEngine);
                DrawContent(new Rect(16, 120, 400, 20), "Browser Engine Version", ApplicationDataManager.Instance.LocalSystemInfo.BrowserEngineVersion);
                DrawContent(new Rect(16, 140, 400, 20), "Browser User Agent", ApplicationDataManager.Instance.LocalSystemInfo.BrowserUserAgent);
            }
            GUI.EndGroup();

            //Game Server Ping Info
            Rect pingGameServerGroupRect;
            if (GameServerManager.Instance.PhotonServerCount > 0)
            {
                pingGameServerGroupRect = new Rect(8, 1456, width, GameServerManager.Instance.PhotonServerCount * 20 + 40);
                DrawGroupControl(pingGameServerGroupRect, "Game Servers", OptionsTheme.GroupTitle);
                GUI.BeginGroup(pingGameServerGroupRect);
                int i = 0;
                foreach (var gs in GameServerManager.Instance.PhotonServerList)
                {
                    DrawContent(new Rect(16, ++i * 20, 400, 20), "Server IP", string.Format("{0} Ping: {1}", gs.ConnectionString, gs.Latency));
                }
                GUI.EndGroup();
            }
            else
            {
                pingGameServerGroupRect = new Rect(8, 1456, width, 60);
                DrawGroupControl(pingGameServerGroupRect, "Game Servers", OptionsTheme.GroupTitle);
                GUI.BeginGroup(pingGameServerGroupRect);
                DrawContent(new Rect(16, 20, 400, 20), "Error", "No game servers currently available.");
                GUI.EndGroup();
            }
        }
        GUITools.EndScrollView();
    }

    private void DoInputControlMapping(Rect rect)
    {
        int i = 0;

        GUI.Label(new Rect(20, 13, 150, 20), LocalizedStrings.Movement, OptionsTheme.Label);
        GUI.Label(new Rect(220, 13, 150, 20), LocalizedStrings.KeyButton, OptionsTheme.Label);

        foreach (UserInputMap m in InputManager.Instance.KeyMapping.Values)
        {
            bool isEditing = m == _targetMap;
            GUI.Label(new Rect(20, 35 + (i * 20), 140, 20), m.Description, OptionsTheme.LabelSmall);

            if (m.IsConfigurable)
            {
                if (OptionsTheme.RadioButton(new Rect(180, 35 + (i * 20), 20, 20), isEditing))
                {
                    _targetMap = m;
                    Screen.lockCursor = true;
                }
            }

            if (isEditing)
            {
                GUI.enabled = true;
                GUI.TextField(new Rect(220, 35 + (i * 20), 100, 20), string.Empty);
                GUI.enabled = false;
            }
            else
            {
                GUI.contentColor = (m.Channel != null) ? Color.white : Color.red;
                GUI.Label(new Rect(220, 35 + (i * 20), 150, 20), m.Assignment, OptionsTheme.LabelSmall);
                GUI.contentColor = Color.white;
            }
            i++;
        }

        if (_targetMap != null)
        {
            if (Event.current.type == EventType.Layout && InputManager.Instance.ListenForNewKeyAssignment(_targetMap))
            {
                _targetMap = null;
                Screen.lockCursor = false;

                //avoid that the GUI event trigers any other kind of action
                Event.current.Use();
            }
        }
    }

    private void DrawGroupLabel(Rect position, string label, string text)
    {
        GUI.Label(position, label + ": " + text, OptionsTheme.LabelLarge);
    }

    private void DrawContent(Rect position, string label, string text)
    {
        GUI.Label(position, label + ": " + text, OptionsTheme.Label);
    }

    private void DrawGroupLabelWithWidth(Rect position, string label, string text)
    {
        string content = label + ": " + text;
        //OptionsTheme.LabelLarge.wordWrap = true;
        int width = Mathf.RoundToInt(BlueStonez.label_interparkbold_16pt.CalcSize(new GUIContent(content)).x);
        GUI.Label(new Rect(position.x, position.y, width, position.height), content, OptionsTheme.LabelLarge);
        _desiredWidth = (width > _desiredWidth) ? width : _desiredWidth;
        //OptionsTheme.LabelLarge.wordWrap = false;
    }

    #region Crosshair tab

    // Desktop panel size (menu units); the crosshair page needs the room. Mobile keeps 528 x 300.
    private const float DesktopWidth = 640;
    private const float DesktopHeight = 460;
    private const string CrosshairHexControl = "CrosshairHex";
    private const string CrosshairRenameControl = "CrosshairRename";
    private const string CrosshairImportControl = "CrosshairImport";
    private const float CrosshairRowHeight = 26;
    private const float CrosshairPreviewHeight = 100;
    private const float CrosshairProfileY = CrosshairPreviewHeight + 10;
    private const float CrosshairScrollTop = CrosshairProfileY + 32;
    private const float CrosshairSliderX = 250;

    private Vector2 _scrollCrosshair;
    private string _crosshairHex;
    private bool _crosshairPreviewLight = true;
    private bool _crosshairEnabled;
    private bool _crosshairRenaming;
    private string _crosshairRenameText;
    private bool _crosshairImportOpen;
    private string _crosshairImportText;
    private string _crosshairStatus;
    private float _crosshairStatusUntil;
    private float _rowY;
    private float _rowWidth;
    private Vector2 _rowToPanel;

    /// <summary>
    /// Crosshair tab: a live preview on top, the profile bar, below it every setting (legacy reticle or a custom
    /// crosshair). Changes are saved right away.
    /// </summary>
    private void DoCrosshairGroup()
    {
        CrosshairSettings s = CrosshairSettings.Current;
        float w = InnerWidth;
        _crosshairEnabled = GUI.enabled;

        DoCrosshairPreview(s, new Rect(0, 4, w, CrosshairPreviewHeight));
        DoCrosshairProfiles(w);
        s = CrosshairSettings.Current;

        const int crosshairRows = 10;
        const int lineRows = 10;
        float crosshairHeight = crosshairRows * CrosshairRowHeight + 20;
        float linesHeight = lineRows * CrosshairRowHeight + 20;
        float contentHeight = 20 + crosshairHeight + 30 + linesHeight + 30 + linesHeight + 10;
        float width = w - 20 - GroupMarginX;

        // The mouse wheel scrolls the settings anywhere on the tab (over the preview and profile bar too). Handled here,
        // before the scroll view, so it works whatever is under the mouse.
        Event wheel = Event.current;
        if (!_crosshairImportOpen && wheel.type == EventType.ScrollWheel && new Rect(0, 0, w, ContentHeight).Contains(wheel.mousePosition))
        {
            OptionsTheme.CloseDropdown();
            float maxScroll = Mathf.Max(0, contentHeight - (ContentHeight - CrosshairScrollTop - 2));
            _scrollCrosshair.y = Mathf.Clamp(_scrollCrosshair.y + wheel.delta.y * 20f, 0, maxScroll);
            wheel.Use();
        }

        if (_crosshairImportOpen)
        {
            DoCrosshairImport(w);
            GUI.enabled = _crosshairEnabled;
            s.Save();
            return;
        }

        _scrollCrosshair = GUITools.BeginScrollView(new Rect(1, CrosshairScrollTop, w - 1, ContentHeight - CrosshairScrollTop - 2), _scrollCrosshair, new Rect(0, 0, w - 20, contentHeight));
        {
            float y = 20;
            BeginCrosshairGroup("Crosshair", y, width, crosshairHeight);
            {
                GUI.enabled = _crosshairEnabled;
                s.Legacy = OptionsTheme.Toggle(new Rect(15, _rowY + 1, 320, 24), s.Legacy, "Legacy UberStrike Crosshair");
                _rowY += CrosshairRowHeight;

                bool custom = !s.Legacy;
                CrosshairColorRow(s, custom);
                s.HitColors = OnOffRow("Hit Colors (red on hit, green on team)", s.HitColors, 0, custom);
                s.Outlines = OnOffRow("Outlines", s.Outlines, 0, custom);
                s.OutlineOpacity = SliderRow("Outline Opacity", s.OutlineOpacity, 0, 1, 0.01f, 1, custom && s.Outlines);
                s.OutlineThickness = IntSliderRow("Outline Thickness", s.OutlineThickness, 1, CrosshairSettings.MaxOutlineThickness, 1, custom && s.Outlines);
                s.CenterDot = OnOffRow("Center Dot", s.CenterDot, 0, custom);
                s.CenterDotOpacity = SliderRow("Center Dot Opacity", s.CenterDotOpacity, 0, 1, 0.01f, 1, custom && s.CenterDot);
                s.CenterDotThickness = IntSliderRow("Center Dot Thickness", s.CenterDotThickness, 1, CrosshairSettings.MaxCenterDotThickness, 1, custom && s.CenterDot);
                s.OverrideFiringErrorOffset = OnOffRow("Override Firing Error Offset With Crosshair Offset", s.OverrideFiringErrorOffset, 0, custom);
            }
            GUI.EndGroup();
            y += crosshairHeight + 30;

            DoCrosshairLines("Inner Lines", "Inner Line", s.Inner, CrosshairSettings.MaxInnerOffset, y, width, linesHeight, !s.Legacy);
            y += linesHeight + 30;
            DoCrosshairLines("Outer Lines", "Outer Line", s.Outer, CrosshairSettings.MaxOuterOffset, y, width, linesHeight, !s.Legacy);
        }
        // A greyed-out last row must not leave the scroll view disabled.
        GUI.enabled = _crosshairEnabled;
        GUITools.EndScrollView();

        GUI.enabled = _crosshairEnabled;
        s.Save();
    }

    private void DoCrosshairPreview(CrosshairSettings s, Rect preview)
    {
        OptionsTheme.PreviewBackground(preview, _crosshairPreviewLight);
        DrawCrosshairPreview(s, preview);
        OptionsTheme.ValueBox(new Rect(Mathf.Round(preview.center.x - 40), preview.y + 8, 80, 20), s.Legacy ? "LEGACY" : "PRIMARY");
        _crosshairPreviewLight = OptionsTheme.OnOff(new Rect(preview.xMax - 118, preview.y + 8, 110, 20), _crosshairPreviewLight, "Light", "Dark");

        GUI.enabled = _crosshairEnabled && !s.Legacy;
        if (GUI.Button(new Rect(preview.xMax - 188, preview.yMax - 28, 180, 20), "Reset Crosshair To Default", OptionsTheme.Choice))
        {
            s.ResetDefaults();
            GUIUtility.keyboardControl = 0;
            ShowCrosshairStatus("Crosshair reset to default");
        }
        GUI.enabled = _crosshairEnabled;

        if (!string.IsNullOrEmpty(_crosshairStatus) && Time.realtimeSinceStartup < _crosshairStatusUntil)
            OptionsTheme.ValueBox(new Rect(preview.x + 8, preview.yMax - 28, OptionsTheme.RowLabel.CalcSize(new GUIContent(_crosshairStatus)).x + 20, 20), _crosshairStatus);
    }

    // Profile bar: delete (trash can), import (window to paste a code), export (code to the clipboard), copy, rename,
    // and the list to pick a profile or create a new one.
    private void DoCrosshairProfiles(float w)
    {
        float y = CrosshairProfileY;
        bool idle = !_crosshairRenaming && !_crosshairImportOpen;
        GUI.enabled = _crosshairEnabled && !_crosshairImportOpen;
        GUI.Label(new Rect(4, y, 130, 24), "Crosshair Profile", OptionsTheme.RowLabel);

        float x = 136;
        GUI.enabled = _crosshairEnabled && CrosshairProfiles.CanDelete && idle;
        if (OptionsTheme.TrashButton(new Rect(x, y + 1, 28, 22)))
        {
            string name = CrosshairSettings.Current.Name;
            CrosshairProfiles.DeleteCurrent();
            ShowCrosshairStatus("Deleted " + name);
        }
        x += 28 + 6;
        GUI.enabled = _crosshairEnabled && !_crosshairImportOpen;
        OptionsTheme.Rule(new Rect(x, y + 3, 1, 18));
        x += 7;

        const float buttonWidth = 54;
        GUI.enabled = _crosshairEnabled && idle;
        if (GUI.Button(new Rect(x, y + 2, buttonWidth, 20), "Import", OptionsTheme.Choice))
        {
            _crosshairImportOpen = true;
            _crosshairImportText = string.Empty;
            OptionsTheme.CloseDropdown();
            GUI.FocusControl(CrosshairImportControl);
        }
        x += buttonWidth + 4;
        if (GUI.Button(new Rect(x, y + 2, buttonWidth, 20), "Export", OptionsTheme.Choice))
        {
            GUIUtility.systemCopyBuffer = CrosshairProfiles.ExportCurrent();
            ShowCrosshairStatus("Copied: " + CrosshairProfiles.ExportCurrent());
        }
        x += buttonWidth + 4;
        GUI.enabled = _crosshairEnabled && idle && CrosshairProfiles.CanAdd;
        if (GUI.Button(new Rect(x, y + 2, buttonWidth, 20), "Copy", OptionsTheme.Choice))
        {
            CrosshairProfiles.Duplicate();
            ShowCrosshairStatus("Copied to " + CrosshairSettings.Current.Name);
        }
        x += buttonWidth + 4;
        GUI.enabled = _crosshairEnabled && !_crosshairImportOpen;
        bool commit = _crosshairRenaming && Event.current.type == EventType.KeyDown
            && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
        if (GUI.Button(new Rect(x, y + 2, buttonWidth, 20), _crosshairRenaming ? "Save" : "Rename", OptionsTheme.Choice) || commit)
        {
            if (_crosshairRenaming)
            {
                CrosshairProfiles.RenameCurrent(_crosshairRenameText);
                _crosshairRenaming = false;
                GUIUtility.keyboardControl = 0;
            }
            else
            {
                _crosshairRenaming = true;
                _crosshairRenameText = CrosshairSettings.Current.Name;
                GUI.FocusControl(CrosshairRenameControl);
            }
            if (commit) Event.current.Use();
        }
        x += buttonWidth + 8;

        Rect pick = new Rect(x, y + 2, w - x, 20);
        if (_crosshairRenaming)
        {
            GUI.SetNextControlName(CrosshairRenameControl);
            _crosshairRenameText = GUI.TextField(pick, _crosshairRenameText ?? string.Empty, CrosshairSettings.MaxNameLength, OptionsTheme.Field);
        }
        else
        {
            // First entry creates a profile, like Valorant's list.
            string[] names = CrosshairProfiles.Names;
            string[] items = new string[names.Length + 1];
            items[0] = "Create New Profile (Slots: " + names.Length + "/" + CrosshairProfiles.MaxProfiles + ")";
            names.CopyTo(items, 1);
            int selected = CrosshairProfiles.SelectedIndex + 1;
            int picked = OptionsTheme.Dropdown("crosshairProfile", pick, new Vector2(OptionsTheme.Margin, 55), _rect.height, items, selected);
            if (picked == 0)
            {
                if (CrosshairProfiles.CreateNew())
                    ShowCrosshairStatus("Created " + CrosshairSettings.Current.Name);
                else
                    ShowCrosshairStatus("All " + CrosshairProfiles.MaxProfiles + " slots are used");
                GUIUtility.keyboardControl = 0;
            }
            else if (picked != selected)
            {
                CrosshairProfiles.SelectedIndex = picked - 1;
                GUIUtility.keyboardControl = 0;
            }
        }
        GUI.enabled = _crosshairEnabled;
    }

    // Import window, in place of the settings list: paste a crosshair code (ours or Valorant's) to add it as a profile.
    private void DoCrosshairImport(float w)
    {
        Rect area = new Rect(0, CrosshairScrollTop, w, ContentHeight - CrosshairScrollTop);
        GUI.enabled = _crosshairEnabled;

        string title = "IMPORT PROFILE";
        float titleWidth = OptionsTheme.GroupTitle.CalcSize(new GUIContent(title)).x;
        float titleY = area.y + 14;
        GUI.Label(new Rect(Mathf.Round((w - titleWidth) * 0.5f), titleY, titleWidth, 24), title, OptionsTheme.GroupTitle);
        float lineY = titleY + 12;
        OptionsTheme.Rule(new Rect(60, lineY, (w - titleWidth) * 0.5f - 80, 1));
        OptionsTheme.Rule(new Rect(Mathf.Round((w + titleWidth) * 0.5f) + 20, lineY, (w - titleWidth) * 0.5f - 80, 1));

        Rect box = new Rect(50, titleY + 38, w - 100, 74);
        GUI.SetNextControlName(CrosshairImportControl);
        _crosshairImportText = GUI.TextArea(box, _crosshairImportText ?? string.Empty, 2000, OptionsTheme.FieldMultiline);
        if (string.IsNullOrEmpty(_crosshairImportText))
            GUI.Label(new Rect(box.x + 8, box.y + 6, box.width - 16, 20), "Paste your profile code here...", OptionsTheme.LabelSmall);

        float buttonsY = box.yMax + 14;
        GUI.enabled = _crosshairEnabled && !string.IsNullOrEmpty(_crosshairImportText) && _crosshairImportText.Trim().Length > 0;
        if (GUI.Button(new Rect(Mathf.Round(w * 0.5f) - 150, buttonsY, 140, 24), "IMPORT", OptionsTheme.Button))
        {
            if (!CrosshairProfiles.CanAdd)
            {
                ShowCrosshairStatus("All " + CrosshairProfiles.MaxProfiles + " slots are used");
            }
            else if (CrosshairProfiles.Import(_crosshairImportText))
            {
                ShowCrosshairStatus("Imported " + CrosshairSettings.Current.Name);
                _crosshairImportOpen = false;
                GUIUtility.keyboardControl = 0;
            }
            else
            {
                ShowCrosshairStatus("That is not a crosshair code");
            }
        }
        GUI.enabled = _crosshairEnabled;
        if (GUI.Button(new Rect(Mathf.Round(w * 0.5f) + 10, buttonsY, 140, 24), "CANCEL", OptionsTheme.Choice))
        {
            _crosshairImportOpen = false;
            GUIUtility.keyboardControl = 0;
        }
    }

    private void ShowCrosshairStatus(string text)
    {
        _crosshairStatus = text;
        _crosshairStatusUntil = Time.realtimeSinceStartup + 2.5f;
    }

    private void DoCrosshairLines(string title, string name, CrosshairLines l, int maxOffset, float y, float width, float height, bool custom)
    {
        BeginCrosshairGroup(title, y, width, height);
        {
            l.Show = OnOffRow("Show " + title, l.Show, 0, custom);
            bool on = custom && l.Show;
            l.Opacity = SliderRow(name + " Opacity", l.Opacity, 0, 1, 0.01f, 1, on);
            bool unbound = OnOffRow("Allow Vertical Scaling", l.VerticalScaling, 1, on, "Unbound", "Bound");
            if (unbound && !l.VerticalScaling) l.VerticalLength = l.Length;
            l.VerticalScaling = unbound;
            LengthRow(name + " Length", l, on);
            l.Thickness = IntSliderRow(name + " Thickness", l.Thickness, 0, CrosshairSettings.MaxThickness, 1, on);
            l.Offset = IntSliderRow(name + " Offset", l.Offset, 0, maxOffset, 1, on);
            l.MovementError = OnOffRow("Movement Error", l.MovementError, 1, on);
            l.MovementErrorMultiplier = SliderRow("Movement Error Multiplier", l.MovementErrorMultiplier, 0, CrosshairSettings.MaxErrorMultiplier, 0.1f, 2, on && l.MovementError);
            l.FiringError = OnOffRow("Firing Error", l.FiringError, 1, on);
            l.FiringErrorMultiplier = SliderRow("Firing Error Multiplier", l.FiringErrorMultiplier, 0, CrosshairSettings.MaxErrorMultiplier, 0.1f, 2, on && l.FiringError);
        }
        GUI.EndGroup();
    }

    private void BeginCrosshairGroup(string title, float y, float width, float height)
    {
        GUI.enabled = _crosshairEnabled;
        DrawGroupControl(new Rect(GroupMarginX, y, width, height), title, OptionsTheme.GroupTitle);
        GUI.BeginGroup(new Rect(GroupMarginX, y, width, height));
        _rowY = 12;
        _rowWidth = width;
        // Where this group sits in the panel, for the dropdown list.
        _rowToPanel = new Vector2(OptionsTheme.Margin + 1 + GroupMarginX, 55 + CrosshairScrollTop + y - _scrollCrosshair.y);
    }

    // Row label; sub-settings are indented and hang off their parent with a thin line. Greyed out when it doesn't apply.
    private void CrosshairRowLabel(string label, int indent, bool enabled, float width)
    {
        GUI.enabled = _crosshairEnabled && enabled;
        if (indent > 0)
        {
            float lineX = 15 + (indent - 1) * 18 + 4;
            float mid = Mathf.Round(_rowY + CrosshairRowHeight * 0.5f);
            OptionsTheme.TreeLine(new Rect(lineX, _rowY - 4, 1, mid - _rowY + 5));
            OptionsTheme.TreeLine(new Rect(lineX, mid, 9, 1));
        }
        GUI.Label(new Rect(15 + indent * 18, _rowY, width - indent * 18, CrosshairRowHeight), label, OptionsTheme.RowLabel);
    }

    private bool OnOffRow(string label, bool value, int indent, bool enabled)
    {
        return OnOffRow(label, value, indent, enabled, "On", "Off");
    }

    private bool OnOffRow(string label, bool value, int indent, bool enabled, string onText, string offText)
    {
        Rect buttons = new Rect(_rowWidth - 15 - 150, _rowY + 3, 150, 20);
        CrosshairRowLabel(label, indent, enabled, buttons.x - 23);
        value = OptionsTheme.OnOff(buttons, value, onText, offText);
        _rowY += CrosshairRowHeight;
        return value;
    }

    private int IntSliderRow(string label, int value, int min, int max, int indent, bool enabled)
    {
        return Mathf.RoundToInt(SliderRow(label, value, min, max, 1f, indent, enabled));
    }

    private float SliderRow(string label, float value, float min, float max, float step, int indent, bool enabled)
    {
        CrosshairRowLabel(label, indent, enabled, CrosshairSliderX - 23);
        Rect box = new Rect(_rowWidth - 15 - 56, _rowY + 3, 56, 20);
        value = OptionsTheme.Slider(new Rect(CrosshairSliderX, _rowY + 5, box.x - 14 - CrosshairSliderX, 16), value, min, max);
        value = Mathf.Clamp(Mathf.Round(value / step) * step, min, max);
        OptionsTheme.ValueBox(box, value.ToString(step >= 1f ? "0" : step >= 0.1f ? "0.#" : "0.##", System.Globalization.CultureInfo.InvariantCulture));
        _rowY += CrosshairRowHeight;
        return value;
    }

    // Line length: left/right lines, and up/down lines ("Unbound" only; "Bound" follows the first).
    private void LengthRow(string label, CrosshairLines l, bool enabled)
    {
        CrosshairRowLabel(label, 2, enabled, CrosshairSliderX - 23);
        float right = _rowWidth - 15;
        Rect boxV = new Rect(right - 26, _rowY + 3, 26, 20);
        Rect boxH = new Rect(boxV.x - 4 - 26, _rowY + 3, 26, 20);
        float sliderWidth = Mathf.Floor((boxH.x - 14 - CrosshairSliderX - 12) * 0.5f);

        l.Length = Mathf.RoundToInt(OptionsTheme.Slider(new Rect(CrosshairSliderX, _rowY + 5, sliderWidth, 16), l.Length, 0, CrosshairSettings.MaxLength));
        OptionsTheme.ValueBox(boxH, l.Length.ToString());

        GUI.enabled = _crosshairEnabled && enabled && l.VerticalScaling;
        int vertical = Mathf.RoundToInt(OptionsTheme.Slider(new Rect(CrosshairSliderX + sliderWidth + 12, _rowY + 5, sliderWidth, 16), l.VerticalLengthOrLength, 0, CrosshairSettings.MaxLength));
        if (l.VerticalScaling) l.VerticalLength = vertical;
        OptionsTheme.ValueBox(boxV, l.VerticalLengthOrLength.ToString());
        _rowY += CrosshairRowHeight;
    }

    // Color: a square of the color, the list of named colors (or "Custom"), and the hex field for a custom color.
    private void CrosshairColorRow(CrosshairSettings s, bool enabled)
    {
        CrosshairRowLabel("Crosshair Color", 0, enabled, CrosshairSliderX - 23);
        OptionsTheme.Swatch(new Rect(CrosshairSliderX + 1, _rowY + 4, 18, 18), s.Color, false);

        int index = s.ColorIndex;
        int picked = OptionsTheme.Dropdown("crosshairColor", new Rect(CrosshairSliderX + 28, _rowY + 3, 150, 20), _rowToPanel, _rect.height, CrosshairSettings.ColorNames, index);
        if (picked != index)
        {
            if (picked < CrosshairSettings.ColorValues.Length)
            {
                s.Color = CrosshairSettings.ColorValues[picked];
                s.CustomColor = false;
            }
            else
            {
                s.CustomColor = true;
            }
            GUIUtility.keyboardControl = 0;
        }

        GUI.enabled = _crosshairEnabled && enabled && s.CustomColor;
        Rect field = new Rect(_rowWidth - 15 - 80, _rowY + 3, 80, 20);
        if (_crosshairHex == null || GUI.GetNameOfFocusedControl() != CrosshairHexControl)
            _crosshairHex = "#" + CrosshairSettings.ToHex(s.Color);
        GUI.SetNextControlName(CrosshairHexControl);
        _crosshairHex = GUI.TextField(field, _crosshairHex, 7, OptionsTheme.Field);
        Color typed;
        if (s.CustomColor && CrosshairSettings.TryParseHex(_crosshairHex, out typed))
            s.Color = typed;
        _rowY += CrosshairRowHeight;
    }

    // The crosshair at its real in-game size, on whole screen pixels.
    private void DrawCrosshairPreview(CrosshairSettings s, Rect preview)
    {
        float unit = 1f / Mathf.Max(0.01f, GUI.matrix.m00);
        // On a whole screen pixel (relative to the panel, which sits on whole menu units).
        Vector2 center = new Vector2(Mathf.Floor(preview.center.x / unit) * unit, Mathf.Floor(preview.center.y / unit) * unit);
        Color prev = GUI.color;
        GUI.color = Color.white;
        if (s.Legacy)
        {
            Reticle reticle = ReticleRepository.Instance.GetReticle(UberstrikeItemClass.WeaponMachinegun);
            if (reticle != null)
                reticle.Draw(new Rect(center.x - 32 * unit, center.y - 32 * unit, 64 * unit, 64 * unit), true);
        }
        else
        {
            CustomCrosshair.Draw(s, center, unit, CustomCrosshair.PixelScale, null, 0f, 0f);
        }
        GUI.color = prev;
    }

    #endregion

    private void DrawGroupControl(Rect rect, string title, GUIStyle style)
    {
        GUI.BeginGroup(rect, string.Empty, OptionsTheme.Group);
        GUI.EndGroup();
        GUI.Label(new Rect(rect.x + 18, rect.y - 8, GetWidth(title, style), 16), title, style);
    }

    private float GetWidth(string content)
    {
        return GetWidth(content, OptionsTheme.GroupTitle);
    }

    private float GetWidth(string content, GUIStyle style)
    {
        return style.CalcSize(new GUIContent(content)).x + 10;
    }

    private void ShowScreenResChangeConfirmation(int oldRes, int newRes)
    {
        _screenResChangeDelay = 15;

        _newScreenResIndex = newRes;
        _isFullscreenBefore = ScreenResolutionManager.IsFullScreen;

        ScreenResolutionManager.IsFullScreen = false;
    }

    private void SetCurrentQuality(int qualityLevel)
    {
        _currentQuality = qualityLevel;
        if (_currentQuality < QualitySettings.names.Length)
        {
            ApplicationDataManager.ApplicationOptions.IsUsingCustom = false;
            GraphicSettings.SetQualityLevel(_currentQuality);
            SyncGraphicsSettings();
        }
        else
        {
            ApplicationDataManager.ApplicationOptions.IsUsingCustom = true;
        }
    }

    private void UpdateApplicationFrameRate()
    {
        ApplicationDataManager.ApplicationOptions.GeneralLimitFrameRate = _limitFrameRate;
        ApplicationDataManager.ApplicationOptions.GeneralTargetFrameRate = Mathf.RoundToInt(_targetFrameRate);
        Application.targetFrameRate = ApplicationDataManager.ApplicationOptions.FrameRateCap;
    }

    private void UpdateMaxQueuedFrames()
    {
        _queuedFrames = Mathf.RoundToInt(_queuedFrames);
        QualitySettings.maxQueuedFrames = (int)_queuedFrames;
        ApplicationDataManager.ApplicationOptions.VideoMaxQueuedFrames = QualitySettings.maxQueuedFrames;
    }

    private void UpdateTextureQuality()
    {
        _textureQuality = Mathf.RoundToInt(_textureQuality);
        QualitySettings.globalTextureMipmapLimit = MasterTextureLimit - (int)_textureQuality;
        ApplicationDataManager.ApplicationOptions.VideoTextureQuality = QualitySettings.globalTextureMipmapLimit;
    }

    private void UpdateVSyncCount()
    {
        ApplicationDataManager.ApplicationOptions.VideoVSyncCount = _vsync;
        QualitySettings.vSyncCount = _vsync;
    }

    private void UpdateAntiAliasing()
    {
        switch (_antiAliasing)
        {
            case 1: QualitySettings.antiAliasing = 2; break;
            case 2: QualitySettings.antiAliasing = 4; break;
            case 3: QualitySettings.antiAliasing = 8; break;
            default: QualitySettings.antiAliasing = 0; break;
        }
        ApplicationDataManager.ApplicationOptions.VideoAntiAliasing = QualitySettings.antiAliasing;
    }

    // Esc: like the OK button (settings saved, panel closed), but not while the "keep this resolution?" countdown or
    // the water quality menu is up.
    public void CloseByEscape()
    {
        if (_screenResChangeDelay > 0 || _showWaterModeMenu) return;

        ApplicationDataManager.ApplicationOptions.SaveApplicationOptions();
        PanelManager.Instance.ClosePanel(PanelType.Options);
    }

    public override void Show()
    {
        base.Show();

        if (ApplicationDataManager.ApplicationOptions.IsUsingCustom)
        {
            _currentQuality = qualitySet.Length - 1;
        }
        else
        {
            _currentQuality = ApplicationDataManager.ApplicationOptions.VideoQualityLevel;
        }
    }

    private class ScreenRes
    {
        public int Index;
        public string Resolution;

        public ScreenRes(int index, string res)
        {
            Index = index;
            Resolution = res;
        }
    }
}

