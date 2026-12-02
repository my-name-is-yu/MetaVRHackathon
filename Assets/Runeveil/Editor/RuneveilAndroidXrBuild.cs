#if RUNEVEIL_ANDROID_XR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
            platform.FindProperty("optimizeBufferDiscards").boolValue = true;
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
            // The SDK inspector normally copies the support feature setting to the OpenXR provider.
            settings.optimizeBufferDiscards = true;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.runeveil.golemduel.androidxr");
            PlayerSettings.bundleVersion = "0.2.4";
            PlayerSettings.Android.bundleVersionCode = 6;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            EditorUserBuildSettings.buildAppBundle = false;

            Debug.Log($"[RuneveilAndroidXR] OpenXR {settings.renderMode}, Vulkan, optimizeBufferDiscards={settings.optimizeBufferDiscards}");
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

        internal static void ConfigureRenderPipeline()
        {
            const string rendererPath = "Assets/Settings/AndroidXR_Renderer.asset";
            const string pipelinePath = "Assets/Settings/AndroidXR_RPAsset.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            renderer.renderingMode = RenderingMode.Forward;
            renderer.depthPrimingMode = DepthPrimingMode.Disabled;
            renderer.intermediateTextureMode = IntermediateTextureMode.Auto;
            EditorUtility.SetDirty(renderer);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }
            pipeline.renderScale = 1f;
            pipeline.msaaSampleCount = 2;
            pipeline.supportsHDR = false;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.useSRPBatcher = true;
            var config = new SerializedObject(pipeline);
            var renderers = config.FindProperty("m_RendererDataList");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            config.FindProperty("m_DefaultRendererIndex").intValue = 0;
            config.FindProperty("m_MainLightShadowsSupported").boolValue = false;
            config.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            config.FindProperty("m_AnyShadowsSupported").boolValue = false;
            // The Android XR arena uses a single directional light.
            config.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.Disabled;
            config.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.ForEach(() => QualitySettings.renderPipeline = pipeline);
            AssetDatabase.SaveAssets();
            foreach (var index in QualitySettings.GetActiveQualityLevelsForPlatform("Android"))
            {
                if (QualitySettings.GetRenderPipelineAssetAt(index) != pipeline)
                    throw new BuildFailedException($"Android quality level {index} lost its render pipeline assignment.");
                Debug.Log($"[RuneveilAndroidXR] quality={QualitySettings.names[index]}, pipeline={pipeline.name}, renderer={renderer.renderingMode}, scale={pipeline.renderScale}, MSAA={pipeline.msaaSampleCount}, HDR={pipeline.supportsHDR}");
            }
        }
    }
}
#endif
