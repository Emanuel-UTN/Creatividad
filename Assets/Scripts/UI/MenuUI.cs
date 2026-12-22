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
    private bool showHowToPlay, lobby;
    private string address = "";
    private string localAddresses = "No disponible";
    private Vector2 scroll;

    private void Start()
    {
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
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.86f);
        GUI.Box(new Rect(0, 0, Screen.width, Screen.height), GUIContent.none);
        GUI.color = old;
        float width = Mathf.Min(560f, Screen.width - 20f);
        float height = Mathf.Min(740f, Screen.height - 20f);
        GUILayout.BeginArea(new Rect((Screen.width-width)/2, (Screen.height-height)/2, width, height), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        var heading = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 28, fontStyle = FontStyle.Bold, wordWrap = true };
        var body = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
        var button = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold, fixedHeight = 42 };
        GUILayout.Space(12);
        GUILayout.Label(title, heading);
        GUILayout.Space(8);
        GUILayout.Label(subtitle, body);
        GUILayout.Space(14);
        if (!lobby)
        {
            if (GUILayout.Button("Jugar solo", button)) { Coop.Leave(); SceneManager.LoadScene(gameSceneName); }
            if (GUILayout.Button("Jugar en cooperativo", button)) lobby = true;
            if (GUILayout.Button(showHowToPlay ? "Ocultar cómo se juega" : "Cómo se juega", button)) showHowToPlay = !showHowToPlay;
            GUILayout.Space(8);
            GUILayout.Label(objectiveText, body);
            if (showHowToPlay) GUILayout.Label(hintText + "\n\nEsc: pausa | Click: empezar | En la partida: exploracion, sigilo y linterna.", body);
            GUILayout.Space(10);
            bool light = GUILayout.Toggle(CoopGraphics.Lightweight, " Gráficos ligeros (recomendado para GPU integrada)");
            if (light != CoopGraphics.Lightweight) CoopGraphics.SetLightweight(light);
            if (GUILayout.Button("Salir", button)) QuitGame();
        }
        else
        {
            GUILayout.Label("COOPERATIVO · hasta 4 jugadores", heading);
            GUILayout.Label("Conectate por la misma red o VPN. Puerto TCP 27841.", body);
            GUILayout.Label("Llaves compartidas · Mantené R junto a un compañero caído para reanimarlo. Lleguen juntos a la salida.", body);
            GUILayout.Label("Tus direcciones IPv4: " + localAddresses, body);
            GUILayout.Space(8);
            if (!Coop.Connected)
            {
                if (GUILayout.Button("Crear sala", button)) Coop.Listen();
                GUILayout.Label("Dirección IPv4 del anfitrión", body);
                address = GUILayout.TextField(address, 64, GUILayout.Height(32));
                if (GUILayout.Button("Unirse a sala", button)) Coop.Join(address.Trim());
            }
            else
            {
                GUILayout.Label((Coop.Host ? "Anfitrión" : "Invitado") + " · " + Coop.Count + "/4 jugadores", body);
                if (Coop.Host)
                {
                    GUI.enabled = Coop.Count >= 2;
                    if (GUILayout.Button("Empezar partida", button)) Coop.Begin();
                    GUI.enabled = true;
                    if (Coop.Count < 2) GUILayout.Label("Esperando al menos a otro jugador...", body);
                }
                if (GUILayout.Button("Salir de la sala", button)) Coop.Leave();
            }
            GUILayout.Space(8);
            GUILayout.Label(Coop.Status ?? "", body);
            if (GUILayout.Button("Volver", button)) { Coop.Leave(); lobby = false; }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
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
