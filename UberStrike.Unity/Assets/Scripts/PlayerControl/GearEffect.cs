using UnityEngine;

/// <summary>
/// Particle effect of a gear item on an avatar. It is only visible while the avatar is.
/// </summary>
public class GearEffect : MonoBehaviour
{
    private Renderer _avatar;
    private Renderer[] _renderers;
    private Light[] _lights;
    private bool _isVisible = true;

    private void Start()
    {
        _avatar = GetComponentInParent<SkinnedMeshRenderer>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        _lights = GetComponentsInChildren<Light>(true);
    }

    private void LateUpdate()
    {
        if (_avatar == null || _avatar.enabled == _isVisible)
            return;

        _isVisible = _avatar.enabled;
        foreach (Renderer r in _renderers)
            r.enabled = _isVisible;
        foreach (Light l in _lights)
            l.enabled = _isVisible;
    }
}
