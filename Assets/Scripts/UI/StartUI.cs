using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.UI;

public class StartUI : MonoBehaviour
{
    public RawImage signImage;
    public GameObject closeButton;
    public AudioSource backgroundVoice;
    public AudioClip voiceClip;

    void Awake()
    {
        gameObject.SetActive(true);

        if (signImage == null)
            signImage = gameObject.AddComponent<RawImage>();
        signImage.enabled = true;
        
        if (backgroundVoice == null)
            backgroundVoice = gameObject.AddComponent<AudioSource>();

        backgroundVoice.clip = voiceClip;
        backgroundVoice.loop = false;
        
    }

    public static bool Showing { get; private set; }
    private float closeAt;

    private void OnDisable() => Showing = false;

    private void Update()
    {
        if (!Showing) return;
        if (Time.unscaledTime >= closeAt || Keyboard.current?.eKey.wasPressedThisFrame == true)
            CloseSign();
    }

    public void Initialize()
    {
        gameObject.SetActive(true);
        Showing = true;
        closeAt = Time.unscaledTime + (voiceClip ? voiceClip.length : 20f);
        if (voiceClip) backgroundVoice.Play();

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
