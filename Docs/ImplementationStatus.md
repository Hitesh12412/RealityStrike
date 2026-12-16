# Implementation status

## M0 | Android setup

The original Get Started project is preserved at 97b5979 on main. Development branch is milestone/m0. Unity 6000.7.0f1 uses the installed Android Build Support, SDK, NDK and OpenJDK modules.

- Packages/manifest.json and packages-lock.json resolve AR Foundation, ARCore and ARKit 6.7.1, XR Management 6.0.0, Netcode for GameObjects 3.3.0, Transport 6.7.0, URP 17.7.0, Input System 6.7.0, uGUI 2.7.0 and Test Framework 1.9.0. Removed the template preview AI assistant. Engine and package versions are recorded in source control.
- Assets/_Game contains application and presentation code, assembly boundaries, seven scenes, Launch prefab, XR manager configuration, tests and the Editor generator. Assets/XR contains provider settings. The Editor generated default Netcode assets. No network session starts.
- ProjectSettings contains the shared scene list and mobile settings. The template's cloud identifiers were cleared locally and analytics submission disabled. No remote project was modified.
- README.md lists the exact batch commands and installation checks. M0.ps1 uses the installed Editor path. Logs and APKs stay local.

## Verification on 16 December 2026

The first compile identified an ambiguous SafeArea reference. The Editor generator now explicitly imports the project type. Unity compiled the corrected scripts and generated the project assets. The first Android build succeeded.

| Run from project root | Observed result |
|---|---|
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 EditMode | 3 passed, 0 failed |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 PlayMode | 1 passed, 0 failed. Bootstrap reached MainMenu and found the launch text and font. |
| powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 Install | Passed on Redmi A5, Android 15. The launch screen also passed resume and cold restart checks. |

## Gate

M0 passed on 16 December 2026. The compiled development APK installed and displayed the expected landscape screen on a physical phone. See [device checks](DeviceTestMatrix.md) for test conditions and AR compatibility. Offline relaunch and iOS remain untested. No M1 features have been implemented.

## Final Android artifact

powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 Build exited 0. Unity produced Builds/Android/RealityStrike-dev.apk (57,292,968 bytes). Android SDK apksigner verified v2 signing. aapt confirmed com.hksut.realitystrike 0.0.1, min 26, target 36, arm64-v8a. The manifest declares CAMERA and INTERNET. M0 does not start a camera or LAN session. The SHA-256 matched before USB installation.

SHA-256 DF5988ABB508ACEB01D837179BE1B89DD58500084B6F6B7B25E9C3DDD6C9BC9E

Unity reported four persistent allocations at batch build shutdown. No allocation stack was supplied. This warning remains untriaged and does not establish a leak on Android. See Logs/M0-Build.log.
