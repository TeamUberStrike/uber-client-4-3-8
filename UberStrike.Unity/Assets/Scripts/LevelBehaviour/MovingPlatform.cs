using UnityEngine;

// Trigger on a moving platform (Monkey Island balloon basket). While the local player
// is on board, the platform's owner calls CarryRider() right after it moved, so the
// player moves with it every rendered frame instead of lagging behind at the physics
// rate (that lag made the player shake and get shoved by the basket fence).
public class MovingPlatform : MonoBehaviour
{
    // The authored trigger is only ~0.5 m tall, so a jump inside the basket leaves it.
    // "On board" therefore reaches this far above it. Only computed, the collider is
    // not resized: a taller trigger blew up projectiles fired from the basket and
    // blocked standing up from a crouch.
    private const float RideHeight = 3f;

    private Vector3 _lastPosition;
    private BoxCollider _box;

    // The balloon this platform belongs to: the ride covers all of it (frame, envelope top).
    public AirBalloon Owner { get; set; }

    private bool OnBoard(Vector3 worldPosition)
    {
        return Contains(worldPosition) || (Owner != null && Owner.InRideZone(worldPosition));
    }

    private void Awake()
    {
        _lastPosition = transform.position;
        _box = GetComponent<BoxCollider>();
    }

    // True if a world position is on board: above the trigger's footprint, from its
    // bottom up to RideHeight over its top.
    public bool Contains(Vector3 worldPosition)
    {
        if (_box == null) return false;
        Vector3 local = transform.InverseTransformPoint(worldPosition) - _box.center;
        Vector3 half = _box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z
            && local.y >= -half.y && local.y <= half.y + RideHeight;
    }

    private void OnTriggerEnter(Collider c)
    {
        if (c.tag == "Player" && GameState.LocalPlayer != null)
            GameState.LocalPlayer.MoveController.Platform = this;
    }

    private void OnTriggerExit(Collider c)
    {
        // A jump inside the basket leaves the trigger but not the ride.
        if (c.tag == "Player" && GameState.LocalPlayer != null && GameState.LocalPlayer.MoveController.Platform == this
            && !OnBoard(GameState.LocalPlayer.transform.position))
            GameState.LocalPlayer.MoveController.Platform = null;
    }

    public void CarryRider()
    {
        Vector3 delta = transform.position - _lastPosition;
        _lastPosition = transform.position;

        if (GameState.LocalPlayer == null) return;
        CharacterMoveController mover = GameState.LocalPlayer.MoveController;
        Transform player = GameState.LocalPlayer.transform;

        // Board when standing in the basket or anywhere else on the balloon (its frame,
        // the top of the envelope). The trigger alone is not enough: on the orange
        // balloon it sits too low for the player's capsule to touch it.
        if (mover.Platform != this)
        {
            if (!mover.IsGrounded) return;
            if (!Contains(player.position) && (Owner == null || !Owner.IsStandingOn(player))) return;
            mover.Platform = this;
        }
        else if (!OnBoard(player.position))
        {
            mover.Platform = null; // jumped or fell off the balloon
            return;
        }

        if (delta != Vector3.zero)
            mover.Carry(delta);
    }
}
