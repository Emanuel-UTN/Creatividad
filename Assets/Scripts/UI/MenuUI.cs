using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuUI : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private string gameSceneName = "RandomMaze";
    [Header("Text")]
    [SerializeField] private string title = "Proyecto Quimera";
    [SerializeField] private string subtitle = "Tu mascota fue secuestrada por una corporacion turbia. Entra, encontrala y sali con vida.";
    [SerializeField] private string objectiveText = "Busca la puerta de salida, reunite con las llaves y esquiva al Cuidador.";
    [SerializeField] private string hintText = "Vas a aprender todo jugando: la puerta te dice cuantas llaves necesita cuando la encuentres.";
    private bool showHowToPlay, lobby, settings, sound, controls;
    private Font menuFont;
    private float sensitivity;
    private string copiedAddress = "";
    private string address = "";
    private string invitation = "";
    private string inviteError = "";
    private bool showLink, copiedInvite;
#if !UNITY_WEBGL || UNITY_EDITOR
    private readonly CoopDiscovery discovery = new CoopDiscovery();
    private string[] addresses = new string[0];
    private bool wasHost;

    private void Update()
    {
        if (!lobby || Coop.Active || Coop.Online || (!Coop.Host && !showLink) || (Coop.Connected && !Coop.Host)) {
            if (discovery.Available) discovery.Dispose();
            wasHost = false;
            return;
        }
        if (Coop.Host && !wasHost) addresses = CoopDiscovery.Addresses();
        wasHost = Coop.Host;
        if (Coop.Host && (!Coop.Listening || Coop.Count >= 4)) discovery.Dispose();
        else discovery.Tick(Coop.Host, Time.realtimeSinceStartup);
        if (Coop.Host) CoopTunnel.CheckTimeout();
    }
#endif
    private void LateUpdate() { PadMenu.Poll(); if (settings && controls) QuimeraControls.UpdateCapture(); }
    private Vector2 scroll;
    private Texture2D backdrop, panel, normalButton, hoverButton;
    private static Texture2D Solid(Color c) {
        var t = new Texture2D(1,1); t.SetPixel(0,0,c); t.Apply(); return t;
    }
    private static AsyncOperation preload;
    private static bool entering;

    public static void EnterGame()
    {
        if (entering) return;
        entering = true;
        if (preload != null) preload.allowSceneActivation = true;
        else SceneManager.LoadSceneAsync("RandomMaze");
    }

    private void OnDestroy() {
        preload = null;
        entering = false;
#if !UNITY_WEBGL || UNITY_EDITOR
        discovery.Dispose();
#endif
        if(menuFont) Destroy(menuFont);
        if(panel) Destroy(panel);
        if(normalButton) Destroy(normalButton);
        if(hoverButton) Destroy(hoverButton);
    }

    private void Start()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        menuFont = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Serif" }, 30);
#endif
        preload = SceneManager.LoadSceneAsync(gameSceneName);
        if (preload != null) preload.allowSceneActivation = false;
        lobby = Coop.Connected;
        sensitivity = PlayerPrefs.GetFloat("MouseSensitivity", .1f);
        backdrop = Resources.Load<Texture2D>("MenuBackground");
        panel = Solid(new Color(.025f,.045f,.052f,.94f));
        normalButton = Solid(new Color(.10f,.21f,.22f,1));
        hoverButton = Solid(new Color(.20f,.36f,.34f,1));
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        CoopGraphics.Apply();
    }

    private void OnGUI()
    {
        GUI.depth = -1000;
        if (backdrop != null) GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), backdrop, ScaleMode.ScaleAndCrop);
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), panel);
        // Keep the scene visible on the right, with a dark translucent card for the controls.
        if (backdrop != null) {
            GUI.color = new Color(1,1,1,.68f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), backdrop, ScaleMode.ScaleAndCrop);
            GUI.color = Color.white;
        }
        if (entering)
        {
            float barWidth = Mathf.Min(420, Screen.width - 40);
            float left = (Screen.width - barWidth) / 2f, top = Screen.height * .72f;
            GUI.DrawTexture(new Rect(left-10,top-10,barWidth+20,70),panel);
            GUI.Label(new Rect(left,top,barWidth,36), "Cargando el laboratorio…",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 19 });
            GUI.DrawTexture(new Rect(left,top+44,barWidth,4),normalButton);
            GUI.DrawTexture(new Rect(left,top+44,barWidth*Mathf.Clamp01((preload?.progress ?? 0f)/.9f),4),Texture2D.whiteTexture);
            return;
        }
        float width = Mathf.Min(540f, Screen.width - 24f);
        float height = Mathf.Min(740f, Screen.height - 24f);
        float x = Screen.width > 850 ? Mathf.Max(24f, Screen.width * .07f) : (Screen.width-width)/2;
        var card = new GUIStyle(GUI.skin.box);
        card.normal.background = panel;
        GUILayout.BeginArea(new Rect(x, (Screen.height-height)/2, width, height), card);
        scroll = GUILayout.BeginScrollView(Event.current.type == EventType.Layout ? PadMenu.Scroll(scroll) : scroll);
        var heading = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 25, fontStyle = FontStyle.Bold, wordWrap = true };
        if (menuFont != null) heading.font = menuFont;
        heading.normal.textColor = new Color(.91f,.91f,.83f);
        var body = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
        body.normal.textColor = new Color(.78f,.83f,.80f);
        var button = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold, fixedHeight = 46, margin = new RectOffset(12,12,5,5) };
        button.normal.background = normalButton; button.hover.background = hoverButton; button.active.background = hoverButton;
        button.normal.textColor = Color.white; button.hover.textColor = Color.white; button.active.textColor = Color.white;
        GUILayout.Space(12);
        if (!settings && !lobby)
        {
            GUILayout.Label("PROYECTO QUIMERA", heading);
            GUILayout.Label(subtitle, body);
            GUILayout.Space(12);
        }
        if (settings)
            GUILayout.Label(sound ? "SONIDO" : controls ? "TECLAS" : "AJUSTES", heading);
        else if (lobby)
        {
            GUILayout.Label("COOPERATIVO  ·  2 A 4", heading);
            GUILayout.Label("Reúnan las llaves y lleguen juntos a la salida. Mantené " + QuimeraControls.Display("Recharge") + " junto a un compañero para reanimarlo.", body);
        }
        if (settings && controls)
        {
            QuimeraControls.Draw(button, body);
            if (PadMenu.LayoutButton("Volver a ajustes", button)) { QuimeraControls.Cancel(); controls=false; scroll=Vector2.zero; }
        }
        else if (settings && sound)
        {
            Rect audioArea = GUILayoutUtility.GetRect(0f, 340f, GUILayout.ExpandWidth(true));
            audioArea.x += 16f;
            audioArea.width -= 32f;
            AudioManager.DrawSoundSliders(audioArea, body);
            if (PadMenu.LayoutButton("Volver a ajustes", button))
            {
                PlayerPrefs.Save();
                sound = false;
                scroll = Vector2.zero;
            }
        }
        else if (settings)
        {
            if (PadMenu.LayoutButton("Sonido", button)) { sound = true; scroll = Vector2.zero; }
            if (PadMenu.LayoutButton("Ajustar teclas", button)) { controls = true; scroll = Vector2.zero; }
            GUILayout.Space(12);
            GUILayout.Label("Sensibilidad del mouse  " + sensitivity.ToString("F2"), body);
            float nextSensitivity = PadMenu.LayoutSlider(sensitivity, .02f, .4f);
            if (!Mathf.Approximately(nextSensitivity, sensitivity)) {
                sensitivity = nextSensitivity; PlayerPrefs.SetFloat("MouseSensitivity", sensitivity);
            }
            GUILayout.Space(12);
            bool light = CoopGraphics.Lightweight;
            if (PadMenu.LayoutButton(light ? "Gráficos ligeros: ON" : "Gráficos ligeros: OFF", button)) light = !light;
            if (light != CoopGraphics.Lightweight) CoopGraphics.SetLightweight(light);
            if (PadMenu.LayoutButton(CoopGraphics.AtmosphereEnabled ? "Niebla y polvo: ON" : "Niebla y polvo: OFF", button))
                CoopGraphics.SetAtmosphere(!CoopGraphics.AtmosphereEnabled);
            if (PadMenu.LayoutButton(CoopGraphics.ExtraEffectsEnabled ? "Brillo y desenfoque: ON" : "Brillo y desenfoque: OFF", button))
                CoopGraphics.SetExtraEffects(!CoopGraphics.ExtraEffectsEnabled);
            if (PadMenu.LayoutButton(PerformanceOverlay.IsEnabled ? "Rendimiento: ON" : "Rendimiento: OFF", button))
                PerformanceOverlay.SetEnabled(!PerformanceOverlay.IsEnabled);
            GUILayout.Label("En partida, apretá " + QuimeraControls.Display("Pause") + " para abrir la pausa.", body);
            if (PadMenu.LayoutButton("Volver", button)) { PlayerPrefs.Save(); settings = false; }
        }
        else if (!lobby)
        {
            if (PadMenu.LayoutButton("Jugar solo", button)) { Coop.Leave(); EnterGame(); }
            if (PadMenu.LayoutButton("Jugar en cooperativo", button)) { lobby = true; scroll = Vector2.zero; }
            if (PadMenu.LayoutButton(showHowToPlay ? "Ocultar cómo se juega" : "Cómo se juega", button)) showHowToPlay = !showHowToPlay;
            GUILayout.Space(8);
            GUILayout.Label(objectiveText, body);
            if (showHowToPlay) GUILayout.Label(hintText + "\n\n" + QuimeraControls.Display("Pause") + ": pausa | Click: empezar | En la partida: exploración, sigilo y linterna.", body);
            GUILayout.Space(10);
            if (PadMenu.LayoutButton("Ajustes", button)) settings = true;
            if (PadMenu.LayoutButton("Salir", button)) QuitGame();
        }
        else
        {
            GUILayout.Space(10);
            if (Coop.Checking || (Coop.Connected && (Coop.Host ? !Coop.Listening : Coop.Count == 0)))
            {
                GUILayout.Label(Coop.Status, body);
                if (PadMenu.LayoutButton("Cancelar", button)) Coop.Leave();
            }
            else if (!Coop.Connected)
            {
                if (PadMenu.LayoutButton("Crear sala online", button))
                {
                    copiedInvite = false;
                    inviteError = "";
                    scroll = Vector2.zero;
                    Coop.CreateOnline();
                }
                DrawInvite(button, body);
#if !UNITY_WEBGL || UNITY_EDITOR
                {
                    GUILayout.Space(12);
                    if (PadMenu.LayoutButton(showLink ? "Ocultar red local" : "Red local o IP", button)) showLink = !showLink;
                    if (showLink)
                    {
                        if (PadMenu.LayoutButton("Crear sala local", button))
                        {
                            scroll = Vector2.zero;
                            copiedAddress = "";
                            Coop.Listen();
                        }
                        if (discovery.Rooms.Count == 0)
                            GUILayout.Label(discovery.Available ? "Buscando salas en tu red…" : "Podés entrar con la IP del anfitrión.", body);
                        foreach (string ip in discovery.Rooms)
                            if (PadMenu.LayoutButton("Entrar   ·   " + ip, button)) Coop.Join(ip);
                        GUILayout.Label("IP del anfitrión", body);
                        address = GUILayout.TextField(address, 64, GUILayout.Height(34));
                        GUI.enabled = !string.IsNullOrWhiteSpace(address);
                        if (PadMenu.LayoutButton("Unirse por IP", button)) Coop.Join(address);
                        GUI.enabled = true;
                    }
                }
#endif
            }
            else
            {
                GUILayout.Label((Coop.Host ? "Tu sala" : "Equipo") + "   ·   " + Coop.Count + " / 4", heading);
                for (int slot = 0; slot < 4; slot++)
                {
                    string label = Coop.Present(slot) ? "Jugador " + (slot + 1) + (slot == 0 ? "   ·   anfitrión" : "") +
                        (slot == Coop.Id ? "   ·   vos" : "") : "Lugar libre";
                    GUILayout.Label(label, body);
                }
                if (Coop.Host)
                {
                    if (!Coop.CanBegin && Coop.Count >= 2) GUILayout.Label("Esperando que todo el equipo vuelva a la sala…", body);
                    GUI.enabled = Coop.CanBegin;
                    if (PadMenu.LayoutButton("Empezar partida", button)) Coop.Begin();
                    GUI.enabled = true;
                    if (Coop.Online && Coop.Listening)
                    {
                        GUILayout.Label("Mandales esta invitación a tus amigos. En Cooperativo eligen Pegar invitación y Unirse por Internet.", body);
#if UNITY_WEBGL && !UNITY_EDITOR
                        GUILayout.TextField(Coop.Invitation ?? "", GUILayout.Height(34));
#endif
                        if (PadMenu.LayoutButton(copiedInvite ? "Invitación copiada   ✓" : "Copiar invitación", button))
                        {
                            GUIUtility.systemCopyBuffer = Coop.Invitation;
                            copiedInvite = true;
                        }
                    }
#if !UNITY_WEBGL || UNITY_EDITOR
                    else if (Coop.Listening)
                    {
                        GUILayout.Label("En la misma red, tus amigos pueden elegir esta sala. También podés copiar una IP.", body);
                        foreach (string ip in addresses)
                        {
                            string kind = ip.StartsWith("100.") ? "VPN" : "Red local";
                            if (PadMenu.LayoutButton(kind + "   ·   " + ip + (copiedAddress == ip ? "   ✓" : "   Copiar"), button))
                            {
                                GUIUtility.systemCopyBuffer = ip;
                                copiedAddress = ip;
                            }
                        }
                        if (addresses.Length == 0) GUILayout.Label("Buscá la IPv4 en los ajustes de red.", body);
                        if (CoopTunnel.Error != null || !CoopTunnel.Running)
                        {
                            if (CoopTunnel.Error != null) GUILayout.Label(CoopTunnel.Error, body);
                            if (PadMenu.LayoutButton("Generar enlace web (experimental)", body))
                            {
                                CoopTunnel.Stop();
                                CoopTunnel.Start();
                            }
                        }
                        else if (!string.IsNullOrEmpty(CoopTunnel.Link) && !string.IsNullOrEmpty(CoopTunnel.Key))
                        {
                            GUILayout.Label("Enlace verificado. Compartilo solo con tu equipo.", body);
                            if (PadMenu.LayoutButton("Copiar invitación", button))
                                GUIUtility.systemCopyBuffer = CoopTunnel.Link + "#" + CoopTunnel.Key;
                        }
                        else GUILayout.Label("Verificando enlace · " + CoopTunnel.Remaining + " s", body);
                    }
#endif
                }
                if (PadMenu.LayoutButton("Salir de la sala", button)) { Coop.Leave(); }
            }
            if (!Coop.Checking && (!Coop.Connected || Coop.Count > 0))
                GUILayout.Label(Coop.Status ?? "", body);
            if (Coop.UpdateRequired && PadMenu.LayoutButton("Actualizar", button))
                Application.OpenURL(Coop.DownloadPage);
            if (!Coop.Checking && !Coop.Connected && PadMenu.LayoutButton("Volver", button)) { Coop.Leave(); lobby = false; scroll = Vector2.zero; copiedAddress = ""; }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
        PadMenu.DrawPointer();
    }
    private void DrawInvite(GUIStyle button, GUIStyle body)
    {
        GUILayout.Label("Pegá la invitación que te pasó el anfitrión", body);
        invitation = GUILayout.TextField(invitation, 384, GUILayout.Height(36));
#if !UNITY_WEBGL || UNITY_EDITOR
        if (PadMenu.LayoutButton("Pegar invitación", body))
            invitation = (GUIUtility.systemCopyBuffer ?? "").Trim();
#endif
        if (PadMenu.LayoutButton("Unirse por Internet", button))
        {
            inviteError = "";
            var fields = invitation.Trim().Split(new[] { '#', '|', ' ', '\n', '\r', '\t' },
                System.StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 2 && System.Uri.TryCreate(fields[0], System.UriKind.Absolute, out var url)
                && (url.Scheme == "https" || url.Scheme == "wss")
                && (Coop.ValidDomain(url.Host) || url.Host.EndsWith(".trycloudflare.com", System.StringComparison.OrdinalIgnoreCase))
                && url.UserInfo.Length == 0 && url.Port == 443
                && System.Text.RegularExpressions.Regex.IsMatch(fields[1], "^[A-Za-z0-9_-]{24}$"))
                Coop.Join("wss://" + url.Host + "|" + fields[1]);
            else inviteError = "Copiá toda la invitación, incluida la clave después del signo #.";
        }
        if (inviteError.Length > 0) GUILayout.Label(inviteError, body);
    }

    private void QuitGame()
    {
        Coop.Leave();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
