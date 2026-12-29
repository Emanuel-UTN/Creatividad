using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenuController : MonoBehaviour
{
    [SerializeField] private string menuSceneName = "Menu Scene";

    private float mouseSensitivity = 0.1f;

    private void Awake()
    {
        mouseSensitivity = PlayerPrefs.GetFloat("MouseSensitivity", 0.1f);
    }

    private void Start()
    {
        ApplySensitivity();
    }

    private void ApplySensitivity()
    {
        PlayerMovement movement = FindAnyObjectByType<PlayerMovement>();
        if (movement != null)
        {
            movement.lookSensitivity = mouseSensitivity;
        }
    }

    private bool sound, controls;
    private Vector2 controlsScroll;
    private void LateUpdate() { PadMenu.Poll(); if (GameController.IsPaused && controls) QuimeraControls.UpdateCapture(); }

    public void TogglePause()
    {
        if (StartUI.Showing) return;
        if (GameController.IsPaused)
            ResumeGame();
        else
            PauseGame();
    }

    private void OnGUI()
    {
        if (!GameController.IsPaused || StartUI.Showing || GameController.IsDead)
            return;

        GUI.depth = -1000;

        Color previousColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.Box(new Rect(0f, 0f, Screen.width, Screen.height), GUIContent.none);
        GUI.color = previousColor;

        Matrix4x4 previousMatrix = GUI.matrix;
        float scale = Mathf.Max(.1f, Mathf.Min(1f, Mathf.Min((Screen.height - 16f) / 565f, (Screen.width - 16f) / 340f)));
        GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float viewWidth = Screen.width / scale, viewHeight = Screen.height / scale;
        float panelWidth = Mathf.Clamp(viewWidth * 0.28f, 320f, 460f);
        float panelHeight = 565f;
        Rect panelRect = new Rect((viewWidth - panelWidth) * 0.5f, (viewHeight - panelHeight) * 0.5f, panelWidth, panelHeight);

        GUI.Box(panelRect, string.Empty);

        GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 30,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };

        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };

        GUIStyle infoStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            normal = { textColor = new Color(1f, 1f, 1f, 0.75f) }
        };

        GUI.Label(new Rect(panelRect.x, panelRect.y + 16f, panelRect.width, 40f), sound ? "SONIDO" : controls ? "TECLAS" : "PAUSA", titleStyle);

        float itemWidth = panelRect.width - 40f;
        float itemX = panelRect.x + 20f;
        float itemY = panelRect.y + 70f;
        float itemHeight = 44f;

        if (controls)
        {
            GUILayout.BeginArea(new Rect(itemX, itemY, itemWidth, 430f));
            controlsScroll=GUILayout.BeginScrollView(Event.current.type == EventType.Layout ? PadMenu.Scroll(controlsScroll) : controlsScroll);
            QuimeraControls.Draw(buttonStyle, labelStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (PadMenu.Button(new Rect(itemX, itemY + 440f, itemWidth, itemHeight), "Volver a pausa", buttonStyle))
            { QuimeraControls.Cancel(); controls=false; }
            GUI.matrix = previousMatrix;
            PadMenu.DrawPointer();
            return;
        }
        if (sound)
        {
            AudioManager.DrawSoundSliders(new Rect(itemX, itemY, itemWidth, 380f), labelStyle);
            if (PadMenu.Button(new Rect(itemX, itemY + 400f, itemWidth, itemHeight), "Volver a pausa", buttonStyle))
            {
                PlayerPrefs.Save();
                sound = false;
            }
            GUI.matrix = previousMatrix;
            PadMenu.DrawPointer();
            return;
        }
        if (PadMenu.Button(new Rect(itemX, itemY, itemWidth * .49f, itemHeight), "Sonido", buttonStyle))
            sound = true;
        if (PadMenu.Button(new Rect(itemX + itemWidth * .51f, itemY, itemWidth * .49f, itemHeight), "Teclas", buttonStyle))
            controls = true;
        itemY += 60f;

        // --- SLIDER SENSIBILIDAD ---
        GUI.Label(new Rect(itemX, itemY, itemWidth, 24f), $"Sensibilidad: {mouseSensitivity:F2}", labelStyle);
        itemY += 26f;
        float newSens = PadMenu.Slider(new Rect(itemX, itemY + 8f, itemWidth, 20f), mouseSensitivity, 0.02f, 0.5f);
        if (!Mathf.Approximately(newSens, mouseSensitivity))
        {
            mouseSensitivity = newSens;
            PlayerPrefs.SetFloat("MouseSensitivity", mouseSensitivity);
            PlayerPrefs.Save();
            ApplySensitivity();
        }
        itemY += 44f;

        // --- BOTONES ---
        if (PadMenu.Button(new Rect(itemX, itemY, itemWidth, itemHeight), "Continuar", buttonStyle))
            ResumeGame();

        itemY += 56f;
        if (PadMenu.Button(new Rect(itemX, itemY, itemWidth, itemHeight), "Volver al menu", buttonStyle))
            ReturnToMainMenu();

        itemY += 56f;
        string CreativoText = GameController.IsCreativoEnabled ? "Creativo: ON" : "Creativo: OFF";
        if (PadMenu.Button(new Rect(itemX, itemY, itemWidth, itemHeight), CreativoText, buttonStyle))
            ToggleCreativo();

        itemY += 56f;
        string performanceText = PerformanceOverlay.IsEnabled ? "Rendimiento: ON" : "Rendimiento: OFF";
        if (PadMenu.Button(new Rect(itemX, itemY, itemWidth, itemHeight), performanceText, buttonStyle))
            PerformanceOverlay.SetEnabled(!PerformanceOverlay.IsEnabled);

        itemY += 56f;
        string atmosphereText = CoopGraphics.AtmosphereEnabled ? "Niebla y polvo: ON" : "Niebla y polvo: OFF";
        if (PadMenu.Button(new Rect(itemX, itemY, itemWidth, itemHeight), atmosphereText, buttonStyle))
            CoopGraphics.SetAtmosphere(!CoopGraphics.AtmosphereEnabled);

        itemY += 56f;
        string effectsText = CoopGraphics.ExtraEffectsEnabled ? "Brillo y desenfoque: ON" : "Brillo y desenfoque: OFF";
        if (PadMenu.Button(new Rect(itemX, itemY, itemWidth, itemHeight), effectsText, buttonStyle))
            CoopGraphics.SetExtraEffects(!CoopGraphics.ExtraEffectsEnabled);

        GUI.Label(new Rect(panelRect.x, panelRect.yMax - 30f, panelRect.width, 24f), QuimeraControls.Display("Pause") + " para pausar o reanudar", infoStyle);
        GUI.matrix = previousMatrix;
        PadMenu.DrawPointer();
    }

    private void PauseGame()
    {
        GameController.SetPaused(true);
        Time.timeScale = Coop.Active ? 1f : 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void ResumeGame()
    {
        if (sound) PlayerPrefs.Save();
        sound = false; controls = false; QuimeraControls.Cancel();
        GameController.SetPaused(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void ToggleCreativo()
    {
        GameController.SetCreativoEnabled(!GameController.IsCreativoEnabled);
    }

    private void ReturnToMainMenu()
    {
        GameController.ResetRuntimeState();
        SceneManager.LoadScene(menuSceneName);
    }
}