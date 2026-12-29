using UnityEngine;
using UnityEngine.InputSystem;

public static class PadMenu
{
    public static bool UsingPad { get; private set; }
    static Vector2 cursor;
    static int frame = -1;
    static bool click;

    public static void Poll()
    {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        click = false;
        var pad = Gamepad.current;
        if (pad == null || Keyboard.current?.anyKey.wasPressedThisFrame == true ||
            Mouse.current?.leftButton.wasPressedThisFrame == true ||
            (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4))
            UsingPad = false;
        if (pad == null) return;
        Vector2 direction = pad.leftStick.ReadValue() + pad.dpad.ReadValue();
        foreach (var control in pad.allControls)
        {
            if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.wasPressedThisFrame)
            {
                Activate();
                break;
            }
        }
        if (direction.sqrMagnitude > .04f || pad.rightStick.ReadValue().sqrMagnitude > .04f)
            Activate();
        if (!UsingPad) return;
        cursor += new Vector2(direction.x, -direction.y) * (650f * Mathf.Min(Time.unscaledDeltaTime, .05f));
        cursor.x = Mathf.Clamp(cursor.x, 0, Screen.width - 1);
        cursor.y = Mathf.Clamp(cursor.y, 0, Screen.height - 1);
        click = !QuimeraControls.Capturing && pad.buttonSouth.wasPressedThisFrame;
    }

    static void Activate()
    {
        if (!UsingPad) cursor = new Vector2(Screen.width / 2f, Screen.height / 2f);
        UsingPad = true;
    }

    static bool Over(Rect rect)
    {
        return UsingPad && GUI.enabled && rect.Contains(GUIUtility.ScreenToGUIPoint(cursor));
    }

    static bool Press(Rect rect)
    {
        if (Event.current.type != EventType.Repaint || !click || !Over(rect)) return false;
        click = false;
        return true;
    }

    public static bool Button(Rect rect, string label, GUIStyle style = null)
    {
        style = style ?? GUI.skin.button;
        bool pressed = GUI.Button(rect, label, style);
        if (Over(rect) && Event.current.type == EventType.Repaint)
            style.Draw(rect, new GUIContent(label), true, false, false, false);
        return pressed || Press(rect);
    }

    public static bool LayoutButton(string label, GUIStyle style)
    {
        Rect rect = GUILayoutUtility.GetRect(new GUIContent(label), style);
        return Button(rect, label, style);
    }

    public static float Slider(Rect rect, float value, float min, float max)
    {
        float next = GUI.HorizontalSlider(rect, value, min, max);
        if (Over(rect) && Event.current.type == EventType.Repaint && Gamepad.current?.buttonSouth.isPressed == true)
            return Mathf.Lerp(min, max, Mathf.InverseLerp(rect.xMin, rect.xMax, GUIUtility.ScreenToGUIPoint(cursor).x));
        return next;
    }

    public static float LayoutSlider(float value, float min, float max)
    {
        return Slider(GUILayoutUtility.GetRect(0, 20, GUILayout.ExpandWidth(true)), value, min, max);
    }

    public static Vector2 Scroll(Vector2 position)
    {
        if (UsingPad && Gamepad.current != null && !QuimeraControls.Capturing)
            position.y = Mathf.Max(0, position.y - Gamepad.current.rightStick.y.ReadValue() * 420f * Time.unscaledDeltaTime);
        return position;
    }

    public static void DrawPointer()
    {
        if (!UsingPad || Event.current.type != EventType.Repaint) return;
        Vector2 point = GUIUtility.ScreenToGUIPoint(cursor);
        GUI.DrawTexture(new Rect(point.x - 4, point.y - 4, 8, 8), Texture2D.whiteTexture);
    }
}
