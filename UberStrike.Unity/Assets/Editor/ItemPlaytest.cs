using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Shoots shop weapons and wears shop gear in play mode, and saves a screenshot of each item.
///
/// Press play, sign in, then use the menu "Item Play Test". Keep the Game window visible.
/// "All" goes through every item, "Specific Item" opens a window to pick one.
/// Results go to Logs/ItemPlaytest/Weapons and Logs/ItemPlaytest/Gear:
/// one picture per item (named by item id) and report.txt with errors and how far each weapon moved.
/// Items are only tried on, nothing is bought or equipped.
/// </summary>
public class ItemPlaytest : EditorWindow
{
    private const string ShootAllMenu = "Item Play Test/Shoot/All";
    private const string ShootOneMenu = "Item Play Test/Shoot/Specific Item...";
    private const string GearAllMenu = "Item Play Test/Gear/All";
    private const string GearOneMenu = "Item Play Test/Gear/Specific Item...";
    private const string StopMenu = "Item Play Test/Stop";

    private const float ScreenshotDelay = 0.08f; // muzzle flash and smoke are visible
    private const float ShotTime = 0.5f;
    private const float GearTime = 1.5f;
    private const float Timeout = 5f;
    private const int PhotoWidth = 300;
    private const int PhotoHeight = 400;

    private static readonly LoadoutSlotType[] WeaponSlots =
    {
        LoadoutSlotType.WeaponMelee, LoadoutSlotType.WeaponPrimary, LoadoutSlotType.WeaponSecondary, LoadoutSlotType.WeaponTertiary
    };

    private static readonly List<string> _errors = new List<string>();
    private static List<IUnityItem> _items;
    private static Func<IUnityItem, IEnumerator> _testItem;
    private static Action _cleanUp;
    private static IEnumerator _step;
    private static string _folder;
    private static string _result;
    private static bool _isAll;
    private static int _index;
    private static int _lastFrame;

    [MenuItem(ShootAllMenu)]
    private static void ShootAll()
    {
        Shoot(GetShopItems(true), true);
    }

    [MenuItem(ShootOneMenu)]
    private static void ShootOne()
    {
        OpenWindow(true);
    }

    [MenuItem(GearAllMenu)]
    private static void WearAll()
    {
        Wear(GetShopItems(false), true);
    }

    [MenuItem(GearOneMenu)]
    private static void WearOne()
    {
        OpenWindow(false);
    }

    [MenuItem(StopMenu)]
    private static void Stop()
    {
        End("STOPPED");
    }

    [MenuItem(ShootAllMenu, true)]
    [MenuItem(ShootOneMenu, true)]
    [MenuItem(GearAllMenu, true)]
    [MenuItem(GearOneMenu, true)]
    private static bool CanStart()
    {
        return EditorApplication.isPlaying && _items == null && GameState.LocalDecorator != null;
    }

    [MenuItem(StopMenu, true)]
    private static bool CanStop()
    {
        return _items != null;
    }

    private static void Shoot(List<IUnityItem> items, bool isAll)
    {
        Begin("Weapons", items, isAll, OpenShootingRange(), ShootWeapon, CloseShootingRange);
    }

    private static void Wear(List<IUnityItem> items, bool isAll)
    {
        Begin("Gear", items, isAll, OpenHomePage(), WearGear, TakeOffGear);
    }

    private static List<IUnityItem> GetShopItems(bool isWeapon)
    {
        var items = new List<IUnityItem>();
        foreach (var item in ItemManager.Instance.ShopItems)
        {
            if (isWeapon ? item is WeaponItem : item is GearItem || item is HoloGearItem)
                items.Add(item);
        }
        items.Sort((a, b) => a.ItemId.CompareTo(b.ItemId));
        return items;
    }

    #region Window

    private bool _isWeaponWindow;
    private string _search = string.Empty;
    private Vector2 _scroll;

    private static void OpenWindow(bool isWeapon)
    {
        var window = GetWindow<ItemPlaytest>(true, isWeapon ? "Shoot Specific Item" : "Wear Specific Item");
        window._isWeaponWindow = isWeapon;
        window._search = string.Empty;
    }

    private void OnGUI()
    {
        if (!CanStart())
        {
            EditorGUILayout.HelpBox(_items != null ? "Running..." : "Press play and sign in first.", MessageType.Info);
            return;
        }

        _search = EditorGUILayout.TextField("Name or item id", _search);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (var item in GetShopItems(_isWeaponWindow))
        {
            string label = item.ItemId + "  " + item.Name;
            if (label.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            if (GUILayout.Button(label, EditorStyles.miniButton))
            {
                var items = new List<IUnityItem> { item };
                if (_isWeaponWindow)
                    Shoot(items, false);
                else
                    Wear(items, false);
                break;
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void OnInspectorUpdate()
    {
        Repaint();
    }

    #endregion

    #region Runner

    private static void Begin(string name, List<IUnityItem> items, bool isAll, IEnumerator open, Func<IUnityItem, IEnumerator> testItem, Action cleanUp)
    {
        _folder = Path.GetFullPath(Path.Combine("Logs/ItemPlaytest", name));
        if (isAll && Directory.Exists(_folder))
            Directory.Delete(_folder, true);
        Directory.CreateDirectory(_folder);

        _items = items;
        _isAll = isAll;
        _testItem = testItem;
        _cleanUp = cleanUp;
        _step = open;
        _index = -1;
        _errors.Clear();

        Application.logMessageReceived += OnLog;
        EditorApplication.update += Update;
    }

    /// <summary>
    /// Moves the current item one step per frame. An exception only ends the item, not the whole run.
    /// </summary>
    private static void Update()
    {
        if (!EditorApplication.isPlaying)
        {
            End("STOPPED");
            return;
        }

        if (Time.frameCount == _lastFrame)
            return;
        _lastFrame = Time.frameCount;

        try
        {
            if (_step.MoveNext())
                return;
        }
        catch (Exception e)
        {
            _errors.Add(e.ToString());
        }

        if (_index >= 0)
            Report(_items[_index].ItemId + "\t" + _items[_index].Name + "\t" + _items[_index].ItemClass + "\t" + _result);
        else if (_errors.Count > 0)
        {
            End("COULD NOT START");
            return;
        }

        if (++_index < _items.Count)
        {
            _result = string.Empty;
            _step = _testItem(_items[_index]);
        }
        else
        {
            End("DONE");
        }
    }

    private static void End(string message)
    {
        EditorApplication.update -= Update;
        Application.logMessageReceived -= OnLog;

        Report(message);
        Debug.Log("[ItemPlaytest] " + message + ": " + Mathf.Max(_index, 0) + "/" + _items.Count + " items, see " + _folder);
        _items = null;

        // a specific item stays on screen, so you can look at it
        if (EditorApplication.isPlaying && (_isAll || message != "DONE"))
            _cleanUp();
    }

    private static void Report(string line)
    {
        if (_errors.Count > 0)
            line += "\tERROR " + string.Join(" | ", _errors.ToArray()).Replace("\r", "").Replace("\n", " ");
        _errors.Clear();

        File.AppendAllText(Path.Combine(_folder, "report.txt"), line + "\n");
    }

    private static void OnLog(string message, string stackTrace, LogType type)
    {
        if (type != LogType.Log && type != LogType.Warning)
            _errors.Add(message);
    }

    private static string PicturePath(IUnityItem item)
    {
        return Path.Combine(_folder, item.ItemId + ".png");
    }

    private static IEnumerator WaitFor(Func<bool> condition, string what)
    {
        float end = Time.time + Timeout;
        while (!condition())
        {
            if (Time.time > end)
                throw new TimeoutException("Waited too long for " + what);
            yield return null;
        }
    }

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
            yield return null;
    }

    #endregion

    #region Weapons

    private static IEnumerator OpenShootingRange()
    {
        if (!GameState.HasCurrentGame)
        {
            // the range is opened from the shop, other pages would stay on top of it
            MenuPageManager.Instance.LoadPage(PageType.Shop);
            for (var wait = Wait(1); wait.MoveNext();) yield return null;

            GameStateController.Instance.LoadTryWeaponMode();
        }

        for (var wait = WaitFor(() => GameState.HasCurrentGame && GameState.HasCurrentPlayer, "the shooting range"); wait.MoveNext();) yield return null;
        for (var wait = Wait(1); wait.MoveNext();) yield return null;
    }

    private static void CloseShootingRange()
    {
        GameStateController.Instance.UnloadLevelAndLoadPage(PageType.Home);
    }

    private static IEnumerator ShootWeapon(IUnityItem item)
    {
        SelectWeapon(item.ItemId);

        // let the weapon come up completely, or the movement below is wrong
        for (var wait = Wait(0.45f); wait.MoveNext();) yield return null;
        for (var wait = WaitFor(() => IsReady(item.ItemId), "the weapon"); wait.MoveNext();) yield return null;

        var parts = new List<Transform>();
        var positions = new List<Vector3>();
        var rotations = new List<Quaternion>();
        var camera = Camera.main.transform;
        foreach (var part in WeaponController.Instance.GetCurrentWeapon().Decorator.GetComponentsInChildren<Transform>())
        {
            if (IsEffect(part))
                continue;

            parts.Add(part);
            positions.Add(camera.InverseTransformPoint(part.position));
            rotations.Add(Quaternion.Inverse(camera.rotation) * part.rotation);
        }

        if (!WeaponController.Instance.Shoot())
            throw new InvalidOperationException("The weapon did not shoot");

        float start = Time.time;
        float distance = 0;
        float angle = 0;
        bool hasScreenshot = false;
        while (Time.time - start < ShotTime)
        {
            yield return null;

            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] == null)
                    continue;

                distance = Mathf.Max(distance, Vector3.Distance(positions[i], camera.InverseTransformPoint(parts[i].position)));
                angle = Mathf.Max(angle, Quaternion.Angle(rotations[i], Quaternion.Inverse(camera.rotation) * parts[i].rotation));
            }

            if (!hasScreenshot && Time.time - start > ScreenshotDelay)
            {
                hasScreenshot = true;
                ScreenCapture.CaptureScreenshot(PicturePath(item));
            }
        }

        // close to 0 means the weapon has no shoot animation and no kick
        _result = "moved " + (distance * 100).ToString("0.0") + " cm, " + angle.ToString("0") + " degrees";
    }

    private static void SelectWeapon(int itemId)
    {
        foreach (var slot in WeaponSlots)
        {
            InventoryItem equipped;
            if (LoadoutManager.Instance.TryGetItemInSlot(slot, out equipped) && equipped.Item.ItemId == itemId)
            {
                WeaponController.Instance.ShowWeapon(slot, true);
                return;
            }
        }

        WeaponController.Instance.SetPickupWeapon(itemId, false, true);
    }

    private static bool IsReady(int itemId)
    {
        var weapon = WeaponController.Instance.GetCurrentWeapon();
        return weapon != null && weapon.Item.ItemId == itemId && WeaponController.Instance.IsWeaponReady;
    }

    private static bool IsEffect(Transform part)
    {
        return part.GetComponent<ParticleSystem>() != null
            || part.GetComponentInParent<MuzzleFlash>() != null
            || part.GetComponentInParent<MuzzleLight>() != null
            || part.name.Contains("Muzzle")
            || part.name.Contains("StandardBullet")
            || part.name.Contains("SplatterTrail");
    }

    #endregion

    #region Gear

    private static IEnumerator OpenHomePage()
    {
        if (GameState.HasCurrentGame)
            GameStateController.Instance.UnloadLevelAndLoadPage(PageType.Home);
        else
            MenuPageManager.Instance.LoadPage(PageType.Home);

        for (var wait = WaitFor(() => !GameState.HasCurrentGame && MenuPageManager.IsCurrentPage(PageType.Home), "the home page"); wait.MoveNext();) yield return null;
        for (var wait = Wait(1); wait.MoveNext();) yield return null;
    }

    private static IEnumerator WearGear(IUnityItem item)
    {
        if (!MenuPageManager.IsCurrentPage(PageType.Home))
            throw new InvalidOperationException("Not on the home page any more");

        TakeOffGear();
        var slot = item is HoloGearItem ? LoadoutSlotType.GearHolo : InventoryManager.GetSlotTypeForGear(item as GearItem);
        TemporaryLoadoutManager.Instance.SetGearLoadout(slot, item);

        var avatar = GameState.LocalDecorator;
        avatar.HudInformation.SetAvatarLabel((_index + 1) + "/" + _items.Count + " " + item.Name);

        // the new mesh is on screen after the next frame
        yield return null;
        yield return null;
        TakePhoto(avatar, item);

        // turn once, so you can look at it
        var rotation = avatar.transform.rotation;
        float start = Time.time;
        while (Time.time - start < GearTime && avatar != null)
        {
            avatar.transform.rotation = rotation * Quaternion.Euler(0, 360 * (Time.time - start) / GearTime, 0);
            yield return null;
        }

        if (avatar != null)
            avatar.transform.rotation = rotation;
    }

    private static void TakeOffGear()
    {
        TemporaryLoadoutManager.Instance.ResetGearLoadout();
        AvatarBuilder.Instance.UpdateLocalAvatar();
    }

    /// <summary>
    /// Front and back of the avatar next to each other, close up for heads, faces and boots.
    /// </summary>
    private static void TakePhoto(AvatarDecorator avatar, IUnityItem item)
    {
        var center = avatar.transform.position + Vector3.up * 0.95f;
        float distance = 4.2f;
        switch (item.ItemClass)
        {
            case UberStrike.Core.Types.UberstrikeItemClass.GearHead:
            case UberStrike.Core.Types.UberstrikeItemClass.GearFace:
                center = avatar.GetBone(BoneIndex.Head).position + Vector3.up * 0.1f;
                distance = 1.9f;
                break;
            case UberStrike.Core.Types.UberstrikeItemClass.GearBoots:
                center = avatar.transform.position + Vector3.up * 0.3f;
                distance = 2;
                break;
        }

        var cameraObject = new GameObject("ItemPlaytestCamera");
        var target = RenderTexture.GetTemporary(PhotoWidth, PhotoHeight, 24);
        var photo = new Texture2D(PhotoWidth * 2, PhotoHeight, TextureFormat.RGB24, false);
        try
        {
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.35f, 0.45f, 0.55f);
            camera.cullingMask = 1 << avatar.gameObject.layer;
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 30;
            camera.targetTexture = target;

            // the room is dark behind the avatar
            var light = cameraObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 30;

            for (int side = 0; side < 2; side++)
            {
                var direction = (side == 0 ? avatar.transform.forward : -avatar.transform.forward) + avatar.transform.right * 0.35f;
                cameraObject.transform.position = center + direction.normalized * distance;
                cameraObject.transform.LookAt(center);
                camera.Render();

                RenderTexture.active = target;
                photo.ReadPixels(new Rect(0, 0, PhotoWidth, PhotoHeight), PhotoWidth * side, 0);
            }

            File.WriteAllBytes(PicturePath(item), photo.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(photo);
            RenderTexture.ReleaseTemporary(target);
        }
    }

    #endregion
}
