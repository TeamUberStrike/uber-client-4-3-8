using System.Collections.Generic;
using UnityEngine;

// Monkey Island balloons: the flight path is a looping Animation clip. It is driven
// by the (smoothed) server clock so every player sees the balloon at the same spot,
// also outside a running match, and it carries its rider in the same frame it moves.
[RequireComponent(typeof(Animation))]
public class AirBalloon : MonoBehaviour
{
    private Animation _animation;
    private AnimationState _state;
    private MovingPlatform[] _platforms;

    private void Start()
    {
        _animation = GetComponent<Animation>();
        _state = _animation[_animation.clip.name];
        _platforms = GetComponentsInChildren<MovingPlatform>(true);
        foreach (MovingPlatform platform in _platforms)
            if (platform != null) platform.Owner = this;
        ComputeRideBounds();
    }

    // The whole balloon rides along, not just the basket: standing on its frame or on
    // the very top of the envelope carries the player too.
    private const float RideHeight = 3f; // jumps above the balloon keep the ride
    private Bounds _rideBounds;           // the balloon's solid parts, relative to transform.position
    private bool _hasRideBounds;

    private void ComputeRideBounds()
    {
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger || !c.enabled) continue;
            Bounds b = c.bounds;
            if (b.size.x > 40f || b.size.y > 40f || b.size.z > 40f) continue; // not part of the balloon itself
            if (!_hasRideBounds) { _rideBounds = b; _hasRideBounds = true; }
            else _rideBounds.Encapsulate(b);
        }
        if (!_hasRideBounds) return;
        _rideBounds.center -= transform.position;
        _rideBounds.SetMinMax(_rideBounds.min - new Vector3(0.5f, 0f, 0.5f), _rideBounds.max + new Vector3(0.5f, RideHeight, 0.5f));
    }

    // True if a world position is on or just above the balloon (basket, frame or envelope).
    public bool InRideZone(Vector3 worldPosition)
    {
        return _hasRideBounds && _rideBounds.Contains(worldPosition - transform.position);
    }

    // True if the ground right under the player is part of this balloon.
    public bool IsStandingOn(Transform player)
    {
        float nearest = float.MaxValue;
        Collider ground = null;
        foreach (RaycastHit hit in Physics.RaycastAll(player.position, Vector3.down, 2.5f, UberstrikeLayerMasks.CrouchMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(player)) continue;
            if (hit.distance < nearest) { nearest = hit.distance; ground = hit.collider; }
        }
        return ground != null && ground.transform.IsChildOf(transform);
    }

    private void Update()
    {
        if (_state == null || _state.length <= 0f) return;

        if (!_animation.isPlaying) _animation.Play(_state.name);
        _state.speed = 0f;
        _state.time = (float)(SyncedSeconds % _state.length);
        _animation.Sample(); // move now, so the rider can follow in this same frame

        foreach (MovingPlatform platform in _platforms)
            if (platform != null) platform.CarryRider();

        RecordPosition();
    }

    private void OnEnable() { Active.Add(this); }
    private void OnDisable() { Active.Remove(this); }

    // Where the balloon was over the last ~1.3 s, keyed by server milliseconds
    // (the clock remote player positions are stamped with).
    private static readonly List<AirBalloon> Active = new List<AirBalloon>();
    private const int HistorySize = 128;
    private const int HistoryStepMs = 10;
    private readonly int[] _historyMs = new int[HistorySize];
    private readonly Vector3[] _historyPos = new Vector3[HistorySize];
    private int _historyCount;
    private int _historyHead; // index of the newest sample

    private void RecordPosition()
    {
        int now = SkyGardenWallSyncController.ServerTimeMs();
        if (_historyCount > 0 && now - _historyMs[_historyHead] < HistoryStepMs)
        {
            if (now < _historyMs[_historyHead]) _historyCount = 0; // clock went back: restart
            else return;
        }
        _historyHead = (_historyHead + 1) % HistorySize;
        _historyMs[_historyHead] = now;
        _historyPos[_historyHead] = transform.position;
        if (_historyCount < HistorySize) _historyCount++;
    }

    public Vector3 PositionAt(int serverMs)
    {
        if (_historyCount == 0) return transform.position;

        int newer = _historyHead;
        for (int n = 1; n < _historyCount; n++)
        {
            int older = (_historyHead - n + HistorySize) % HistorySize;
            if (_historyMs[older] <= serverMs)
            {
                int span = _historyMs[newer] - _historyMs[older];
                float t = span > 0 ? Mathf.Clamp01((float)(serverMs - _historyMs[older]) / span) : 1f;
                return Vector3.Lerp(_historyPos[older], _historyPos[newer], t);
            }
            newer = older;
        }
        return _historyPos[newer]; // older than the history: oldest known
    }

    // A remote player position from serverMs ago: if it was on a balloon platform
    // then, return where that spot is now.
    public static Vector3 CompensateRider(Vector3 position, int serverMs)
    {
        serverMs &= int.MaxValue;
        foreach (AirBalloon balloon in Active)
        {
            if (balloon == null || balloon._platforms == null) continue;
            Vector3 moved = balloon.transform.position - balloon.PositionAt(serverMs);
            Vector3 shifted = position + moved;
            if (balloon.InRideZone(shifted)) return shifted;
            foreach (MovingPlatform platform in balloon._platforms)
                if (platform != null && platform.Contains(shifted))
                    return shifted;
        }
        return position;
    }

    // Server time in seconds, followed by the local clock: ServerTimeTicks is whole
    // milliseconds and gets corrected now and then, which would make the balloon jump.
    private static double _clockOffset;
    private static bool _hasClockOffset;
    private static int _clockFrame = -1;
    private static double _clockSeconds;

    private static double SyncedSeconds
    {
        get
        {
            if (_clockFrame == Time.frameCount) return _clockSeconds;
            _clockFrame = Time.frameCount;

            double local = Time.realtimeSinceStartupAsDouble;
            double server = SkyGardenWallSyncController.ServerTimeMs() / 1000.0;
            double error = server - (local + _clockOffset);
            if (!_hasClockOffset || System.Math.Abs(error) > 0.5)
            {
                _clockOffset = server - local; // first sync or clock wrapped: snap
                _hasClockOffset = true;
            }
            else
            {
                _clockOffset += error * System.Math.Min(1.0, Time.unscaledDeltaTime * 2.0);
            }

            _clockSeconds = local + _clockOffset;
            return _clockSeconds;
        }
    }
}
