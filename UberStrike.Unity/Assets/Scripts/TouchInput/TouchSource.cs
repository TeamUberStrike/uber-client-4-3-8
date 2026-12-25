using UnityEngine;

public static class TouchSource
{
#if UNITY_WEBGL && !UNITY_EDITOR
    private const int MaxTouches = 16;
    private const int TouchFields = 6;

    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern int UberReadTouches(float[] buffer, int maxTouches, int afterGap);

    private static readonly float[] _buffer = new float[MaxTouches * TouchFields];
    private static Touch[] _touchesArray = new Touch[0];
    private static int _builtFrame = -1;

    public static Touch[] Touches
    {
        get
        {
            if (Time.frameCount != _builtFrame)
            {
                bool afterGap = Time.frameCount != _builtFrame + 1;
                _builtFrame = Time.frameCount;
                Rebuild(afterGap);
            }
            return _touchesArray;
        }
    }
#else
    public static Touch[] Touches
    {
        get
        {
#if UNITY_EDITOR
            if (EditorTouchSimulator.Active)
                return EditorTouchSimulator.Touches;
#endif
            return Input.touches;
        }
    }
#endif

    public static int TouchCount
    {
        get { return Touches.Length; }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    private static void Rebuild(bool afterGap)
    {
        int count = UberReadTouches(_buffer, MaxTouches, afterGap ? 1 : 0);
        _touchesArray = new Touch[count];

        for (int i = 0; i < count; i++)
        {
            int o = i * TouchFields;
            TouchPhase phase = (TouchPhase)(int)_buffer[o + 1];
            Vector2 position = ToScreen(_buffer[o + 2], _buffer[o + 3]);
            Vector2 delta = Vector2.zero;
            if (phase == TouchPhase.Moved)
            {
                delta = position - ToScreen(_buffer[o + 4], _buffer[o + 5]);
                if (delta == Vector2.zero) phase = TouchPhase.Stationary;
            }
            _touchesArray[i] = MakeTouch((int)_buffer[o], position, delta, phase);
        }
    }

    private static Vector2 ToScreen(float x, float y)
    {
        return new Vector2(Mathf.Floor(x * Screen.width + 0.5f), Screen.height - 1 - Mathf.Floor(y * Screen.height + 0.5f));
    }

    private static Touch MakeTouch(int fingerId, Vector2 position, Vector2 delta, TouchPhase phase)
    {
        Touch touch = new Touch();
        touch.fingerId = fingerId;
        touch.position = position;
        touch.rawPosition = position;
        touch.deltaPosition = delta;
        touch.deltaTime = Time.unscaledDeltaTime;
        touch.tapCount = 1;
        touch.phase = phase;
        touch.type = TouchType.Direct;
        touch.pressure = 1f;
        touch.maximumPossiblePressure = 1f;
        touch.radius = 1f;
        touch.radiusVariance = 0f;
        touch.altitudeAngle = 0f;
        touch.azimuthAngle = 0f;
        return touch;
    }
#endif
}
