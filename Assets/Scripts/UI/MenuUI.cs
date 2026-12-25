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
    private bool showHowToPlay, lobby, settings, showVpnHelp;
    private Font menuFont;
    private float volume, sensitivity;
    private string copiedAddress = "";
    private string address = "";
    private string link = "";
    private string roomKey = "";
    private bool showLink;
#if !UNITY_WEBGL || UNITY_EDITOR
    private readonly CoopDiscovery discovery = new CoopDiscovery();
    private string[] addresses = new string[0];
    private bool wasHost;

    private void Update()
    {
        if (!lobby || Coop.Active || (Coop.Connected && !Coop.Host)) {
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
            if (Coop.Checking || (Coop.Connected && !Coop.Host && Coop.Count == 0))
            {
                GUILayout.Label(Coop.Status, body);
                if (GUILayout.Button("Cancelar", button)) Coop.Leave();
            }
            else if (!Coop.Connected)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                DrawInvite(button, body);
#else
                if (GUILayout.Button("Crear sala", button))
                {
                    scroll = Vector2.zero;
                    copiedAddress = "";
                    showVpnHelp = showLink = false;
                    Coop.Listen();
                }
                GUILayout.Space(12);
                GUILayout.Label("Unirse al equipo", heading);
                if (discovery.Rooms.Count == 0)
                    GUILayout.Label(discovery.Available ? "Buscando salas en tu red…" : "Podés entrar con la IP del anfitrión.", body);
                foreach (string ip in discovery.Rooms)
                    if (GUILayout.Button("Entrar   ·   " + ip, button)) Coop.Join(ip);

                GUILayout.Label("IP local o de Tailscale", body);
                address = GUILayout.TextField(address, 64, GUILayout.Height(34));
                GUI.enabled = !string.IsNullOrWhiteSpace(address);
                if (GUILayout.Button("Unirse por IP", button)) Coop.Join(address);
                GUI.enabled = true;
                if (GUILayout.Button(showLink ? "Ocultar invitación" : "Tengo un enlace de Cloudflare", body)) showLink = !showLink;
                if (showLink) DrawInvite(button, body);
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
                    if (Coop.Listening)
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
                        if (addresses.Length == 0) GUILayout.Label("Buscá la IPv4 en los ajustes de red o en Tailscale.", body);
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
                            GUILayout.Label(CoopTunnel.Link, body);
                            GUILayout.Label("Clave   " + CoopTunnel.Key, body);
                            if (GUILayout.Button("Copiar enlace y clave", button))
                                GUIUtility.systemCopyBuffer = CoopTunnel.Link + "\n" + CoopTunnel.Key;
                        }
                        else GUILayout.Label("Verificando enlace · " + CoopTunnel.Remaining + " s", body);
                    }
#endif
                }
                if (GUILayout.Button("Salir de la sala", button)) { showVpnHelp = false; Coop.Leave(); }
            }
#if !UNITY_WEBGL || UNITY_EDITOR
            if (!Coop.Checking && (!Coop.Connected || Coop.Host)) {
                if (GUILayout.Button(showVpnHelp ? "Cerrar guía" : "¿Están en redes distintas?", body)) showVpnHelp = !showVpnHelp;
                if (showVpnHelp) {
                    GUILayout.Label("Instalen Tailscale por separado y únanse a la misma red privada. El anfitrión crea la sala y comparte su IP de Tailscale (100.x.x.x). Los demás la pegan en Unirse por IP. Tras entrar dos jugadores, el anfitrión puede empezar.", body);
                    if (GUILayout.Button("Descargar Tailscale", button)) Application.OpenURL("https://tailscale.com/download");
                }
            }
#endif
            if (!Coop.Checking && (!Coop.Connected || Coop.Count > 0))
                GUILayout.Label(Coop.Status ?? "", body);
            if (Coop.UpdateRequired && GUILayout.Button("Actualizar", button))
                Application.OpenURL(Coop.DownloadPage);
            if (!Coop.Checking && !Coop.Connected && GUILayout.Button("Volver", button)) { Coop.Leave(); lobby = false; scroll = Vector2.zero; copiedAddress = ""; }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
    private void DrawInvite(GUIStyle button, GUIStyle body)
    {
        GUILayout.Label("Enlace de la sala", body);
        link = GUILayout.TextField(link, 256, GUILayout.Height(32));
        GUILayout.Label("Clave", body);
        roomKey = GUILayout.TextField(roomKey, 128, GUILayout.Height(32));
        if (GUILayout.Button("Unirse con enlace", button))
            Coop.Join(link.Trim().Replace("https://", "wss://") + "|" + roomKey.Trim());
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
