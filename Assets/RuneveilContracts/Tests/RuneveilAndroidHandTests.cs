#if RUNEVEIL_ANDROID_XR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace Runeveil.Contracts.Tests
{
    public class RuneveilAndroidHandTests
    {
        [Test]
        public void ProfilePinchActivatesShippedSystemOnlyDetectorAndTrackingLossResetsIt()
        {
            const string layout = "RuneveilSyntheticAndroidHand";
            InputSystem.RegisterLayout<HandInteractionProfile.HandInteraction>(layout);
            var hand = (HandInteractionProfile.HandInteraction)InputSystem.AddDevice(layout);
            var host = new GameObject();
            host.SetActive(false);
            try
            {
                InputSystem.SetDeviceUsage(hand, UnityEngine.InputSystem.CommonUsages.LeftHand);
                var demoType = Type.GetType("Runeveil.RuneveilDemo, Assembly-CSharp", true);
                var demo = host.AddComponent(demoType);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                demoType.GetField("androidSpace", flags).SetValue(demo, host.transform);
                var detector = demoType.GetField("leftPinch", flags).GetValue(demo);
                var read = demoType.GetMethod("ReadAndroidHand", flags);
                var pinching = detector.GetType().GetProperty("Pinching");
                object[] args = { true, detector, false, Activator.CreateInstance(read.GetParameters()[3].ParameterType), 0.3f };

                using (StateEvent.From(hand, out var pressed))
                {
                    hand.pinchPose.isTracked.WriteValueIntoEvent(1f, pressed);
                    hand.pinchPose.trackingState.WriteValueIntoEvent((int)InputTrackingState.Position, pressed);
                    hand.pinchTouched.WriteValueIntoEvent(1f, pressed);
                    InputSystem.QueueEvent(pressed);
                }
                InputSystem.Update();
                read.Invoke(demo, args);
                Assert.AreEqual(true, pinching.GetValue(detector), "A native binary pinch must activate the shipped settings.");

                using (StateEvent.From(hand, out var released))
                {
                    hand.pinchTouched.WriteValueIntoEvent(0f, released);
                    InputSystem.QueueEvent(released);
                }
                InputSystem.Update();
                read.Invoke(demo, args);
                Assert.AreEqual(false, pinching.GetValue(detector), "The native release must end the pinch after its grace period.");
                Assert.AreEqual(true, args[2], "A tracked release arms the next stroke.");

                using (StateEvent.From(hand, out var lost))
                {
                    hand.pinchPose.isTracked.WriteValueIntoEvent(0f, lost);
                    InputSystem.QueueEvent(lost);
                }
                InputSystem.Update();
                read.Invoke(demo, args);
                Assert.AreEqual(false, pinching.GetValue(detector));
                Assert.AreEqual(false, args[2], "Tracking loss requires an open hand before starting another stroke.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                InputSystem.RemoveDevice(hand);
                InputSystem.RemoveLayout(layout);
            }
        }
    }
}
#endif
