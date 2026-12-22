using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class CoopBuild
{
    [MenuItem("Build/Build Co-op Mac and Windows")]
    public static void BuildBoth()
    {
        string root = Environment.GetEnvironmentVariable("COOP_OUTPUT");
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
            throw new InvalidOperationException("COOP_OUTPUT must be an absolute output directory.");

        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0)
            throw new InvalidOperationException("No enabled scenes in Build Settings.");

        PlayerSettings.runInBackground = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        Build(scenes, BuildTarget.StandaloneOSX, Path.Combine(root, "Mac", "Creatividad.app"));
        Build(scenes, BuildTarget.StandaloneWindows64, Path.Combine(root, "Windows", "Creatividad.exe"));
    }

    public static void BuildWeb()
    {
        string root = Environment.GetEnvironmentVariable("COOP_OUTPUT");
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
            throw new InvalidOperationException("COOP_OUTPUT must be an absolute output directory.");
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        PlayerSettings.WebGL.decompressionFallback = true;
        Build(scenes, BuildTarget.WebGL, Path.Combine(root, "web"));
    }

    private static void Build(string[] scenes, BuildTarget target, string output)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        BuildReport report = BuildPipeline.BuildPlayer(scenes, output, target, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(target + " build failed: " + report.summary.result);
    }
}
