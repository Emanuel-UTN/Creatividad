using System;
using UnityEngine;
using UnityEngine.Profiling;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.Runtime.InteropServices;
#endif
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Diagnostics;
#endif

public sealed class PerformanceOverlay : MonoBehaviour
{
    private const string Preference = "QuimeraShowPerformance";
    private static PerformanceOverlay instance;
    private static bool loaded;
    private static bool enabledOverlay;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters
    {
        public uint size, pageFaultCount;
        public UIntPtr peakWorkingSet, workingSet, quotaPeakPagedPool, quotaPagedPool;
        public UIntPtr quotaPeakNonPagedPool, quotaNonPagedPool, pagefileUsage, peakPagefileUsage;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessMemoryInfo(IntPtr process, ref ProcessMemoryCounters counters, uint size);
#endif
    private GUIStyle textStyle;
    private int frames;
    private float elapsed;
    private string fpsText = "FPS  —";
    private string cpuText = "CPU del juego  —";
    private string memoryText = "Memoria  —";
#if !UNITY_WEBGL || UNITY_EDITOR
    private Process process;
    private TimeSpan lastCpu;
    private double lastSample;
    private bool cpuBaseline;
#endif

    public static bool IsEnabled
    {
        get
        {
            if (!loaded) { enabledOverlay = PlayerPrefs.GetInt(Preference, 0) != 0; loaded = true; }
            return enabledOverlay;
        }
    }

    public static void SetEnabled(bool value)
    {
        if (IsEnabled == value) return;
        enabledOverlay = value;
        PlayerPrefs.SetInt(Preference, value ? 1 : 0);
        PlayerPrefs.Save();
        if (instance) instance.ResetSample();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (instance) return;
        var obj = new GameObject("PerformanceOverlay");
        DontDestroyOnLoad(obj);
        instance = obj.AddComponent<PerformanceOverlay>();
    }

    private void Update()
    {
        if (!IsEnabled) return;
        frames++;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < 1f) return;
        fpsText = $"FPS  {frames / elapsed:F0}   ·   {1000f * elapsed / frames:F1} ms";
        frames = 0; elapsed = 0f;
        SampleProcess();
    }

    private void ResetSample()
    {
        frames = 0; elapsed = 0f;
        fpsText = "FPS  —";
        cpuText = "CPU del juego  —";
        memoryText = "Memoria  —";
#if !UNITY_WEBGL || UNITY_EDITOR
        cpuBaseline = false;
#endif
    }

    private void SampleProcess()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        cpuText = "CPU del juego  No disponible en web";
        SetUnityMemoryFallback();
#else
        // CPU and RAM are sampled independently: one unsupported API must not hide the other.
        try
        {
            if (process == null) process = Process.GetCurrentProcess();
            process.Refresh();
            double now = Time.realtimeSinceStartupAsDouble;
            TimeSpan cpu = process.TotalProcessorTime;
            if (cpuBaseline && now > lastSample)
            {
                double percent = (cpu - lastCpu).TotalSeconds / (now - lastSample) * 100.0 / Math.Max(1, Environment.ProcessorCount);
                cpuText = $"CPU del proceso  {Math.Max(0.0, Math.Min(100.0, percent)):F1}% del equipo";
            }
            lastCpu = cpu; lastSample = now; cpuBaseline = true;
        }
        catch (Exception) { cpuText = "CPU del proceso  No disponible"; cpuBaseline = false; }

        long resident = 0;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        try
        {
            var counters = new ProcessMemoryCounters();
            counters.size = (uint)Marshal.SizeOf(typeof(ProcessMemoryCounters));
            if (GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.size))
                resident = (long)counters.workingSet.ToUInt64();
        }
        catch (Exception) { }
#endif
        if (resident <= 0)
        {
            try
            {
                if (process == null) process = Process.GetCurrentProcess();
                process.Refresh();
                resident = process.WorkingSet64;
            }
            catch (Exception) { }
        }
        if (resident > 0)
        {
#if UNITY_EDITOR
            memoryText = $"RAM de Unity Editor  {resident / 1048576f:F0} MB";
#else
            memoryText = $"RAM del proceso  {resident / 1048576f:F0} MB";
#endif
        }
        else SetUnityMemoryFallback();
#endif
    }

    private void SetUnityMemoryFallback()
    {
        long allocated = Profiler.GetTotalAllocatedMemoryLong();
        if (allocated > 0) memoryText = $"Memoria Unity  {allocated / 1048576f:F0} MB";
        else
        {
            long managed = GC.GetTotalMemory(false);
            memoryText = managed > 0 ? $"Memoria C#  {managed / 1048576f:F0} MB" : "Memoria  No disponible";
        }
    }

    private void OnGUI()
    {
        if (!IsEnabled) return;
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        }
        int oldDepth = GUI.depth;
        GUI.depth = -1100;
        float width = Mathf.Min(280f, Screen.width - 16f);
        float x = Screen.width - width - 8f;
        GUI.Box(new Rect(x, 8, width, 78), GUIContent.none);
        GUI.Label(new Rect(x + 10, 14, width - 20, 20), fpsText, textStyle);
        GUI.Label(new Rect(x + 10, 36, width - 20, 20), cpuText, textStyle);
        GUI.Label(new Rect(x + 10, 58, width - 20, 20), memoryText, textStyle);
        GUI.depth = oldDepth;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
#if !UNITY_WEBGL || UNITY_EDITOR
        if (process != null) { process.Dispose(); process = null; }
#endif
    }
}
