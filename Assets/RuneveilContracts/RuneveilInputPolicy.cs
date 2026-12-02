using UnityEngine;

namespace Runeveil.Contracts
{
    public readonly struct RuneveilAimRays
    {
        public Ray? SpellRay { get; }
        public Ray? MenuActionRay { get; }

        internal RuneveilAimRays(Ray? spellRay, Ray? menuActionRay)
        {
            SpellRay = spellRay;
            MenuActionRay = menuActionRay;
        }
    }

    public static class RuneveilInputPolicy
    {
        // XR render views use -Z forward. The middle of an off-axis projection is not
        // the eye's -Z axis. Intersect both viewport-center rays with one world plane
        // before taking their midpoint, including the runtime's per-eye cant and IPD.
        public static bool TryBinocularHeadRay(Matrix4x4 leftView, Matrix4x4 leftProjection,
            Matrix4x4 rightView, Matrix4x4 rightProjection, Plane targetPlane, out Ray ray)
        {
            ray = default;
            if (!TryViewportCenter(leftView, leftProjection, targetPlane, out Vector3 leftEye, out Vector3 leftHit) ||
                !TryViewportCenter(rightView, rightProjection, targetPlane, out Vector3 rightEye, out Vector3 rightHit))
                return false;

            Vector3 origin = (leftEye + rightEye) * 0.5f;
            Vector3 direction = (leftHit + rightHit) * 0.5f - origin;
            if (!(direction.sqrMagnitude > 0f && direction.sqrMagnitude < float.PositiveInfinity)) return false;
            ray = new Ray(origin, direction);
            return true;
        }

        static bool TryViewportCenter(Matrix4x4 view, Matrix4x4 projection, Plane plane,
            out Vector3 origin, out Vector3 point)
        {
            origin = point = default;
            if (projection.m32 >= 0f || projection.m00 <= 0f || projection.m11 <= 0f)
                return false;
            Matrix4x4 cameraToWorld = view.inverse;
            origin = cameraToWorld.MultiplyPoint3x4(Vector3.zero);
            var center = new Vector3(projection.m02 / projection.m00, projection.m12 / projection.m11, -1f);
            var eyeRay = new Ray(origin, cameraToWorld.MultiplyVector(center));
            if (!plane.Raycast(eyeRay, out float distance)) return false;
            point = eyeRay.GetPoint(distance);
            return true;
        }

        public static RuneveilAimRays ResolveAndroidXr(Ray? eyeRay, Ray headRay, bool menuActionAvailable)
        {
            Ray aim = eyeRay ?? headRay;
            return new RuneveilAimRays(aim, menuActionAvailable ? aim : null);
        }

        public static RuneveilAimRays Resolve(Ray? eyeRay, Ray headRay, bool menuActionAvailable)
        {
            Ray? menuActionRay = menuActionAvailable ? eyeRay ?? headRay : null;
            return new RuneveilAimRays(eyeRay, menuActionRay);
        }
    }
}
