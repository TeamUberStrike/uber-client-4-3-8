using UnityEngine;

// Trigger on a moving platform (Monkey Island balloon basket). While the local player
// is inside, the platform's owner calls CarryRider() right after it moved, so the
// player moves with it every rendered frame instead of lagging behind at the physics
// rate (that lag made the player shake and get shoved by the basket fence).
public class MovingPlatform : MonoBehaviour
{
    // The authored trigger is only ~0.5 m tall, so a jump inside the basket used to
    // leave it and stop the ride. Extend it upward to cover the basket.
    private const float RideHeight = 3f;

    private Vector3 _lastPosition;
    private BoxCollider _box;

    private void Awake()
    {
        _lastPosition = transform.position;

        _box = GetComponent<BoxCollider>();
        if (_box != null && _box.isTrigger)
        {
            Vector3 size = _box.size;
            Vector3 center = _box.center;
            center.y += RideHeight * 0.5f;
            size.y += RideHeight;
            _box.center = center;
            _box.size = size;
        }
    }

    // True if a world position is inside the (extended) ride volume.
    public bool Contains(Vector3 worldPosition)
    {
        if (_box == null) return false;
        Vector3 local = transform.InverseTransformPoint(worldPosition) - _box.center;
        Vector3 half = _box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void OnTriggerEnter(Collider c)
    {
        if (c.tag == "Player" && GameState.LocalPlayer != null)
            GameState.LocalPlayer.MoveController.Platform = this;
    }

    private void OnTriggerExit(Collider c)
    {
        if (c.tag == "Player" && GameState.LocalPlayer != null && GameState.LocalPlayer.MoveController.Platform == this)
            GameState.LocalPlayer.MoveController.Platform = null;
    }

    public void CarryRider()
    {
        Vector3 delta = transform.position - _lastPosition;
        _lastPosition = transform.position;

        if (delta != Vector3.zero && GameState.LocalPlayer != null && GameState.LocalPlayer.MoveController.Platform == this)
            GameState.LocalPlayer.MoveController.Carry(delta);
    }
}
