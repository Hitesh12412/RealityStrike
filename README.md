# Reality Strike

## Camera Duel and Arena

Install a fresh build on each phone. The RS-6.0 room protocol rejects clients with the old stationary target logic. Use a private play area with only consenting players in view. Join the same Wi-Fi room, choose **Duel** for two players or **Arena** for three or four, and ready up. Allow the rear camera and local network access.

- In **Duel**, frame the other player's shoulders and torso. Both phones automatically signal readiness on the first good pose. If the camera sees multiple people, hits stop until just one is visible. A single bystander could be mistaken for the other player.
- In **Arena**, wear distinct shirt colours. Centre each named player with shoulders and hips visible and tap **Confirm**. Each phone uses a local shirt colour sample and recent position to associate live poses with names. **Pair Again** restarts pairing for the room. Similar colours, changing light and overlap can confuse this estimate.
- A missing detection, uncertain match or observation older than 180 ms disables that hit area. Tags use visible joint estimates and their connecting segments. Partial cover can still lead to pose errors. The host validates the target seat, zone, timing and ammunition, trusting the shooting phone for the local observation.
- iOS uses Vision. Android uses the bundled MoveNet MultiPose model and LiteRT. Camera images, joint coordinates and colour samples stay in memory on the phone. Duel mode uses the camera preview without AR plane setup or GPS. Solo AR training continues to use AR Foundation.

### Device check

With two phones, confirm that a stationary tag changes the named opponent's health. Step sideways while keeping the first phone still. Fire at the original location, the new location, then an empty view. Only the second shot should score. Repeat in both landscape orientations, while aiming, and after pausing. In Arena, have two players cross and leave the frame in different orders. Check that only the correct name loses health and ambiguous observations do not score.

## Drone Rush over Wi-Fi

1. Install the same build on both phones. Connect them to the same private Wi-Fi with peer communication enabled. To verify offline play, use a router with no internet uplink and turn off mobile data on both phones. Keep the game open on both.
2. On the first phone choose **Wi-Fi Rooms**. Set a player name, leave UDP port 7777 or enter an unused port from 1024 to 65535, tap the mode selector until it shows Drones with the desired player limit, then choose **Create Room**. The limit includes you.
3. On the second phone choose **Wi-Fi Rooms**, use a different name and the same port. Enter the host's IPv4 address without the port and the six-digit PIN from the host screen. Tap **Join Room**. The PIN controls admission on a trusted network. Traffic is unencrypted.
4. When Android asks, allow the camera while using the app to see your own rear camera feed. If camera access is unavailable, the game can still display drones against a plain background. Stay still in a clear space. The game shares virtual drone state and scores, never camera frames.
5. Tap **Ready** on both phones, then **Start** on the host. The gameplay screen opens during a three-second countdown. Each player sees the same virtual drone in screen space. Tap it directly, or use **Fire** when it crosses the center. Tap the model name to switch. Reload takes 1.5 seconds.
6. The first tag accepted by the host earns 10 points. An escaped drone costs everyone 10 HP. Watch the standings under the timer. Players who run out of health or energy can watch the rest of the round. The match ends at 60 seconds or when everyone is out. Highest score wins and equal top scores draw.
7. The host can choose **Rematch** at results. Both players return to the room, ready up again and start with fresh scores. The pause menu leaves the network clock running. A departing client aborts the round. If the host leaves, clients return to room entry. Backgrounding closes the local session.

If the connection times out, check the host IP, port, router client isolation, VPN and Wi-Fi. If the host cannot open a room, try a different port. Use private IPv4 addressing in the 10.x, 172.16–31.x or 192.168.x ranges. No discovery or internet relay is used.

## Solo training

Open RealityStrike in landscape. **Camera Training** works on the Redmi A5 without ARCore. **AR Training** places targets above a detected surface on supported phones. Both modes use the rear camera. Only rendered drones can score. Solo modes do not use body tracking. The game does not record or transmit camera images.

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
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 Install

With multiple USB devices, append -Serial followed by the device serial from adb devices. Run once per phone. The script uses the embedded platform-tools adb to install Builds\Android\RealityStrike-M4-DroneRush.apk with -r and start com.hksut.realitystrike. If unauthorized, acknowledge the USB prompt. For a missing phone check the cable, USB mode and vendor driver. For a signing conflict keep the original signing key or use another app ID to preserve data. Alternatively copy the APK to Downloads on the phone and open it in Files. You can revoke USB debugging or temporary install permissions afterward.

## Build and test on Windows

Use Unity 6.7 LTS 6000.7.0f1 with Android Build Support, OpenJDK and the embedded SDK and NDK. Initial package and Gradle downloads need internet. Close the Editor before these batch commands. Run individually at the project root.

    powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 Prepare
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 EditMode
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 PlayMode
    powershell -NoProfile -ExecutionPolicy Bypass -File .\M4.ps1 Build

Logs/M4-*.log and Logs/*Mode-*.xml contain the results. Build also runs Prepare. For interactive use open the project via Hub, select Android in File > Build Profiles, then Reality Strike > Prepare M4. Open Assets/_Game/Scenes/Bootstrap.unity and press Play. The Editor uses synthetic targets on a plain background without accessing a camera. Click a target, press Space for center fire, R for reload or Escape for pause. Stop Play Mode before Reality Strike > Build Android development APK.

## Project map

- Assets/_Game/Scenes contains Bootstrap, MainMenu and ARGameplay. NetworkSandbox runs the direct LAN room. Lobby, Calibration and Results remain placeholders. Solo results appear within ARGameplay.
- Assets/_Game/Config/Training.asset holds the round rules and target lifetime. Domain contains the engine-independent round. Presentation owns the menu, HUD and touch interactions. AR owns permissions, rear preview, tracking and teardown.
- Effects builds original mesh assets and synthesizes sounds locally. Reality Strike > Rebuild training models regenerates all three blasters and the Orbit drone. Editor/TrainingSetup.cs wires the scenes, loadout, XR components, renderer features and UI. For synthetic previews run the PlayMode command with -Preview and inspect Logs/M1-*.png.
- Android uses Mobile URP, fixed landscape, ARM64 IL2CPP, minimum API 26 and automatic target SDK. XR is initialized only on demand. Package versions are in Packages/manifest.json and packages-lock.json. The engine analytics module is a transitive dependency of AR Foundation and Entities. Analytics submission is off. No advertising, Firebase or online game services are initialized.
- The title backdrop is original generated art. The display and text fonts are Tomorrow Black Italic and Barlow SemiBold from the Google Fonts repository, with each OFL license in Assets/_Game/Art/Fonts.
- M0 is preserved on milestone/m0. Check out that branch separately for its historical setup and launcher. See [implementation status](Docs/ImplementationStatus.md) for verification scope.
