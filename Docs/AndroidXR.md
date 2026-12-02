# Runeveil on Android XR

## Devices and input

| Target | Input and display implications |
| --- | --- |
| Samsung Galaxy XR | Samsung documents hand aiming, eye aiming and pinch selection. The game requests fine eye tracking on supported hardware. Looking at a target aims the spell. With eye access disabled or an invalid sample, the HUD shows “Head aim”. [Samsung gesture guide](https://www.samsung.com/us/support/answer/ANS10007511/) |
| XREAL AURA with Compute Puck | XREAL lists hands, voice and a puck touchpad as native inputs. Its specifications list no eye input. Use head aim and a hand pinch for the casting test. Check rune edges and text on light and dark real backgrounds because the optical display adds light. [AURA specifications](https://tutorials.xreal.com/docs/aura/specifications/) · [Android XR display guidance](https://developer.android.com/design/ui/xr/guides/get-started) |

## Aiming and rendering

On AURA, align the hollow cursor with a weak point or menu button. The game finds the center of each eye’s rendered viewport on a plane through the boss, accounts for the two view positions and projections, and uses their midpoint for head aim. The camera updates again when the input system receives the predicted pose before rendering. A tracked shot outside the boss follows the release ray and deals no damage. The player life bar sits in the lower-left area shared by both eyes. Devices with supported eye tracking still prioritize a valid eye ray.

The Android XR build generates its own URP asset and Forward renderer. It uses Vulkan single-pass instanced stereo, render scale 1.0, 2× MSAA and optimized buffer discards. HDR, post-processing, additional lights, shadow rendering, and camera color/depth copies are off. The XR runtime controls display cadence. [Google’s Unity performance guidance](https://developer.android.com/develop/xr/unity/performance/androidxr-extension-settings)

In a development build, `[RuneveilAim]` reports when the targeting source changes and `[RuneveilFrame]` reports the game loop’s median and 95th-percentile frame intervals over five seconds. Compare the same foreground scene while the glasses are worn. Measure headset presentation with the XR compositor.

## Unity and the packaged manifest

The staged build enables Android XR Support and uses the Hand Interaction Profile for pinch position and its binary press/release action. The Eye Gaze Interaction Profile needs the Android eye-tracking permission `android.permission.EYE_TRACKING_FINE`. Treat unavailable or denied gaze as a normal operating condition. Enable controller profiles when the build binds those inputs. [Unity project setup](https://docs.unity.cn/Packages/com.unity.xr.androidxr-openxr@1.4/manual/get-started/project-setup.html) · [Google interaction profiles](https://developer.android.com/develop/xr/unity/interaction-framework) · [Google Unity guide](https://developer.android.com/develop/xr/unity)

Inspect the manifest inside the built APK. Google specifies `android.software.xr.api.openxr` as required, a `uses-native-library` declaration for `libopenxr.google.so` with `android:required="false"`, and `android.window.PROPERTY_XR_ACTIVITY_START_MODE` set to `XR_ACTIVITY_START_MODE_FULL_SPACE_UNMANAGED`. These settings apply to headsets and wired XR glasses. Eye and hand hardware declarations are optional for package installation. Gameplay requires tracked hand pinch input. The game uses the pinch pose without requesting hand-joint data. [Google OpenXR manifest guide](https://developer.android.com/develop/xr/openxr/get-started)

## Build the Android XR APK

Install Unity 6000.7.0b9 with Android Build Support, SDK, NDK and OpenJDK. From the repository root, fetch the game assets and prepare a fresh project directory:

```sh
git lfs pull
stage=Builds/AndroidXR/Project
python3 Tools/prepare_android_xr.py "$stage"
unity build "$stage" --target Android --execute-method Runeveil.Editor.RuneveilAndroidXrBuild.BuildApk
apk="$stage/Builds/Runeveil-Android-XR.apk"
package=com.runeveil.golemduel.androidxr
```

The staging tool expects a new directory. For a new snapshot after editing the source, set `stage` to a fresh path before running the commands. The Android XR build uses Vulkan, which Unity recommends for Android XR. [Unity graphics API guidance](https://docs.unity3d.com/Manual/vulkan.html)

## Physical verification

Enable USB debugging, authorize the development computer, and select the connected device by serial. For AURA, keep the glasses attached to the right port of the powered Compute Puck and connect the computer to its left charging port with a data cable. [XREAL developer setup](https://tutorials.xreal.com/docs/aura/developers/getting-started/)

Run the following commands in the same shell, substituting the serial printed by the first command.

```sh
metavr device list
serial='<device serial>'
metavr --device "$serial" app install "$apk"
metavr --device "$serial" app launch "$package"
```

On each device, confirm stereo rendering, head tracking, target acquisition, and menu selection with a brief pinch. Hold a pinch, trace a spell, and release to cast. Repeat after cooldown to confirm a second distinct cast. Record the device model, package ID and observed result. Google excludes Unity/OpenXR apps from Android XR emulator support; run these checks on physical devices. [Android XR OpenXR engine support](https://developer.android.com/develop/xr/openxr)
