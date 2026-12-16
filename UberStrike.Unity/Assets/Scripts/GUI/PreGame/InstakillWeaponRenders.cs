using System.Collections.Generic;
using UnityEngine;

// HD side views of the Instakill lances for the weapon picker. The shop icons are only 48x48, so each lance
// model is rendered once into a texture (on a free layer, far below the map, lit by its own lights).
public static class InstakillWeaponRenders
{
    public const int Width = 864;
    public const int Height = 320;

    // The renders are opaque on this colour, the picker's row colour (gamma colour space).
    public static readonly Color Background = new Color(0.105f, 0.115f, 0.125f, 1f);

    private const int RenderLayer = 30;
    private static readonly Vector3 RenderPosition = new Vector3(0f, -3000f, 0f);
    private static readonly Dictionary<int, RenderTexture> _renders = new Dictionary<int, RenderTexture>();
    private static readonly HashSet<int> _failed = new HashSet<int>();

    public static Texture Get(int itemId)
    {
        RenderTexture rt;
        return _renders.TryGetValue(itemId, out rt) && rt != null && rt.IsCreated() ? rt : null;
    }

    // Renders the lances that have no (valid) picture yet. Call from Update, not OnGUI.
    public static void EnsureRendered()
    {
        foreach (int id in Instakill.WeaponIds)
        {
            if (Get(id) == null && !_failed.Contains(id))
                Render(id);
        }
    }

    private static void Render(int itemId)
    {
        // marked as failed until the render succeeds, so a missing model is not retried every frame
        _failed.Add(itemId);
        GameObject weapon = null;
        GameObject rig = null;
        try
        {
            weapon = ItemManager.Instance.Instantiate(itemId);
            if (weapon == null) return;

            weapon.transform.position = RenderPosition;
            weapon.transform.rotation = Quaternion.identity;
            weapon.transform.localScale = Vector3.one;
            foreach (BaseWeaponEffect effect in weapon.GetComponentsInChildren<BaseWeaponEffect>(true))
                effect.Hide();
            LayerUtil.SetLayerRecursively(weapon.transform, (UberstrikeLayer)RenderLayer);

            // the model's size (meshes only, no effects)
            Bounds bounds = new Bounds(RenderPosition, Vector3.zero);
            bool hasBounds = false;
            foreach (Renderer r in weapon.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!r.enabled) continue;
                if (hasBounds) bounds.Encapsulate(r.bounds);
                else { bounds = r.bounds; hasBounds = true; }
            }
            if (!hasBounds) return;

            // side view: the camera looks across the barrel, barrel pointing left
            bool alongZ = bounds.size.z >= bounds.size.x;
            Vector3 lookDir = alongZ ? Vector3.right : Vector3.back;
            float length = alongZ ? bounds.size.z : bounds.size.x;
            float distance = Mathf.Max(bounds.size.x, bounds.size.z) + 2f;
            float aspect = (float)Width / Height;

            rig = new GameObject("InstakillWeaponRender");
            rig.transform.position = bounds.center - lookDir * distance;
            rig.transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);

            Camera cam = rig.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.aspect = aspect;
            cam.orthographicSize = Mathf.Max(bounds.extents.y, length * 0.5f / aspect) * 1.08f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = distance * 2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.cullingMask = 1 << RenderLayer;

            AddLight(rig, Quaternion.LookRotation(lookDir + Vector3.down * 0.6f + Vector3.forward * 0.3f), 1.15f);
            AddLight(rig, Quaternion.LookRotation(-lookDir + Vector3.down * 0.2f), 0.45f);

            RenderTexture rt;
            if (!_renders.TryGetValue(itemId, out rt) || rt == null)
            {
                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                rt.antiAliasing = 8;
                rt.name = "Instakill_" + itemId;
                _renders[itemId] = rt;
            }
            if (!rt.IsCreated()) rt.Create();

            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            _failed.Remove(itemId);
            return;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Instakill weapon render " + itemId + " failed: " + e.Message);
        }
        finally
        {
            if (weapon != null) { weapon.SetActive(false); Object.Destroy(weapon); }
            if (rig != null) Object.Destroy(rig);
        }
    }

    private static void AddLight(GameObject rig, Quaternion rotation, float intensity)
    {
        GameObject go = new GameObject("Light");
        go.transform.parent = rig.transform;
        go.transform.rotation = rotation;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = Color.white;
        light.cullingMask = 1 << RenderLayer;
    }
}
