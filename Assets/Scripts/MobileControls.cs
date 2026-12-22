using UnityEngine;
using UnityEngine.InputSystem;

// Touch overlay is created only on touchscreen WebGL clients.
public class MobileControls : MonoBehaviour
{
    public static Vector2 Move, Look;
    public static bool Sprint, InteractHeld, ReviveHeld;
    static int interactFrame = -1, jumpFrame = -1, pauseFrame = -1, flashlightFrame = -1, rechargeFrame = -1;
    public static bool InteractPressed => interactFrame == Time.frameCount;
    public static bool JumpPressed => jumpFrame == Time.frameCount;
    public static bool PausePressed => pauseFrame == Time.frameCount;
    public static bool FlashlightPressed => flashlightFrame == Time.frameCount;
    public static bool RechargePressed => rechargeFrame == Time.frameCount;
    static MobileControls instance;
    int moveFinger = -1, lookFinger = -1;
    Vector2 moveOrigin, lookPrevious;
    bool previousInteract;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (instance == null)
        {
            var go = new GameObject("MobileControls");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MobileControls>();
        }
#endif
    }

    void Update()
    {
        if (InteractHeld && !previousInteract) interactFrame = Time.frameCount;
        previousInteract = InteractHeld;
        Look = Vector2.zero;
        var screen = Touchscreen.current;
        if (screen == null) { Move = Vector2.zero; return; }
        bool moveSeen = false, lookSeen = false;
        foreach (var touch in screen.touches)
        {
            if (!touch.press.isPressed) continue;
            int id = touch.touchId.ReadValue();
            Vector2 p = touch.position.ReadValue();
            if (id == moveFinger) { moveSeen = true; Move = Vector2.ClampMagnitude((p - moveOrigin) / (Screen.height * .12f), 1f); }
            else if (id == lookFinger) { lookSeen = true; Look += p - lookPrevious; lookPrevious = p; }
            else if (p.x < Screen.width * .42f && p.y < Screen.height * .55f && moveFinger < 0)
            { moveFinger = id; moveOrigin = p; moveSeen = true; }
            else if (p.x >= Screen.width * .42f && p.y > Screen.height * .3f && lookFinger < 0)
            { lookFinger = id; lookPrevious = p; lookSeen = true; }
        }
        if (!moveSeen) { moveFinger = -1; Move = Vector2.zero; }
        if (!lookSeen) lookFinger = -1;
    }

    void OnGUI()
    {
        if (Touchscreen.current == null || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "RandomMaze") return;
        float s = Mathf.Max(42f, Screen.height * .095f);
        GUI.skin.button.fontSize = Mathf.RoundToInt(s * .25f);
        float y = Screen.height - s * 1.15f;
        Sprint = GUI.RepeatButton(new Rect(s * .1f, y - s * 1.1f, s * 1.3f, s), "Correr");
        InteractHeld = GUI.RepeatButton(new Rect(Screen.width - s * 1.1f, y, s, s), "Usar");
        ReviveHeld = GUI.RepeatButton(new Rect(Screen.width - s * 2.2f, y, s, s), "Revivir");
        if (GUI.Button(new Rect(Screen.width - s * 3.3f, y, s, s), "Saltar")) jumpFrame = Time.frameCount + 1;
        if (GUI.Button(new Rect(Screen.width - s * 1.1f, y - s * 1.1f, s, s), "Luz")) flashlightFrame = Time.frameCount + 1;
        if (GUI.Button(new Rect(Screen.width - s * 2.2f, y - s * 1.1f, s, s), "Batería")) rechargeFrame = Time.frameCount + 1;
        if (GUI.Button(new Rect(Screen.width - s * 1.1f, s * .1f, s, s), "Pausa")) pauseFrame = Time.frameCount + 1;
    }
}
