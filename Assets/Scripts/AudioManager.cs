using System.Collections;
using UnityEngine;

public enum MusicState
{
    Ambient,
    Suspense,
    Encounter,
    Chase,
    Escape,
    Victory
}

public class AudioManager : MonoBehaviour
{
    private const string MasterVolumePreference = "GlobalVolume";

    public static float MasterVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumePreference, .75f));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedVolume()
    {
        AudioListener.volume = MasterVolume;
    }

    public static void SetMasterVolume(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(value, MasterVolume))
            return;

        AudioListener.volume = value;
        PlayerPrefs.SetFloat(MasterVolumePreference, value);
    }

    private static readonly string[] Labels = { "General", "Jugador", "Ambiente y música", "Efectos", "Enemigos" };
    private static readonly string[] Parameters = { MasterVolumePreference, "PlayerVolume", "AmbientVolume", "EffectsVolume", "EnemiesVolume" };
    private static UnityEngine.Audio.AudioMixer mixer;

    private static void ApplyGroup(int i, float value)
    {
        if (mixer && !mixer.SetFloat(Parameters[i], value <= .0001f ? -80f : 20f * Mathf.Log10(value)))
            Debug.LogWarning("Parámetro de audio no disponible: " + Parameters[i]);
    }

    public static void DrawSoundSliders(Rect area, GUIStyle label)
    {
        float row = area.height / Labels.Length;
        for (int i = 0; i < Labels.Length; i++)
        {
            float y = area.y + row * i;
            float value = i == 0 ? MasterVolume : Mathf.Clamp01(PlayerPrefs.GetFloat(Parameters[i], 1f));
            GUI.Label(new Rect(area.x, y, area.width, 26f), $"{Labels[i]}   {Mathf.RoundToInt(value * 100)}%", label);
            float next = PadMenu.Slider(new Rect(area.x, y + 33f, area.width, 22f), value, 0f, 1f);
            if (Mathf.Approximately(value, next)) continue;
            if (i == 0) SetMasterVolume(next);
            else
            {
                PlayerPrefs.SetFloat(Parameters[i], next);
                ApplyGroup(i, next);
            }
        }
    }


    [Header("Referencias")]
    private Transform player;
    private Transform enemy;

    [Header("Audio Sources")]
    public AudioSource sourceA;
    public AudioSource sourceB;
    public AudioSource backgroundNoiseSource;

    [Header("Musica")]
    public AudioClip ambientClip;
    public AudioClip suspenseClip;
    public AudioClip encounterClip;
    public AudioClip chaseClip;
    public AudioClip escapeClip;
    public AudioClip victoryClip;

    [Header("Distancias")]
    public float suspenseDistance = 30f;
    public float encounterDistance = 15f;

    [Header("Fade")]
    public float fadeSpeed = 1.5f;

    [Header("Estado")]
    public bool killerIsChasing = false;

    [Header("Sonidos de fondo")]
    public AudioClip[] backgroundNoise;
    public float backgroundNoiseIntervalMin = 20f;
    public float backgroundNoiseIntervalMax = 35f;
    private float backgroundNoiseTimer;

    private MusicState currentState;
    private AudioSource activeSource;
    private AudioSource inactiveSource;

    private Coroutine fadeCoroutine;
    private bool dinamicMusicEnabled = true;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // Both music sources route to Ambient on the same mixer as the other groups.
        mixer = sourceA.outputAudioMixerGroup ? sourceA.outputAudioMixerGroup.audioMixer : null;
        for (int i = 1; i < Parameters.Length; i++)
            ApplyGroup(i, Mathf.Clamp01(PlayerPrefs.GetFloat(Parameters[i], 1f)));

        activeSource = sourceA;
        inactiveSource = sourceB;

        ChangeMusic(MusicState.Ambient, true);

        backgroundNoiseTimer = Random.Range(backgroundNoiseIntervalMin, backgroundNoiseIntervalMax);
    }

    // Update is called once per frame
    void Update()
    {
        UpdateMusicState();
    }

    void UpdateMusicState()
    {
        if (GameController.IsPaused || !dinamicMusicEnabled)
            return;

        if (player == null || enemy == null)
            return;

        if (killerIsChasing)
        {
            ChangeMusic(MusicState.Chase);
            return;
        }

        float sqrDistance = (player.position - enemy.position).sqrMagnitude;
        float encounterDistSqr = encounterDistance * encounterDistance;
        float suspenseDistSqr = suspenseDistance * suspenseDistance;

        if (sqrDistance <= encounterDistSqr)
        {
            ChangeMusic(MusicState.Encounter);
        }
        else if (sqrDistance <= suspenseDistSqr)
        {
            ChangeMusic(MusicState.Suspense);
        }
        else
        {
            ChangeMusic(MusicState.Ambient);
        }

        BackgroundNoiseUpdate();
    }

    void BackgroundNoiseUpdate()
    {
        if (backgroundNoise.Length == 0)
                return;
        
        backgroundNoiseTimer -= Time.deltaTime;
        if (backgroundNoiseTimer <= 0f)
        {
            backgroundNoiseTimer = Random.Range(backgroundNoiseIntervalMin, backgroundNoiseIntervalMax);

            int randomIndex = Random.Range(0, backgroundNoise.Length);
            backgroundNoiseSource.PlayOneShot(backgroundNoise[randomIndex]);
        }
    }

    public void ChangeMusic(MusicState newState, bool instant = false)
    {
        if (currentState == newState)
            return;

        currentState = newState;
        AudioClip newClip = GetClipFromState(newState);

        if (newClip == null)
            return;
        
        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);

        fadeCoroutine = StartCoroutine(Crossfade(newClip, instant));
    }

    AudioClip GetClipFromState(MusicState state)
    {
        return state switch
        {
            MusicState.Ambient => ambientClip,
            MusicState.Suspense => suspenseClip,
            MusicState.Encounter => encounterClip,
            MusicState.Chase => chaseClip,
            MusicState.Escape => escapeClip,
            MusicState.Victory => victoryClip,
            _ => null
        };
    }

    IEnumerator Crossfade(AudioClip newClip, bool instant)
    {
        inactiveSource.clip = newClip;
        inactiveSource.loop = true;
        inactiveSource.volume = 0f;
        inactiveSource.Play();

        float timer = 0f;

        float duration = instant ? .01f : fadeSpeed;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = timer / fadeSpeed;

            activeSource.volume = Mathf.Lerp(1f, 0f, t);
            inactiveSource.volume = Mathf.Lerp(0f, 1f, t);

            yield return null;
        }

        // Asegurarse de que los volúmenes estén al final del proceso
        activeSource.volume = 0f;
        inactiveSource.volume = 1f;

        // Detener la fuente inactiva
        activeSource.Stop();

        // Intercambiar las fuentes
        AudioSource temp = activeSource;
        activeSource = inactiveSource;
        inactiveSource = temp;
    }

    // ---------- EVENTOS PUBLICOS ----------

    public void SetCoopChase(bool chasing) { killerIsChasing = chasing; }

    public void StartChase()
    {
        killerIsChasing = true;
    }

    public void StopChase()
    {
        killerIsChasing = false;

        ChangeMusic(MusicState.Escape);
    }

    public void PlayerWon()
    {
        ChangeMusic(MusicState.Victory);
    }

    public void SetPlayer(Transform playerTransform)
    {
        player = playerTransform;
    }

    public void SetEnemy(Transform enemyTransform)
    {
        enemy = enemyTransform;
    }

    public void PlayersDeath(float delay)
    {
        dinamicMusicEnabled = false;
        activeSource.Stop();

        Invoke(nameof(PlayerWon), delay);
    }
}
