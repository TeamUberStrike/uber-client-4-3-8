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
            foreach (MovingPlatform platform in balloon._platforms)
                if (platform != null && platform.Contains(position + moved))
                    return position + moved;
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
