using UnityEngine;

/// <summary>
/// Esc closes the popup in front. Ask it once per GUI event, at the start of OnGUI.
/// </summary>
public class PopupEscapeKey
{
    private int _lastRepaint = -10;
    private int _pressed = -10;

    public bool IsPressed()
    {
        var e = Event.current;
        if (e.type == EventType.Repaint)
        {
            _lastRepaint = Time.frameCount;
            return false;
        }

        // Closed one frame after the press: whoever else asks for the key in that frame (the menus go back to Home on
        // Esc) still finds this popup open and leaves the page alone
        if (e.type == EventType.Layout)
        {
            int waited = Time.frameCount - _pressed;
            if (waited < 1) return false;
            _pressed = -10;
            return waited <= 2;
        }

        // On Android, Esc is the Back button of the system
        if (ApplicationDataManager.IsMobile || e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return false;

        // The same press has just closed something in front of this popup, or brought the player back to it
        if (Time.frameCount - _lastRepaint > 1) return false;

        e.Use();
        _pressed = Time.frameCount;
        return false;
    }
}
