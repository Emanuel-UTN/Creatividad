using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public class CoopGraphics : MonoBehaviour
{
    private const string Preference = "CoopLightweightGraphics";
    private const string AtmospherePreference = "QuimeraAtmosphere";
    private const string ExtraEffectsPreference = "QuimeraExtraEffects";
    private static CoopGraphics instance;
    private static int originalWidth, originalHeight;
    private static FullScreenMode originalMode;
    private static bool resolutionReduced;
    private static RenderPipelineAsset originalPipeline;
    private static UniversalRenderPipelineAsset lightweightPipeline;
    private static bool sceneFogDefault;
    private static bool sceneFogCaptured;
    public static bool Lightweight => PlayerPrefs.GetInt(Preference, 1) != 0;
    public static bool AtmosphereEnabled => PlayerPrefs.GetInt(AtmospherePreference, 1) != 0;
    public static bool ExtraEffectsEnabled => PlayerPrefs.HasKey(ExtraEffectsPreference)
        ? PlayerPrefs.GetInt(ExtraEffectsPreference) != 0 : !Lightweight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (instance != null) return;
        var obj = new GameObject("CoopGraphics");
        DontDestroyOnLoad(obj);
        instance = obj.AddComponent<CoopGraphics>();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        sceneFogDefault = RenderSettings.fog;
        sceneFogCaptured = true;
        if (instance != null) instance.StartCoroutine(ApplyAfterStart());
    }
    private static IEnumerator ApplyAfterStart()
    {
        yield return null;
        Apply();
        if (Lightweight && SceneManager.GetActiveScene().name=="RandomMaze")
        {
            foreach (Light light in FindObjectsByType<Light>())
                if(light.type==LightType.Point || light.type==LightType.Spot)
                    light.shadows=LightShadows.None;
        }
    }
    private void OnDestroy(){
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if(lightweightPipeline && QualitySettings.renderPipeline==lightweightPipeline)
            QualitySettings.renderPipeline=originalPipeline;
    }
    public static void SetLightweight(bool value)
    {
        PlayerPrefs.SetInt(Preference, value ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
    }
    public static void SetAtmosphere(bool value)
    {
        PlayerPrefs.SetInt(AtmospherePreference, value ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
    }
    public static void SetExtraEffects(bool value)
    {
        PlayerPrefs.SetInt(ExtraEffectsPreference, value ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
    }
    public static void Apply()
    {
        if (Lightweight)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            QualitySettings.shadowDistance = 15f;
            if (lightweightPipeline == null)
            {
                originalPipeline = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
                var urp = originalPipeline as UniversalRenderPipelineAsset;
                if (urp != null)
                {
                    lightweightPipeline = Instantiate(urp);
                    lightweightPipeline.shadowDistance = 15f;
                }
            }
            if (lightweightPipeline != null) QualitySettings.renderPipeline = lightweightPipeline;
            if (Screen.width > 1280 || Screen.height > 720)
            {
                if (!resolutionReduced) { originalWidth = Screen.width; originalHeight = Screen.height; originalMode = Screen.fullScreenMode; resolutionReduced = true; }
                float scale = Mathf.Min(1280f / Screen.width, 720f / Screen.height);
                Screen.SetResolution(Mathf.RoundToInt(Screen.width * scale), Mathf.RoundToInt(Screen.height * scale), Screen.fullScreenMode);
            }
        }
        else
        {
            if (resolutionReduced) { Screen.SetResolution(originalWidth, originalHeight, originalMode); resolutionReduced = false; }
            if (lightweightPipeline != null) { QualitySettings.renderPipeline = originalPipeline; Destroy(lightweightPipeline); lightweightPipeline = null; }
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
            QualitySettings.shadowDistance = 50f;
        }
        if (sceneFogCaptured) RenderSettings.fog = sceneFogDefault && AtmosphereEnabled;
        foreach (DustParticles dust in FindObjectsByType<DustParticles>())
            dust.SetAtmosphereEnabled(AtmosphereEnabled);
        foreach (LowHealthEffects effects in FindObjectsByType<LowHealthEffects>())
            effects.ApplyGraphicsQuality(!ExtraEffectsEnabled);

        foreach (Camera camera in Camera.allCameras)
        {
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = true;
        }
    }
}
