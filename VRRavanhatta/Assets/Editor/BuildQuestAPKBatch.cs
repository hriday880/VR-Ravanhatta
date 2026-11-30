using System.IO;
using Unity.XR.Oculus;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

public static class BuildQuestAPKBatch
{
    public const string OutApk = "/Users/admin/Downloads/vr ravanhatta/Builds/VRRavanhatta-Quest.apk";
    public const string MirrorApk = "/Users/admin/Downloads/vr ravanhatta/VRRavanhatta-Quest.apk";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    public static void ConfigureQuestXRPlugin()
    {
        PlayerSettings.productName = "VR Ravanhatta";
        PlayerSettings.companyName = "RavanhattaVR";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.ravanhattavr.instrument");
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
        PlayerSettings.Android.forceInternetPermission = true;

        if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
        if (!AssetDatabase.IsValidFolder("Assets/XR/Loaders")) AssetDatabase.CreateFolder("Assets/XR", "Loaders");

        const string xrSettingsAssetPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
        var perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(xrSettingsAssetPath);
        if (perTarget == null)
        {
            perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(perTarget, xrSettingsAssetPath);
        }
        EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);

        if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
        {
            perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
        }
        if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
        {
            perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
        }

        XRGeneralSettings androidSettings = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
        if (androidSettings != null)
        {
            androidSettings.InitManagerOnStart = true;
            if (androidSettings.Manager != null)
            {
                bool assigned = XRPackageMetadataStore.AssignLoader(
                    androidSettings.Manager,
                    typeof(OculusLoader).FullName,
                    BuildTargetGroup.Android
                );
                if (!assigned || androidSettings.Manager.activeLoaders.Count == 0)
                {
                    const string loaderPath = "Assets/XR/Loaders/OculusLoader.asset";
                    var loader = AssetDatabase.LoadAssetAtPath<OculusLoader>(loaderPath);
                    if (loader == null)
                    {
                        loader = ScriptableObject.CreateInstance<OculusLoader>();
                        AssetDatabase.CreateAsset(loader, loaderPath);
                    }
                    androidSettings.Manager.TryAddLoader(loader);
                }
                EditorUtility.SetDirty(androidSettings.Manager);
            }
            EditorUtility.SetDirty(androidSettings);
        }
        EditorUtility.SetDirty(perTarget);

        const string oculusSettingsPath = "Assets/XR/OculusSettings.asset";
        UpdateOculusSettingsAsset(oculusSettingsPath, false);
        const string xrSubdirSettingsPath = "Assets/XR/Settings/OculusSettings.asset";
        if (File.Exists(xrSubdirSettingsPath))
        {
            UpdateOculusSettingsAsset(xrSubdirSettingsPath, true);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void UpdateOculusSettingsAsset(string path, bool onlyIfExists)
    {
        var oculusSettings = AssetDatabase.LoadAssetAtPath<OculusSettings>(path);
        if (oculusSettings == null)
        {
            if (onlyIfExists) return;
            oculusSettings = ScriptableObject.CreateInstance<OculusSettings>();
            AssetDatabase.CreateAsset(oculusSettings, path);
        }
        oculusSettings.TargetQuest2 = true;
        oculusSettings.TargetQuestPro = true;
        oculusSettings.TargetQuest3 = true;
        oculusSettings.TargetQuest3S = true;
        oculusSettings.EnableTrackingOriginStageMode = true;
        oculusSettings.m_StereoRenderingModeAndroid = OculusSettings.StereoRenderingModeAndroid.Multiview;
        EditorUtility.SetDirty(oculusSettings);
        if (!onlyIfExists)
        {
            EditorBuildSettings.AddConfigObject("Unity.XR.Oculus.Settings", oculusSettings, true);
        }
    }

    public static string ExecuteBuild(bool exitOnFinish)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        {
            string msg = "{\"built\":false,\"androidSupported\":false,\"reason\":\"Android Build Support missing\"}";
            Debug.LogError(msg);
            if (exitOnFinish && Application.isBatchMode) EditorApplication.Exit(1);
            return msg;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutApk));
        ConfigureQuestXRPlugin();

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = OutApk,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        bool ok = report.summary.result == BuildResult.Succeeded;
        if (ok && File.Exists(OutApk))
        {
            File.Copy(OutApk, MirrorApk, true);
        }
        long bytes = File.Exists(OutApk) ? new FileInfo(OutApk).Length : 0;
        string summary = $"{{\"built\":{ok.ToString().ToLower()},\"result\":\"{report.summary.result}\",\"errors\":{report.summary.totalErrors},\"bytes\":{bytes},\"apkPath\":\"{OutApk}\",\"mirrorPath\":\"{MirrorApk}\"}}";
        Debug.Log(summary);

        if (exitOnFinish && Application.isBatchMode)
        {
            EditorApplication.Exit(ok ? 0 : 1);
        }
        return summary;
    }

    public static void RunBatch()
    {
        ExecuteBuild(true);
    }
}
