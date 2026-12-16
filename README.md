# Reality Strike | M0

Unity 6.7 LTS (6000.7.0f1), Android development APK. This checkpoint tests installation, startup and a safe-area-aware status screen. No training, camera session, room, account or backend is started.

## Install on a phone from Windows

Use an ARM64 Android 8.0 or newer device. On the phone open Settings > About phone (on Samsung open Software information). Tap Build number seven times and enter the phone PIN if prompted. In Settings search for Developer options, enable USB debugging, then connect to this PC with a USB data cable. Unlock and authorize this computer on the phone.

In PowerShell run

    cd C:\Users\hksut\RealityStrike
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 Install

This uses Unity's platform-tools adb, lists devices, installs Builds\Android\RealityStrike-dev.apk with adb install -r and starts com.hksut.realitystrike. Connect just one phone. For unauthorized, unlock and accept the prompt. For no device, try USB file transfer, a different cable or the manufacturer's Windows USB driver. A signature conflict requires the original signing key or a different app ID. Avoid uninstalling if you need existing data.

Expect a dark landscape screen with REALITY / STRIKE and M0 / LAUNCH OK. Press Home, resume, then close and reopen RealityStrike in airplane mode. Check that both labels are visible around any cutout. Record the result in Docs/DeviceTestMatrix.md. You can disable debugging afterward.

Alternatively copy the APK to Downloads on the phone, tap it in Files and allow installation from that source if prompted. Open RealityStrike and revoke that source permission afterward.

## Reproduce

Install the exact Editor with Android Build Support, OpenJDK and Android SDK & NDK Tools. Use the embedded tools. Initial package and Gradle downloads need internet. Close Unity before the batch commands. Run these individually in PowerShell at the project root.

    powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 Prepare
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 EditMode
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 PlayMode
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M0.ps1 Build

See Logs/M0-*.log and test XML in Logs. Build also runs Prepare. The generator restores missing scenes, configures XR and replaces the shared scene list. It preserves existing scenes. To regenerate Launch.prefab restore it from Git or regenerate it together with MainMenu in a clean working copy.

For interactive use open the root from Hub. In File > Build Profiles switch to Android with the shared scene list. Select Reality Strike > Prepare M0, open Assets/_Game/Scenes/Bootstrap.unity and press Play. Stop Play Mode before using Reality Strike > Build Android development APK. No Inspector wiring is required.

## Layout

Assets/_Game/Scripts/Application contains the startup flow. Presentation handles screen insets. Domain is an engine-free assembly boundary. AR and Networking are reserved adapter assemblies. Editor contains the generator and build entry point. Tests are separate assemblies. Bootstrap loads MainMenu. Lobby, Calibration, ARGameplay, NetworkSandbox and Results are intentionally empty. Original tutorial content is retained outside _Game and excluded from the scene list.

Package manifest and lockfile pin dependencies. Android uses the existing Mobile URP quality profile, IL2CPP, ARM64, minimum API 26 and automatic target SDK. The package ID com.hksut.realitystrike is provisional. XR startup is disabled and ARCore optional. AR Foundation and Entities pull in the built-in Unity analytics module transitively. Unity Analytics is disabled. No advertising, Firebase or cloud service integration was added.
