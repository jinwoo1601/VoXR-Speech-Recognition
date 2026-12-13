// ============================================================================
// Purpose:  Builds the R5 recorder scene, with the prompt list, the pinned
//           grammar and their SHA-256s embedded, and a Quest APK holding only it
// Layer:    Assets.R5Recorder.Editor (host copy; not part of the package)
// Owns:     R5RecorderBuild (internal static class)
// Depends:  R5RecorderApp, VoxrSpeechRecogniser, PromptList, PinnedGrammar,
//           Digest (Core), XR Plug-in Management, the Input System
// ============================================================================
// Menu: VoXR/R5/Build Recorder APK. Headless:
//   -executeMethod R5RecorderBuild.BuildAndroid  (exits the Editor with the build's status)
using System;
using System.IO;
using System.Linq;
using R5Recorder;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using VoXR;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

internal static class R5RecorderBuild
{
    const string LogPrefix = "[R5RecorderBuild]";
    const string TouchProfileId = "com.unity.openxr.feature.input.oculustouch";
    const string RecorderDir = "Assets/R5Recorder";
    const string ScenePath = RecorderDir + "/R5Recorder.unity";
    const string GameAudioDir = RecorderDir + "/GameAudio";
    const string ApkName = "R5Recorder.apk";
    const string SessionsFolder = "r5-sessions";

    static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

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

    [MenuItem("VoXR/R5/Build Recorder APK")]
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
        if (!AndroidHasXrLoader())
        {
            Debug.LogError($"{LogPrefix} Android has no XR loader assigned, so the APK would not run as an " +
                           "immersive app. Choose VoXR > Tier D > Configure Android XR, then build again.");
            return false;
        }
        if (!EnableTouchProfile())
            return false;

        PackageInfo package = PackageInfo.FindForAssembly(typeof(VoxrSpeechRecogniser).Assembly);
        if (package == null)
        {
            Debug.LogError($"{LogPrefix} the VoXR package is not installed in this project.");
            return false;
        }
        string root = package.resolvedPath;
        PromptList prompts = PromptList.FromFileBytes(
            File.ReadAllBytes(Path.Combine(root, "Tests~", "Fixtures", "prompts-pilot.json")));
        PinnedGrammar grammar = PinnedGrammar.FromExpectations(
            File.ReadAllText(Path.Combine(root, "NativeBridge~", "harness", "expectations.json")));
        string libvosk = "arm64-v8a libvosk.so sha256:" + Digest.Sha256Hex(
            File.ReadAllBytes(Path.Combine(root, "Runtime", "Plugins", "Android", "arm64-v8a", "libvosk.so")));
        if (!TryFindGameAudio(out AudioClip clip, out string clipId))
            return false;

        BuildScene(prompts, grammar, package.version, libvosk, clip, clipId);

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
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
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
        Debug.Log($"{LogPrefix} SUCCESS {apkPath}; applicationIdentifier={id}; prompts {prompts.Sha256}; " +
                  $"grammar {grammar.Sha256}; game audio {clipId ?? "none"}; pull each session: " +
                  $"adb pull /sdcard/Android/data/{id}/files/{SessionsFolder}/<session> <store>/sessions/");
        return true;
    }

    // Without an enabled interaction profile OpenXR creates no controller devices, so
    // every button action stays silent. The active OpenXR settings asset can lack it
    // even where an older asset beside it has it, so the build sets it itself.
    static bool EnableTouchProfile()
    {
        FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
        var touch = FeatureHelpers.GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, TouchProfileId);
        if (touch == null)
        {
            Debug.LogError($"{LogPrefix} the OpenXR feature {TouchProfileId} is missing for Android.");
            return false;
        }
        if (!touch.enabled)
        {
            touch.enabled = true;
            EditorUtility.SetDirty(touch);
            AssetDatabase.SaveAssets();
            Debug.Log($"{LogPrefix} enabled the Oculus Touch controller profile for Android.");
        }
        return true;
    }

    static bool AndroidHasXrLoader()
    {
        var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        return settings != null && settings.Manager != null && settings.Manager.activeLoaders.Count > 0;
    }

    // The game-audio clip is the one audio file in Assets/R5Recorder/GameAudio, if
    // any; its id is the file name without its extension.
    static bool TryFindGameAudio(out AudioClip clip, out string clipId)
    {
        clip = null;
        clipId = null;
        if (!AssetDatabase.IsValidFolder(GameAudioDir))
            return true;
        string[] paths = AssetDatabase.FindAssets("t:AudioClip", new[] { GameAudioDir })
            .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (paths.Length > 1)
        {
            Debug.LogError($"{LogPrefix} {GameAudioDir} holds {paths.Length} clips ({string.Join(", ", paths)}); " +
                           "keep one.");
            return false;
        }
        if (paths.Length == 1)
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[0]);
            clipId = Path.GetFileNameWithoutExtension(paths[0]);
        }
        return true;
    }

    static void BuildScene(PromptList prompts, PinnedGrammar grammar, string packageVersion, string libvosk,
        AudioClip clip, string clipId)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        Camera camera = scene.GetRootGameObjects().Select(g => g.GetComponent<Camera>()).First(c => c != null);
        camera.tag = "MainCamera";
        camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.nearClipPlane = 0.05f;
        var head = camera.gameObject.AddComponent<TrackedPoseDriver>();
        head.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        head.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        head.positionInput = new InputActionProperty(new InputAction("Position",
            binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
        head.rotationInput = new InputActionProperty(new InputAction("Rotation",
            binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
        head.trackingStateInput = new InputActionProperty(new InputAction("Tracking State",
            binding: "<XRHMD>/trackingState", expectedControlType: "Integer"));

        var go = new GameObject("R5Recorder");
        go.AddComponent<VoxrSpeechRecogniser>();
        var app = go.AddComponent<R5RecorderApp>();
        app.promptText = prompts.Text;
        app.promptSha256 = prompts.Sha256;
        app.grammarText = grammar.JsonText;
        app.grammarSha256 = grammar.Sha256;
        app.packageVersion = packageVersion;
        app.libvosk = libvosk;
        app.gameAudioClip = clip;
        app.gameAudioClipId = clipId;
        EditorUtility.SetDirty(app);

        Directory.CreateDirectory(RecorderDir);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log($"{LogPrefix} scene saved to {ScenePath}");
    }
}
