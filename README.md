# Reality Strike | M1 solo training and loadout

Open RealityStrike in landscape. **Camera Training** works on the Redmi A5 without ARCore. **AR Training** places targets above a detected surface on supported phones. Both modes use the rear camera. Only rendered drones can score. The app does not identify people, record images or transmit video.

## Pick a blaster

Open **Loadout** on the menu. Select a model, tap **Test Fire** for its sound and recoil, then **Equip**. Sound can be toggled on the main menu. Your choice is saved on this phone.

| Model | Style | Feedback |
|---|---|---|
| Striker L (default) | Sand and charcoal, SCAR-L inspired | Fast, bright pulse and light kick |
| Comet M | Walnut and steel, AKM inspired | Deep, slower boom and strong kick |
| Sunbeam | Matte graphite | Smooth laser chirp and medium kick |

During training, tap the name above **Reload** to cycle models, or press Q in the Editor. Switching preserves the energy pool, score and timer. Wait for an active reload to finish. Hold **Fire** to repeat at the center ring or tap an individual drone. Recoil moves only the model.

## Play a round

1. Stay still in a clear private space. Keep other people out of view. Tap **How to Play** for the controls or **Sound On** to mute.
2. Choose **Camera Training** for targets moving across the screen. Allow the camera while using the app. If permission is denied permanently, open Android Settings > Apps > RealityStrike > Permissions > Camera, allow access, return and tap **Retry**.
3. On a supported AR phone, choose **AR Training**. First-time provider setup can require internet. Slowly point the phone around a well-lit, textured floor, keep the ring on a clear spot and tap **Place Drone**. If tracking is lost, the timer stops. Rescan, or choose **Use Camera**. A phone without the AR hardware feature falls back to camera training.
4. Tap the drone directly or tap **Fire** to tag at the center ring. A hit scores 10 points. An expired drone costs 10 health. A missed tap spends one energy cell. Tap **Reload** at lower left for a 1.5 s charge from the reserve. You start with 100 health, 30 loaded and 90 reserve.
5. Use the pause button at top right or Android Back to pause. Backgrounding an active round also pauses it. The round ends after three minutes, zero health or complete energy depletion. Choose **Play Again** or **Main Menu**.

For an offline check, finish any initial AR provider installation first, disconnect from the network, reopen the app and play through to results. Check the camera orientation, HUD and sound on the phone. Record observations in [the device matrix](Docs/DeviceTestMatrix.md).

## Install the development build on Android

Use an ARM64 phone on Android 8.0 or newer. In Settings > About phone, tap Build number seven times and enter the PIN if requested. Enable USB debugging in Developer options. Connect one unlocked phone with a data cable and authorize the PC. In PowerShell run

    cd C:\Users\hksut\RealityStrike
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 Install

The script uses the embedded platform-tools adb to install Builds\Android\RealityStrike-M1-loadout.apk with -r and start com.hksut.realitystrike. If unauthorized, acknowledge the USB prompt. For a missing phone check the cable, USB mode and vendor driver. For a signing conflict keep the original signing key or use another app ID to preserve data. Alternatively copy the APK to Downloads on the phone and open it in Files. You can revoke USB debugging or temporary install permissions afterward.

## Build and test on Windows

Use Unity 6.7 LTS 6000.7.0f1 with Android Build Support, OpenJDK and the embedded SDK and NDK. Initial package and Gradle downloads need internet. Close the Editor before these batch commands. Run individually at the project root.

    powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 Prepare
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 EditMode
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 PlayMode
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M1.ps1 Build

Logs/M1-*.log and Logs/*Mode-*.xml contain the results. Build also runs Prepare. For interactive use open the project via Hub, select Android in File > Build Profiles, then Reality Strike > Prepare M1. Open Assets/_Game/Scenes/Bootstrap.unity and press Play. The Editor uses synthetic targets on a plain background without accessing a camera. Click a target, press Space for center fire, R for reload or Escape for pause. Stop Play Mode before Reality Strike > Build Android development APK.

## Project map

- Assets/_Game/Scenes contains Bootstrap, MainMenu and ARGameplay. Lobby, Calibration, NetworkSandbox and Results remain placeholders. Solo results appear within ARGameplay.
- Assets/_Game/Config/Training.asset holds the round rules and target lifetime. Domain contains the engine-independent round. Presentation owns the menu, HUD and touch interactions. AR owns permissions, rear preview, tracking and teardown.
- Effects builds original mesh assets and synthesizes sounds locally. Reality Strike > Rebuild training models regenerates all three blasters and the Orbit drone. Editor/TrainingSetup.cs wires the scenes, loadout, XR components, renderer features and UI. For synthetic previews run the PlayMode command with -Preview and inspect Logs/M1-*.png.
- Android uses Mobile URP, fixed landscape, ARM64 IL2CPP, minimum API 26 and automatic target SDK. XR is initialized only on demand. Package versions are in Packages/manifest.json and packages-lock.json. The engine analytics module is a transitive dependency of AR Foundation and Entities. Analytics submission is off. No advertising, Firebase or online game services are initialized.
- The title backdrop is original generated art. The display and text fonts are Tomorrow Black Italic and Barlow SemiBold from the Google Fonts repository, with each OFL license in Assets/_Game/Art/Fonts.
- M0 is preserved on milestone/m0. Check out that branch separately for its historical setup and launcher. See [implementation status](Docs/ImplementationStatus.md) for verification scope.
