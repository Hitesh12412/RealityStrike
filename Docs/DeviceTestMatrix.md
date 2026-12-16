# Physical device checks

| Build | Phone and Android version | Install | Landscape launch | Resume | Cold restart | Offline relaunch |
|---|---|---|---|---|---|---|
| M0 development 0.0.1 (1) | Redmi A5 (25028RN03I), Android 15 (API 35), ARM64 | Passed | Passed | Passed | Passed | Not tested |

## 16 December 2026

Installed the verified APK over USB using M0.ps1 Install. The 1640 x 720 landscape screen showed both labels in full, including M0 / LAUNCH OK. Camera permission remained ungranted. Home followed by a hot start resumed the same process. A forced stop followed by a cold start created a new process. All three screen captures matched byte for byte. The local captures are in Builds/Android as M0-launch.png, M0-resume.png and M0-cold-start.png.

Unity received a low-memory notification while backgrounded, then resumed successfully. Android recorded only the deliberate force stop for this app at the time of testing. The phone had an active network. Airplane mode was not changed.

## AR compatibility

The Redmi A5 reported false for `adb shell pm has-feature android.hardware.camera.ar`. The command `adb shell pm path com.google.ar.core` returned no package path. The model was absent from [Google's ARCore list](https://developers.google.com/ar/devices) when checked. Use a listed phone to test tracked AR. No AR session was started in M0.
