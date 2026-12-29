using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.UI;

public class StartUI : MonoBehaviour
{
    public RawImage signImage;
    public GameObject closeButton;
    public AudioSource backgroundVoice;
    public AudioClip voiceClip;

    private TMPro.TMP_Text closeLabel;
    void Awake()
    {
        gameObject.SetActive(true);
        foreach (var label in GetComponentsInChildren<TMPro.TMP_Text>(true))
            if (label.text == "Cerrar [E]") { closeLabel=label; break; }
        QuimeraControls.BindingsChanged += RefreshCloseLabel;
        RefreshCloseLabel();

        if (signImage == null)
            signImage = gameObject.AddComponent<RawImage>();
        signImage.enabled = true;
        
        if (backgroundVoice == null)
            backgroundVoice = gameObject.AddComponent<AudioSource>();

        backgroundVoice.clip = voiceClip;
        backgroundVoice.loop = false;
        
    }

    private void RefreshCloseLabel()
    {
        if (closeLabel) closeLabel.text = "Cerrar " + QuimeraControls.SpriteTag("Interact");
    }
    private void OnDestroy() => QuimeraControls.BindingsChanged -= RefreshCloseLabel;

    public static bool Showing { get; private set; }
    private float closeAt;
    private AudioSource playingVoice;

    private void OnDisable() => Showing = false;

    private void Update()
    {
        if (!Showing) return;
        PadMenu.Poll();
        RefreshCloseLabel();
        if (Time.unscaledTime >= closeAt || QuimeraControls.Pressed("Interact"))
            CloseSign();
    }

    public void Initialize()
    {
        gameObject.SetActive(true);
        Showing = true;
        closeAt = Time.unscaledTime + (voiceClip ? voiceClip.length : 20f);
        if (voiceClip)
        {
            if (playingVoice) Destroy(playingVoice.gameObject);
            var voiceObject = new GameObject("Voz de la carta");
            playingVoice = voiceObject.AddComponent<AudioSource>();
            playingVoice.clip = voiceClip;
            playingVoice.outputAudioMixerGroup = backgroundVoice.outputAudioMixerGroup;
            playingVoice.volume = backgroundVoice.volume;
            playingVoice.pitch = backgroundVoice.pitch;
            playingVoice.spatialBlend = 0f;
            playingVoice.ignoreListenerPause = true;
            playingVoice.Play();
            Destroy(voiceObject, voiceClip.length / Mathf.Max(.01f, Mathf.Abs(playingVoice.pitch)) + 2f);
        }

        GameController.SetPaused(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
    }

    public void CloseSign()
    {
        if (!Showing) return;
        Showing = false;
        gameObject.SetActive(false);
        GameController.SetPaused(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Time.timeScale = 1f;
    }
}
