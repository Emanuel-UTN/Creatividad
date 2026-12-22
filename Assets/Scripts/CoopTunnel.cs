#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

public static class CoopTunnel
{
    static Process process;
    public static string Link { get; private set; }
    public static string Key { get; private set; }
    public static string Error { get; private set; }
    static float startedAt;
    public static int Remaining => Mathf.Max(0, Mathf.CeilToInt(30f - (Time.realtimeSinceStartup - startedAt)));
    public static void CheckTimeout()
    {
        if (!Running || Error != null || (Link != null && Key != null) || Remaining > 0) return;
        Stop();
        Error = "El enlace público no respondió. La sala sigue abierta por LAN o Tailscale.";
    }
    public static bool Running => process != null;

    public static void Start()
    {
        if (Running) return;
        startedAt = Time.realtimeSinceStartup;
        Link = Key = Error = null;
        string root = Path.Combine(Application.streamingAssetsPath, "QuimeraTunnel");
        string suffix = Application.platform == RuntimePlatform.WindowsPlayer ||
                        Application.platform == RuntimePlatform.WindowsEditor ? ".exe" : "";
        string node = Path.Combine(root, "node" + suffix);
        string cloudflared = Path.Combine(root, "cloudflared" + suffix);
        string launcher = Path.Combine(root, "start-tunnel.js");
        if (!File.Exists(node) || !File.Exists(cloudflared) || !File.Exists(launcher))
        {
            Error = "Esta instalación no incluye los archivos de Cloudflare.";
            return;
        }
        try
        {
            var info = new ProcessStartInfo(node, "\"" + launcher + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            info.EnvironmentVariables["QUIMERA_CLOUDFLARED"] = cloudflared;
            var candidate = new Process { StartInfo = info, EnableRaisingEvents = true };
            process = candidate;
            candidate.OutputDataReceived += (_, output) =>
            {
                if (process != candidate || output.Data == null) return;
                if (output.Data.StartsWith("Clave de la sala: ")) Key = output.Data.Substring(18);
                if (output.Data.StartsWith("Enlace de la sala: ")) Link = output.Data.Substring(19);
            };
            candidate.ErrorDataReceived += (_, output) =>
            {
                if (process == candidate && output.Data != null) Error = output.Data;
            };
            candidate.Exited += (_, __) =>
            {
                if (process == candidate && string.IsNullOrEmpty(Error)) Error = "El túnel se cerró. Volvé a crear la sala.";
            };
            candidate.Start();
            candidate.BeginOutputReadLine();
            candidate.BeginErrorReadLine();
        }
        catch (Exception)
        {
            Stop();
            Error = "No se pudo iniciar Cloudflare.";
        }
    }

    public static void Stop()
    {
        var previous = process;
        process = null;
        if (previous == null) return;
        try
        {
            if (!previous.HasExited)
            {
                previous.StandardInput.Close();
                if (!previous.WaitForExit(400)) previous.Kill();
            }
        }
        catch (InvalidOperationException) { }
        finally { previous.Dispose(); }
    }
}
#endif
