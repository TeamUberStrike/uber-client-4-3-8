using System;
using UnityEngine;

public class Reticle
{
    public Reticle()
    {
        _texRotate = null;
        _texScale1 = null;
        _texScale2 = null;
        _texTranslate = null;

        //_rotateAngle = 0;
        _innerScaleRatio = 0;
        _outterScaleRatio = 0;
        _translateDistance = 0;
    }

    public void SetRotate(Texture image, float angle)
    {
        _texRotate = image;
        //_rotateAngle = angle;
    }

    public void SetInnerScale(Texture image, float ratio)
    {
        _texScale1 = image;
        _innerScaleRatio = ratio;
    }

    public void SetOutterScale(Texture image, float ratio)
    {
        _texScale2 = image;
        _outterScaleRatio = ratio;
    }

    public void SetTranslate(Texture image, float distance)
    {
        _texTranslate = image;
        _translateDistance = distance;
    }

    public void Update()
    {
        switch (_currentState)
        {
            case STATE_NORMAL:
                {
                    _timer = Mathf.Lerp(_timer, 0, Time.deltaTime);
                    _currentDistance = Mathf.Lerp(_currentDistance, 0, Time.deltaTime);
                    _currentInnerRatio = Mathf.Lerp(_currentInnerRatio, 1, Time.deltaTime);
                    _currentOutterRatio = Mathf.Lerp(_currentOutterRatio, 1, Time.deltaTime);
                }
                break;

            case STATE_BIG:
                if (_timer < DURATION)
                {
                    _timer += Time.deltaTime * 5;
                    _currentAngle = Mathf.Lerp(0, 60, _timer / DURATION);
                    _currentDistance = _translateDistance * _timer / DURATION;
                    _currentInnerRatio = Mathf.Lerp(1, _innerScaleRatio, _timer / DURATION);
                    _currentOutterRatio = Mathf.Lerp(1, _outterScaleRatio, _timer / DURATION);
                }
                else
                {
                    _currentState = STATE_SMALL;
                }
                break;

            case STATE_SMALL:
                if (_timer > 0)
                {
                    _timer -= Time.deltaTime * 5;
                    _currentDistance = _translateDistance * _timer / DURATION;
                    _currentInnerRatio = Mathf.Lerp(1, _innerScaleRatio, _timer / DURATION);
                    _currentOutterRatio = Mathf.Lerp(1, _outterScaleRatio, _timer / DURATION);
                }
                else
                {
                    _currentState = STATE_NORMAL;
                }
                break;
        }
    }

    public void Trigger()
    {
        _currentState = STATE_BIG;
    }

    public void Draw(Rect position)
    {
        Draw(position, false);
    }

    /// <summary>
    /// <paramref name="keepMatrix"/>: put GUI.matrix back as it was (for drawing inside a scaled panel, e.g. the
    /// crosshair preview in the options) instead of resetting it to identity like the in-game HUD always did.
    /// </summary>
    public void Draw(Rect position, bool keepMatrix)
    {
        Matrix4x4 reset = keepMatrix ? GUI.matrix : Matrix4x4.identity;
        Vector2 center = new Vector2(position.x + position.width * 0.5f, position.y + position.height * 0.5f);
        // The pivot in the coordinates GUI.matrix is applied to (inside groups too). Unity's RotateAroundPivot and
        // ScaleAroundPivot use this point but apply the turn after the matrix, which puts the parts in the wrong place
        // under a scaled matrix (the crosshair preview in the options is drawn at 2x at 1440p).
        GUI.matrix = Matrix4x4.identity;
        Vector2 pivot = GUIUtility.GUIToScreenPoint(center);
        GUI.matrix = reset;
        // Before the first Update (the crosshair preview in the options) the ratios are still 0, which would be a
        // scale-0 matrix that Unity refuses and logs every frame; 1 is the resting size the HUD animates back to.
        float innerRatio = _currentInnerRatio > 0f ? _currentInnerRatio : 1f;
        float outterRatio = _currentOutterRatio > 0f ? _currentOutterRatio : 1f;

        // rotate
        if (_texRotate)
        {
            GUI.matrix = reset * AroundPivot(pivot, _currentAngle, 1f);
            GUI.DrawTexture(position, _texRotate);
            GUI.matrix = reset;
        }

        // scale
        if (_texScale1)
        {
            GUI.matrix = reset * AroundPivot(pivot, 0f, innerRatio);
            GUI.DrawTexture(position, _texScale1);
            GUI.matrix = reset;
        }

        if (_texScale2)
        {
            GUI.matrix = reset * AroundPivot(pivot, 0f, outterRatio);
            GUI.DrawTexture(position, _texScale2);
            GUI.matrix = reset;
        }

        // translate: the same piece four times, turned a quarter each time
        if (_texTranslate)
        {
            position.x += _currentDistance;
            for (int i = 0; i < 4; i++)
            {
                GUI.matrix = reset * AroundPivot(pivot, -90f * i, 1f);
                GUI.DrawTexture(position, _texTranslate);
            }
            GUI.matrix = reset;
        }
    }

    private static Matrix4x4 AroundPivot(Vector2 pivot, float angle, float scale)
    {
        return Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, angle), new Vector3(scale, scale, 1f)) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
    }

    private Texture _texRotate;
    private Texture _texScale1;
    private Texture _texScale2;
    private Texture _texTranslate;

    private float _innerScaleRatio;
    private float _outterScaleRatio;
    private float _translateDistance;

    private float _currentAngle;
    private float _currentDistance;
    private float _currentInnerRatio;
    private float _currentOutterRatio;

    private const int STATE_NORMAL = 0;
    private const int STATE_BIG = 1;
    private const int STATE_SMALL = 2;

    private int _currentState;
    private float _timer;
    private const float DURATION = 1;
}
