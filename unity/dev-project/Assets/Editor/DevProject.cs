using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Batch-mode entry points for this project. See the README beside Assets.</summary>
public static class DevProject
{
    private const string BootScene = "Assets/Smoke/Boot.unity";
    private const string GroveScene = "Assets/Smoke/Grove.unity";

    /// <summary>Creates the two scenes and lists them in the build settings.</summary>
    public static void CreateScenes()
    {
        var boot = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Smoke", typeof(SmokeRun));
        EditorSceneManager.SaveScene(boot, BootScene);

        var grove = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Lantern");
        EditorSceneManager.SaveScene(grove, GroveScene);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(BootScene, true),
            new EditorBuildSettingsScene(GroveScene, true),
        };
        AssetDatabase.SaveAssets();
    }

    /// <summary>Copies the package's sample into Assets/Samples, the way the Package Manager window does.</summary>
    public static void ImportSample()
    {
        var sample = Sample.FindByPackage("com.simam.otel", null).Single();
        if (!sample.Import(Sample.ImportOptions.OverridePreviousImports)) throw new Exception("The sample wasn't imported.");
    }

    /// <summary>A web build. Web builds always use IL2CPP.</summary>
    public static void BuildWeb()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);

        Build(BuildTarget.WebGL, Path.Combine("Builds", "Web"));
    }

    /// <summary>A Windows build on Mono, to see what happens when a player quits.</summary>
    public static void BuildWindows() =>
        Build(BuildTarget.StandaloneWindows64, Path.Combine("Builds", "Windows", "Smoke.exe"));

    private static void Build(BuildTarget target, string path)
    {
        // This project only ever talks to localhost.
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { BootScene, GroveScene },
            locationPathName = path,
            target = target,
            options = BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed: " + report.summary.result);
    }
}
