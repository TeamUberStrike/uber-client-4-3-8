using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// Mobile only: Android/iOS apps and phone/tablet browsers. Everything else stops before login.
public class DeviceLock : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern int UberGetDeviceType();
#endif

    public static bool IsAllowed { get; private set; } = true;

    private static DeviceLock _instance;
    private GUIStyle _title;
    private GUIStyle _body;
    private Texture2D _background;
    private Texture2D _logo;
    private static readonly Color BackgroundColor = new Color(0.08f, 0.08f, 0.09f);

    public static bool CheckAllowed()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return UberGetDeviceType() != 0;
#else
        return true;
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        IsAllowed = CheckAllowed();
        if (!IsAllowed) Show();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartCheck()
    {
        DeviceCheck.Install();
    }

    public static void Lock()
    {
        IsAllowed = false;
        if (_instance != null) return;
        Show();
        FreezeAll();
    }

    private static void Show()
    {
        ApplicationDataManager.AutoLogin = false;
        AudioListener.volume = 0f;

        var go = new GameObject("DeviceLock");
        DontDestroyOnLoad(go);
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BackgroundColor;
        cam.cullingMask = 0;
        cam.depth = 1000f;
        _instance = go.AddComponent<DeviceLock>();
        SceneManager.sceneLoaded += (scene, mode) => Freeze(scene);
    }

    private static void FreezeAll()
    {
        // Deactivate every active scene-root object, including those living in the
        // hidden DontDestroyOnLoad scene (its name is not reliably queryable via
        // SceneManager.GetSceneByName in this Unity version).
        var all = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (var t in all)
        {
            if (t == null || t.parent != null) continue;
            var go = t.gameObject;
            if (!go.scene.IsValid()) continue;      // skip prefab/asset objects
            if (_instance != null && go == _instance.gameObject) continue;
            if (go.name == "DeviceCheck") continue; // diagnostics sender draws nothing
            if (go.activeSelf) go.SetActive(false);
        }
    }

    private static void Freeze(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (_instance == null) continue;
            if (root == _instance.gameObject) continue;
            // Keep the diagnostics sender alive; it draws nothing.
            if (root.name == "DeviceCheck") continue;
            root.SetActive(false);
        }
    }

    private IEnumerator Start()
    {
        FreezeAll();
#if UNITY_WEBGL && !UNITY_EDITOR
        using (var www = new WWW("TemplateData/uberstrike-logo.png"))
        {
            yield return www;

            if (string.IsNullOrEmpty(www.error))
                _logo = www.texture;
        }
#else
        yield return null;
#endif
        FreezeAll();
    }

    private void OnGUI()
    {
        GUI.depth = -1000;
        GUI.color = Color.white;
        if (_title == null)
        {
            _title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
            _body = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _title.normal.textColor = Color.white;
            _body.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
        }
        if (_background == null)
        {
            _background = new Texture2D(1, 1, TextureFormat.RGB24, false);
            _background.SetPixel(0, 0, BackgroundColor);
            _background.Apply();
            _background.hideFlags = HideFlags.HideAndDontSave;
        }

        // Draw the background here, not only via the lock camera: IMGUI from
        // other scripts (splash, login, HUD) renders after cameras and would
        // otherwise appear on top of the camera's clear color.
        GUI.DrawTexture(new Rect(-1, -1, Screen.width + 2, Screen.height + 2),
            _background, ScaleMode.StretchToFill, false);

        float unit = Mathf.Max(12f, Mathf.Min(Screen.width, Screen.height) / 24f);
        _title.fontSize = Mathf.RoundToInt(unit * 1.1f);
        _body.fontSize = Mathf.RoundToInt(unit * 0.8f);

        float w = Screen.width * 0.8f;
        float x = (Screen.width - w) / 2f;
        float y = Screen.height * 0.22f;
        if (_logo != null)
        {
            float lw = Mathf.Min(Screen.width * 0.5f, unit * 18f);
            float lh = lw * _logo.height / _logo.width;
            GUI.DrawTexture(new Rect((Screen.width - lw) / 2f, y, lw, lh), _logo, ScaleMode.ScaleToFit, true);
            y += lh + unit;
        }
        GUI.Label(new Rect(x, y, w, unit * 2f), "Mobile only", _title);
        GUI.Label(new Rect(x, y + unit * 2.2f, w, unit * 4f),
            "This version only runs on Android and iOS phones and tablets.\nOpen it on your phone or tablet to play.", _body);
    }
}
