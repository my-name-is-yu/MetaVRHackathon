#if RUNEVEIL_ANDROID_XR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Android;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace Runeveil.Editor
{
    public static class RuneveilAndroidXrBuild
    {
        public static void BuildApk()
        {
            var output = Path.GetFullPath(Environment.GetEnvironmentVariable("RUNEVEIL_ANDROID_XR_APK")
                ?? "Builds/Runeveil-Android-XR.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            const BuildTargetGroup group = BuildTargetGroup.Android;
            FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            foreach (var feature in settings.GetFeatures())
                if (feature != null)
                    feature.enabled = false;
            var support = settings.GetFeature<AndroidXRSupportFeature>();
            support.enabled = true;
            // Android XR 1.5.1 derives Play hardware requirements from this serialized list.
            var platform = new SerializedObject(support);
            var optional = platform.FindProperty("optionalFeatures");
            var optionalIds = new[] { EyeGazeInteraction.featureId, HandInteractionProfile.featureId };
            optional.arraySize = optionalIds.Length;
            for (int i = 0; i < optionalIds.Length; i++)
                optional.GetArrayElementAtIndex(i).FindPropertyRelative("m_FeatureId").stringValue = optionalIds[i];
            platform.ApplyModifiedPropertiesWithoutUndo();
            settings.GetFeature<HandInteractionProfile>().enabled = true;
            settings.GetFeature<KHRSimpleControllerProfile>().enabled = true;
            settings.GetFeature<EyeGazeInteraction>().enabled = true;
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.runeveil.golemduel.androidxr");
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            EditorUserBuildSettings.buildAppBundle = false;

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { RuneveilAndroidXrScene.Create() },
                target = BuildTarget.Android,
                options = BuildOptions.Development,
                extraScriptingDefines = new[] { "RUNEVEIL_ANDROID_XR" },
                locationPathName = output
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Android XR build {report.summary.result} with {report.summary.totalErrors} errors.");
        }
    }
}
#endif
