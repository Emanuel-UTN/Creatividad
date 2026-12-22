using System.Linq;
using System.Net;
using System.Net.Sockets;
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
    private string inviteCode = "";
    private bool manual;
    private string roomKey = "";
    private bool joinViaCloudflare = true;
    private string localAddresses = "No disponible";
    private Vector2 scroll;
    private Texture2D backdrop, panel, normalButton, hoverButton;
    private static Texture2D Solid(Color c) {
        var t = new Texture2D(1,1); t.SetPixel(0,0,c); t.Apply(); return t;
    }
    private void OnDestroy() {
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
        try { localAddresses = string.Join(", ", Dns.GetHostAddresses(Dns.GetHostName()).Where(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip)).Select(ip => ip.ToString()).ToArray()); }
        catch (SocketException) { }
        if (string.IsNullOrEmpty(localAddresses)) localAddresses = "No disponible";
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
            GUILayout.Label("Cooperativo", heading);
#if !UNITY_WEBGL || UNITY_EDITOR
            if (!Coop.Connected)
            {
                if (GUILayout.Button("Crear sala privada", button))
                {
                    scroll = Vector2.zero;
                    showVpnHelp = false;
                    Coop.Listen();
                }
                GUILayout.Label("Compartí el código con hasta tres amigos.", body);

            }
            if (Coop.Host)
            {
                if (GUILayout.Button(showVpnHelp ? "Ocultar direcciones" : "Invitar por LAN o Tailscale", button))
                    showVpnHelp = !showVpnHelp;
                if (showVpnHelp)
                {
                    GUILayout.Label("DIRECCIONES DE ESTA COMPUTADORA", body);
                    foreach (string ip in localAddresses.Split(','))
                    {
                        string clean = ip.Trim();
                        if (clean == "" || clean == "No disponible") continue;
                        if (GUILayout.Button(clean + (copiedAddress == clean ? "   ✓ Copiada" : "   · Copiar"), button)) {
                            GUIUtility.systemCopyBuffer = clean; copiedAddress = clean;
                        }
                    }
                    if (localAddresses == "No disponible") GUILayout.Label(localAddresses, body);
                    GUILayout.Label("Compartí la IP de la red o VPN que usen todos.", body);
                }
            }
#endif
            GUILayout.Space(8);
            if (!Coop.Connected)
            {
                #if UNITY_WEBGL && !UNITY_EDITOR
                DrawInvite(button, body);
#else
                GUILayout.Space(8);
                GUILayout.Label("Unirse a una sala", heading);
                bool cloudflare = GUILayout.Toolbar(joinViaCloudflare ? 1 : 0, new[] { "LAN / Tailscale", "Internet" }, GUILayout.Height(38)) == 1;
                if (cloudflare != joinViaCloudflare) { address = ""; joinViaCloudflare = cloudflare; }
                if (!cloudflare)
                {
                    if (GUILayout.Button(showVpnHelp ? "Ocultar guía de conexión" : "Cómo jugar con Tailscale", button))
                        showVpnHelp = !showVpnHelp;
                    if (showVpnHelp)
                    {
                        GUILayout.Label(@"1. Si están en la misma red local, no necesitan VPN.
        
        2. Si están en redes distintas, instalen Tailscale en cada computadora e inicien sesión con sus propias cuentas.
        
        3. El anfitrión invita a sus amigos a su red de Tailscale. Todos deben conectarse a esa misma red.
        
        4. El anfitrión crea una sala y comparte su IP de Tailscale, que empieza con 100.
        
        5. Los invitados eligen Unirse, escriben esa IP y esperan a que el anfitrión inicie. El firewall debe permitir el juego por TCP 27841.", body);
                        if (GUILayout.Button("Descargar Tailscale", button)) Application.OpenURL("https://tailscale.com/download");
                        if (GUILayout.Button("Cómo invitar amigos", button)) Application.OpenURL("https://tailscale.com/docs/features/sharing/how-to/invite-any-user");
                    }
                }
                if (cloudflare) DrawInvite(button, body);
                else
                {
                    GUILayout.Label("Dirección IPv4 del anfitrión", body);
                    address = GUILayout.TextField(address, 64, GUILayout.Height(32));
                    if (GUILayout.Button("Unirse a sala", button)) Coop.Join(address.Trim());
                }
#endif
            }
            else
            {
                GUILayout.Label((Coop.Host ? "TU SALA" : "SALA DEL ANFITRIÓN") + "  ·  " + Coop.Count + " / 4 jugadores", heading);
                for (int i = 0; i < Coop.Count; i++)
                    GUILayout.Label(i < Coop.Count ? "●  Jugador " + (i + 1) + (i == 0 ? "  ·  anfitrión" : "  ·  conectado") : "○  Lugar disponible", body);
                if (Coop.Host)
                {
#if !UNITY_WEBGL || UNITY_EDITOR
                    if (!string.IsNullOrEmpty(CoopTunnel.Link) && !string.IsNullOrEmpty(CoopTunnel.Key))
                    {
                        if (!string.IsNullOrEmpty(Coop.RoomCode))
                        {
                            GUILayout.Label(Coop.RoomCode, heading);
                            if (GUILayout.Button("Copiar código", button))
                                GUIUtility.systemCopyBuffer = Coop.RoomCode;
                        }
                        else GUILayout.Label(Coop.InviteStatus, body);
                        if (GUILayout.Button(manual ? "Ocultar enlace" : "Invitar con enlace", button)) manual = !manual;
                        if (manual)
                        {
                        GUILayout.Label(CoopTunnel.Link, body);
                        GUILayout.Label("Clave " + CoopTunnel.Key, body);
                        if (GUILayout.Button("Copiar enlace y clave", button))
                            GUIUtility.systemCopyBuffer = CoopTunnel.Link + "\n" + CoopTunnel.Key;
                        }
                    }
                    else GUILayout.Label(CoopTunnel.Error ?? "Abriendo túnel de Cloudflare…", body);
#endif
                    GUI.enabled = Coop.Count >= 2;
                    if (GUILayout.Button("Empezar partida", button)) Coop.Begin();
                    GUI.enabled = true;
                    if (Coop.Count < 2) GUILayout.Label("Esperando al menos a otro jugador...", body);
                }
                if (GUILayout.Button("Salir de la sala", button)) { showVpnHelp = false; Coop.Leave(); }
            }
            GUILayout.Space(8);
            GUILayout.Label(Coop.Status ?? "", body);
            if (Coop.UpdateRequired && GUILayout.Button("Actualizar", button))
                Application.OpenURL(Coop.DownloadPage);
            if (GUILayout.Button("Volver", button)) { Coop.Leave(); lobby = false; scroll = Vector2.zero; copiedAddress = ""; }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
    private void DrawInvite(GUIStyle button, GUIStyle body)
    {
        if (!manual)
        {
            GUILayout.Label("Código de la sala", body);
            inviteCode = GUILayout.TextField(inviteCode, 16, GUILayout.Height(38));
            if (GUILayout.Button("Unirse con código", button)) Coop.JoinCode(inviteCode);
        }
        else
        {
            GUILayout.Label("Enlace de la sala", body);
            address = GUILayout.TextField(address, 256, GUILayout.Height(32));
            GUILayout.Label("Clave", body);
            roomKey = GUILayout.TextField(roomKey, 128, GUILayout.Height(32));
            if (GUILayout.Button("Unirse con enlace", button))
                Coop.Join(address.Trim().Replace("https://", "wss://") + "|" + roomKey.Trim());
        }
        if (GUILayout.Button(manual ? "Usar código" : "Tengo enlace y clave", button)) manual = !manual;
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
