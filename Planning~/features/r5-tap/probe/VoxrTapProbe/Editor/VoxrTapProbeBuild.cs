// ============================================================================
// Purpose:  Builds the one-object tap-probe scene and a Quest APK holding only it
// Layer:    Assets.VoxrTapProbe.Editor (host copy; not part of the package)
// Owns:     VoxrTapProbeBuild (internal static class)
// Depends:  VoxrTapProbe, VoxrSpeechRecogniser
// ============================================================================
// Menu: VoXR/Testing/Build Tap Probe APK. Headless:
//   -executeMethod VoxrTapProbeBuild.BuildAndroid  (exits the Editor with the build's status)
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using VoXR;

internal static class VoxrTapProbeBuild
{
    const string LogPrefix = "[TapProbeBuild]";
    const string SceneDir = "Assets/VoxrTapProbe";
    const string ScenePath = SceneDir + "/TapProbe.unity";
    const string ApkName = "TapProbe.apk";

    static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var go = new GameObject("TapProbe");
        go.AddComponent<VoxrSpeechRecogniser>();
        go.AddComponent<VoxrTapProbe>();
        Directory.CreateDirectory(SceneDir);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log($"{LogPrefix} scene saved to {ScenePath}");
    }

    public static void BuildAndroid()
    {
        bool ok;
        try
        {
            ok = Run();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            ok = false;
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    [MenuItem("VoXR/Testing/Build Tap Probe APK")]
    static void BuildAndroidMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        try
        {
            Debug.Log($"{LogPrefix} menu build finished ok={Run()}");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }

    static bool Run()
    {
        BuildScene();

        var android = NamedBuildTarget.Android;
        if (PlayerSettings.GetScriptingBackend(android) != ScriptingImplementation.IL2CPP)
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
            !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
        {
            Debug.LogError($"{LogPrefix} could not switch the active build target to Android.");
            return false;
        }

        string buildsDir = Path.Combine(ProjectRoot, "Builds");
        Directory.CreateDirectory(buildsDir);
        string apkPath = Path.Combine(buildsDir, ApkName);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = apkPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.Development,
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"{LogPrefix} FAILED result={report.summary.result} errors={report.summary.totalErrors}");
            foreach (var m in report.steps.SelectMany(s => s.messages)
                         .Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                Debug.LogError($"{LogPrefix} build error: {m.content}");
            return false;
        }

        string id = PlayerSettings.GetApplicationIdentifier(android);
        Debug.Log($"{LogPrefix} SUCCESS {apkPath}; applicationIdentifier={id}; " +
                  $"pull: adb pull /sdcard/Android/data/{id}/files/voxr-tap-probe/");
        return true;
    }
}
