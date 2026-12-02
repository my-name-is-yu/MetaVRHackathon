using NUnit.Framework;
using UnityEngine;

namespace Runeveil.Contracts.Tests
{
    public sealed class RuneveilInputPolicyTests
    {
        static readonly Ray HeadRay = new(Vector3.zero, Vector3.forward);
        static readonly Ray EyeRay = new(Vector3.up, Vector3.right);

        [TestCase(0f, 0f, 0f)]
        [TestCase(0.025f, -0.018f, 8f)]
        public void BinocularAimHitsMidpointOfProjectedCentersInWorldSpace(float shiftX, float shiftY, float cant)
        {
            Vector3 center = new(3f, 1.6f, -2f);
            Quaternion head = Quaternion.Euler(7f, 42f, -11f);
            Vector3 forward = head * Vector3.forward;
            var plane = new Plane(forward, center + forward * 5f);
            Matrix4x4 View(float side) => Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) *
                Matrix4x4.TRS(center + head * Vector3.right * (side * 0.032f),
                    head * Quaternion.Euler(0f, side * cant, 0f), Vector3.one).inverse;
            Matrix4x4 Projection(float side) => Matrix4x4.Frustum(-0.07f + shiftX * (1f + 0.2f * side),
                0.07f + shiftX * (1f + 0.2f * side), -0.055f + shiftY, 0.055f + shiftY, 0.1f, 50f);

            Vector3 ViewportCenterAtTarget(float side)
            {
                Matrix4x4 unproject = (Projection(side) * View(side)).inverse;
                Vector3 near = unproject.MultiplyPoint(new Vector3(0f, 0f, -1f));
                Vector3 mid = unproject.MultiplyPoint(Vector3.zero);
                var eyeRay = new Ray(near, mid - near);
                Assert.That(plane.Raycast(eyeRay, out float distance), Is.True);
                return eyeRay.GetPoint(distance);
            }

            Assert.That(RuneveilInputPolicy.TryBinocularHeadRay(View(-1f), Projection(-1f),
                View(1f), Projection(1f), plane, out Ray aim), Is.True);
            Assert.That(Vector3.Distance(aim.origin, center), Is.LessThan(0.0001f));
            Assert.That(plane.Raycast(aim, out float depth), Is.True);
            Vector3 expected = (ViewportCenterAtTarget(-1f) + ViewportCenterAtTarget(1f)) * 0.5f;
            Assert.That(Vector3.Distance(aim.GetPoint(depth), expected), Is.LessThan(0.001f));
            if (shiftX != 0f) Assert.That(Vector3.Angle(aim.direction, forward), Is.GreaterThan(5f));
        }

        [Test]
        public void UnavailableStereoProjectionFallsBackToTrackedHead()
        {
            var plane = new Plane(Vector3.forward, Vector3.forward * 4f);
            Assert.That(RuneveilInputPolicy.TryBinocularHeadRay(Matrix4x4.identity, Matrix4x4.zero,
                Matrix4x4.identity, Matrix4x4.zero, plane, out _), Is.False);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void AndroidXrCanAimAtSpellsAndVisibleButtonsWithEitherSource(bool eyes, bool menu)
        {
            Ray? eye = eyes ? EyeRay : null;
            var rays = RuneveilInputPolicy.ResolveAndroidXr(eye, HeadRay, menu);
            Ray expected = eyes ? EyeRay : HeadRay;
            Assert.That(rays.SpellRay, Is.EqualTo(expected));
            Assert.That(rays.MenuActionRay, Is.EqualTo(menu ? expected : (Ray?)null));
        }

        [Test]
        public void DeniedEyeAccessUsesHeadRayForMenuOnly()
        {
            var rays = RuneveilInputPolicy.Resolve(null, HeadRay, true);

            Assert.That(rays.MenuActionRay, Is.EqualTo(HeadRay));
            Assert.That(rays.SpellRay, Is.Null);
        }

        [Test]
        public void RecoveredEyeRayTakesPriorityForMenuAndSpells()
        {
            var denied = RuneveilInputPolicy.Resolve(null, HeadRay, true);
            var recovered = RuneveilInputPolicy.Resolve(EyeRay, HeadRay, true);

            Assert.That(denied.MenuActionRay, Is.EqualTo(HeadRay));
            Assert.That(recovered.MenuActionRay, Is.EqualTo(EyeRay));
            Assert.That(recovered.SpellRay, Is.EqualTo(EyeRay));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoMenuActionPreservesOnlyTheEyeRay(bool hasEyeRay)
        {
            Ray? eyeRay = hasEyeRay ? EyeRay : null;
            var rays = RuneveilInputPolicy.Resolve(eyeRay, HeadRay, false);

            Assert.That(rays.MenuActionRay, Is.Null);
            Assert.That(rays.SpellRay, Is.EqualTo(eyeRay));
        }
    }
}
