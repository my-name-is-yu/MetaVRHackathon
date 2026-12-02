#if RUNEVEIL_ANDROID_XR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Runeveil.Editor
{
    public static class RuneveilAndroidXrScene
    {
        public static string Create()
        {
            // Only the tracking rig differs. The same runtime components build the arena,
            // boss, spells, music and HUD as in the authored Meta scene.
            const string path = "Assets/Scenes/RuneveilAndroidXR.unity";
            RuneveilAndroidXrBuild.ConfigureRenderPipeline();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Android XR Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 1.6f, 0f);
            camera.nearClipPlane = 0.045f;
            camera.farClipPlane = 160f;
            camera.fieldOfView = 51f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(31, 19, 44, 255);
            camera.allowHDR = false;
            camera.allowMSAA = true;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.allowXRRendering = true;
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            camera.gameObject.AddComponent<RuneveilAndroidXrFrameStats>();
#endif

            var light = new GameObject("Hand Rim Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color32(255, 210, 188, 255);
            light.intensity = 1.25f;
            light.transform.rotation = Quaternion.Euler(30f, -32f, 0f);

            var arena = new GameObject("Moonlit Arena").AddComponent<RuneveilArena>();
            var hud = new GameObject("Runeveil HUD").AddComponent<RuneveilHud>();
            var duel = new GameObject("Runeveil Duel").AddComponent<RuneveilDemo>();
            var settings = new SerializedObject(duel);
            settings.FindProperty("desktopView").objectReferenceValue = camera;
            settings.FindProperty("arena").objectReferenceValue = arena;
            settings.FindProperty("hud").objectReferenceValue = hud;
            settings.FindProperty("desktopPreviewInEditor").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("Could not save the Android XR scene.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
            return path;
        }
    }
}
#endif
