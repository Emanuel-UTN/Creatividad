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
    private bool showHowToPlay, lobby, settings;
    private Font menuFont;
    private float volume, sensitivity;
    private string copiedAddress = "";
    private string address = "";
    private string invitation = "";
    private string inviteError = "";
    private bool showLink, configureServer, copiedInvite;
    private string serverDomain = "";
    private string hostPassword = "";
#if !UNITY_WEBGL || UNITY_EDITOR
    private readonly CoopDiscovery discovery = new CoopDiscovery();
    private string[] addresses = new string[0];
    private bool wasHost;

    private void Update()
    {
        if (Coop.Host && Coop.Online && Coop.Listening && hostPassword.Length > 0) {
            PlayerPrefs.SetString("QuimeraDomain", serverDomain);
            hostPassword = "";
        }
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
    private Vector2 scroll;
    private Texture2D backdrop, panel, normalButton, hoverButton;
    private static Texture2D Solid(Color c) {
        var t = new Texture2D(1,1); t.SetPixel(0,0,c); t.Apply(); return t;
    }
    private void OnDestroy() {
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
        serverDomain = PlayerPrefs.GetString("QuimeraDomain", "");
        volume = PlayerPrefs.GetFloat("GlobalVolume", .75f);
        sensitivity = PlayerPrefs.GetFloat("MouseSensitivity", .1f);
        AudioListener.volume = volume;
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
        float width = Mathf.Min(540f, Screen.width - 24f);
        float height = Mathf.Min(740f, Screen.height - 24f);
        float x = Screen.width > 850 ? Mathf.Max(24f, Screen.width * .07f) : (Screen.width-width)/2;
        var card = new GUIStyle(GUI.skin.box);
        card.normal.background = panel;
        GUILayout.BeginArea(new Rect(x, (Screen.height-height)/2, width, height), card);
        scroll = GUILayout.BeginScrollView(scroll);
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
        {
            GUILayout.Label("AJUSTES", heading);
            GUILayout.Label("Volumen  " + Mathf.RoundToInt(volume * 100) + "%", body);
            float nextVolume = GUILayout.HorizontalSlider(volume, 0f, 1f);
            if (!Mathf.Approximately(nextVolume, volume)) {
                volume = nextVolume; AudioListener.volume = volume;
                PlayerPrefs.SetFloat("GlobalVolume", volume);
            }
            GUILayout.Space(12);
            GUILayout.Label("Sensibilidad del mouse  " + sensitivity.ToString("F2"), body);
            float nextSensitivity = GUILayout.HorizontalSlider(sensitivity, .02f, .4f);
            if (!Mathf.Approximately(nextSensitivity, sensitivity)) {
                sensitivity = nextSensitivity; PlayerPrefs.SetFloat("MouseSensitivity", sensitivity);
            }
            GUILayout.Space(12);
            bool light = GUILayout.Toggle(CoopGraphics.Lightweight, " Gráficos ligeros para equipos con GPU integrada");
            if (light != CoopGraphics.Lightweight) CoopGraphics.SetLightweight(light);
            GUILayout.Label("En partida, apretá Esc para abrir la pausa.", body);
            if (GUILayout.Button("Volver", button)) { PlayerPrefs.Save(); settings = false; }
        }
        else if (!lobby)
        {
            if (GUILayout.Button("Jugar solo", button)) { Coop.Leave(); SceneManager.LoadScene(gameSceneName); }
            if (GUILayout.Button("Jugar en cooperativo", button)) { lobby = true; scroll = Vector2.zero; }
            if (GUILayout.Button(showHowToPlay ? "Ocultar cómo se juega" : "Cómo se juega", button)) showHowToPlay = !showHowToPlay;
            GUILayout.Space(8);
            GUILayout.Label(objectiveText, body);
            if (showHowToPlay) GUILayout.Label(hintText + "\n\nEsc: pausa | Click: empezar | En la partida: exploracion, sigilo y linterna.", body);
            GUILayout.Space(10);
            if (GUILayout.Button("Ajustes", button)) settings = true;
            if (GUILayout.Button("Salir", button)) QuitGame();
        }
        else
        {
            GUILayout.Label("COOPERATIVO  ·  2 A 4", heading);
            GUILayout.Label("Reúnan las llaves y lleguen juntos a la salida. Mantené R junto a un compañero para reanimarlo.", body);
            GUILayout.Space(10);
            if (Coop.Checking || (Coop.Connected && (Coop.Host ? !Coop.Listening : Coop.Count == 0)))
            {
                GUILayout.Label(Coop.Status, body);
                if (GUILayout.Button("Cancelar", button)) Coop.Leave();
            }
            else if (!Coop.Connected)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                DrawInvite(button, body);
#else
                if (GUILayout.Button(configureServer ? "Cerrar configuración" : "Crear sala online", button))
                {
                    configureServer = !configureServer;
                    showLink = false;
                    inviteError = "";
                }
                if (configureServer)
                {
                    GUILayout.Label("Dominio del anfitrión  ·  usuario.pythonanywhere.com", body);
                    serverDomain = GUILayout.TextField(serverDomain, 120, GUILayout.Height(32));
                    GUILayout.Label("Clave privada del servidor  ·  solo para vos", body);
                    hostPassword = GUILayout.PasswordField(hostPassword, '*', 64, GUILayout.Height(32));
                    if (GUILayout.Button("Abrir sala online", button))
                    {
                        copiedInvite = false;
                        scroll = Vector2.zero;
                        serverDomain = serverDomain.Trim().ToLowerInvariant().Replace("https://", "").TrimEnd('/');
                        Coop.CreateOnline(serverDomain, hostPassword.Trim());
                    }
                }
                else
                {
                    DrawInvite(button, body);
                    GUILayout.Space(12);
                    if (GUILayout.Button(showLink ? "Ocultar red local" : "Red local o IP", button)) showLink = !showLink;
                    if (showLink)
                    {
                        if (GUILayout.Button("Crear sala local", button))
                        {
                            scroll = Vector2.zero;
                            copiedAddress = "";
                            Coop.Listen();
                        }
                        if (discovery.Rooms.Count == 0)
                            GUILayout.Label(discovery.Available ? "Buscando salas en tu red…" : "Podés entrar con la IP del anfitrión.", body);
                        foreach (string ip in discovery.Rooms)
                            if (GUILayout.Button("Entrar   ·   " + ip, button)) Coop.Join(ip);
                        GUILayout.Label("IP del anfitrión", body);
                        address = GUILayout.TextField(address, 64, GUILayout.Height(34));
                        GUI.enabled = !string.IsNullOrWhiteSpace(address);
                        if (GUILayout.Button("Unirse por IP", button)) Coop.Join(address);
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
#if !UNITY_WEBGL || UNITY_EDITOR
                    GUI.enabled = Coop.Listening && Coop.Count >= 2;
                    if (GUILayout.Button("Empezar partida", button)) Coop.Begin();
                    GUI.enabled = true;
                    if (Coop.Online && Coop.Listening)
                    {
                        GUILayout.Label("Mandales esta invitación a tus amigos. En Cooperativo eligen Pegar invitación y Unirse por Internet.", body);
                        if (GUILayout.Button(copiedInvite ? "Invitación copiada   ✓" : "Copiar invitación", button))
                        {
                            GUIUtility.systemCopyBuffer = Coop.Invitation;
                            copiedInvite = true;
                        }
                    }
                    else if (Coop.Listening)
                    {
                        GUILayout.Label("En la misma red, tus amigos pueden elegir esta sala. También podés copiar una IP.", body);
                        foreach (string ip in addresses)
                        {
                            string kind = ip.StartsWith("100.") ? "VPN" : "Red local";
                            if (GUILayout.Button(kind + "   ·   " + ip + (copiedAddress == ip ? "   ✓" : "   Copiar"), button))
                            {
                                GUIUtility.systemCopyBuffer = ip;
                                copiedAddress = ip;
                            }
                        }
                        if (addresses.Length == 0) GUILayout.Label("Buscá la IPv4 en los ajustes de red.", body);
                        if (CoopTunnel.Error != null || !CoopTunnel.Running)
                        {
                            if (CoopTunnel.Error != null) GUILayout.Label(CoopTunnel.Error, body);
                            if (GUILayout.Button("Generar enlace web (experimental)", body))
                            {
                                CoopTunnel.Stop();
                                CoopTunnel.Start();
                            }
                        }
                        else if (!string.IsNullOrEmpty(CoopTunnel.Link) && !string.IsNullOrEmpty(CoopTunnel.Key))
                        {
                            GUILayout.Label("Enlace verificado. Compartilo solo con tu equipo.", body);
                            if (GUILayout.Button("Copiar invitación", button))
                                GUIUtility.systemCopyBuffer = CoopTunnel.Link + "#" + CoopTunnel.Key;
                        }
                        else GUILayout.Label("Verificando enlace · " + CoopTunnel.Remaining + " s", body);
                    }
#endif
                }
                if (GUILayout.Button("Salir de la sala", button)) { configureServer = false; Coop.Leave(); }
            }
            if (!Coop.Checking && (!Coop.Connected || Coop.Count > 0))
                GUILayout.Label(Coop.Status ?? "", body);
            if (Coop.UpdateRequired && GUILayout.Button("Actualizar", button))
                Application.OpenURL(Coop.DownloadPage);
            if (!Coop.Checking && !Coop.Connected && GUILayout.Button("Volver", button)) { Coop.Leave(); hostPassword = ""; configureServer = false; lobby = false; scroll = Vector2.zero; copiedAddress = ""; }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
    private void DrawInvite(GUIStyle button, GUIStyle body)
    {
        GUILayout.Label("Pegá la invitación que te pasó el anfitrión", body);
        invitation = GUILayout.TextField(invitation, 384, GUILayout.Height(36));
#if !UNITY_WEBGL || UNITY_EDITOR
        if (GUILayout.Button("Pegar invitación", body))
            invitation = (GUIUtility.systemCopyBuffer ?? "").Trim();
#endif
        if (GUILayout.Button("Unirse por Internet", button))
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
