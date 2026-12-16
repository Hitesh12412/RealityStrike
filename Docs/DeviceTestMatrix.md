# Physical device checks

## Drone Rush | 16 December 2026

The Redmi A5 (Android 15) hosted version 0.4.0 (6) with a vivo V2355 (Android 16) client. Both entered camera gameplay from the ready lobby. Both logged 19 drone resolutions, 30 HP left and a final score of 110 to 10 in favor of the vivo. The host had 11 energy left in the magazine and the client had zero. This was a live Wi-Fi run. A test with all internet routes disabled remains pending.

On the vivo the first permission dialog was followed by an unresponsive join screen. Restarting after approval allowed connection. The 0.4.1 patch defers networking until the Unity player regains focus. Both devices already had permission after the initial test. A fresh permission prompt still needs retesting.

## M2 direct rooms | 16 December 2026

| Test | Result |
|---|---|
| Redmi A5, Android 15, upgrade and launch | Passed for 0.1.2 and 0.2.0. Camera training on 0.1.2 logged hits, model changes and reloads. |
| Redmi A5 host and Unity Editor client | Passed on private Wi-Fi and wired LAN. Both names and ready states were visible, countdown ran, both peers reached Running and Finished, and the phone freed the slot after the client exited. Logs/Phone.xml records the Editor result. |
| Address entry on Redmi | Passed with individual input events. A fast automated text injection dropped one digit. Unity warned about the Game Activity keyboard. Check the displayed address before joining. |
| Editor loopback | Passed wrong PIN rejection, join, ready, countdown, running, abort on client leave, reconnect and host shutdown. |
| Redmi A5 host and vivo V2355 Android 16 client | Passed on the same Wi-Fi with 0.2.0 (5). Both showed the two aliases, ready status, Running and Finished. Host reset to the lobby with both players listed. The vivo USB connection dropped after completion. Redacted captures are in Builds/Android/M2-Redmi-finished.png and M2-vivo-finished.png. |
| Two real phones, no internet | Pending. Both phones had mobile data enabled. Hotspot and iOS remain unverified. |

## M1 loadout | Redmi A5, Android 15, 16 December 2026

Version 0.1.1 (3) upgraded the existing app over USB. The Loadout panel displayed Comet M in landscape. Logcat confirmed Test Fire events for Comet M, Sunbeam and Striker L, then Comet M equipped and started Camera Training. Hits added 10 points each and spent energy. The menu capture is Builds/Android/M1-LoadoutMenu.png. Audio samples were checked in Unity. Phone speaker loudness and sound quality were not independently measured.

## M1 | Redmi A5, Android 15, 16 December 2026

| Check | Result |
|---|---|
| USB upgrade and launch | Passed. 0.1.0 (2) installed over M0, cold start succeeded. Both training choices, sound and help appeared in landscape. |
| Camera Training | Passed startup. Permission was granted, Camera2 opened camera 0, selected 30 FPS and delivered frames to the app. The rate is a camera configuration, not a measured game frame rate. |
| Tap, score and health | Confirmed live hits added 10 points, misses consumed energy and successive expiries removed 10 health each. |
| Empty reload | Confirmed at 240 points. At 11:28:22 the HUD state was 0 loaded and 90 reserve. At 11:28:23 it was 30 loaded and 60 reserve. Further hits increased the score to 270. |
| Pause | The phone stopped preview, closed the camera and logged a pause with 270 points, 30 health and 11 / 60 energy. |
| Fallback | At 11:29:11 the AR path reported unavailable, opened camera training, reset to 0 points / 100 health / 30 loaded / 90 reserve, then scored a hit. |
| End of round and replay | Passed in the Editor. No complete round observed on the phone before pause. |
| Offline round | Unverified. Android reported an active default network during the observed sessions. Test through results and Play Again with Wi-Fi and mobile data off. |
| Tracked AR | Unsupported test handset. Still requires a second device with ARCore support. |

Only the menu was captured on the phone (Builds/Android/M1-menu.png). Player events were checked using Logcat. No camera image was copied from the device. See README for the offline test steps.

## M0 | Startup

| Build | Phone and Android version | Install | Landscape launch | Resume | Cold restart | Offline relaunch |
|---|---|---|---|---|---|---|
| M0 development 0.0.1 (1) | Redmi A5 (25028RN03I), Android 15 (API 35), ARM64 | Passed | Passed | Passed | Passed | Not tested |

## 16 December 2026

Installed the verified APK over USB using M0.ps1 Install. The 1640 x 720 landscape screen showed both labels in full, including M0 / LAUNCH OK. Camera permission remained ungranted. Home followed by a hot start resumed the same process. A forced stop followed by a cold start created a new process. All three screen captures matched byte for byte. The local captures are in Builds/Android as M0-launch.png, M0-resume.png and M0-cold-start.png.

Unity received a low-memory notification while backgrounded, then resumed successfully. Android recorded only the deliberate force stop for this app at the time of testing. The phone had an active network. Airplane mode was not changed.

## AR compatibility

The Redmi A5 reported false for `adb shell pm has-feature android.hardware.camera.ar`. The command `adb shell pm path com.google.ar.core` returned no package path. The model was absent from [Google's ARCore list](https://developers.google.com/ar/devices) when checked. Use a listed phone to test tracked AR. No AR session was started in M0.
