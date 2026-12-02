#if RUNEVEIL_ANDROID_XR
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Runeveil
{
    public sealed class RuneveilAndroidXrFrameStats : MonoBehaviour
    {
#if UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR
        // One sample per Unity frame. The compositor can still reproject that frame.
        readonly float[] intervals = new float[1024];
        int count;
        double previous, windowStart;

        void Start()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                Debug.Log($"[RuneveilRender] pipeline={urp.name} renderScale={urp.renderScale:F2} msaa={urp.msaaSampleCount} hdr={urp.supportsHDR} graphics={SystemInfo.graphicsDeviceType}");
        }

        void OnApplicationFocus(bool focused) => ResetWindow();
        void OnApplicationPause(bool paused) => ResetWindow();

        void ResetWindow()
        {
            count = 0;
            previous = 0;
        }

        void LateUpdate()
        {
            if (!Application.isFocused) return;
            double now = Time.unscaledTimeAsDouble;
            if (previous == 0) windowStart = now;
            else intervals[count++] = (float)((now - previous) * 1000);
            previous = now;
            if (now - windowStart < 5 && count < intervals.Length) return;

            Array.Sort(intervals, 0, count);
            int p95 = Mathf.CeilToInt(count * 0.95f) - 1;
            Debug.Log($"[RuneveilFrame] samples={count} appHz={count / (now - windowStart):F1} medianMs={intervals[(count - 1) / 2]:F2} p95Ms={intervals[p95]:F2} maxMs={intervals[count - 1]:F2}");
            count = 0;
            windowStart = now;
        }
#endif
    }
}
#endif
